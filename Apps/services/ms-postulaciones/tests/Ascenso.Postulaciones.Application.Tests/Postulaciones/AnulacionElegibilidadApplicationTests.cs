using System.Text.Json;
using Ascenso.Postulaciones.Application.Auditoria.Eventos;
using Ascenso.Postulaciones.Application.Auditoria.Interfaces;
using Ascenso.Postulaciones.Application.IntegracionEventos;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.Postulaciones.Comandos.AnularElegibilidad;
using Ascenso.Postulaciones.Domain.Borradores.Agregados;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using Ascenso.Postulaciones.Domain.Postulaciones.Agregados;
using Ascenso.Postulaciones.Domain.Postulaciones.Eventos;
using Ascenso.Postulaciones.Domain.Postulaciones.Servicios;
using Ascenso.Postulaciones.Domain.Postulantes.Agregados;
using Ascenso.Postulaciones.Domain.Postulantes.ObjetosValor;
using FluentAssertions;
using FluentValidation;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Ascenso.Postulaciones.Application.Tests.Postulaciones;

public sealed class AnulacionElegibilidadApplicationTests
{
    private static readonly DateTimeOffset _ahoraUtc = new(2026, 12, 15, 17, 15, 0, TimeSpan.Zero);
    private static readonly Guid _usuarioPostulanteId = Guid.Parse("01900000-0000-7000-8000-000000001001");
    private static readonly Guid _coordinadorId = Guid.Parse("01900000-0000-7000-8000-000000001002");
    private static readonly Guid _universidadId = Guid.Parse("01900000-0000-7000-8000-000000001010");
    private static readonly Guid _carreraId = Guid.Parse("01900000-0000-7000-8000-000000001020");
    private static readonly Guid _periodoId = Guid.Parse("01900000-0000-7000-8000-000000001030");
    private static readonly Guid _programaId = Guid.Parse("01900000-0000-7000-8000-000000001040");
    private static readonly Guid _otroProgramaId = Guid.Parse("01900000-0000-7000-8000-000000001049");
    private static readonly Guid _reqId = Guid.Parse("01900000-0000-7000-8000-000000001050");

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Corta")]
    public async Task AnularElegibilidad_ConJustificacionInvalida_LanzaValidationExceptionConCodigoJustificacionRequerida(
        string justificacionInvalida)
    {
        var escenario = CrearEscenario();

        var accion = () => escenario.Handler.HandleAsync(
            new AnularElegibilidadCommand(escenario.Postulacion.Id, justificacionInvalida));

        var ex = (await accion.Should().ThrowAsync<ValidationException>()).Which;
        ex.Errors.Should().Contain(e => e.ErrorCode == "JUSTIFICACION_REQUERIDA");
        escenario.Postulacion.Estado.Should().Be(EstadoPostulacion.NoElegible);
    }

    [Fact]
    public async Task AnularElegibilidad_ConConflictoDeInteresDeclarado_LanzaConflictoInteres403()
    {
        var escenario = CrearEscenario(tieneConflictoInteres: true);

        var accion = () => escenario.Handler.HandleAsync(
            new AnularElegibilidadCommand(
                escenario.Postulacion.Id,
                "Justificación completa de al menos diez caracteres.",
                ProgramasAutorizados: [_programaId]));

        await accion.Should()
            .ThrowAsync<ConflictoInteresAnulacionElegibilidadException>()
            .Where(ex => ex.EstadoHttp == 403 && ex.Codigo == "CONFLICTO_INTERES_ANULACION_ELEGIBILIDAD");
        escenario.Postulacion.Estado.Should().Be(EstadoPostulacion.NoElegible);
    }

    [Fact]
    public async Task AnularElegibilidad_ConCausaDocumentacionNoSubsanada_LanzaTransicionInvalida409()
    {
        var escenario = CrearEscenario(causaDocumental: true);

        var accion = () => escenario.Handler.HandleAsync(
            new AnularElegibilidadCommand(
                escenario.Postulacion.Id,
                "Intento de anular elegibilidad cuando la causa fue documental.",
                ProgramasAutorizados: [_programaId]));

        await accion.Should()
            .ThrowAsync<TransicionPostulacionInvalidaException>()
            .Where(ex => ex.EstadoHttp == 409 && ex.Codigo == "TRANSICION_INVALIDA");
    }

