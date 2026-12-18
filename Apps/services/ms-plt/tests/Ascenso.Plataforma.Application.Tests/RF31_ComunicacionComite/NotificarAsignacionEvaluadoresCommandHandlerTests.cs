using Ascenso.Plataforma.Application.Comunicaciones.Comandos.NotificarAsignacionEvaluadores;
using Ascenso.Plataforma.Application.Comunicaciones.Interfaces;
using Ascenso.Plataforma.Application.Comunicaciones.Servicios;
using Ascenso.Plataforma.Application.IntegracionEventos;
using Ascenso.Plataforma.Application.Tests.RF31_ComunicacionComite.Dobles;
using Ascenso.Plataforma.Application.Tests.RF31_ComunicacionComite.ObjectMothers;
using Ascenso.Plataforma.Domain.Comunicaciones.Agregados;
using Ascenso.Plataforma.Domain.Comunicaciones.Entidades;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;
using Ascenso.Plataforma.Domain.Interfaces;
using FluentAssertions;
using FluentValidation;
using NSubstitute;

namespace Ascenso.Plataforma.Application.Tests.RF31_ComunicacionComite;

// RF-31 (HU 31.1): Agrupación de notificaciones y plazos vigilados al asignar expedientes al comité.
public sealed class NotificarAsignacionEvaluadoresCommandHandlerTests
{
    private static NotificarAsignacionEvaluadoresCommandHandler CrearSut(
        INotificacionRepository? notificacionRepo = null,
        IPlazoVigiladoRepository? plazoRepo = null,
        IUnitOfWork? unitOfWork = null,
        IResolvedorDestinatarioCorreo? resolvedor = null,
        IServicioCorreoElectronico? correo = null,
        DateTimeOffset? ahoraUtc = null)
    {
        var uow = unitOfWork ?? Substitute.For<IUnitOfWork>();
        uow.EjecutarEnTransaccionAsync(Arg.Any<Func<CancellationToken, Task>>(), Arg.Any<CancellationToken>())
            .Returns(call => call.Arg<Func<CancellationToken, Task>>()(call.Arg<CancellationToken>()));

        return new NotificarAsignacionEvaluadoresCommandHandler(
            notificacionRepo ?? Substitute.For<INotificacionRepository>(),
            plazoRepo ?? Substitute.For<IPlazoVigiladoRepository>(),
            uow,
            resolvedor ?? Substitute.For<IResolvedorDestinatarioCorreo>(),
            correo ?? new ServicioCorreoEspia(),
            new ConstructorMensajeComite(ComunicacionAplicacionMother.OpcionesPorDefecto()),
            new NotificarAsignacionEvaluadoresCommandValidator(),
            new FakeTimeProvider(ahoraUtc ?? ComunicacionAplicacionMother.FechaBaseUtc));
    }

