using Ascenso.Plataforma.Application.Comunicaciones.Comandos.ProcesarConsecuenciaPermanenciaAplicada;
using Ascenso.Plataforma.Application.Comunicaciones.DTOs;
using Ascenso.Plataforma.Application.Comunicaciones.Interfaces;
using Ascenso.Plataforma.Application.Tests.RF_EventosAcademicosBecas.ObjectMothers;
using Ascenso.Plataforma.Domain.Comunicaciones.Agregados;
using Ascenso.Plataforma.Domain.Comunicaciones.Entidades;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Ascenso.Plataforma.Application.Tests.RF_EventosAcademicosBecas;

// Idempotencia y deduplicación por (correlationId, becaId) en ConsecuenciaPermanenciaAplicada.
public sealed class ProcesarConsecuenciaPermanenciaAplicadaCommandHandlerTests
{
    private static ProcesarConsecuenciaPermanenciaAplicadaCommandHandler CrearSut(
        IEventoIntegracionProcesadoRepository? eventosRepo = null,
        INotificacionRepository? notificacionesRepo = null,
        IUnitOfWork? unitOfWork = null,
        IResolvedorDestinatarioCorreo? resolvedorCorreo = null,
        IServicioCorreoElectronico? servicioCorreo = null,
        TimeProvider? reloj = null)
        => new(
            eventosRepo ?? Substitute.For<IEventoIntegracionProcesadoRepository>(),
            notificacionesRepo ?? Substitute.For<INotificacionRepository>(),
            unitOfWork ?? EventosAcademicosAplicacionMother.CrearUnitOfWorkTransaccional(),
            resolvedorCorreo ?? Substitute.For<IResolvedorDestinatarioCorreo>(),
            servicioCorreo ?? Substitute.For<IServicioCorreoElectronico>(),
            reloj ?? new FakeTimeProviderEventosAcademicos(EventosAcademicosAplicacionMother.FechaBaseUtc));

