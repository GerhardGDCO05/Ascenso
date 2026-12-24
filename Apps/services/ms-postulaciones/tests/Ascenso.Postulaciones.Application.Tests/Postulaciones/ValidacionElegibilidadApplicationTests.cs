using System.Text.Json;
using Ascenso.Postulaciones.Application.Auditoria.Eventos;
using Ascenso.Postulaciones.Application.Auditoria.Interfaces;
using Ascenso.Postulaciones.Application.IntegracionEventos;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.Postulaciones.Comandos.EnviarPostulacion;
using Ascenso.Postulaciones.Application.Postulaciones.Consultas.ObtenerVerificacionElegibilidad;
using Ascenso.Postulaciones.Domain.Borradores.Agregados;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using Ascenso.Postulaciones.Domain.Postulaciones.Agregados;
using Ascenso.Postulaciones.Domain.Postulaciones.Eventos;
using Ascenso.Postulaciones.Domain.Postulantes.Agregados;
using Ascenso.Postulaciones.Domain.Postulantes.ObjetosValor;
using FluentAssertions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Ascenso.Postulaciones.Application.Tests.Postulaciones;

public sealed class ValidacionElegibilidadApplicationTests
{
    private static readonly DateTimeOffset _ahoraUtc = new(2026, 12, 7, 18, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _cierreUtc = new(2026, 12, 11, 3, 59, 59, TimeSpan.Zero);
    private static readonly Guid _usuarioPropietarioId = Guid.Parse("01900000-0000-7000-8000-000000000301");
    private static readonly Guid _usuarioOtroId = Guid.Parse("01900000-0000-7000-8000-000000000302");
    private static readonly Guid _usuarioCoordinadorId = Guid.Parse("01900000-0000-7000-8000-000000000303");
    private static readonly Guid _reqCedulaId = Guid.Parse("01900000-0000-7000-8000-000000000401");

    [Fact]
    public async Task EnviarPostulacion_CuandoIncumplePromedioMinimo_DictaminaNoElegibleYPublicaAuditoriaYEvento()
    {
        var escenario = CrearEscenario(promedioPostulante: 14.50m);

        var dto = await escenario.HandlerEnviar.HandleAsync(
            new EnviarPostulacionCommand(escenario.Borrador.Id));

        dto.Estado.Should().Be("NO_ELEGIBLE");
        dto.EstadoElegibilidadAutomatica.Should().Be("RECHAZADA");
        dto.CausaNoElegibilidad.Should().Be("REGLA_ELEGIBILIDAD");
        dto.VerificacionElegibilidad.Should().NotBeNull();
        dto.VerificacionElegibilidad!.EsElegible.Should().BeFalse();
        dto.VerificacionElegibilidad.Resultado.Should().Be("NO_ELEGIBLE");
        dto.VerificacionElegibilidad.ReglasEvaluadas
            .Single(r => r.Codigo == "PROMEDIO_MINIMO")
            .Cumple.Should().BeFalse();

        await escenario.PublicadorAuditoria.Received(1).PublicarRevisionDocumentalAsync(
            Arg.Is<EventoAuditoriaRevisionDocumental>(e =>
                e.Accion == "VERIFICACION_ELEGIBILIDAD_DICTAMINADA"
                && e.PostulacionId == dto.Id
                && e.EstadoPostulacionResultante == "NO_ELEGIBLE"),
            Arg.Any<CancellationToken>());

        await escenario.PublicadorEventos.Received(1).PublicarPostulacionDictaminadaNoElegibleAsync(
            Arg.Is<PostulacionDictaminadaNoElegibleEvento>(e =>
                e.PostulacionId == dto.Id
                && e.CausaNoElegibilidad == CausaNoElegibilidad.ReglaElegibilidad),
            Arg.Any<CancellationToken>());

        await escenario.PublicadorEventos.DidNotReceive().PublicarPostulacionElegibleParaEvaluacionAsync(
            Arg.Any<PostulacionElegibleParaEvaluacionEvento>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EnviarPostulacion_ElegibleConRevisionDocumentalPrevia_PermaneceEnVerificacionSinEventoEvaluacion()
    {
        var escenario = CrearEscenario(requiereRevisionDocumentalPrevia: true);

        var dto = await escenario.HandlerEnviar.HandleAsync(
            new EnviarPostulacionCommand(escenario.Borrador.Id));

        dto.Estado.Should().Be("EN_VERIFICACION");
        dto.EstadoElegibilidadAutomatica.Should().Be("APROBADA");
        dto.CausaNoElegibilidad.Should().BeNull();
        dto.VerificacionElegibilidad.Should().NotBeNull();
        dto.VerificacionElegibilidad!.EsElegible.Should().BeTrue();
        dto.VerificacionElegibilidad.ReglasEvaluadas.Should().HaveCount(7);
        dto.VerificacionElegibilidad.ReglasEvaluadas.Should().OnlyContain(r => r.Cumple);

        await escenario.PublicadorEventos.DidNotReceive().PublicarPostulacionElegibleParaEvaluacionAsync(
            Arg.Any<PostulacionElegibleParaEvaluacionEvento>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EnviarPostulacion_ElegibleSinRevisionDocumentalPrevia_AvanzaAEnEvaluacionYPublicaEvento()
    {
        var escenario = CrearEscenario(requiereRevisionDocumentalPrevia: false);

        var dto = await escenario.HandlerEnviar.HandleAsync(
            new EnviarPostulacionCommand(escenario.Borrador.Id));

        dto.Estado.Should().Be("EN_EVALUACION");
        dto.EstadoElegibilidadAutomatica.Should().Be("APROBADA");
        dto.CausaNoElegibilidad.Should().BeNull();

        await escenario.PublicadorEventos.Received(1).PublicarPostulacionElegibleParaEvaluacionAsync(
            Arg.Is<PostulacionElegibleParaEvaluacionEvento>(e =>
                e.PostulacionId == dto.Id
                && e.ConvocatoriaId == escenario.Convocatoria.Id),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EnviarPostulacion_CuandoCatalogoAcademicoFalla_AbortaCon503SinCrearPostulacionNiCerrarBorrador()
    {
        var escenario = CrearEscenario();
        escenario.CatalogoAcademicoClient.ObtenerUniversidadAsync(
                escenario.Postulante.UniversidadAliadaId,
                Arg.Any<CancellationToken>())
            .ThrowsAsync(new DependenciaNoDisponibleException("MS-PRG no disponible"));

        var accion = () => escenario.HandlerEnviar.HandleAsync(
            new EnviarPostulacionCommand(escenario.Borrador.Id));

        await accion.Should()
            .ThrowAsync<DependenciaNoDisponibleException>()
            .Where(ex => ex.EstadoHttp == 503);
        escenario.PostulacionRepository.Almacen.Should().BeEmpty();
        escenario.Borrador.Estado.Should().Be(EstadoBorrador.EnProgreso);
    }

    [Fact]
    public async Task EnviarPostulacion_CuandoBecasActivasFalla_AbortaCon503SinCrearPostulacionNiCerrarBorrador()
    {
        var escenario = CrearEscenario();
        escenario.BecasActivasClient.ConsultarActivasAsync(
                escenario.Postulante.Id,
                escenario.Convocatoria.PeriodoAcademicoId,
                Arg.Any<CancellationToken>())
            .ThrowsAsync(new DependenciaNoDisponibleException("MS-BEC timeout"));

        var accion = () => escenario.HandlerEnviar.HandleAsync(
            new EnviarPostulacionCommand(escenario.Borrador.Id));

        await accion.Should()
            .ThrowAsync<DependenciaNoDisponibleException>()
            .Where(ex => ex.EstadoHttp == 503);
        escenario.PostulacionRepository.Almacen.Should().BeEmpty();
        escenario.Borrador.Estado.Should().Be(EstadoBorrador.EnProgreso);
    }

    [Fact]
    public async Task ObtenerVerificacionElegibilidad_ComoPropietario_RetornaDictamenCompleto()
    {
        var escenario = CrearEscenario(promedioPostulante: 14.0m);
        var enviada = await escenario.HandlerEnviar.HandleAsync(
            new EnviarPostulacionCommand(escenario.Borrador.Id));

        var dictamen = await escenario.HandlerConsulta.HandleAsync(
            new ObtenerVerificacionElegibilidadQuery(enviada.Id, PermitirAccesoAdministrativo: false));

        dictamen.PostulacionId.Should().Be(enviada.Id);
        dictamen.EsElegible.Should().BeFalse();
        dictamen.Resultado.Should().Be("NO_ELEGIBLE");
        dictamen.EstadoPostulacion.Should().Be("NO_ELEGIBLE");
        dictamen.CausaNoElegibilidad.Should().Be("REGLA_ELEGIBILIDAD");
        dictamen.ReglasEvaluadas.Should().HaveCount(7);
        dictamen.ReglasIncumplidas.Should().ContainSingle(r =>
            r.Codigo == "PROMEDIO_MINIMO"
            && !r.Cumple
            && r.ValorEsperado == ">= 15.00"
            && r.ValorObtenido == "14.00");
        dictamen.PuedeConsultarFundacion.Should().BeTrue();
        dictamen.UrlCanalConsultas.Should().Be($"/postulaciones/{enviada.Id}/consultas");
        dictamen.MensajeEstadoPostulante.Should().Contain("No elegible");
    }

    [Fact]
    public async Task ObtenerVerificacionElegibilidad_FavorableEnVerificacion_RetornaSinReglasIncumplidasNiRechazo()
    {
        var escenario = CrearEscenario(requiereRevisionDocumentalPrevia: true);
        var enviada = await escenario.HandlerEnviar.HandleAsync(
            new EnviarPostulacionCommand(escenario.Borrador.Id));

        var dictamen = await escenario.HandlerConsulta.HandleAsync(
            new ObtenerVerificacionElegibilidadQuery(enviada.Id, PermitirAccesoAdministrativo: false));

        dictamen.EsElegible.Should().BeTrue();
        dictamen.EstadoPostulacion.Should().Be("EN_VERIFICACION");
        dictamen.MotivoNoElegibilidad.Should().BeNull();
        dictamen.ReglasIncumplidas.Should().BeEmpty();
        dictamen.PuedeConsultarFundacion.Should().BeFalse();
        dictamen.UrlCanalConsultas.Should().BeNull();
        dictamen.MensajeEstadoPostulante.Should().Contain("revisión documental");
    }

    [Fact]
    public async Task ObtenerVerificacionElegibilidad_FavorableEnEvaluacion_RetornaEstadoEnEvaluacion()
    {
        var escenario = CrearEscenario(requiereRevisionDocumentalPrevia: false);
        var enviada = await escenario.HandlerEnviar.HandleAsync(
            new EnviarPostulacionCommand(escenario.Borrador.Id));

        var dictamen = await escenario.HandlerConsulta.HandleAsync(
            new ObtenerVerificacionElegibilidadQuery(enviada.Id, PermitirAccesoAdministrativo: false));

        dictamen.EsElegible.Should().BeTrue();
        dictamen.EstadoPostulacion.Should().Be("EN_EVALUACION");
        dictamen.ReglasIncumplidas.Should().BeEmpty();
        dictamen.PuedeConsultarFundacion.Should().BeFalse();
        dictamen.MensajeEstadoPostulante.Should().Contain("evaluación");
    }

    [Fact]
    public async Task ObtenerVerificacionElegibilidad_ComoOtroPostulante_LanzaAccesoDenegado403()
    {
        var escenario = CrearEscenario();
        var enviada = await escenario.HandlerEnviar.HandleAsync(
            new EnviarPostulacionCommand(escenario.Borrador.Id));

        var otroPostulante = CrearPostulanteCompleto(_usuarioOtroId, promedioActual: 18.0m);
        escenario.UsuarioActual.UsuarioId.Returns(_usuarioOtroId);
        escenario.PostulanteRepository.ObtenerPorUsuarioIdAsync(_usuarioOtroId, Arg.Any<CancellationToken>())
            .Returns(otroPostulante);

        var accion = () => escenario.HandlerConsulta.HandleAsync(
            new ObtenerVerificacionElegibilidadQuery(enviada.Id, PermitirAccesoAdministrativo: false));

        await accion.Should()
            .ThrowAsync<AccesoVerificacionElegibilidadDenegadoException>()
            .Where(ex => ex.Codigo == "ACCESO_VERIFICACION_ELEGIBILIDAD_DENEGADO" && ex.EstadoHttp == 403);
    }

    [Fact]
    public async Task ObtenerVerificacionElegibilidad_UsuarioSinPerfilNiRolAdministrativo_LanzaAccesoDenegado403()
    {
        var escenario = CrearEscenario();
        var enviada = await escenario.HandlerEnviar.HandleAsync(
            new EnviarPostulacionCommand(escenario.Borrador.Id));

        escenario.UsuarioActual.UsuarioId.Returns(_usuarioOtroId);
        escenario.PostulanteRepository.ObtenerPorUsuarioIdAsync(_usuarioOtroId, Arg.Any<CancellationToken>())
            .Returns((Postulante?)null);

        var accion = () => escenario.HandlerConsulta.HandleAsync(
            new ObtenerVerificacionElegibilidadQuery(enviada.Id, PermitirAccesoAdministrativo: false));

        await accion.Should()
            .ThrowAsync<AccesoVerificacionElegibilidadDenegadoException>()
            .Where(ex => ex.EstadoHttp == 403);
    }

    [Fact]
    public async Task ObtenerVerificacionElegibilidad_ComoCoordinador_RetornaDictamenSinSerPropietario()
    {
        var escenario = CrearEscenario();
        var enviada = await escenario.HandlerEnviar.HandleAsync(
            new EnviarPostulacionCommand(escenario.Borrador.Id));

        escenario.UsuarioActual.UsuarioId.Returns(_usuarioCoordinadorId);
        escenario.PostulanteRepository.ObtenerPorUsuarioIdAsync(_usuarioCoordinadorId, Arg.Any<CancellationToken>())
            .Returns((Postulante?)null);

        var dictamen = await escenario.HandlerConsulta.HandleAsync(
            new ObtenerVerificacionElegibilidadQuery(
                enviada.Id,
                PermitirAccesoAdministrativo: true,
                EsAccesoGlobal: false,
                ProgramasAutorizados: [escenario.Convocatoria.ProgramaBecaId]));

        dictamen.PostulacionId.Should().Be(enviada.Id);
        dictamen.EsElegible.Should().BeTrue();
        dictamen.Resultado.Should().Be("ELEGIBLE");
        dictamen.PuedeAnularElegibilidad.Should().BeFalse();
    }

    [Fact]
    public async Task ObtenerVerificacionElegibilidad_ComoCoordinadorSinConflictoEnNoElegible_HabilitaPuedeAnularElegibilidad()
    {
        var escenario = CrearEscenario(promedioPostulante: 13.5m);
        var enviada = await escenario.HandlerEnviar.HandleAsync(
            new EnviarPostulacionCommand(escenario.Borrador.Id));

        escenario.UsuarioActual.UsuarioId.Returns(_usuarioCoordinadorId);

        var dictamen = await escenario.HandlerConsulta.HandleAsync(
            new ObtenerVerificacionElegibilidadQuery(
                enviada.Id,
                PermitirAccesoAdministrativo: true,
                PuedeEvaluarAnulacion: true,
                EsAccesoGlobal: false,
                ProgramasAutorizados: [escenario.Convocatoria.ProgramaBecaId]));

        dictamen.PuedeAnularElegibilidad.Should().BeTrue();
    }

    [Fact]
    public async Task ObtenerVerificacionElegibilidad_ComoCoordinadorConConflictoEnNoElegible_DeshabilitaPuedeAnularElegibilidad()
    {
        var escenario = CrearEscenario(promedioPostulante: 13.5m, coordinadorConConflicto: true);
        var enviada = await escenario.HandlerEnviar.HandleAsync(
            new EnviarPostulacionCommand(escenario.Borrador.Id));

        escenario.UsuarioActual.UsuarioId.Returns(_usuarioCoordinadorId);

        var dictamen = await escenario.HandlerConsulta.HandleAsync(
            new ObtenerVerificacionElegibilidadQuery(
                enviada.Id,
                PermitirAccesoAdministrativo: true,
                PuedeEvaluarAnulacion: true,
                EsAccesoGlobal: false,
                ProgramasAutorizados: [escenario.Convocatoria.ProgramaBecaId]));

        dictamen.PuedeAnularElegibilidad.Should().BeFalse();
    }

    [Fact]
    public void CrearSobreIntegracion_PostulacionDictaminadaNoElegible_SerializaSinPiiYConEventId()
    {
        var postulacionId = Guid.Parse("01900000-0000-7000-8000-000000000701");
        var postulanteId = Guid.Parse("01900000-0000-7000-8000-000000000702");
        var convocatoriaId = Guid.Parse("01900000-0000-7000-8000-000000000703");
        var evento = new PostulacionDictaminadaNoElegibleEvento(
            postulacionId,
            "POST-2026-ABCDEF12",
            postulanteId,
            convocatoriaId,
            CausaNoElegibilidad.ReglaElegibilidad,
            [CodigoReglaElegibilidad.TopeIngresoFamiliar],
            "Tu postulación fue dictaminada como No elegible.",
            $"/postulaciones/{postulacionId}/verificacion-elegibilidad",
            permiteConsultaMensajeria: true,
            versionAgregado: 2,
            _ahoraUtc);

        var sobre = PostulacionDictaminadaNoElegiblePayload.CrearSobreIntegracion(evento);
        var json = JsonSerializer.Serialize(sobre);

        sobre.EventId.Should().Be(evento.EventId);
        sobre.Producer.Should().Be("ms-postulaciones");
        sobre.AggregateId.Should().Be(postulacionId);
        sobre.AggregateVersion.Should().Be(2);
        sobre.AccionEsperada.Should().Be("NOTIFICAR_POSTULACION_NO_ELEGIBLE");
        sobre.Payload.CodigosReglasIncumplidas.Should().Equal("TOPE_INGRESO_FAMILIAR");
        sobre.Payload.PermiteConsultaMensajeria.Should().BeTrue();
        sobre.Payload.UrlAccion.Should().Be($"/postulaciones/{postulacionId}/verificacion-elegibilidad");
        json.Should().Contain("\"eventId\"");
        json.Should().Contain("\"urlAccion\"");
        json.Should().NotContain("ingresoFamiliarMensualTotal");
    }

    private static EscenarioElegibilidad CrearEscenario(
        decimal promedioPostulante = 17.50m,
        bool requiereRevisionDocumentalPrevia = true,
        bool coordinadorConConflicto = false)
    {
        var postulante = CrearPostulanteCompleto(_usuarioPropietarioId, promedioPostulante);
        var convocatoria = CrearConvocatoria(requiereRevisionDocumentalPrevia);
        var borrador = BorradorPostulacion.Crear(
            postulante.Id,
            convocatoria.Id,
            convocatoria.ProgramaBecaId,
            convocatoria.PeriodoAcademicoId,
            _usuarioPropietarioId,
            _ahoraUtc.AddDays(-1));
        borrador.RegistrarOReemplazarDocumento(
            _reqCedulaId,
            "cedula.pdf",
            "application/pdf",
            1024,
            "gs://bucket/borradores/cedula.pdf",
            new string('a', 64),
            _usuarioPropietarioId,
            _ahoraUtc.AddHours(-2));

        var usuarioActual = Substitute.For<IUsuarioActual>();
        usuarioActual.EstaAutenticado.Returns(true);
        usuarioActual.UsuarioId.Returns(_usuarioPropietarioId);

        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        postulanteRepo.ObtenerPorUsuarioIdAsync(_usuarioPropietarioId, Arg.Any<CancellationToken>())
            .Returns(postulante);

        var borradorRepo = new FakeBorradorPostulacionRepository();
        borradorRepo.AgregarAsync(borrador).GetAwaiter().GetResult();

        var postulacionRepo = new FakePostulacionRepository();

        var convocatoriasClient = Substitute.For<IConvocatoriasClient>();
        convocatoriasClient.ObtenerPorIdAsync(convocatoria.Id, Arg.Any<CancellationToken>())
            .Returns(convocatoria);

        var programasClient = Substitute.For<IProgramasClient>();
        programasClient.ObtenerPoliticaPorIdAsync(convocatoria.ProgramaBecaId, Arg.Any<CancellationToken>())
            .Returns(new ProgramaBecaPolitica(convocatoria.ProgramaBecaId, ModalidadCobertura.Parcial, false));

        var becasClient = Substitute.For<IBecasActivasClient>();
        becasClient.ConsultarActivasAsync(postulante.Id, convocatoria.PeriodoAcademicoId, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<BecaActivaInformacion>());

        var catalogoClient = Substitute.For<ICatalogoAcademicoClient>();
        catalogoClient.ObtenerUniversidadAsync(postulante.UniversidadAliadaId, Arg.Any<CancellationToken>())
            .Returns(new UniversidadAliadaCatalogo(
                postulante.UniversidadAliadaId,
                "Universidad Mayor",
                EstadoUniversidadAliada.Activa,
                TieneConvenioVigente: true,
                [new CarreraCatalogo(postulante.CarreraId, "Ingeniería de Sistemas", Activa: true)]));

        var unitOfWork = Substitute.For<IUnitOfWork>();
        var publicadorAuditoria = Substitute.For<IPublicadorAuditoria>();
        var registradorFallo = Substitute.For<IRegistradorFalloAuditoria>();
        var publicadorEventos = Substitute.For<IPublicadorEventosPostulacion>();
        var reloj = new RelojFijo(_ahoraUtc);

        var handlerEnviar = new EnviarPostulacionCommandHandler(
            usuarioActual,
            postulanteRepo,
            borradorRepo,
            postulacionRepo,
            convocatoriasClient,
            programasClient,
            becasClient,
            catalogoClient,
            unitOfWork,
            publicadorAuditoria,
            registradorFallo,
            publicadorEventos,
            reloj,
            new EnviarPostulacionCommandValidator());

        var verificadorConflicto = Substitute.For<IVerificadorConflictoInteresDecisor>();
        verificadorConflicto.TieneConflictoEnPostulacionesAsync(
                convocatoria.Id,
                _usuarioCoordinadorId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>())
            .Returns(coordinadorConConflicto);

        var handlerConsulta = new ObtenerVerificacionElegibilidadQueryHandler(
            usuarioActual,
            postulanteRepo,
            postulacionRepo,
            verificadorConflicto,
            new ObtenerVerificacionElegibilidadQueryValidator());

        return new EscenarioElegibilidad(
            postulante,
            convocatoria,
            borrador,
            usuarioActual,
            postulanteRepo,
            postulacionRepo,
            becasClient,
            catalogoClient,
            publicadorAuditoria,
            publicadorEventos,
            handlerEnviar,
            handlerConsulta);
    }

    private static Postulante CrearPostulanteCompleto(Guid usuarioId, decimal promedioActual)
    {
        var postulante = Postulante.Crear(
            personaId: null,
            usuarioId,
            "12345678",
            "Ana",
            "Pérez",
            new DatosContacto("ana@example.com", "+59170000000"),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            CondicionAcademicaIngreso.Admitido,
            aceptaTratamientoDatos: true,
            _ahoraUtc.AddDays(-5),
            fechaNacimiento: new DateOnly(2005, 5, 10));

        postulante.RegistrarPerfilSocioeconomico(
            EstadoCivil.Soltero,
            promedioActual,
            false,
            Ocupacion.Estudiante,
            0m,
            [],
            usuarioId,
            _ahoraUtc.AddDays(-4));

        return postulante;
    }

    private static ConvocatoriaInformacion CrearConvocatoria(bool requiereRevisionDocumentalPrevia)
    {
        var apertura = _ahoraUtc.AddDays(-5);
        return new ConvocatoriaInformacion(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "CONV-2026-01",
            "Convocatoria Nacional 2026",
            Guid.NewGuid(),
            EstadoConvocatoria.Publicada,
            apertura,
            _cierreUtc,
            _cierreUtc.AddDays(1),
            _cierreUtc.AddDays(2),
            _cierreUtc.AddDays(8),
            requiereRevisionDocumentalPrevia,
            15,
            new CriteriosElegibilidadConvocatoria(15m, 18, 30, 1000m, [], []),
            [new DocumentoRequeridoConvocatoria(_reqCedulaId, "CEDULA", "Cédula", null, true, ["application/pdf"], 5)],
            apertura.AddDays(-1),
            apertura.AddDays(-2),
            apertura.AddDays(-1));
    }

    private sealed record EscenarioElegibilidad(
        Postulante Postulante,
        ConvocatoriaInformacion Convocatoria,
        BorradorPostulacion Borrador,
        IUsuarioActual UsuarioActual,
        IPostulanteRepository PostulanteRepository,
        FakePostulacionRepository PostulacionRepository,
        IBecasActivasClient BecasActivasClient,
        ICatalogoAcademicoClient CatalogoAcademicoClient,
        IPublicadorAuditoria PublicadorAuditoria,
        IPublicadorEventosPostulacion PublicadorEventos,
        EnviarPostulacionCommandHandler HandlerEnviar,
        ObtenerVerificacionElegibilidadQueryHandler HandlerConsulta);

    private sealed class FakeBorradorPostulacionRepository : IBorradorPostulacionRepository
    {
        private readonly List<BorradorPostulacion> _almacen = [];

        public Task<BorradorPostulacion?> ObtenerPorIdAsync(Guid borradorId, CancellationToken cancellationToken = default)
            => Task.FromResult(_almacen.SingleOrDefault(b => b.Id == borradorId));

        public Task<BorradorPostulacion?> ObtenerParaActualizarPorIdAsync(Guid borradorId, CancellationToken cancellationToken = default)
            => Task.FromResult(_almacen.SingleOrDefault(b => b.Id == borradorId));

        public Task<BorradorPostulacion?> ObtenerPorPostulanteYConvocatoriaAsync(
            Guid postulanteId,
            Guid convocatoriaId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(_almacen.SingleOrDefault(b =>
                b.PostulanteId == postulanteId && b.ConvocatoriaId == convocatoriaId));

        public Task<IReadOnlyList<BorradorPostulacion>> ListarPorPostulanteAsync(
            Guid postulanteId,
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<BorradorPostulacion>>(
                _almacen.Where(b => b.PostulanteId == postulanteId).ToArray());

        public Task AgregarAsync(BorradorPostulacion borrador, CancellationToken cancellationToken = default)
        {
            _almacen.Add(borrador);
            return Task.CompletedTask;
        }
    }

    private sealed class FakePostulacionRepository : IPostulacionRepository
    {
        public List<Postulacion> Almacen { get; } = [];

        public Task<Postulacion?> ObtenerPorIdAsync(Guid postulacionId, CancellationToken cancellationToken = default)
            => Task.FromResult(Almacen.SingleOrDefault(p => p.Id == postulacionId));

        public Task<Postulacion?> ObtenerParaActualizarPorIdAsync(Guid postulacionId, CancellationToken cancellationToken = default)
            => Task.FromResult(Almacen.SingleOrDefault(p => p.Id == postulacionId));

        public Task<Postulacion?> ObtenerPorPostulanteYConvocatoriaAsync(
            Guid postulanteId,
            Guid convocatoriaId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(Almacen.SingleOrDefault(p =>
                p.PostulanteId == postulanteId && p.ConvocatoriaId == convocatoriaId));

        public Task<IReadOnlyList<Postulacion>> ListarPorPostulanteAsync(
            Guid postulanteId,
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Postulacion>>(
                Almacen.Where(p => p.PostulanteId == postulanteId).ToArray());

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
            Almacen.Add(postulacion);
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
