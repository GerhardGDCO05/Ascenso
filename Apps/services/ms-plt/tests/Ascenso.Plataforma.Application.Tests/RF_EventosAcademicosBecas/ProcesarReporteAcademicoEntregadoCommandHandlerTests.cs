using System.Text.RegularExpressions;
using Ascenso.Plataforma.Application.Comunicaciones.Comandos.ProcesarReporteAcademicoEntregado;
using Ascenso.Plataforma.Application.Comunicaciones.DTOs;
using Ascenso.Plataforma.Application.Comunicaciones.Interfaces;
using Ascenso.Plataforma.Application.Comunicaciones.Servicios;
using Ascenso.Plataforma.Application.Tests.RF_EventosAcademicosBecas.ObjectMothers;
using Ascenso.Plataforma.Domain.Comunicaciones.Agregados;
using Ascenso.Plataforma.Domain.Comunicaciones.Entidades;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Ascenso.Plataforma.Application.Tests.RF_EventosAcademicosBecas;

// RN-PLT-06: Cierre de PlazoVigilado, confirmación tolerante y deduplicación por eventId en ReporteAcademicoEntregado.
public sealed class ProcesarReporteAcademicoEntregadoCommandHandlerTests
{
    private static ProcesarReporteAcademicoEntregadoCommandHandler CrearSut(
        IEventoIntegracionProcesadoRepository? eventosRepo = null,
        IPlazoVigiladoRepository? plazosRepo = null,
        INotificacionRepository? notificacionesRepo = null,
        IUnitOfWork? unitOfWork = null,
        IResolvedorDestinatarioCorreo? resolvedorCorreo = null,
        IServicioCorreoElectronico? servicioCorreo = null,
        TimeProvider? reloj = null,
        IResolvedorUsuarioPostulante? usuarios = null)
        => new(
            eventosRepo ?? Substitute.For<IEventoIntegracionProcesadoRepository>(),
            plazosRepo ?? Substitute.For<IPlazoVigiladoRepository>(),
            notificacionesRepo ?? Substitute.For<INotificacionRepository>(),
            unitOfWork ?? EventosAcademicosAplicacionMother.CrearUnitOfWorkTransaccional(),
            resolvedorCorreo ?? Substitute.For<IResolvedorDestinatarioCorreo>(),
            servicioCorreo ?? Substitute.For<IServicioCorreoElectronico>(),
            reloj ?? new FakeTimeProviderEventosAcademicos(EventosAcademicosAplicacionMother.FechaBaseUtc),
            usuarios ?? Substitute.For<IResolvedorUsuarioPostulante>());