    // LLAMADO_ATENCION con PostulanteEstudianteId presente: crea notificación y despacha correo.
    [Fact]
    public async Task ProcesarConsecuencia_LlamadoAtencionConDestinatario_CreaNotificacionYEnviaCorreo()
    {
        // Arrange
        var resolvedorCorreo = Substitute.For<IResolvedorDestinatarioCorreo>();
        resolvedorCorreo.ResolverPorUsuarioIdAsync(EventosAcademicosAplicacionMother.EstudianteIdDefecto, Arg.Any<CancellationToken>())
            .Returns(new DestinatarioCorreo(EventosAcademicosAplicacionMother.EstudianteIdDefecto, "becario@ascenso.edu", Activo: true));

        var notificacionesCapturadas = new List<Notificacion>();
        var notificacionesRepo = Substitute.For<INotificacionRepository>();
        notificacionesRepo.AgregarAsync(Arg.Do<Notificacion>(n => notificacionesCapturadas.Add(n)), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var servicioCorreo = Substitute.For<IServicioCorreoElectronico>();
        var sut = CrearSut(
            notificacionesRepo: notificacionesRepo,
            resolvedorCorreo: resolvedorCorreo,
            servicioCorreo: servicioCorreo);

        var comando = EventosAcademicosAplicacionMother.CrearComandoConsecuencia(
            consecuenciaAplicada: "llamado_atencion",
            postulanteEstudianteId: EventosAcademicosAplicacionMother.EstudianteIdDefecto);

        // Act
        var resultado = await sut.EjecutarAsync(comando, CancellationToken.None);

        // Assert
        resultado.Procesado.Should().BeTrue();
        resultado.NotificacionesGeneradas.Should().Be(1);
        resultado.OmitidoPorCorrelacion.Should().BeFalse();
        resultado.CodigoAdvertencia.Should().BeNull();

        notificacionesCapturadas.Should().ContainSingle();
        var notificacion = notificacionesCapturadas[0];
        notificacion.TipoHito.Should().Be(TipoHitoNotificacion.ConsecuenciaPermanenciaAplicada);
        notificacion.EntidadTipo.Should().Be(Notificacion.EntidadTipoBeca);
        notificacion.EntidadId.Should().Be(comando.BecaId);
        notificacion.Mensaje.Should().Contain("LLAMADO_ATENCION");

        await servicioCorreo.Received(1).EnviarAsync(
            "becario@ascenso.edu",
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
    }

    // Lector tolerante: LLAMADO_ATENCION sin PostulanteEstudianteId deduplica y retorna advertencia sin fallar.
    [Fact]
    public async Task ProcesarConsecuencia_LlamadoAtencionSinDestinatario_DeduplicaYRetornaAdvertencia()
    {
        // Arrange
        var eventosRepo = Substitute.For<IEventoIntegracionProcesadoRepository>();
        var notificacionesRepo = Substitute.For<INotificacionRepository>();
        var sut = CrearSut(eventosRepo: eventosRepo, notificacionesRepo: notificacionesRepo);

        var comando = EventosAcademicosAplicacionMother.CrearComandoConsecuencia(
            consecuenciaAplicada: "LLAMADO_ATENCION",
            postulanteEstudianteId: null);

        // Act
        var resultado = await sut.EjecutarAsync(comando, CancellationToken.None);

        // Assert
        resultado.Procesado.Should().BeTrue();
        resultado.NotificacionesGeneradas.Should().Be(0);
        resultado.CodigoAdvertencia.Should().Be(ResultadoProcesamientoEventoAcademico.AdvertenciaDestinatarioNoResoluble);
        await eventosRepo.Received(1).AgregarAsync(
            Arg.Is<EventoIntegracionProcesado>(e => e.EventId == comando.EventId && e.ClaveDeduplicacionCorrelacion == null),
            Arg.Any<CancellationToken>());
        await notificacionesRepo.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
    }

    // Deduplicación por (correlationId, becaId): en SUSPENSION o REVOCACION ya registrada, registra el nuevo eventId pero omite notificación duplicada.
    [Theory]
    [InlineData("SUSPENSION")]
    [InlineData("REVOCACION")]
    public async Task ProcesarConsecuencia_SuspensionORevocacionConCorrelacionYaRegistrada_RegistraEventIdYOmiteNotificacion(
        string consecuencia)
    {
        // Arrange
        var claveEsperada = EventoIntegracionProcesado.ConstruirClaveDeduplicacionCicloVidaBeca(
            EventosAcademicosAplicacionMother.CorrelationIdDefecto,
            EventosAcademicosAplicacionMother.BecaIdDefecto);

        var eventosRepo = Substitute.For<IEventoIntegracionProcesadoRepository>();
        eventosRepo.ExistePorCorrelacionCicloVidaBecaAsync(
                EventosAcademicosAplicacionMother.CorrelationIdDefecto,
                EventosAcademicosAplicacionMother.BecaIdDefecto,
                claveEsperada,
                Arg.Any<CancellationToken>())
            .Returns(true);

        var notificacionesRepo = Substitute.For<INotificacionRepository>();
        var servicioCorreo = Substitute.For<IServicioCorreoElectronico>();
        var sut = CrearSut(
            eventosRepo: eventosRepo,
            notificacionesRepo: notificacionesRepo,
            servicioCorreo: servicioCorreo);

        var nuevoEventId = Guid.Parse("01950000-0000-7000-8000-000000007399");
        var comando = EventosAcademicosAplicacionMother.CrearComandoConsecuencia(
            eventId: nuevoEventId,
            consecuenciaAplicada: consecuencia,
            postulanteEstudianteId: EventosAcademicosAplicacionMother.EstudianteIdDefecto);

        // Act
        var resultado = await sut.EjecutarAsync(comando, CancellationToken.None);

        // Assert
        resultado.Procesado.Should().BeTrue();
        resultado.OmitidoPorDuplicado.Should().BeFalse();
        resultado.OmitidoPorCorrelacion.Should().BeTrue();
        resultado.NotificacionesGeneradas.Should().Be(0);

        await eventosRepo.Received(1).AgregarAsync(
            Arg.Is<EventoIntegracionProcesado>(e => e.EventId == nuevoEventId && e.ClaveDeduplicacionCorrelacion == null),
            Arg.Any<CancellationToken>());
        await notificacionesRepo.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
        await servicioCorreo.DidNotReceiveWithAnyArgs().EnviarAsync(default!, default!, default!, default);
    }

    // Primera ocurrencia de SUSPENSION/REVOCACION registra la clave de correlación en EventoIntegracionProcesado.
    [Fact]
    public async Task ProcesarConsecuencia_PrimeraSuspensionConDestinatario_RegistraClaveCorrelacionYNotifica()
    {
        // Arrange
        var claveEsperada = EventoIntegracionProcesado.ConstruirClaveDeduplicacionCicloVidaBeca(
            EventosAcademicosAplicacionMother.CorrelationIdDefecto,
            EventosAcademicosAplicacionMother.BecaIdDefecto);

        var eventosRepo = Substitute.For<IEventoIntegracionProcesadoRepository>();
        var notificacionesRepo = Substitute.For<INotificacionRepository>();
        var sut = CrearSut(eventosRepo: eventosRepo, notificacionesRepo: notificacionesRepo);

        var comando = EventosAcademicosAplicacionMother.CrearComandoConsecuencia(
            consecuenciaAplicada: "SUSPENSION",
            postulanteEstudianteId: EventosAcademicosAplicacionMother.EstudianteIdDefecto);

        // Act
        var resultado = await sut.EjecutarAsync(comando, CancellationToken.None);

        // Assert
        resultado.Procesado.Should().BeTrue();
        resultado.OmitidoPorCorrelacion.Should().BeFalse();
        resultado.NotificacionesGeneradas.Should().Be(1);

        await eventosRepo.Received(1).AgregarAsync(
            Arg.Is<EventoIntegracionProcesado>(e =>
                e.EventId == comando.EventId
                && e.ClaveDeduplicacionCorrelacion == claveEsperada),
            Arg.Any<CancellationToken>());
        await notificacionesRepo.Received(1).AgregarAsync(Arg.Any<Notificacion>(), Arg.Any<CancellationToken>());
    }

    // Lector tolerante: consecuencia desconocida deduplica el evento con advertencia sin fallar la cola.
    [Fact]
    public async Task ProcesarConsecuencia_ConValorNoReconocido_DeduplicaYRetornaAdvertencia()
    {
        // Arrange
        var eventosRepo = Substitute.For<IEventoIntegracionProcesadoRepository>();
        var notificacionesRepo = Substitute.For<INotificacionRepository>();
        var sut = CrearSut(eventosRepo: eventosRepo, notificacionesRepo: notificacionesRepo);

        var comando = EventosAcademicosAplicacionMother.CrearComandoConsecuencia(
            consecuenciaAplicada: "OTRA_CONSECUENCIA_FUTURA",
            postulanteEstudianteId: EventosAcademicosAplicacionMother.EstudianteIdDefecto);

        // Act
        var resultado = await sut.EjecutarAsync(comando, CancellationToken.None);

        // Assert
        resultado.Procesado.Should().BeTrue();
        resultado.NotificacionesGeneradas.Should().Be(0);
        resultado.CodigoAdvertencia.Should().Be(ResultadoProcesamientoEventoAcademico.AdvertenciaConsecuenciaNoReconocida);
        await eventosRepo.Received(1).AgregarAsync(Arg.Any<EventoIntegracionProcesado>(), Arg.Any<CancellationToken>());
        await notificacionesRepo.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
    }

    // Idempotencia: reentrega con mismo eventId se omite sin persistir.
    [Fact]
    public async Task ProcesarConsecuencia_CuandoEventIdYaExiste_OmitePorDuplicado()
    {
        // Arrange
        var eventosRepo = Substitute.For<IEventoIntegracionProcesadoRepository>();
        eventosRepo.ExistePorEventIdAsync(EventosAcademicosAplicacionMother.EventIdDefecto, Arg.Any<CancellationToken>())
            .Returns(true);
        var uow = EventosAcademicosAplicacionMother.CrearUnitOfWorkTransaccional();
        var sut = CrearSut(eventosRepo: eventosRepo, unitOfWork: uow);

        // Act
        var resultado = await sut.EjecutarAsync(EventosAcademicosAplicacionMother.CrearComandoConsecuencia(), CancellationToken.None);

        // Assert
        resultado.Procesado.Should().BeFalse();
        resultado.OmitidoPorDuplicado.Should().BeTrue();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // Carrera concurrente por clave de correlación: persiste el eventId sin emitir notificación duplicada.
    [Fact]
    public async Task ProcesarConsecuencia_CuandoCarreraConcurrenteEnClaveCorrelacion_RegistraEventIdSinNotificar()
    {
        // Arrange
        var eventosRepo = Substitute.For<IEventoIntegracionProcesadoRepository>();
        eventosRepo.ExistePorEventIdAsync(EventosAcademicosAplicacionMother.EventIdDefecto, Arg.Any<CancellationToken>())
            .Returns(false, false);

        var intentos = 0;
        var uow = EventosAcademicosAplicacionMother.CrearUnitOfWorkTransaccional();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                intentos++;
                return intentos == 1
                    ? Task.FromException<int>(new ExcepcionConflictoConcurrencia())
                    : Task.FromResult(1);
            });

        var servicioCorreo = Substitute.For<IServicioCorreoElectronico>();
        var sut = CrearSut(eventosRepo: eventosRepo, unitOfWork: uow, servicioCorreo: servicioCorreo);

        var comando = EventosAcademicosAplicacionMother.CrearComandoConsecuencia(
            consecuenciaAplicada: "REVOCACION",
            postulanteEstudianteId: EventosAcademicosAplicacionMother.EstudianteIdDefecto);

        // Act
        var resultado = await sut.EjecutarAsync(comando, CancellationToken.None);

        // Assert
        resultado.Procesado.Should().BeTrue();
        resultado.OmitidoPorCorrelacion.Should().BeTrue();
        resultado.NotificacionesGeneradas.Should().Be(0);
        await servicioCorreo.DidNotReceiveWithAnyArgs().EnviarAsync(default!, default!, default!, default);
    }
}
