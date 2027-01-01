using System.Text.RegularExpressions;
using Ascenso.Plataforma.Application.Comunicaciones.Comandos.ProcesarConsecuenciaPermanenciaAplicada;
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

namespace Ascenso.Plataforma.Application.Tests.RF_EventosAcademicosBecas;

// Idempotencia y deduplicación por (correlationId, becaId) en ConsecuenciaPermanenciaAplicada.
public sealed class ProcesarConsecuenciaPermanenciaAplicadaCommandHandlerTests
{
    private static ProcesarConsecuenciaPermanenciaAplicadaCommandHandler CrearSut(
        IEventoIntegracionProcesadoRepository? eventosRepo = null,
        INotificacionRepository? notificacionesRepo = null,
        IUnitOfWork? unitOfWork = null,
        IResolvedorUsuarioPostulante? usuarios = null,
        IServicioCorreoElectronico? servicioCorreo = null,
        TimeProvider? reloj = null)
        => new(
            eventosRepo ?? Substitute.For<IEventoIntegracionProcesadoRepository>(),
            notificacionesRepo ?? Substitute.For<INotificacionRepository>(),
            unitOfWork ?? EventosAcademicosAplicacionMother.CrearUnitOfWorkTransaccional(),
            usuarios ?? CrearIdentidad(),
            servicioCorreo ?? Substitute.For<IServicioCorreoElectronico>(),
            reloj ?? new FakeTimeProviderEventosAcademicos(EventosAcademicosAplicacionMother.FechaBaseUtc));

    private static readonly Guid _usuarioId = Guid.Parse("01950000-0000-7000-8000-000000007499");

    private static IResolvedorUsuarioPostulante CrearIdentidad()
    {
        var identidad = Substitute.For<IResolvedorUsuarioPostulante>();
        identidad.ResolverPorPostulanteIdAsync(EventosAcademicosAplicacionMother.EstudianteIdDefecto, Arg.Any<CancellationToken>())
            .Returns(new UsuarioPostulanteResuelto(_usuarioId, "becario@ascenso.edu", Activo: true));
        return identidad;
    }

    [Theory]
    [InlineData("llamado_atencion")]
    [InlineData("SUSPENSION")]
    [InlineData("REVOCACION")]
    public async Task ProcesarConsecuencia_ConTitularResuelto_NotificaAlUsuarioDeIdentidad(string consecuencia)
    {
        var notificacionesCapturadas = new List<Notificacion>();
        var notificacionesRepo = Substitute.For<INotificacionRepository>();
        notificacionesRepo.AgregarAsync(Arg.Do<Notificacion>(n => notificacionesCapturadas.Add(n)), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var servicioCorreo = Substitute.For<IServicioCorreoElectronico>();
        var sut = CrearSut(
            notificacionesRepo: notificacionesRepo,
            servicioCorreo: servicioCorreo);

        var comando = EventosAcademicosAplicacionMother.CrearComandoConsecuencia(
            consecuenciaAplicada: consecuencia,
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
        notificacion.UsuarioDestinatarioId.Should().Be(_usuarioId).And.NotBe(comando.PostulanteEstudianteId!.Value);
        var refEvaluacion = FormateadorReferenciaCorreo.Formatear(FormateadorReferenciaCorreo.PrefijoEvaluacion, comando.EvaluacionPermanenciaId);
        var refBeca = FormateadorReferenciaCorreo.Formatear(FormateadorReferenciaCorreo.PrefijoBeca, comando.BecaId);

        notificacion.Mensaje.Should().Contain(consecuencia.ToUpperInvariant());
        notificacion.Mensaje.Should().Contain(refEvaluacion);
        notificacion.Mensaje.Should().Contain(refBeca);

        await servicioCorreo.Received(1).EnviarAsync(
            "becario@ascenso.edu",
            Arg.Is<string>(a => !Regex.IsMatch(a, @"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}")),
            Arg.Is<string>(c =>
                c.Contains(refBeca, StringComparison.Ordinal)
                && !Regex.IsMatch(c, @"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}")
                && !Regex.IsMatch(c, @"(?<![0-9a-fA-F])[0-9a-fA-F]{32}(?![0-9a-fA-F])")),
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
        eventosRepo.ExistePorClaveAsync(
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

    [Fact]
    public async Task ProcesarConsecuencia_AvisoReservadoMientrasSeResuelveElTitular_OmiteSoloElAviso()
    {
        var eventos = Substitute.For<IEventoIntegracionProcesadoRepository>();
        eventos.ExisteAvisoCicloVidaBajoBloqueoAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(true);
        var sut = CrearSut(eventosRepo: eventos);
        var comando = EventosAcademicosAplicacionMother.CrearComandoConsecuencia(
            consecuenciaAplicada: "REVOCACION", postulanteEstudianteId: EventosAcademicosAplicacionMother.EstudianteIdDefecto);

        var resultado = await sut.EjecutarAsync(comando);

        resultado.OmitidoPorCorrelacion.Should().BeTrue();
        resultado.NotificacionesGeneradas.Should().Be(0);
        await eventos.Received(1).AgregarAsync(Arg.Is<EventoIntegracionProcesado>(
            e => e.EventId == comando.EventId && e.ClaveDeduplicacionCorrelacion == null), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcesarConsecuencia_SinTitularVerificado_NoInfiereUsuarioNiReservaElAvisoDelHistorial()
    {
        var eventos = Substitute.For<IEventoIntegracionProcesadoRepository>();
        var sut = CrearSut(eventosRepo: eventos, usuarios: Substitute.For<IResolvedorUsuarioPostulante>());
        var comando = EventosAcademicosAplicacionMother.CrearComandoConsecuencia(
            consecuenciaAplicada: "SUSPENSION", postulanteEstudianteId: EventosAcademicosAplicacionMother.EstudianteIdDefecto);

        var resultado = await sut.EjecutarAsync(comando);

        resultado.NotificacionesGeneradas.Should().Be(0);
        resultado.CodigoAdvertencia.Should().Be(ResultadoProcesamientoEventoAcademico.AdvertenciaDestinatarioNoResoluble);
        await eventos.Received(1).AgregarAsync(Arg.Is<EventoIntegracionProcesado>(
            e => e.EventId == comando.EventId && e.ClaveDeduplicacionCorrelacion == null), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcesarConsecuencia_IdentidadNoDisponible_DejaElEventoParaReintento()
    {
        var eventos = Substitute.For<IEventoIntegracionProcesadoRepository>();
        var usuarios = Substitute.For<IResolvedorUsuarioPostulante>();
        usuarios.ResolverPorPostulanteIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<UsuarioPostulanteResuelto?>(new DependenciaNoDisponibleException()));
        var sut = CrearSut(eventosRepo: eventos, usuarios: usuarios);
        var comando = EventosAcademicosAplicacionMother.CrearComandoConsecuencia(
            postulanteEstudianteId: EventosAcademicosAplicacionMother.EstudianteIdDefecto);

        var accion = () => sut.EjecutarAsync(comando);

        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
        await eventos.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
    }
}