    // HU 31.1 (RF-31): 3 postulaciones a Evaluador A y 1 a Evaluador B generan 1 notificación agrupada por evaluador y 4 plazos.
    [Fact]
    public async Task NotificarAsignacion_TresYUnExpedientes_CreaUnaNotificacionPorEvaluadorYEnviaDosCorreos()
    {
        // Arrange (Stubs de lectura + Spies de salidas)
        var notificacionesGuardadas = new List<Notificacion>();
        var plazosGuardados = new List<PlazoVigilado>();
        var notificacionRepo = Substitute.For<INotificacionRepository>();
        notificacionRepo.AgregarAsync(Arg.Do<Notificacion>(n => notificacionesGuardadas.Add(n)), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        var plazoRepo = Substitute.For<IPlazoVigiladoRepository>();
        plazoRepo.AgregarAsync(Arg.Do<PlazoVigilado>(p => plazosGuardados.Add(p)), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var resolvedor = Substitute.For<IResolvedorDestinatarioCorreo>();
        resolvedor.ResolverPorUsuarioIdAsync(ComunicacionAplicacionMother.EvaluadorAId, Arg.Any<CancellationToken>())
            .Returns(ComunicacionAplicacionMother.DestinatarioActivo(ComunicacionAplicacionMother.EvaluadorAId, "eval.a@ascenso.edu"));
        resolvedor.ResolverPorUsuarioIdAsync(ComunicacionAplicacionMother.EvaluadorBId, Arg.Any<CancellationToken>())
            .Returns(ComunicacionAplicacionMother.DestinatarioActivo(ComunicacionAplicacionMother.EvaluadorBId, "eval.b@ascenso.edu"));

        var correoEspia = new ServicioCorreoEspia();
        var sut = CrearSut(
            notificacionRepo: notificacionRepo,
            plazoRepo: plazoRepo,
            resolvedor: resolvedor,
            correo: correoEspia);

        var comando = new NotificarAsignacionEvaluadoresCommand(
            ComunicacionAplicacionMother.ConvocatoriaId,
            ComunicacionAplicacionMother.ProgramaId,
            "Beca Excelencia",
            ComunicacionAplicacionMother.FechaLimiteCincoDias,
            EvaluadoresAsignadosAPostulacionPayload.MotivoAsignacionInicial,
            [
                new AsignacionEvaluadorItem(ComunicacionAplicacionMother.Asignacion1Id, ComunicacionAplicacionMother.EvaluadorAId, "EXP-001"),
                new AsignacionEvaluadorItem(ComunicacionAplicacionMother.Asignacion2Id, ComunicacionAplicacionMother.EvaluadorAId, "EXP-002"),
                new AsignacionEvaluadorItem(ComunicacionAplicacionMother.Asignacion3Id, ComunicacionAplicacionMother.EvaluadorAId, "EXP-003"),
                new AsignacionEvaluadorItem(ComunicacionAplicacionMother.Asignacion4Id, ComunicacionAplicacionMother.EvaluadorBId, "EXP-004")
            ]);

        // Act
        var resultado = await sut.EjecutarAsync(comando, CancellationToken.None);

        // Assert
        resultado.NotificacionesCreadas.Should().Be(2);
        resultado.CorreosEnviados.Should().Be(2);
        resultado.CorreosFallidos.Should().Be(0);
        plazosGuardados.Should().HaveCount(4);
        notificacionesGuardadas.Should().HaveCount(2);

        var notifA = notificacionesGuardadas.Single(n => n.UsuarioDestinatarioId == ComunicacionAplicacionMother.EvaluadorAId);
        notifA.Mensaje.Should().Contain("EXP-001").And.Contain("EXP-002").And.Contain("EXP-003");
        notifA.EstadoEnvio.Should().Be(EstadoEnvioNotificacion.Enviada);

        var notifB = notificacionesGuardadas.Single(n => n.UsuarioDestinatarioId == ComunicacionAplicacionMother.EvaluadorBId);
        notifB.Mensaje.Should().Contain("EXP-004");
        notifB.EstadoEnvio.Should().Be(EstadoEnvioNotificacion.Enviada);

        correoEspia.Enviados.Should().HaveCount(2);
    }

    // HU 31.1 (RF-31 / RF-39): Una reasignación por conflicto notifica al evaluador sustituto con su expediente.
    [Fact]
    public async Task NotificarAsignacion_ReasignacionPorConflicto_NotificaAlSustituto()
    {
        // Arrange
        var notificacionesGuardadas = new List<Notificacion>();
        var notificacionRepo = Substitute.For<INotificacionRepository>();
        notificacionRepo.AgregarAsync(Arg.Do<Notificacion>(n => notificacionesGuardadas.Add(n)), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        var resolvedor = Substitute.For<IResolvedorDestinatarioCorreo>();
        resolvedor.ResolverPorUsuarioIdAsync(ComunicacionAplicacionMother.EvaluadorBId, Arg.Any<CancellationToken>())
            .Returns(ComunicacionAplicacionMother.DestinatarioActivo(ComunicacionAplicacionMother.EvaluadorBId, "sustituto@ascenso.edu"));
        var correoEspia = new ServicioCorreoEspia();
        var sut = CrearSut(notificacionRepo: notificacionRepo, resolvedor: resolvedor, correo: correoEspia);

        var comando = new NotificarAsignacionEvaluadoresCommand(
            ComunicacionAplicacionMother.ConvocatoriaId,
            ComunicacionAplicacionMother.ProgramaId,
            "Beca Talento",
            ComunicacionAplicacionMother.FechaLimiteCincoDias,
            EvaluadoresAsignadosAPostulacionPayload.MotivoReasignacionConflicto,
            [new AsignacionEvaluadorItem(ComunicacionAplicacionMother.Asignacion1Id, ComunicacionAplicacionMother.EvaluadorBId, "EXP-CONF-01")]);

        // Act
        var resultado = await sut.EjecutarAsync(comando, CancellationToken.None);

        // Assert
        resultado.NotificacionesCreadas.Should().Be(1);
        resultado.CorreosEnviados.Should().Be(1);
        notificacionesGuardadas.Should().ContainSingle()
            .Which.Titulo.Should().StartWith("Reasignación");
        correoEspia.Enviados.Should().ContainSingle(c => c.Destinatario == "sustituto@ascenso.edu");
    }

    // HU 31.1 (RF-31): Si el evento ya fue procesado (plazos existentes), no crea notificación duplicada ni reenvía correo.
    [Fact]
    public async Task NotificarAsignacion_CuandoPlazosYaExisten_NoDuplicaNotificacionNiReenviaCorreo()
    {
        // Arrange
        var plazoRepo = Substitute.For<IPlazoVigiladoRepository>();
        plazoRepo.ExisteAsync(
                TipoPlazoVencimiento.EvaluacionComite,
                ComunicacionAplicacionMother.Asignacion1Id,
                ComunicacionAplicacionMother.EvaluadorAId,
                Arg.Any<CancellationToken>())
            .Returns(true);
        var notificacionRepo = Substitute.For<INotificacionRepository>();
        var correoEspia = new ServicioCorreoEspia();
        var sut = CrearSut(notificacionRepo: notificacionRepo, plazoRepo: plazoRepo, correo: correoEspia);

        var comando = new NotificarAsignacionEvaluadoresCommand(
            ComunicacionAplicacionMother.ConvocatoriaId,
            ComunicacionAplicacionMother.ProgramaId,
            "Beca Talento",
            ComunicacionAplicacionMother.FechaLimiteCincoDias,
            EvaluadoresAsignadosAPostulacionPayload.MotivoAsignacionInicial,
            [new AsignacionEvaluadorItem(ComunicacionAplicacionMother.Asignacion1Id, ComunicacionAplicacionMother.EvaluadorAId, "EXP-001")]);

        // Act
        var resultado = await sut.EjecutarAsync(comando, CancellationToken.None);

        // Assert
        resultado.NotificacionesCreadas.Should().Be(0);
        resultado.CorreosEnviados.Should().Be(0);
        await notificacionRepo.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
        correoEspia.Enviados.Should().BeEmpty();
    }

    // HU 31.1 (RF-31): Si un evaluador no tiene correo o falla SMTP, su notificación queda Fallida sin afectar al resto.
    [Fact]
    public async Task NotificarAsignacion_EvaluadorSinCorreoYFalloSmtp_ConservaBandejaSinAfectarOtrosEvaluadores()
    {
        // Arrange
        var notificacionesGuardadas = new List<Notificacion>();
        var notificacionRepo = Substitute.For<INotificacionRepository>();
        notificacionRepo.AgregarAsync(Arg.Do<Notificacion>(n => notificacionesGuardadas.Add(n)), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var resolvedor = Substitute.For<IResolvedorDestinatarioCorreo>();
        resolvedor.ResolverPorUsuarioIdAsync(ComunicacionAplicacionMother.EvaluadorAId, Arg.Any<CancellationToken>())
            .Returns((DestinatarioCorreo?)null);
        resolvedor.ResolverPorUsuarioIdAsync(ComunicacionAplicacionMother.EvaluadorBId, Arg.Any<CancellationToken>())
            .Returns(ComunicacionAplicacionMother.DestinatarioActivo(ComunicacionAplicacionMother.EvaluadorBId, "falla@ascenso.edu"));

        var correoEspia = new ServicioCorreoEspia(dest =>
            dest == "falla@ascenso.edu" ? new InvalidOperationException("SMTP caído") : null);
        var sut = CrearSut(notificacionRepo: notificacionRepo, resolvedor: resolvedor, correo: correoEspia);

        var comando = new NotificarAsignacionEvaluadoresCommand(
            ComunicacionAplicacionMother.ConvocatoriaId,
            ComunicacionAplicacionMother.ProgramaId,
            "Beca Talento",
            ComunicacionAplicacionMother.FechaLimiteCincoDias,
            EvaluadoresAsignadosAPostulacionPayload.MotivoAsignacionInicial,
            [
                new AsignacionEvaluadorItem(ComunicacionAplicacionMother.Asignacion1Id, ComunicacionAplicacionMother.EvaluadorAId, "EXP-001"),
                new AsignacionEvaluadorItem(ComunicacionAplicacionMother.Asignacion2Id, ComunicacionAplicacionMother.EvaluadorBId, "EXP-002")
            ]);

        // Act
        var resultado = await sut.EjecutarAsync(comando, CancellationToken.None);

        // Assert
        resultado.NotificacionesCreadas.Should().Be(2);
        resultado.CorreosEnviados.Should().Be(0);
        resultado.CorreosFallidos.Should().Be(2);

        var notifA = notificacionesGuardadas.Single(n => n.UsuarioDestinatarioId == ComunicacionAplicacionMother.EvaluadorAId);
        notifA.EstadoEnvio.Should().Be(EstadoEnvioNotificacion.Fallida);
        notifA.DetalleErrorEnvio.Should().Be(EntregaCorreoHelper.DetalleDestinatarioSinCorreo);

        var notifB = notificacionesGuardadas.Single(n => n.UsuarioDestinatarioId == ComunicacionAplicacionMother.EvaluadorBId);
        notifB.EstadoEnvio.Should().Be(EstadoEnvioNotificacion.Fallida);
        notifB.DetalleErrorEnvio.Should().Be("SMTP caído");
    }

    // HU 31.1 (RF-31): Comando con lista de asignaciones vacía falla validación sin persistir nada.
    [Fact]
    public async Task NotificarAsignacion_SinAsignaciones_LanzaValidacionYNoPersiste()
    {
        // Arrange
        var unitOfWork = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(unitOfWork: unitOfWork);
        var comando = new NotificarAsignacionEvaluadoresCommand(
            ComunicacionAplicacionMother.ConvocatoriaId,
            ComunicacionAplicacionMother.ProgramaId,
            "Beca Talento",
            ComunicacionAplicacionMother.FechaLimiteCincoDias,
            EvaluadoresAsignadosAPostulacionPayload.MotivoAsignacionInicial,
            []);

        // Act
        var accion = () => sut.EjecutarAsync(comando, CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<ValidationException>();
        await unitOfWork.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }
}
