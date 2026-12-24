using Ascenso.Postulaciones.Domain.Borradores.Agregados;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using Ascenso.Postulaciones.Domain.Postulaciones.Agregados;
using Ascenso.Postulaciones.Domain.Postulaciones.Eventos;
using Ascenso.Postulaciones.Domain.Postulaciones.Servicios;
using Ascenso.Postulaciones.Domain.Postulantes.Agregados;
using Ascenso.Postulaciones.Domain.Postulantes.ObjetosValor;
using FluentAssertions;

namespace Ascenso.Postulaciones.Domain.Tests.Postulaciones;

public sealed class AnulacionElegibilidadTests
{
    private static readonly DateTimeOffset _ahoraUtc = new(2026, 12, 15, 17, 0, 0, TimeSpan.Zero);
    private static readonly Guid _usuarioPostulanteId = Guid.Parse("01900000-0000-7000-8000-000000000901");
    private static readonly Guid _coordinadorId = Guid.Parse("01900000-0000-7000-8000-000000000902");
    private static readonly Guid _universidadId = Guid.Parse("01900000-0000-7000-8000-000000000910");
    private static readonly Guid _carreraId = Guid.Parse("01900000-0000-7000-8000-000000000920");
    private static readonly Guid _periodoId = Guid.Parse("01900000-0000-7000-8000-000000000930");
    private static readonly Guid _programaId = Guid.Parse("01900000-0000-7000-8000-000000000940");
    private static readonly Guid _reqId = Guid.Parse("01900000-0000-7000-8000-000000000950");

    [Fact]
    public void AnularElegibilidad_ConRevisionDocumentalPrevia_TransicionaAEnVerificacionRegistraHistorialYHabilitaAprobacionDocumental()
    {
        var postulacion = CrearPostulacionNoElegiblePorRegla();
        var fechaAnulacion = _ahoraUtc.AddHours(2);
        const string justificacion = "Caso límite validado por coordinación académica con respaldo institucional.";

        var verificacion = postulacion.AnularElegibilidad(
            justificacion,
            requiereRevisionDocumentalPrevia: true,
            _coordinadorId,
            fechaAnulacion);

        postulacion.Estado.Should().Be(EstadoPostulacion.EnVerificacion);
        postulacion.EstadoElegibilidadAutomatica.Should().Be(EstadoElegibilidadAutomatica.AnuladaPorExcepcion);
        postulacion.CausaNoElegibilidad.Should().BeNull();

        verificacion.AnuladaPorCoordinador.Should().BeTrue();
        verificacion.CoordinadorAnuladorId.Should().Be(_coordinadorId);
        verificacion.JustificacionAnulacion.Should().Be(justificacion);
        verificacion.FechaAnulacion.Should().Be(fechaAnulacion);

        postulacion.HistorialEstados.Should().ContainSingle(h =>
            h.EstadoAnterior == EstadoPostulacion.NoElegible
            && h.EstadoNuevo == EstadoPostulacion.EnVerificacion
            && h.Motivo == justificacion
            && h.UsuarioAutorId == _coordinadorId
            && h.FechaCambio == fechaAnulacion);

        postulacion.EventosDominio.OfType<ElegibilidadAnuladaPorExcepcionEvento>()
            .Should().ContainSingle(e =>
                e.EventId != Guid.Empty
                && e.PostulacionId == postulacion.Id
                && e.VerificacionElegibilidadId == verificacion.Id
                && e.CoordinadorAnuladorId == _coordinadorId
                && e.EstadoResultante == EstadoPostulacion.EnVerificacion
                && e.VersionAgregado == postulacion.Version);

        postulacion.EventosDominio.OfType<PostulacionElegibleParaEvaluacionEvento>().Should().BeEmpty();

        postulacion.AprobarDocumento(_reqId, _coordinadorId, [_reqId], fechaAnulacion.AddMinutes(5));
        postulacion.Estado.Should().Be(EstadoPostulacion.EnEvaluacion);
    }