    [Fact]
    public async Task AnularElegibilidad_CoordinadorFueraDeAlcancePrograma_LanzaProgramaNoAutorizado403()
    {
        var escenario = CrearEscenario();

        var accion = () => escenario.Handler.HandleAsync(
            new AnularElegibilidadCommand(
                escenario.Postulacion.Id,
                "Justificación suficiente de prueba.",
                ProgramasAutorizados: [_otroProgramaId]));

        await accion.Should()
            .ThrowAsync<ProgramaNoAutorizadoAnulacionException>()
            .Where(ex => ex.EstadoHttp == 403 && ex.Codigo == "PROGRAMA_NO_AUTORIZADO");
    }

    [Fact]
    public async Task AnularElegibilidad_CoordinadorNoGlobalSinProgramasAutorizados_LanzaProgramaNoAutorizado403()
    {
        var escenario = CrearEscenario();

        var accion = () => escenario.Handler.HandleAsync(
            new AnularElegibilidadCommand(
                escenario.Postulacion.Id,
                "Justificación suficiente sin programa_ids.",
                ProgramasAutorizados: null));

        await accion.Should()
            .ThrowAsync<ProgramaNoAutorizadoAnulacionException>()
            .Where(ex => ex.EstadoHttp == 403 && ex.Codigo == "PROGRAMA_NO_AUTORIZADO");
    }

    [Fact]
    public async Task AnularElegibilidad_ComoDireccionDelegada_PermiteAnularAunqueNoTengaProgramaAsignado()
    {
        var escenario = CrearEscenario();

        var dto = await escenario.Handler.HandleAsync(
            new AnularElegibilidadCommand(
                escenario.Postulacion.Id,
                "Delegación institucional por Dirección ante conflicto de interés del coordinador.",
                EsDireccion: true,
                ProgramasAutorizados: [_otroProgramaId]));

        dto.Estado.Should().Be("EN_VERIFICACION");
        dto.VerificacionElegibilidad!.AnuladaPorCoordinador.Should().BeTrue();
    }

    [Fact]
    public async Task AnularElegibilidad_ConVersionDesactualizada_LanzaConcurrencyConflict409()
    {
        var escenario = CrearEscenario();
        var versionObsoleta = escenario.Postulacion.Version - 1;

        var accion = () => escenario.Handler.HandleAsync(
            new AnularElegibilidadCommand(
                escenario.Postulacion.Id,
                "Justificación válida para prueba de concurrencia optimista.",
                VersionEsperada: versionObsoleta,
                ProgramasAutorizados: [_programaId]));

        await accion.Should()
            .ThrowAsync<ExcepcionConflictoConcurrencia>()
            .Where(ex => ex.EstadoHttp == 409 && ex.Codigo == "CONCURRENCY_CONFLICT");
    }

    [Fact]
    public async Task AnularElegibilidad_CuandoUnitOfWorkDetectaConcurrencia_TraduceAConcurrencyConflict409()
    {
        var escenario = CrearEscenario();
        escenario.UnitOfWork.GuardarCambiosAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new ExcepcionConflictoConcurrencia());

        var accion = () => escenario.Handler.HandleAsync(
            new AnularElegibilidadCommand(
                escenario.Postulacion.Id,
                "Justificación válida para concurrencia optimista en almacenamiento.",
                ProgramasAutorizados: [_programaId]));

