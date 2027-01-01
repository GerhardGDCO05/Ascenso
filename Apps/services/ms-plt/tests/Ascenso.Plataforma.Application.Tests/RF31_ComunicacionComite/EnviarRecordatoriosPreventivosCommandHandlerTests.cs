using Ascenso.Plataforma.Application.Comunicaciones.Comandos.EnviarRecordatoriosPreventivos;
using Ascenso.Plataforma.Application.Comunicaciones.Interfaces;
using Ascenso.Plataforma.Application.Comunicaciones.Servicios;
using Ascenso.Plataforma.Application.Tests.RF31_ComunicacionComite.Dobles;
using Ascenso.Plataforma.Application.Tests.RF31_ComunicacionComite.ObjectMothers;
using Ascenso.Plataforma.Domain.Comunicaciones.Agregados;
using Ascenso.Plataforma.Domain.Comunicaciones.Entidades;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Ascenso.Plataforma.Application.Tests.RF31_ComunicacionComite;

// RF-31 (HU 31.2 / RN-PLT-06): Barrido de recordatorios preventivos agrupados, zona America/Caracas e idempotencia.
public sealed class EnviarRecordatoriosPreventivosCommandHandlerTests
{
    private static EnviarRecordatoriosPreventivosCommandHandler CrearSut(
        IPlazoVigiladoRepository? plazoRepo = null,
        IConfiguracionRecordatorioRepository? configRepo = null,
        IRegistroRecordatorioRepository? registroRepo = null,
        INotificacionRepository? notificacionRepo = null,
        IUnitOfWork? unitOfWork = null,
        IResolvedorDestinatarioCorreo? resolvedor = null,
        IServicioCorreoElectronico? correo = null,
        DateTimeOffset? ahoraUtc = null)
    {
        var uow = unitOfWork ?? Substitute.For<IUnitOfWork>();
        if (unitOfWork is null)
        {
            uow.EjecutarEnTransaccionAsync(Arg.Any<Func<CancellationToken, Task>>(), Arg.Any<CancellationToken>())
                .Returns(call => call.Arg<Func<CancellationToken, Task>>()(call.Arg<CancellationToken>()));
        }

        return new EnviarRecordatoriosPreventivosCommandHandler(
            plazoRepo ?? Substitute.For<IPlazoVigiladoRepository>(),
            configRepo ?? Substitute.For<IConfiguracionRecordatorioRepository>(),
            registroRepo ?? Substitute.For<IRegistroRecordatorioRepository>(),
            notificacionRepo ?? Substitute.For<INotificacionRepository>(),
            uow,
            resolvedor ?? Substitute.For<IResolvedorDestinatarioCorreo>(),
            correo ?? new ServicioCorreoEspia(),
            new ConstructorMensajeComite(ComunicacionAplicacionMother.OpcionesPorDefecto()),
            new FakeTimeProvider(ahoraUtc ?? ComunicacionAplicacionMother.FechaBaseUtc));
    }

