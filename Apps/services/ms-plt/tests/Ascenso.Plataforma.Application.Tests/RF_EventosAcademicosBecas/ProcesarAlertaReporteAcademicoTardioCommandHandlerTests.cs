using System.Text.RegularExpressions;
using Ascenso.Plataforma.Application.Comunicaciones.Comandos.ProcesarAlertaReporteAcademicoTardio;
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

// RN-BEC-05: Alertas a coordinadores activos del programa ante entrega tardía de reporte académico (cero PII).
public sealed class ProcesarAlertaReporteAcademicoTardioCommandHandlerTests
{
    private static ProcesarAlertaReporteAcademicoTardioCommandHandler CrearSut(
        IEventoIntegracionProcesadoRepository? eventosRepo = null,
        IResolvedorCoordinadoresPrograma? resolvedorCoordinadores = null,
        INotificacionRepository? notificacionesRepo = null,
        IUnitOfWork? unitOfWork = null,
        IServicioCorreoElectronico? servicioCorreo = null,
        TimeProvider? reloj = null)
        => new(
            eventosRepo ?? Substitute.For<IEventoIntegracionProcesadoRepository>(),
            resolvedorCoordinadores ?? Substitute.For<IResolvedorCoordinadoresPrograma>(),
            notificacionesRepo ?? Substitute.For<INotificacionRepository>(),
            unitOfWork ?? EventosAcademicosAplicacionMother.CrearUnitOfWorkTransaccional(),
            servicioCorreo ?? Substitute.For<IServicioCorreoElectronico>(),
            reloj ?? new FakeTimeProviderEventosAcademicos(EventosAcademicosAplicacionMother.FechaBaseUtc));

    // RN-BEC-05: Genera notificaciones de prioridad ALTA y correos únicamente a los coordinadores activos sin PII.
    [Fact]
    public async Task ProcesarAlertaTardia_ConDosCoordinadoresActivos_GeneraDosAlertasYCorreosSinPii()
    {
        // Arrange
        var resolvedor = Substitute.For<IResolvedorCoordinadoresPrograma>();
        resolvedor.ListarActivosPorProgramaAsync(EventosAcademicosAplicacionMother.ProgramaBecaIdDefecto, Arg.Any<CancellationToken>())
            .Returns(EventosAcademicosAplicacionMother.DosCoordinadoresActivos());

        var notificacionesCapturadas = new List<Notificacion>();
        var notificacionesRepo = Substitute.For<INotificacionRepository>();
        notificacionesRepo.AgregarAsync(Arg.Do<Notificacion>(n => notificacionesCapturadas.Add(n)), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var correosEnviados = new List<(string Destinatario, string Asunto, string Cuerpo)>();
        var servicioCorreo = Substitute.For<IServicioCorreoElectronico>();
        servicioCorreo.EnviarAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                correosEnviados.Add((call.ArgAt<string>(0), call.ArgAt<string>(1), call.ArgAt<string>(2)));
                return Task.CompletedTask;
            });

        var eventosRepo = Substitute.For<IEventoIntegracionProcesadoRepository>();
        var sut = CrearSut(
            eventosRepo: eventosRepo,
            resolvedorCoordinadores: resolvedor,
            notificacionesRepo: notificacionesRepo,
            servicioCorreo: servicioCorreo);

        var comando = EventosAcademicosAplicacionMother.CrearComandoAlertaTardia();

        // Act
        var resultado = await sut.EjecutarAsync(comando, CancellationToken.None);

        // Assert
        resultado.Procesado.Should().BeTrue();
        resultado.OmitidoPorDuplicado.Should().BeFalse();
        resultado.NotificacionesGeneradas.Should().Be(2);
        resultado.CodigoAdvertencia.Should().BeNull();

        notificacionesCapturadas.Should().HaveCount(2);
        notificacionesCapturadas.Should().OnlyContain(n =>
            n.TipoHito == TipoHitoNotificacion.AlertaReporteAcademicoTardio
            && n.Prioridad == PrioridadNotificacion.Alta
            && n.EntidadTipo == Notificacion.EntidadTipoReporteAcademico
            && n.EntidadId == comando.ReporteAcademicoId
            && n.EstadoEnvio == EstadoEnvioNotificacion.Enviada
            && !n.Mensaje.Contains("cédula", StringComparison.OrdinalIgnoreCase)
            && !n.Mensaje.Contains("promedio", StringComparison.OrdinalIgnoreCase));

        var refReporte = FormateadorReferenciaCorreo.Formatear(FormateadorReferenciaCorreo.PrefijoReporte, comando.ReporteAcademicoId);
        var refBeca = FormateadorReferenciaCorreo.Formatear(FormateadorReferenciaCorreo.PrefijoBeca, comando.BecaId);