    [Fact]
    public void AnularElegibilidad_SinRevisionDocumentalPrevia_AvanzaAEnEvaluacionConDosEntradasDeHistorialYEventos()
    {
        var postulacion = CrearPostulacionNoElegiblePorRegla();
        var fechaAnulacion = _ahoraUtc.AddHours(2);
        const string justificacion = "Aprobación excepcional documentada para convocatoria sin revisión previa.";

        postulacion.AnularElegibilidad(
            justificacion,
            requiereRevisionDocumentalPrevia: false,
            _coordinadorId,
            fechaAnulacion);

        postulacion.Estado.Should().Be(EstadoPostulacion.EnEvaluacion);
        postulacion.EstadoElegibilidadAutomatica.Should().Be(EstadoElegibilidadAutomatica.AnuladaPorExcepcion);
        postulacion.HistorialEstados.Should().HaveCount(3);
        postulacion.HistorialEstados.Select(h => (h.EstadoAnterior, h.EstadoNuevo))
            .Should().Equal(
                (EstadoPostulacion.Recibida, EstadoPostulacion.NoElegible),
                (EstadoPostulacion.NoElegible, EstadoPostulacion.EnVerificacion),
                (EstadoPostulacion.EnVerificacion, EstadoPostulacion.EnEvaluacion));

        postulacion.EventosDominio.OfType<ElegibilidadAnuladaPorExcepcionEvento>()
            .Should().ContainSingle(e => e.EstadoResultante == EstadoPostulacion.EnEvaluacion);
        postulacion.EventosDominio.OfType<PostulacionElegibleParaEvaluacionEvento>()
            .Should().ContainSingle(e => e.PostulacionId == postulacion.Id);
    }

    [Fact]
    public void AnularElegibilidad_CuandoCausaEsDocumentacionNoSubsanada_LanzaTransicionInvalida409()
    {
        var postulacion = CrearPostulacionNoElegiblePorDocumentacion();

        var accion = () => postulacion.AnularElegibilidad(
            "Justificación suficiente de prueba para intento inválido.",
            requiereRevisionDocumentalPrevia: true,
            _coordinadorId,
            _ahoraUtc.AddDays(5));

        accion.Should()
            .Throw<TransicionPostulacionInvalidaException>()
            .Where(ex => ex.EstadoHttp == 409 && ex.Codigo == "TRANSICION_INVALIDA");
    }

    [Fact]
    public void AnularElegibilidad_CuandoPostulacionNoEstaEnNoElegible_LanzaTransicionInvalida409()
    {
        var postulacion = CrearPostulacionElegibleEnVerificacion();

        var accion = () => postulacion.AnularElegibilidad(
            "Justificación suficiente de prueba sobre postulación en verificación.",
            requiereRevisionDocumentalPrevia: true,
            _coordinadorId,
            _ahoraUtc.AddHours(1));

        accion.Should()
            .Throw<TransicionPostulacionInvalidaException>()
            .Where(ex => ex.EstadoHttp == 409 && ex.Codigo == "TRANSICION_INVALIDA");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Corta 123")]
    public void AnularElegibilidad_ConJustificacionMenorA10Caracteres_LanzaArgumentException(string justificacionInvalida)
    {
        var postulacion = CrearPostulacionNoElegiblePorRegla();

        var accion = () => postulacion.AnularElegibilidad(
            justificacionInvalida,
            requiereRevisionDocumentalPrevia: true,
            _coordinadorId,
            _ahoraUtc.AddHours(1));

        accion.Should().Throw<ArgumentException>();
        postulacion.Estado.Should().Be(EstadoPostulacion.NoElegible);
    }

    [Fact]
    public void ExcepcionesDeHu43_CodigosYEstadosHttp_CumplenContrato()
    {
        var conflicto = new ConflictoInteresAnulacionElegibilidadException();
        var programa = new ProgramaNoAutorizadoAnulacionException();
        var dosFa = new SegundoFactorRequeridoException();

        conflicto.EstadoHttp.Should().Be(403);
        conflicto.Codigo.Should().Be("CONFLICTO_INTERES_ANULACION_ELEGIBILIDAD");

        programa.EstadoHttp.Should().Be(403);
        programa.Codigo.Should().Be("PROGRAMA_NO_AUTORIZADO");

        dosFa.EstadoHttp.Should().Be(401);
        dosFa.Codigo.Should().Be("SEGUNDO_FACTOR_REQUERIDO");
    }

    private static Postulacion CrearPostulacionNoElegiblePorRegla()
        => CrearPostulacionEvaluada(promedio: 13.00m);

    private static Postulacion CrearPostulacionElegibleEnVerificacion()
        => CrearPostulacionEvaluada(promedio: 17.50m);

    private static Postulacion CrearPostulacionNoElegiblePorDocumentacion()
    {
        var postulacion = CrearPostulacionEvaluada(promedio: 17.50m);
        postulacion.RechazarDocumento(_reqId, "Documento borroso", _ahoraUtc.AddDays(2), _coordinadorId, _ahoraUtc.AddHours(1));
        postulacion.VencerSubsanacion(_ahoraUtc.AddDays(3), UsuarioSistema.Id);
        return postulacion;
    }

    private static Postulacion CrearPostulacionEvaluada(decimal promedio)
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
            promedio,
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
            true,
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

        postulacion.AplicarVerificacionElegibilidad(verificacion, true, UsuarioSistema.Id, _ahoraUtc);
        return postulacion;
    }
}
