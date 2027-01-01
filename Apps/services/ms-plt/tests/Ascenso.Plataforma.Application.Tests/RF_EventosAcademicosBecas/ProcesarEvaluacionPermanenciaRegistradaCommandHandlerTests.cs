using System.Text.RegularExpressions;
using Ascenso.Plataforma.Application.Comunicaciones.Comandos.ProcesarEvaluacionPermanenciaRegistrada;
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

// Lector tolerante: procesamiento idempotente de EvaluacionPermanenciaRegistrada con y sin ProgramaBecaId.
public sealed class ProcesarEvaluacionPermanenciaRegistradaCommandHandlerTests
{
    private static ProcesarEvaluacionPermanenciaRegistradaCommandHandler CrearSut(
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

    // Incumplimiento con ProgramaBecaId presente: alerta a todos los coordinadores activos incluyendo consecuencia recomendada.
    [Fact]
    public async Task ProcesarEvaluacion_ConIncumplimientoYProgramaInformado_AlertaACoordinadoresActivos()
    {
        // Arrange
        var resolvedor = Substitute.For<IResolvedorCoordinadoresPrograma>();
        resolvedor.ListarActivosPorProgramaAsync(EventosAcademicosAplicacionMother.ProgramaBecaIdDefecto, Arg.Any<CancellationToken>())
            .Returns(EventosAcademicosAplicacionMother.DosCoordinadoresActivos());

        var notificacionesCapturadas = new List<Notificacion>();
        var notificacionesRepo = Substitute.For<INotificacionRepository>();
        notificacionesRepo.AgregarAsync(Arg.Do<Notificacion>(n => notificacionesCapturadas.Add(n)), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var servicioCorreo = Substitute.For<IServicioCorreoElectronico>();
        var sut = CrearSut(
            resolvedorCoordinadores: resolvedor,
            notificacionesRepo: notificacionesRepo,
            servicioCorreo: servicioCorreo);

        var comando = EventosAcademicosAplicacionMother.CrearComandoEvaluacion(
            cumpleCondiciones: false,
            consecuenciaRecomendada: "SUSPENSION",
            programaBecaId: EventosAcademicosAplicacionMother.ProgramaBecaIdDefecto);

        // Act
        var resultado = await sut.EjecutarAsync(comando, CancellationToken.None);

        // Assert
        resultado.Procesado.Should().BeTrue();
        resultado.NotificacionesGeneradas.Should().Be(2);
        resultado.CodigoAdvertencia.Should().BeNull();

        var refEvaluacion = FormateadorReferenciaCorreo.Formatear(FormateadorReferenciaCorreo.PrefijoEvaluacion, comando.EvaluacionPermanenciaId);
        var refBeca = FormateadorReferenciaCorreo.Formatear(FormateadorReferenciaCorreo.PrefijoBeca, comando.BecaId);

        notificacionesCapturadas.Should().HaveCount(2);
        notificacionesCapturadas.Should().OnlyContain(n =>
            n.TipoHito == TipoHitoNotificacion.EvaluacionPermanenciaIncumplimiento
            && n.Prioridad == PrioridadNotificacion.Alta
            && n.EntidadTipo == Notificacion.EntidadTipoEvaluacionPermanencia
            && n.EntidadId == comando.EvaluacionPermanenciaId
            && n.Mensaje.Contains("SUSPENSION", StringComparison.Ordinal)
            && n.Mensaje.Contains(refEvaluacion, StringComparison.Ordinal)
            && n.Mensaje.Contains(refBeca, StringComparison.Ordinal));

        await servicioCorreo.Received(2).EnviarAsync(
            Arg.Any<string>(),
            Arg.Is<string>(a => !Regex.IsMatch(a, @"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}")),
            Arg.Is<string>(c =>
                c.Contains(refBeca, StringComparison.Ordinal)
                && !Regex.IsMatch(c, @"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}")
                && !Regex.IsMatch(c, @"(?<![0-9a-fA-F])[0-9a-fA-F]{32}(?![0-9a-fA-F])")),
            Arg.Any<CancellationToken>());
    }

    // Lector tolerante: incumplimiento sin ProgramaBecaId registra deduplicación y retorna advertencia sin fallar.
    [Fact]
    public async Task ProcesarEvaluacion_ConIncumplimientoSinProgramaBecaId_DeduplicaYRetornaAdvertencia()
    {
        // Arrange
        var eventosRepo = Substitute.For<IEventoIntegracionProcesadoRepository>();
        var notificacionesRepo = Substitute.For<INotificacionRepository>();
        var servicioCorreo = Substitute.For<IServicioCorreoElectronico>();
        var sut = CrearSut(
            eventosRepo: eventosRepo,
            notificacionesRepo: notificacionesRepo,
            servicioCorreo: servicioCorreo);

        var comando = EventosAcademicosAplicacionMother.CrearComandoEvaluacion(
            cumpleCondiciones: false,
            consecuenciaRecomendada: "LLAMADO_ATENCION",
            programaBecaId: null);

        // Act
        var resultado = await sut.EjecutarAsync(comando, CancellationToken.None);

        // Assert
        resultado.Procesado.Should().BeTrue();
        resultado.NotificacionesGeneradas.Should().Be(0);
        resultado.CodigoAdvertencia.Should().Be(ResultadoProcesamientoEventoAcademico.AdvertenciaProgramaBecaNoInformado);

        await eventosRepo.Received(1).AgregarAsync(
            Arg.Is<EventoIntegracionProcesado>(e => e.EventId == comando.EventId),
            Arg.Any<CancellationToken>());
        await notificacionesRepo.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
        await servicioCorreo.DidNotReceiveWithAnyArgs().EnviarAsync(default!, default!, default!, default);
    }

    // Evaluación favorable: solo registra deduplicación sin emitir notificaciones ni advertencias.
    [Fact]
    public async Task ProcesarEvaluacion_CuandoCumpleCondiciones_SoloDeduplicaSinNotificaciones()
    {
        // Arrange
        var eventosRepo = Substitute.For<IEventoIntegracionProcesadoRepository>();
        var notificacionesRepo = Substitute.For<INotificacionRepository>();
        var servicioCorreo = Substitute.For<IServicioCorreoElectronico>();
        var sut = CrearSut(
            eventosRepo: eventosRepo,
            notificacionesRepo: notificacionesRepo,
            servicioCorreo: servicioCorreo);

        var comando = EventosAcademicosAplicacionMother.CrearComandoEvaluacion(
            cumpleCondiciones: true,
            consecuenciaRecomendada: null,
            programaBecaId: EventosAcademicosAplicacionMother.ProgramaBecaIdDefecto);

        // Act
        var resultado = await sut.EjecutarAsync(comando, CancellationToken.None);

        // Assert
        resultado.Procesado.Should().BeTrue();
        resultado.NotificacionesGeneradas.Should().Be(0);
        resultado.CodigoAdvertencia.Should().BeNull();

        await eventosRepo.Received(1).AgregarAsync(
            Arg.Is<EventoIntegracionProcesado>(e => e.EventId == comando.EventId),
            Arg.Any<CancellationToken>());
        await notificacionesRepo.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
        await servicioCorreo.DidNotReceiveWithAnyArgs().EnviarAsync(default!, default!, default!, default);
    }

    // Incumplimiento con ProgramaBecaId presente pero sin coordinadores activos: deduplica y retorna advertencia.
    [Fact]
    public async Task ProcesarEvaluacion_ConIncumplimientoYSinCoordinadoresActivos_DeduplicaYRetornaAdvertencia()
    {
        // Arrange
        var resolvedor = Substitute.For<IResolvedorCoordinadoresPrograma>();
        resolvedor.ListarActivosPorProgramaAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns([]);
        var sut = CrearSut(resolvedorCoordinadores: resolvedor);

        var comando = EventosAcademicosAplicacionMother.CrearComandoEvaluacion(
            cumpleCondiciones: false,
            consecuenciaRecomendada: "REVOCACION",
            programaBecaId: EventosAcademicosAplicacionMother.ProgramaBecaIdDefecto);

        // Act
        var resultado = await sut.EjecutarAsync(comando, CancellationToken.None);

        // Assert
        resultado.Procesado.Should().BeTrue();
        resultado.NotificacionesGeneradas.Should().Be(0);
        resultado.CodigoAdvertencia.Should().Be(ResultadoProcesamientoEventoAcademico.AdvertenciaSinCoordinadoresActivos);
    }

    // Idempotencia y concurrencia: eventId existente o conflicto de clave única se confirma sin efectos.
    [Fact]
    public async Task ProcesarEvaluacion_CuandoConflictoUnicoAlGuardar_ConfirmaComoDuplicado()
    {
        // Arrange
        var eventosRepo = Substitute.For<IEventoIntegracionProcesadoRepository>();
        eventosRepo.ExistePorEventIdAsync(EventosAcademicosAplicacionMother.EventIdDefecto, Arg.Any<CancellationToken>())
            .Returns(false, true);

        var uow = EventosAcademicosAplicacionMother.CrearUnitOfWorkTransaccional();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new ExcepcionConflictoConcurrencia());
        var sut = CrearSut(eventosRepo: eventosRepo, unitOfWork: uow);

        var comando = EventosAcademicosAplicacionMother.CrearComandoEvaluacion(cumpleCondiciones: true);

        // Act
        var resultado = await sut.EjecutarAsync(comando, CancellationToken.None);

        // Assert
        resultado.Procesado.Should().BeFalse();
        resultado.OmitidoPorDuplicado.Should().BeTrue();
    }
}