        correosEnviados.Select(c => c.Destinatario).Should().BeEquivalentTo(["coord1@ascenso.edu", "coord2@ascenso.edu"]);
        correosEnviados.Should().OnlyContain(c =>
            c.Cuerpo.Contains(refReporte, StringComparison.Ordinal)
            && c.Cuerpo.Contains(refBeca, StringComparison.Ordinal)
            && !Regex.IsMatch(c.Asunto, @"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}")
            && !Regex.IsMatch(c.Cuerpo, @"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}")
            && !Regex.IsMatch(c.Cuerpo, @"(?<![0-9a-fA-F])[0-9a-fA-F]{32}(?![0-9a-fA-F])"));
        await eventosRepo.Received(1).AgregarAsync(
            Arg.Is<EventoIntegracionProcesado>(e => e.EventId == comando.EventId),
            Arg.Any<CancellationToken>());
    }

    // RN-BEC-05: Sin coordinadores activos asignados al programa, deduplica el evento y retorna advertencia sin fallar.
    [Fact]
    public async Task ProcesarAlertaTardia_SinCoordinadoresActivos_DeduplicaYRetornaAdvertencia()
    {
        // Arrange
        var resolvedor = Substitute.For<IResolvedorCoordinadoresPrograma>();
        resolvedor.ListarActivosPorProgramaAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns([]);

        var eventosRepo = Substitute.For<IEventoIntegracionProcesadoRepository>();
        var notificacionesRepo = Substitute.For<INotificacionRepository>();
        var servicioCorreo = Substitute.For<IServicioCorreoElectronico>();
        var sut = CrearSut(
            eventosRepo: eventosRepo,
            resolvedorCoordinadores: resolvedor,
            notificacionesRepo: notificacionesRepo,
            servicioCorreo: servicioCorreo);

        var comando = EventosAcademicosAplicacionMother.CrearComandoAlertaTardia();

        // Act
        var resultado = await sut.EjecutarAsync(comando, CancellationToken.None);

        // Assert
        resultado.Procesado.Should().BeTrue();
        resultado.NotificacionesGeneradas.Should().Be(0);
        resultado.CodigoAdvertencia.Should().Be(ResultadoProcesamientoEventoAcademico.AdvertenciaSinCoordinadoresActivos);

        await eventosRepo.Received(1).AgregarAsync(
            Arg.Is<EventoIntegracionProcesado>(e => e.EventId == comando.EventId),
            Arg.Any<CancellationToken>());
        await notificacionesRepo.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
        await servicioCorreo.DidNotReceiveWithAnyArgs().EnviarAsync(default!, default!, default!, default);
    }

    // Idempotencia: reentrega con el mismo eventId se omite sin enviar correos adicionales.
    [Fact]
    public async Task ProcesarAlertaTardia_CuandoEventIdYaExiste_OmitePorDuplicado()
    {
        // Arrange
        var eventosRepo = Substitute.For<IEventoIntegracionProcesadoRepository>();
        eventosRepo.ExistePorEventIdAsync(EventosAcademicosAplicacionMother.EventIdDefecto, Arg.Any<CancellationToken>())
            .Returns(true);
        var servicioCorreo = Substitute.For<IServicioCorreoElectronico>();
        var sut = CrearSut(eventosRepo: eventosRepo, servicioCorreo: servicioCorreo);

        // Act
        var resultado = await sut.EjecutarAsync(EventosAcademicosAplicacionMother.CrearComandoAlertaTardia(), CancellationToken.None);

        // Assert
        resultado.Procesado.Should().BeFalse();
        resultado.OmitidoPorDuplicado.Should().BeTrue();
        await servicioCorreo.DidNotReceiveWithAnyArgs().EnviarAsync(default!, default!, default!, default);
    }

    // Concurrencia: conflicto de clave única en BD se resuelve como duplicado sin correos.
    [Fact]
    public async Task ProcesarAlertaTardia_CuandoConflictoUnicoAlGuardar_RetornaDuplicadoSinCorreos()
    {
        // Arrange
        var eventosRepo = Substitute.For<IEventoIntegracionProcesadoRepository>();
        eventosRepo.ExistePorEventIdAsync(EventosAcademicosAplicacionMother.EventIdDefecto, Arg.Any<CancellationToken>())
            .Returns(false, true);

        var resolvedor = Substitute.For<IResolvedorCoordinadoresPrograma>();
        resolvedor.ListarActivosPorProgramaAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(EventosAcademicosAplicacionMother.DosCoordinadoresActivos());

        var uow = EventosAcademicosAplicacionMother.CrearUnitOfWorkTransaccional();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new ExcepcionConflictoConcurrencia());
        var servicioCorreo = Substitute.For<IServicioCorreoElectronico>();
        var sut = CrearSut(
            eventosRepo: eventosRepo,
            resolvedorCoordinadores: resolvedor,
            unitOfWork: uow,
            servicioCorreo: servicioCorreo);

        // Act
        var resultado = await sut.EjecutarAsync(EventosAcademicosAplicacionMother.CrearComandoAlertaTardia(), CancellationToken.None);

        // Assert
        resultado.Procesado.Should().BeFalse();
        resultado.OmitidoPorDuplicado.Should().BeTrue();
        await servicioCorreo.DidNotReceiveWithAnyArgs().EnviarAsync(default!, default!, default!, default);
    }

    // Validación estructural: rechaza ProgramaBecaId vacío sin persistir.
    [Fact]
    public async Task ProcesarAlertaTardia_ConProgramaBecaIdVacio_LanzaExcepcionYNoPersiste()
    {
        // Arrange
        var uow = EventosAcademicosAplicacionMother.CrearUnitOfWorkTransaccional();
        var sut = CrearSut(unitOfWork: uow);
        var comando = EventosAcademicosAplicacionMother.CrearComandoAlertaTardia(programaBecaId: Guid.Empty);

        // Act
        var accion = () => sut.EjecutarAsync(comando, CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<NotificacionComiteInvalidaException>();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }
}