    // RN-PLT-06: Cierra el plazo vigilado pendiente y notifica al UsuarioDestinatarioId asociado cuando PostulanteEstudianteId se omite.
    [Fact]
    public async Task ProcesarReporteEntregado_ConPlazoPendienteYSinPostulanteOpcional_CierraPlazoYNotificaDestinatarioDelPlazo()
    {
        // Arrange (Stubs de entrada + Spies/Mocks de salida)
        var plazo = EventosAcademicosAplicacionMother.CrearPlazoReportePendiente();
        var plazosRepo = Substitute.For<IPlazoVigiladoRepository>();
        plazosRepo.ListarPendientesPorBecaYPeriodoAsync(
                EventosAcademicosAplicacionMother.BecaIdDefecto,
                EventosAcademicosAplicacionMother.PeriodoAcademicoIdDefecto,
                Arg.Any<CancellationToken>())
            .Returns([plazo]);

        var resolvedorCorreo = Substitute.For<IResolvedorDestinatarioCorreo>();
        resolvedorCorreo.ResolverPorUsuarioIdAsync(EventosAcademicosAplicacionMother.EstudianteIdDefecto, Arg.Any<CancellationToken>())
            .Returns(new DestinatarioCorreo(EventosAcademicosAplicacionMother.EstudianteIdDefecto, "becario@ascenso.edu", Activo: true));

        var notificacionesCapturadas = new List<Notificacion>();
        var notificacionesRepo = Substitute.For<INotificacionRepository>();
        notificacionesRepo.AgregarAsync(Arg.Do<Notificacion>(n => notificacionesCapturadas.Add(n)), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var eventosRepo = Substitute.For<IEventoIntegracionProcesadoRepository>();
        var servicioCorreo = Substitute.For<IServicioCorreoElectronico>();
        var sut = CrearSut(
            eventosRepo: eventosRepo,
            plazosRepo: plazosRepo,
            notificacionesRepo: notificacionesRepo,
            resolvedorCorreo: resolvedorCorreo,
            servicioCorreo: servicioCorreo);

        var comando = EventosAcademicosAplicacionMother.CrearComandoReporteEntregado(postulanteEstudianteId: null);

        // Act
        var resultado = await sut.EjecutarAsync(comando, CancellationToken.None);

        // Assert
        resultado.Procesado.Should().BeTrue();
        resultado.OmitidoPorDuplicado.Should().BeFalse();
        resultado.PlazosCerrados.Should().Be(1);
        resultado.NotificacionesGeneradas.Should().Be(1);
        resultado.CodigoAdvertencia.Should().BeNull();

        plazo.Cumplido.Should().BeTrue();
        plazo.FechaCumplimiento.Should().Be(EventosAcademicosAplicacionMother.FechaBaseUtc);

        notificacionesCapturadas.Should().ContainSingle();
        var notificacion = notificacionesCapturadas[0];
        notificacion.TipoHito.Should().Be(TipoHitoNotificacion.ReporteAcademicoEntregado);
        notificacion.UsuarioDestinatarioId.Should().Be(EventosAcademicosAplicacionMother.EstudianteIdDefecto);
        notificacion.EntidadTipo.Should().Be(Notificacion.EntidadTipoReporteAcademico);
        notificacion.EntidadId.Should().Be(EventosAcademicosAplicacionMother.ReporteAcademicoIdDefecto);
        notificacion.EstadoEnvio.Should().Be(EstadoEnvioNotificacion.Enviada);

        await eventosRepo.Received(1).AgregarAsync(
            Arg.Is<EventoIntegracionProcesado>(e => e.EventId == comando.EventId && e.BecaId == comando.BecaId),
            Arg.Any<CancellationToken>());
        var refReporte = FormateadorReferenciaCorreo.Formatear(FormateadorReferenciaCorreo.PrefijoReporte, comando.ReporteAcademicoId);
        var refBeca = FormateadorReferenciaCorreo.Formatear(FormateadorReferenciaCorreo.PrefijoBeca, comando.BecaId);

        await servicioCorreo.Received(1).EnviarAsync(
            "becario@ascenso.edu",
            Arg.Is<string>(a => !Regex.IsMatch(a, @"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}")),
            Arg.Is<string>(c =>
                c.Contains(refReporte, StringComparison.Ordinal)
                && c.Contains(refBeca, StringComparison.Ordinal)
                && !Regex.IsMatch(c, @"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}")
                && !Regex.IsMatch(c, @"(?<![0-9a-fA-F])[0-9a-fA-F]{32}(?![0-9a-fA-F])")),
            Arg.Any<CancellationToken>());
    }

    // Lector tolerante: sin plazo previo ni PostulanteEstudianteId, deduplica y retorna código de advertencia sin fallar.
    [Fact]
    public async Task ProcesarReporteEntregado_SinPlazoNiPostulanteOpcional_PersisteDeduplicacionYRetornaAdvertencia()
    {
        // Arrange
        var plazosRepo = Substitute.For<IPlazoVigiladoRepository>();
        plazosRepo.ListarPendientesPorBecaYPeriodoAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns([]);

        var eventosRepo = Substitute.For<IEventoIntegracionProcesadoRepository>();
        var notificacionesRepo = Substitute.For<INotificacionRepository>();
        var servicioCorreo = Substitute.For<IServicioCorreoElectronico>();
        var sut = CrearSut(
            eventosRepo: eventosRepo,
            plazosRepo: plazosRepo,
            notificacionesRepo: notificacionesRepo,
            servicioCorreo: servicioCorreo);

        var comando = EventosAcademicosAplicacionMother.CrearComandoReporteEntregado(postulanteEstudianteId: null);

        // Act
        var resultado = await sut.EjecutarAsync(comando, CancellationToken.None);

        // Assert
        resultado.Procesado.Should().BeTrue();
        resultado.OmitidoPorDuplicado.Should().BeFalse();
        resultado.PlazosCerrados.Should().Be(0);
        resultado.NotificacionesGeneradas.Should().Be(0);
        resultado.CodigoAdvertencia.Should().Be(ResultadoProcesamientoEventoAcademico.AdvertenciaDestinatarioNoResoluble);

        await eventosRepo.Received(1).AgregarAsync(
            Arg.Is<EventoIntegracionProcesado>(e => e.EventId == comando.EventId),
            Arg.Any<CancellationToken>());
        await notificacionesRepo.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
        await servicioCorreo.DidNotReceiveWithAnyArgs().EnviarAsync(default!, default!, default!, default);
    }

    // Lector tolerante: si PostulanteEstudianteId está presente aunque no haya plazo previo, emite confirmación.
    [Fact]
    public async Task ProcesarReporteEntregado_ConPostulanteOpcionalPresenteYSinPlazo_EmiteConfirmacion()
    {
        // Arrange
        var plazosRepo = Substitute.For<IPlazoVigiladoRepository>();
        plazosRepo.ListarPendientesPorBecaYPeriodoAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns([]);

        var usuarioId = Guid.CreateVersion7();
        var usuarios = Substitute.For<IResolvedorUsuarioPostulante>();
        usuarios.ResolverPorPostulanteIdAsync(EventosAcademicosAplicacionMother.EstudianteIdDefecto,
                Arg.Any<CancellationToken>())
            .Returns(new UsuarioPostulanteResuelto(usuarioId, "becario@example.test", true));
        var correo = Substitute.For<IServicioCorreoElectronico>();
        var notificacionesRepo = Substitute.For<INotificacionRepository>();
        var sut = CrearSut(plazosRepo: plazosRepo, notificacionesRepo: notificacionesRepo,
            usuarios: usuarios, servicioCorreo: correo);

        var comando = EventosAcademicosAplicacionMother.CrearComandoReporteEntregado(
            postulanteEstudianteId: EventosAcademicosAplicacionMother.EstudianteIdDefecto);
        var resultado = await sut.EjecutarAsync(comando, CancellationToken.None);

        resultado.Procesado.Should().BeTrue();
        resultado.PlazosCerrados.Should().Be(0);
        resultado.NotificacionesGeneradas.Should().Be(1);
        resultado.CodigoAdvertencia.Should().BeNull();
        await notificacionesRepo.Received(1).AgregarAsync(
            Arg.Is<Notificacion>(n => n.UsuarioDestinatarioId == usuarioId),
            Arg.Any<CancellationToken>());
        await correo.Received(1).EnviarAsync("becario@example.test", Arg.Any<string>(),
            Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SinIdentidadNiPlazo_NoUsaElIdDelExpedienteComoUsuario()
    {
        var comando = EventosAcademicosAplicacionMother.CrearComandoReporteEntregado(
            postulanteEstudianteId: EventosAcademicosAplicacionMother.EstudianteIdDefecto);
        var correo = Substitute.For<IServicioCorreoElectronico>();
        var sut = CrearSut(servicioCorreo: correo);
        var resultado = await sut.EjecutarAsync(comando);

        resultado.Procesado.Should().BeTrue();
        resultado.NotificacionesGeneradas.Should().Be(0);
        resultado.CodigoAdvertencia.Should().Be(ResultadoProcesamientoEventoAcademico.AdvertenciaDestinatarioNoResoluble);
        correo.ReceivedCalls().Should().BeEmpty();
    }

    [Fact]
    public async Task ConExpedienteSinMapper_UsaElSujetoExternoDelPlazo()
    {
        var plazo = EventosAcademicosAplicacionMother.CrearPlazoReportePendiente();
        var plazos = Substitute.For<IPlazoVigiladoRepository>();
        plazos.ListarPendientesPorBecaYPeriodoAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns([plazo]);
        var usuarios = Substitute.For<IResolvedorUsuarioPostulante>();
        usuarios.ResolverPorUsuarioIdAsync(plazo.UsuarioDestinatarioId, Arg.Any<CancellationToken>())
            .Returns(new UsuarioPostulanteResuelto(plazo.UsuarioDestinatarioId, "titular@example.test", true));
        var correo = Substitute.For<IServicioCorreoElectronico>();
        var sut = CrearSut(plazosRepo: plazos, usuarios: usuarios, servicioCorreo: correo);
        var comando = EventosAcademicosAplicacionMother.CrearComandoReporteEntregado(
            postulanteEstudianteId: Guid.CreateVersion7());

        var resultado = await sut.EjecutarAsync(comando);

        resultado.PlazosCerrados.Should().Be(1);
        resultado.NotificacionesGeneradas.Should().Be(1);
        await correo.Received(1).EnviarAsync("titular@example.test", Arg.Any<string>(),
            Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task IdentidadInactiva_NoEnviaCorreoNiBuscaUnDestinatarioAlternativo()
    {
        var usuarios = Substitute.For<IResolvedorUsuarioPostulante>();
        usuarios.ResolverPorPostulanteIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(new UsuarioPostulanteResuelto(Guid.CreateVersion7(), "inactivo@example.test", false));
        var correo = Substitute.For<IServicioCorreoElectronico>();
        var local = Substitute.For<IResolvedorDestinatarioCorreo>();
        var sut = CrearSut(usuarios: usuarios, servicioCorreo: correo, resolvedorCorreo: local);
        var comando = EventosAcademicosAplicacionMother.CrearComandoReporteEntregado(
            postulanteEstudianteId: Guid.CreateVersion7());

        var resultado = await sut.EjecutarAsync(comando);

        resultado.Procesado.Should().BeTrue();
        correo.ReceivedCalls().Should().BeEmpty();
        local.ReceivedCalls().Should().BeEmpty();
    }

    // Idempotencia: un eventId ya procesado se omite sin crear notificaciones ni modificar plazos.
    [Fact]
    public async Task ProcesarReporteEntregado_CuandoEventIdYaExiste_OmitePorDuplicadoSinEfectos()
    {
        // Arrange
        var eventosRepo = Substitute.For<IEventoIntegracionProcesadoRepository>();
        eventosRepo.ExistePorEventIdAsync(EventosAcademicosAplicacionMother.EventIdDefecto, Arg.Any<CancellationToken>())
            .Returns(true);
        var uow = EventosAcademicosAplicacionMother.CrearUnitOfWorkTransaccional();
        var sut = CrearSut(eventosRepo: eventosRepo, unitOfWork: uow);

        var comando = EventosAcademicosAplicacionMother.CrearComandoReporteEntregado();

        // Act
        var resultado = await sut.EjecutarAsync(comando, CancellationToken.None);

        // Assert
        resultado.Procesado.Should().BeFalse();
        resultado.OmitidoPorDuplicado.Should().BeTrue();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // Concurrencia: si dos hilos compiten por el mismo eventId y la BD lanza conflicto único, confirma idempotentemente.
    [Fact]
    public async Task ProcesarReporteEntregado_CuandoConflictoUnicoEnGuardar_ConfirmaComoDuplicadoSinCorreos()
    {
        // Arrange
        var eventosRepo = Substitute.For<IEventoIntegracionProcesadoRepository>();
        eventosRepo.ExistePorEventIdAsync(EventosAcademicosAplicacionMother.EventIdDefecto, Arg.Any<CancellationToken>())
            .Returns(false, true);

        var plazosRepo = Substitute.For<IPlazoVigiladoRepository>();
        plazosRepo.ListarPendientesPorBecaYPeriodoAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns([]);

        var uow = EventosAcademicosAplicacionMother.CrearUnitOfWorkTransaccional();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new ExcepcionConflictoConcurrencia());

        var servicioCorreo = Substitute.For<IServicioCorreoElectronico>();
        var sut = CrearSut(
            eventosRepo: eventosRepo,
            plazosRepo: plazosRepo,
            unitOfWork: uow,
            servicioCorreo: servicioCorreo);

        var comando = EventosAcademicosAplicacionMother.CrearComandoReporteEntregado(
            postulanteEstudianteId: EventosAcademicosAplicacionMother.EstudianteIdDefecto);

        // Act
        var resultado = await sut.EjecutarAsync(comando, CancellationToken.None);

        // Assert
        resultado.Procesado.Should().BeFalse();
        resultado.OmitidoPorDuplicado.Should().BeTrue();
        await servicioCorreo.DidNotReceiveWithAnyArgs().EnviarAsync(default!, default!, default!, default);
    }

    // Concurrencia: si falla por conflicto y el eventId no existe al revalidar, propaga la excepción sin tragarla.
    [Fact]
    public async Task ProcesarReporteEntregado_CuandoConflictoConcurrenciaYEventIdNoExiste_PropagaExcepcion()
    {
        // Arrange
        var eventosRepo = Substitute.For<IEventoIntegracionProcesadoRepository>();
        eventosRepo.ExistePorEventIdAsync(EventosAcademicosAplicacionMother.EventIdDefecto, Arg.Any<CancellationToken>())
            .Returns(false);

        var plazosRepo = Substitute.For<IPlazoVigiladoRepository>();
        plazosRepo.ListarPendientesPorBecaYPeriodoAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns([]);

        var uow = EventosAcademicosAplicacionMother.CrearUnitOfWorkTransaccional();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new ExcepcionConflictoConcurrencia());

        var sut = CrearSut(eventosRepo: eventosRepo, plazosRepo: plazosRepo, unitOfWork: uow);
        var comando = EventosAcademicosAplicacionMother.CrearComandoReporteEntregado();

        // Act
        var accion = () => sut.EjecutarAsync(comando, CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<ExcepcionConflictoConcurrencia>();
    }

    // Validación estructural: rechaza identificadores obligatorios vacíos sin persistir.
    [Fact]
    public async Task ProcesarReporteEntregado_ConEventIdVacio_LanzaExcepcionYNoPersiste()
    {
        // Arrange
        var uow = EventosAcademicosAplicacionMother.CrearUnitOfWorkTransaccional();
        var sut = CrearSut(unitOfWork: uow);
        var comando = EventosAcademicosAplicacionMother.CrearComandoReporteEntregado(eventId: Guid.Empty);

        // Act
        var accion = () => sut.EjecutarAsync(comando, CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<NotificacionComiteInvalidaException>();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }
}