        await accion.Should()
            .ThrowAsync<ExcepcionConflictoConcurrencia>()
            .Where(ex => ex.EstadoHttp == 409 && ex.Codigo == "CONCURRENCY_CONFLICT");
    }

    [Fact]
    public async Task AnularElegibilidad_ConRevisionDocumentalPrevia_TransicionaAEnVerificacionRegistraHistorialYPublicaAuditoriaYEvento()
    {
        var escenario = CrearEscenario(requiereRevisionDocumentalPrevia: true);
        const string justificacion = "Error material verificado en certificado universitario del postulante.";

        var dto = await escenario.Handler.HandleAsync(
            new AnularElegibilidadCommand(
                escenario.Postulacion.Id,
                justificacion,
                VersionEsperada: escenario.Postulacion.Version,
                ProgramasAutorizados: [_programaId]));

        dto.Estado.Should().Be("EN_VERIFICACION");
        dto.EstadoElegibilidadAutomatica.Should().Be("ANULADA_POR_EXCEPCION");
        dto.CausaNoElegibilidad.Should().BeNull();
        dto.VerificacionElegibilidad!.AnuladaPorCoordinador.Should().BeTrue();
        dto.VerificacionElegibilidad.CoordinadorAnuladorId.Should().Be(_coordinadorId);
        dto.VerificacionElegibilidad.JustificacionAnulacion.Should().Be(justificacion);
        dto.HistorialEstados.Should().ContainSingle(h =>
            h.EstadoAnterior == "NO_ELEGIBLE"
            && h.EstadoNuevo == "EN_VERIFICACION"
            && h.Motivo == justificacion);

        await escenario.PublicadorAuditoria.Received(1).PublicarRevisionDocumentalAsync(
            Arg.Is<EventoAuditoriaRevisionDocumental>(e =>
                e.Accion == "ELEGIBILIDAD_ANULADA_POR_EXCEPCION"
                && e.PostulacionId == escenario.Postulacion.Id
                && e.EstadoPostulacionResultante == "EN_VERIFICACION"),
            Arg.Any<CancellationToken>());

        await escenario.PublicadorEventos.Received(1).PublicarElegibilidadAnuladaPorExcepcionAsync(
            Arg.Is<ElegibilidadAnuladaPorExcepcionEvento>(e =>
                e.PostulacionId == escenario.Postulacion.Id
                && e.EstadoResultante == EstadoPostulacion.EnVerificacion
                && e.JustificacionAnulacion == justificacion),
            Arg.Any<CancellationToken>());

        await escenario.PublicadorEventos.DidNotReceive().PublicarPostulacionElegibleParaEvaluacionAsync(
            Arg.Any<PostulacionElegibleParaEvaluacionEvento>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AnularElegibilidad_SinRevisionDocumentalPrevia_AvanzaAEnEvaluacionYPublicaAmbosEventos()
    {
        var escenario = CrearEscenario(requiereRevisionDocumentalPrevia: false);

        var dto = await escenario.Handler.HandleAsync(
            new AnularElegibilidadCommand(
                escenario.Postulacion.Id,
                "Excepción aprobada en convocatoria sin revisión documental previa.",
                ProgramasAutorizados: [_programaId]));

        dto.Estado.Should().Be("EN_EVALUACION");
        dto.HistorialEstados.Should().HaveCount(3);

        await escenario.PublicadorEventos.Received(1).PublicarElegibilidadAnuladaPorExcepcionAsync(
            Arg.Is<ElegibilidadAnuladaPorExcepcionEvento>(e =>
                e.PostulacionId == escenario.Postulacion.Id
                && e.EstadoResultante == EstadoPostulacion.EnEvaluacion),
            Arg.Any<CancellationToken>());

        await escenario.PublicadorEventos.Received(1).PublicarPostulacionElegibleParaEvaluacionAsync(
            Arg.Is<PostulacionElegibleParaEvaluacionEvento>(e =>
                e.PostulacionId == escenario.Postulacion.Id),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public void CrearSobreIntegracion_ElegibilidadAnuladaPorExcepcion_IncluyeEventIdYUrlAccion()
    {
        var evento = new ElegibilidadAnuladaPorExcepcionEvento(
            Guid.Parse("01900000-0000-7000-8000-000000001111"),
            "POST-2026-ABCDEF12",
            Guid.Parse("01900000-0000-7000-8000-000000001112"),
            Guid.Parse("01900000-0000-7000-8000-000000001113"),
            Guid.Parse("01900000-0000-7000-8000-000000001114"),
            _coordinadorId,
            "Caso límite validado.",
            EstadoPostulacion.EnVerificacion,
            "/postulaciones/01900000-0000-7000-8000-000000001111/verificacion-elegibilidad",
            3,
            _ahoraUtc);

        var sobre = ElegibilidadAnuladaPorExcepcionPayload.CrearSobreIntegracion(evento);
        var json = JsonSerializer.Serialize(sobre);

        sobre.EventId.Should().Be(evento.EventId);
        sobre.Producer.Should().Be("ms-postulaciones");
        sobre.AggregateVersion.Should().Be(3);
        sobre.AccionEsperada.Should().Be("NOTIFICAR_ELEGIBILIDAD_ANULADA_POR_EXCEPCION");
        sobre.Payload.EstadoResultante.Should().Be("EN_VERIFICACION");
        json.Should().Contain("\"eventId\"");
        json.Should().Contain("\"urlAccion\"");
    }

    private static EscenarioAnulacion CrearEscenario(
        bool requiereRevisionDocumentalPrevia = true,
        bool tieneConflictoInteres = false,
        bool causaDocumental = false)
    {
        var postulante = Postulante.Crear(
            personaId: null,
            _usuarioPostulanteId,
            "12345678",
            "Ana",
            "Pérez",
            new DatosContacto("ana@example.com", "+59170000000"),
            _universidadId,
            _carreraId,
            _periodoId,
            CondicionAcademicaIngreso.Admitido,
            aceptaTratamientoDatos: true,
            _ahoraUtc.AddDays(-5),
            new DateOnly(2004, 5, 10));

        postulante.RegistrarPerfilSocioeconomico(
            EstadoCivil.Soltero,
            causaDocumental ? 17.50m : 13.00m,
            false,
            Ocupacion.Estudiante,
            0m,
            [],
            _usuarioPostulanteId,
            _ahoraUtc.AddDays(-4));

        var convocatoria = new ConvocatoriaInformacion(
            Guid.NewGuid(),
            _programaId,
            "CONV-2026",
            "Convocatoria Nacional",
            _periodoId,
            EstadoConvocatoria.Publicada,
            _ahoraUtc.AddDays(-10),
            _ahoraUtc.AddDays(5),
            _ahoraUtc.AddDays(8),
            _ahoraUtc.AddDays(9),
            _ahoraUtc.AddDays(15),
            requiereRevisionDocumentalPrevia,
            20,
            new CriteriosElegibilidadConvocatoria(15.00m, 18, 30, 1000.00m, [], []),
            [new DocumentoRequeridoConvocatoria(_reqId, "CEDULA", "Cédula", null, true, ["application/pdf"], 5)],
            _ahoraUtc.AddDays(-11),
            _ahoraUtc.AddDays(-12),
            _ahoraUtc.AddDays(-11));

        var borrador = BorradorPostulacion.Crear(
            postulante.Id,
            convocatoria.Id,
            _programaId,
            _periodoId,
            _usuarioPostulanteId,
            _ahoraUtc.AddHours(-2));
        borrador.RegistrarOReemplazarDocumento(
            _reqId,
            "cedula.pdf",
            "application/pdf",
            1024,
            "gs://bucket/cedula.pdf",
            new string('a', 64),
            _usuarioPostulanteId,
            _ahoraUtc.AddHours(-1));

        var postulacion = Postulacion.CrearDesdeBorrador(borrador, convocatoria.DocumentosRequeridos, _usuarioPostulanteId, _ahoraUtc);
        var universidad = new UniversidadAliadaCatalogo(
            _universidadId,
            "Universidad Central",
            EstadoUniversidadAliada.Activa,
            true,
            [new CarreraCatalogo(_carreraId, "Ingeniería", true)]);

        var verificacion = MotorElegibilidadBasica.Evaluar(
            postulacion.Id,
            postulante,
            convocatoria,
            universidad,
            new ProgramaBecaPolitica(_programaId, ModalidadCobertura.Parcial, false),
            [],
            UsuarioSistema.Id,
            _ahoraUtc);

        postulacion.AplicarVerificacionElegibilidad(verificacion, requiereRevisionDocumentalPrevia, UsuarioSistema.Id, _ahoraUtc);

        if (causaDocumental)
        {
            postulacion.RechazarDocumento(_reqId, "Ilegible", _ahoraUtc.AddDays(1), _coordinadorId, _ahoraUtc.AddHours(1));
            postulacion.VencerSubsanacion(_ahoraUtc.AddDays(2), UsuarioSistema.Id);
        }

        var usuarioActual = Substitute.For<IUsuarioActual>();
        usuarioActual.EstaAutenticado.Returns(true);
        usuarioActual.UsuarioId.Returns(_coordinadorId);

        var postulacionRepo = new FakePostulacionRepository([postulacion]);

        var convocatoriasClient = Substitute.For<IConvocatoriasClient>();
        convocatoriasClient.ObtenerPorIdAsync(convocatoria.Id, Arg.Any<CancellationToken>())
            .Returns(convocatoria);

        var verificadorConflicto = Substitute.For<IVerificadorConflictoInteresDecisor>();
        verificadorConflicto.TieneConflictoEnPostulacionesAsync(
                convocatoria.Id,
                _coordinadorId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>())
            .Returns(tieneConflictoInteres);

        var unitOfWork = Substitute.For<IUnitOfWork>();
        var publicadorAuditoria = Substitute.For<IPublicadorAuditoria>();
        var registradorFallo = Substitute.For<IRegistradorFalloAuditoria>();
        var publicadorEventos = Substitute.For<IPublicadorEventosPostulacion>();

        var handler = new AnularElegibilidadCommandHandler(
            usuarioActual,
            postulacionRepo,
            convocatoriasClient,
            verificadorConflicto,
            unitOfWork,
            publicadorAuditoria,
            registradorFallo,
            publicadorEventos,
            new RelojFijo(_ahoraUtc.AddHours(2)),
            new AnularElegibilidadCommandValidator());

        return new EscenarioAnulacion(
            postulacion,
            unitOfWork,
            publicadorAuditoria,
            publicadorEventos,
            handler);
    }

    private sealed record EscenarioAnulacion(
        Postulacion Postulacion,
        IUnitOfWork UnitOfWork,
        IPublicadorAuditoria PublicadorAuditoria,
        IPublicadorEventosPostulacion PublicadorEventos,
        AnularElegibilidadCommandHandler Handler);

    private sealed class FakePostulacionRepository : IPostulacionRepository
    {
        private readonly List<Postulacion> _almacen;

        public FakePostulacionRepository(IEnumerable<Postulacion> iniciales)
        {
            _almacen = [.. iniciales];
        }

        public Task<Postulacion?> ObtenerPorIdAsync(Guid postulacionId, CancellationToken cancellationToken = default)
            => Task.FromResult(_almacen.SingleOrDefault(p => p.Id == postulacionId));

        public Task<Postulacion?> ObtenerParaActualizarPorIdAsync(Guid postulacionId, CancellationToken cancellationToken = default)
            => Task.FromResult(_almacen.SingleOrDefault(p => p.Id == postulacionId));

        public Task<Postulacion?> ObtenerPorPostulanteYConvocatoriaAsync(
            Guid postulanteId,
            Guid convocatoriaId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(_almacen.SingleOrDefault(p =>
                p.PostulanteId == postulanteId && p.ConvocatoriaId == convocatoriaId));

        public Task<IReadOnlyList<Postulacion>> ListarPorPostulanteAsync(
            Guid postulanteId,
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Postulacion>>(
                _almacen.Where(p => p.PostulanteId == postulanteId).ToArray());

        public Task<ResultadoListadoPostulacionesEquipo> ListarPaginadoEquipoAsync(
            FiltroListadoPostulacionesEquipo filtro,
            CancellationToken cancellationToken = default)
            => Task.FromResult(new ResultadoListadoPostulacionesEquipo([], 0));

        public Task<IReadOnlyList<Postulacion>> ListarConSubsanacionVencidaAsync(
            DateTimeOffset ahoraUtc,
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Postulacion>>([]);

        public Task AgregarAsync(Postulacion postulacion, CancellationToken cancellationToken = default)
        {
            _almacen.Add(postulacion);
            return Task.CompletedTask;
        }
    }

    private sealed class RelojFijo : TimeProvider
    {
        private readonly DateTimeOffset _instanteUtc;

        public RelojFijo(DateTimeOffset instanteUtc)
        {
            _instanteUtc = instanteUtc;
        }

        public override DateTimeOffset GetUtcNow() => _instanteUtc;
    }
}