    // HU 31.2 (RF-31): Programa sin configuración explícita aplica [5, 2] y agrupa 2 pendientes parciales en 1 recordatorio.
    [Fact]
    public async Task EnviarRecordatorios_ProgramaSinConfiguracionYDosPendientes_AplicaPorDefectoYEnviaUnRecordatorioAgrupado()
    {
        // Arrange (2 pendientes de 3 originales; el 3.º ya fue cumplido y no aparece en pendientes)
        var plazoRepo = Substitute.For<IPlazoVigiladoRepository>();
        plazoRepo.ListarPendientesVigentesAsync(TipoPlazoVencimiento.EvaluacionComite, new DateOnly(2026, 11, 10), Arg.Any<CancellationToken>())
            .Returns([
                ComunicacionAplicacionMother.CrearPlazo(ComunicacionAplicacionMother.Asignacion1Id, ComunicacionAplicacionMother.EvaluadorAId, "EXP-001", new DateOnly(2026, 11, 15)),
                ComunicacionAplicacionMother.CrearPlazo(ComunicacionAplicacionMother.Asignacion2Id, ComunicacionAplicacionMother.EvaluadorAId, "EXP-002", new DateOnly(2026, 11, 15))
            ]);
        var configRepo = Substitute.For<IConfiguracionRecordatorioRepository>();
        configRepo.ListarPorTipoAsync(TipoPlazoVencimiento.EvaluacionComite, Arg.Any<CancellationToken>())
            .Returns([]);

        var notificaciones = new List<Notificacion>();
        var notificacionRepo = Substitute.For<INotificacionRepository>();
        notificacionRepo.AgregarAsync(Arg.Do<Notificacion>(n => notificaciones.Add(n)), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        var registros = new List<RegistroRecordatorio>();
        var registroRepo = Substitute.For<IRegistroRecordatorioRepository>();
        registroRepo.AgregarAsync(Arg.Do<RegistroRecordatorio>(r => registros.Add(r)), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var resolvedor = Substitute.For<IResolvedorDestinatarioCorreo>();
        resolvedor.ResolverPorUsuarioIdAsync(ComunicacionAplicacionMother.EvaluadorAId, Arg.Any<CancellationToken>())
            .Returns(ComunicacionAplicacionMother.DestinatarioActivo(ComunicacionAplicacionMother.EvaluadorAId, "eval@ascenso.edu"));

        var correoEspia = new ServicioCorreoEspia();
        var sut = CrearSut(
            plazoRepo: plazoRepo,
            configRepo: configRepo,
            registroRepo: registroRepo,
            notificacionRepo: notificacionRepo,
            resolvedor: resolvedor,
            correo: correoEspia);

        // Act
        var resumen = await sut.EjecutarAsync(new EnviarRecordatoriosPreventivosCommand(), CancellationToken.None);

        // Assert
        resumen.Enviados.Should().Be(1);
        resumen.OmitidosPorIdempotencia.Should().Be(0);
        notificaciones.Should().ContainSingle();
        notificaciones[0].Prioridad.Should().Be(PrioridadNotificacion.Normal);
        notificaciones[0].Mensaje.Should().Contain("2 postulación(es) pendiente(s)");
        notificaciones[0].UrlAccion.Should().EndWith("/evaluaciones");
        notificaciones[0].UrlAccion.Should().NotContain("/evaluaciones/convocatorias/");
        notificaciones[0].Mensaje.Should().NotMatchRegex(@"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}");
        notificaciones[0].Mensaje.Should().NotMatchRegex(@"(?<![0-9a-fA-F])[0-9a-fA-F]{32}(?![0-9a-fA-F])");
        registros.Should().ContainSingle(r => r.DiasAnticipacion == 5 && r.NotificacionId == notificaciones[0].Id);
        correoEspia.Enviados.Should().ContainSingle(c => c.Destinatario == "eval@ascenso.edu");
    }

    // HU 31.2 (RF-31 / DDD V7 UTC-4): Calcula "hoy" en zona America/Caracas (2026-11-11T02:30Z => 2026-11-10 en Caracas => 5 días hasta 2026-11-15).
    [Fact]
    public async Task EnviarRecordatorios_EnMadrugadaUtcQueAunEsDiaAnteriorEnCaracas_CalculaDiasConZonaAmericaCaracas()
    {
        // Arrange (02:30 UTC del 11 nov = 22:30 UTC-4 del 10 nov)
        var horaUtcBorde = new DateTimeOffset(2026, 11, 11, 2, 30, 0, TimeSpan.Zero);
        var hoyCaracasEsperado = new DateOnly(2026, 11, 10);

        var plazoRepo = Substitute.For<IPlazoVigiladoRepository>();
        plazoRepo.ListarPendientesVigentesAsync(TipoPlazoVencimiento.EvaluacionComite, hoyCaracasEsperado, Arg.Any<CancellationToken>())
            .Returns([
                ComunicacionAplicacionMother.CrearPlazo(ComunicacionAplicacionMother.Asignacion1Id, ComunicacionAplicacionMother.EvaluadorAId, "EXP-001", new DateOnly(2026, 11, 15))
            ]);
        var configRepo = Substitute.For<IConfiguracionRecordatorioRepository>();
        configRepo.ListarPorTipoAsync(TipoPlazoVencimiento.EvaluacionComite, Arg.Any<CancellationToken>())
            .Returns([]);
        var resolvedor = Substitute.For<IResolvedorDestinatarioCorreo>();
        resolvedor.ResolverPorUsuarioIdAsync(ComunicacionAplicacionMother.EvaluadorAId, Arg.Any<CancellationToken>())
            .Returns(ComunicacionAplicacionMother.DestinatarioActivo());

        var correoEspia = new ServicioCorreoEspia();
        var sut = CrearSut(
            plazoRepo: plazoRepo,
            configRepo: configRepo,
            resolvedor: resolvedor,
            correo: correoEspia,
            ahoraUtc: horaUtcBorde);

        // Act
        var resumen = await sut.EjecutarAsync(new EnviarRecordatoriosPreventivosCommand(), CancellationToken.None);

        // Assert
        resumen.Enviados.Should().Be(1);
        correoEspia.Enviados.Should().ContainSingle();
    }

    // HU 31.2 (RF-31): Un recordatorio con <= 2 días restantes se genera con prioridad Alta.
    [Fact]
    public async Task EnviarRecordatorios_ConDosDiasRestantes_AsignaPrioridadAlta()
    {
        // Arrange
        var plazoRepo = Substitute.For<IPlazoVigiladoRepository>();
        plazoRepo.ListarPendientesVigentesAsync(TipoPlazoVencimiento.EvaluacionComite, new DateOnly(2026, 11, 10), Arg.Any<CancellationToken>())
            .Returns([
                ComunicacionAplicacionMother.CrearPlazo(ComunicacionAplicacionMother.Asignacion1Id, ComunicacionAplicacionMother.EvaluadorAId, "EXP-001", ComunicacionAplicacionMother.FechaLimiteDosDias)
            ]);
        var configRepo = Substitute.For<IConfiguracionRecordatorioRepository>();
        configRepo.ListarPorTipoAsync(TipoPlazoVencimiento.EvaluacionComite, Arg.Any<CancellationToken>())
            .Returns([]);
        var notificaciones = new List<Notificacion>();
        var notificacionRepo = Substitute.For<INotificacionRepository>();
        notificacionRepo.AgregarAsync(Arg.Do<Notificacion>(n => notificaciones.Add(n)), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        var resolvedor = Substitute.For<IResolvedorDestinatarioCorreo>();
        resolvedor.ResolverPorUsuarioIdAsync(ComunicacionAplicacionMother.EvaluadorAId, Arg.Any<CancellationToken>())
            .Returns(ComunicacionAplicacionMother.DestinatarioActivo());

        var sut = CrearSut(plazoRepo: plazoRepo, configRepo: configRepo, notificacionRepo: notificacionRepo, resolvedor: resolvedor);

        // Act
        var resumen = await sut.EjecutarAsync(new EnviarRecordatoriosPreventivosCommand(), CancellationToken.None);

        // Assert
        resumen.Enviados.Should().Be(1);
        notificaciones.Should().ContainSingle().Which.Prioridad.Should().Be(PrioridadNotificacion.Alta);
    }

    // HU 31.2 (RF-31): Si los días restantes no coinciden con la anticipación configurada, no envía recordatorio.
    [Fact]
    public async Task EnviarRecordatorios_CuandoDiaNoCoincideConConfigurados_NoEnviaNada()
    {
        // Arrange (cierre a 4 días; programa configurado en [5, 2])
        var plazoRepo = Substitute.For<IPlazoVigiladoRepository>();
        plazoRepo.ListarPendientesVigentesAsync(TipoPlazoVencimiento.EvaluacionComite, new DateOnly(2026, 11, 10), Arg.Any<CancellationToken>())
            .Returns([
                ComunicacionAplicacionMother.CrearPlazo(ComunicacionAplicacionMother.Asignacion1Id, ComunicacionAplicacionMother.EvaluadorAId, "EXP-DIA4", new DateOnly(2026, 11, 14))
            ]);
        var configRepo = Substitute.For<IConfiguracionRecordatorioRepository>();
        configRepo.ListarPorTipoAsync(TipoPlazoVencimiento.EvaluacionComite, Arg.Any<CancellationToken>())
            .Returns([
                ComunicacionAplicacionMother.CrearConfiguracion(programaId: ComunicacionAplicacionMother.ProgramaId, dias: [5, 2], activo: true)
            ]);
        var correoEspia = new ServicioCorreoEspia();
        var sut = CrearSut(plazoRepo: plazoRepo, configRepo: configRepo, correo: correoEspia);

        // Act
        var resumen = await sut.EjecutarAsync(new EnviarRecordatoriosPreventivosCommand(), CancellationToken.None);

        // Assert
        resumen.Enviados.Should().Be(0);
        resumen.OmitidosPorIdempotencia.Should().Be(0);
        correoEspia.Enviados.Should().BeEmpty();
    }

    // HU 31.2 (RF-31): Si la configuración del programa está inactiva, no envía recordatorio.
    [Fact]
    public async Task EnviarRecordatorios_CuandoConfiguracionEstaInactiva_NoEnviaNada()
    {
        // Arrange
        var programaInactivo = Guid.Parse("01950000-0000-7000-8000-000000004999");
        var plazoRepo = Substitute.For<IPlazoVigiladoRepository>();
        plazoRepo.ListarPendientesVigentesAsync(TipoPlazoVencimiento.EvaluacionComite, new DateOnly(2026, 11, 10), Arg.Any<CancellationToken>())
            .Returns([
                ComunicacionAplicacionMother.CrearPlazo(ComunicacionAplicacionMother.Asignacion2Id, ComunicacionAplicacionMother.EvaluadorAId, "EXP-INAC", new DateOnly(2026, 11, 15), programaId: programaInactivo)
            ]);
        var configRepo = Substitute.For<IConfiguracionRecordatorioRepository>();
        configRepo.ListarPorTipoAsync(TipoPlazoVencimiento.EvaluacionComite, Arg.Any<CancellationToken>())
            .Returns([
                ComunicacionAplicacionMother.CrearConfiguracion(programaId: programaInactivo, dias: [5, 2], activo: false)
            ]);
        var correoEspia = new ServicioCorreoEspia();
        var sut = CrearSut(plazoRepo: plazoRepo, configRepo: configRepo, correo: correoEspia);

        // Act
        var resumen = await sut.EjecutarAsync(new EnviarRecordatoriosPreventivosCommand(), CancellationToken.None);

        // Assert
        resumen.Enviados.Should().Be(0);
        resumen.OmitidosPorIdempotencia.Should().Be(0);
        correoEspia.Enviados.Should().BeEmpty();
    }

    // HU 31.2 (RF-31): Si el evaluador está inactivo, omite el envío de recordatorio.
    [Fact]
    public async Task EnviarRecordatorios_CuandoEvaluadorEstaInactivo_NoEnviaNada()
    {
        // Arrange
        var plazoRepo = Substitute.For<IPlazoVigiladoRepository>();
        plazoRepo.ListarPendientesVigentesAsync(TipoPlazoVencimiento.EvaluacionComite, new DateOnly(2026, 11, 10), Arg.Any<CancellationToken>())
            .Returns([
                ComunicacionAplicacionMother.CrearPlazo(ComunicacionAplicacionMother.Asignacion3Id, ComunicacionAplicacionMother.EvaluadorBId, "EXP-EVAL-INAC", new DateOnly(2026, 11, 15))
            ]);
        var configRepo = Substitute.For<IConfiguracionRecordatorioRepository>();
        configRepo.ListarPorTipoAsync(TipoPlazoVencimiento.EvaluacionComite, Arg.Any<CancellationToken>())
            .Returns([]);
        var resolvedor = Substitute.For<IResolvedorDestinatarioCorreo>();
        resolvedor.ResolverPorUsuarioIdAsync(ComunicacionAplicacionMother.EvaluadorBId, Arg.Any<CancellationToken>())
            .Returns(ComunicacionAplicacionMother.DestinatarioInactivo(ComunicacionAplicacionMother.EvaluadorBId));
        var correoEspia = new ServicioCorreoEspia();
        var sut = CrearSut(plazoRepo: plazoRepo, configRepo: configRepo, resolvedor: resolvedor, correo: correoEspia);

        // Act
        var resumen = await sut.EjecutarAsync(new EnviarRecordatoriosPreventivosCommand(), CancellationToken.None);

        // Assert
        resumen.Enviados.Should().Be(0);
        resumen.OmitidosPorIdempotencia.Should().Be(0);
        correoEspia.Enviados.Should().BeEmpty();
    }

    // HU 31.2 (RF-31 / RN-PLT-06): Cuando no hay ningún plazo pendiente, retorna resumen en cero.
    [Fact]
    public async Task EnviarRecordatorios_SinPlazosPendientes_RetornaCero()
    {
        // Arrange
        var plazoRepo = Substitute.For<IPlazoVigiladoRepository>();
        plazoRepo.ListarPendientesVigentesAsync(TipoPlazoVencimiento.EvaluacionComite, Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns([]);
        var sut = CrearSut(plazoRepo: plazoRepo);

        // Act
        var resumen = await sut.EjecutarAsync(new EnviarRecordatoriosPreventivosCommand(), CancellationToken.None);

        // Assert
        resumen.Enviados.Should().Be(0);
        resumen.OmitidosPorIdempotencia.Should().Be(0);
    }

    // HU 31.2 (RF-31 / RN-PLT-06): Reejecución el mismo día omite el recordatorio ya registrado sin enviar correo duplicado.
    [Fact]
    public async Task EnviarRecordatorios_CuandoRegistroYaExiste_OmitePorIdempotencia()
    {
        // Arrange
        var plazoRepo = Substitute.For<IPlazoVigiladoRepository>();
        plazoRepo.ListarPendientesVigentesAsync(TipoPlazoVencimiento.EvaluacionComite, new DateOnly(2026, 11, 10), Arg.Any<CancellationToken>())
            .Returns([
                ComunicacionAplicacionMother.CrearPlazo(ComunicacionAplicacionMother.Asignacion1Id, ComunicacionAplicacionMother.EvaluadorAId, "EXP-001", new DateOnly(2026, 11, 15))
            ]);
        var configRepo = Substitute.For<IConfiguracionRecordatorioRepository>();
        configRepo.ListarPorTipoAsync(TipoPlazoVencimiento.EvaluacionComite, Arg.Any<CancellationToken>())
            .Returns([]);
        var registroRepo = Substitute.For<IRegistroRecordatorioRepository>();
        registroRepo.ExisteAsync(
                TipoPlazoVencimiento.EvaluacionComite,
                ComunicacionAplicacionMother.ConvocatoriaId,
                ComunicacionAplicacionMother.EvaluadorAId,
                5,
                Arg.Any<CancellationToken>())
            .Returns(true);
        var resolvedor = Substitute.For<IResolvedorDestinatarioCorreo>();
        resolvedor.ResolverPorUsuarioIdAsync(ComunicacionAplicacionMother.EvaluadorAId, Arg.Any<CancellationToken>())
            .Returns(ComunicacionAplicacionMother.DestinatarioActivo());

        var correoEspia = new ServicioCorreoEspia();
        var sut = CrearSut(plazoRepo: plazoRepo, configRepo: configRepo, registroRepo: registroRepo, resolvedor: resolvedor, correo: correoEspia);

        // Act
        var resumen = await sut.EjecutarAsync(new EnviarRecordatoriosPreventivosCommand(), CancellationToken.None);

        // Assert
        resumen.Enviados.Should().Be(0);
        resumen.OmitidosPorIdempotencia.Should().Be(1);
        correoEspia.Enviados.Should().BeEmpty();
    }

    // HU 31.2 (RF-31 / RN-PLT-06): En carrera concurrente (violación de índice único), se traduce a no-op sin enviar correo.
    [Fact]
    public async Task EnviarRecordatorios_AnteConflictoConcurrenciaEnRegistro_OmiteSinEnviarCorreo()
    {
        // Arrange
        var plazoRepo = Substitute.For<IPlazoVigiladoRepository>();
        plazoRepo.ListarPendientesVigentesAsync(TipoPlazoVencimiento.EvaluacionComite, new DateOnly(2026, 11, 10), Arg.Any<CancellationToken>())
            .Returns([
                ComunicacionAplicacionMother.CrearPlazo(ComunicacionAplicacionMother.Asignacion1Id, ComunicacionAplicacionMother.EvaluadorAId, "EXP-001", new DateOnly(2026, 11, 15))
            ]);
        var configRepo = Substitute.For<IConfiguracionRecordatorioRepository>();
        configRepo.ListarPorTipoAsync(TipoPlazoVencimiento.EvaluacionComite, Arg.Any<CancellationToken>())
            .Returns([]);
        var uow = Substitute.For<IUnitOfWork>();
        uow.EjecutarEnTransaccionAsync(Arg.Any<Func<CancellationToken, Task>>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new ExcepcionConflictoConcurrencia("Registro duplicado concurrente.", ExcepcionConflictoConcurrencia.CodigoRestriccionUnicidad));
        var resolvedor = Substitute.For<IResolvedorDestinatarioCorreo>();
        resolvedor.ResolverPorUsuarioIdAsync(ComunicacionAplicacionMother.EvaluadorAId, Arg.Any<CancellationToken>())
            .Returns(ComunicacionAplicacionMother.DestinatarioActivo());

        var correoEspia = new ServicioCorreoEspia();
        var sut = CrearSut(plazoRepo: plazoRepo, configRepo: configRepo, unitOfWork: uow, resolvedor: resolvedor, correo: correoEspia);

        // Act
        var resumen = await sut.EjecutarAsync(new EnviarRecordatoriosPreventivosCommand(), CancellationToken.None);

        // Assert
        resumen.Enviados.Should().Be(0);
        resumen.OmitidosPorIdempotencia.Should().Be(1);
        correoEspia.Enviados.Should().BeEmpty();
    }
}
