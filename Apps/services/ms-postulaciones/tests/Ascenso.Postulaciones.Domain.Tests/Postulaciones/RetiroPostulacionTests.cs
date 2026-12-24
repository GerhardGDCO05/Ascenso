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

public sealed class RetiroPostulacionTests
{
    private static readonly DateTimeOffset _ahoraUtc = new(2026, 12, 15, 18, 0, 0, TimeSpan.Zero);
    private static readonly Guid _usuarioPostulanteId = Guid.Parse("01900000-0000-7000-8000-000000001001");
    private static readonly Guid _coordinadorId = Guid.Parse("01900000-0000-7000-8000-000000001002");
    private static readonly Guid _universidadId = Guid.Parse("01900000-0000-7000-8000-000000001010");
    private static readonly Guid _carreraId = Guid.Parse("01900000-0000-7000-8000-000000001020");
    private static readonly Guid _periodoId = Guid.Parse("01900000-0000-7000-8000-000000001030");
    private static readonly Guid _programaId = Guid.Parse("01900000-0000-7000-8000-000000001040");
    private static readonly Guid _reqId = Guid.Parse("01900000-0000-7000-8000-000000001050");

    [Fact]
    public void RetirarVoluntariamente_DesdeRecibidaSinMotivo_TransicionaARetiradaConservandoDocumentosYRegistrandoHistorial()
    {
        // Arrange
        var postulacion = CrearPostulacionRecibida();
        var fechaRetiro = _ahoraUtc.AddMinutes(30);
        var documentoIdOriginal = postulacion.Documentos.Single().Id;

        // Act
        postulacion.RetirarVoluntariamente(_usuarioPostulanteId, fechaRetiro);

        // Assert
        postulacion.Estado.Should().Be(EstadoPostulacion.Retirada);
        postulacion.Documentos.Should().ContainSingle(d => d.Id == documentoIdOriginal && d.Congelado);
        postulacion.HistorialEstados.Should().ContainSingle(h =>
            h.EstadoAnterior == EstadoPostulacion.Recibida
            && h.EstadoNuevo == EstadoPostulacion.Retirada
            && h.Motivo == "Retiro voluntario confirmado por el postulante."
            && h.UsuarioAutorId == _usuarioPostulanteId
            && h.FechaCambio == fechaRetiro);

        postulacion.EventosDominio.OfType<PostulacionRetiradaVoluntariamenteEvento>()
            .Should().ContainSingle(e =>
                e.EventId != Guid.Empty
                && e.PostulacionId == postulacion.Id
                && e.CodigoPostulacion == postulacion.CodigoPostulacion
                && e.PostulanteId == postulacion.PostulanteId
                && e.ConvocatoriaId == postulacion.ConvocatoriaId
                && e.EstadoAnterior == EstadoPostulacion.Recibida
                && e.VersionAgregado == postulacion.Version
                && e.FechaRetiro == fechaRetiro);
    }

    [Fact]
    public void RetirarVoluntariamente_DesdeEnVerificacionConMotivoEnLimite500_TransicionaARetiradaYConservaExpediente()
    {
        // Arrange
        var postulacion = CrearPostulacionEnVerificacion();
        var fechaRetiro = _ahoraUtc.AddHours(1);
        var motivoEnLimite = new string('M', Postulacion.LongitudMaximaMotivoRetiro);
        var verificacionId = postulacion.UltimaVerificacionElegibilidad!.Id;

        // Act
        postulacion.RetirarVoluntariamente(_usuarioPostulanteId, fechaRetiro, $"  {motivoEnLimite}  ");

        // Assert
        postulacion.Estado.Should().Be(EstadoPostulacion.Retirada);
        postulacion.Documentos.Should().ContainSingle(d => d.Congelado);
        postulacion.VerificacionesElegibilidad.Should().ContainSingle(v => v.Id == verificacionId);
        postulacion.HistorialEstados.Should().ContainSingle(h =>
            h.EstadoAnterior == EstadoPostulacion.EnVerificacion
            && h.EstadoNuevo == EstadoPostulacion.Retirada
            && h.Motivo == motivoEnLimite
            && h.UsuarioAutorId == _usuarioPostulanteId
            && h.FechaCambio == fechaRetiro);

        postulacion.EventosDominio.OfType<PostulacionRetiradaVoluntariamenteEvento>()
            .Should().ContainSingle(e =>
                e.EstadoAnterior == EstadoPostulacion.EnVerificacion
                && e.VersionAgregado == postulacion.Version);
    }

    [Fact]
    public void RetirarVoluntariamente_ConMotivoMayorA500Caracteres_LanzaArgumentExceptionSinAlterarEstado()
    {
        // Arrange
        var postulacion = CrearPostulacionEnVerificacion();
        var motivoExcesivo = new string('X', Postulacion.LongitudMaximaMotivoRetiro + 1);

        // Act
        var accion = () => postulacion.RetirarVoluntariamente(
            _usuarioPostulanteId,
            _ahoraUtc.AddMinutes(10),
            motivoExcesivo);

        // Assert
        accion.Should().Throw<ArgumentException>();
        postulacion.Estado.Should().Be(EstadoPostulacion.EnVerificacion);
        postulacion.HistorialEstados.Should().ContainSingle(h =>
            h.EstadoAnterior == EstadoPostulacion.Recibida
            && h.EstadoNuevo == EstadoPostulacion.EnVerificacion);
    }

    [Fact]
    public void RetirarVoluntariamente_ConUsuarioVacio_LanzaArgumentException()
    {
        // Arrange
        var postulacion = CrearPostulacionRecibida();

        // Act
        var accion = () => postulacion.RetirarVoluntariamente(Guid.Empty, _ahoraUtc.AddMinutes(5));

        // Assert
        accion.Should().Throw<ArgumentException>();
        postulacion.Estado.Should().Be(EstadoPostulacion.Recibida);
    }

    [Fact]
    public void RetirarVoluntariamente_DesdeEnEvaluacion_LanzaTransicionInvalida409()
    {
        // Arrange
        var postulacion = CrearPostulacionEnVerificacion();
        postulacion.AprobarDocumento(_reqId, _coordinadorId, [_reqId], _ahoraUtc.AddMinutes(15));

        // Act
        var accion = () => postulacion.RetirarVoluntariamente(_usuarioPostulanteId, _ahoraUtc.AddMinutes(30));

        // Assert
        accion.Should()
            .Throw<TransicionPostulacionInvalidaException>()
            .Where(ex => ex.EstadoHttp == 409 && ex.Codigo == "TRANSICION_INVALIDA");
        postulacion.Estado.Should().Be(EstadoPostulacion.EnEvaluacion);
    }

    [Fact]
    public void RetirarVoluntariamente_DesdeNoElegiblePorReglaElegibilidad_LanzaTransicionInvalida409()
    {
        // Arrange
        var postulacion = CrearPostulacionNoElegiblePorRegla();

        // Act
        var accion = () => postulacion.RetirarVoluntariamente(_usuarioPostulanteId, _ahoraUtc.AddMinutes(30));

        // Assert
        accion.Should()
            .Throw<TransicionPostulacionInvalidaException>()
            .Where(ex => ex.EstadoHttp == 409 && ex.Codigo == "TRANSICION_INVALIDA");
        postulacion.Estado.Should().Be(EstadoPostulacion.NoElegible);
    }

    [Fact]
    public void RetirarVoluntariamente_DesdeNoElegiblePorDocumentacionNoSubsanada_LanzaTransicionInvalida409()
    {
        // Arrange
        var postulacion = CrearPostulacionNoElegiblePorDocumentacion();

        // Act
        var accion = () => postulacion.RetirarVoluntariamente(_usuarioPostulanteId, _ahoraUtc.AddDays(4));

        // Assert
        accion.Should()
            .Throw<TransicionPostulacionInvalidaException>()
            .Where(ex => ex.EstadoHttp == 409 && ex.Codigo == "TRANSICION_INVALIDA");
        postulacion.Estado.Should().Be(EstadoPostulacion.NoElegible);
    }

    [Fact]
    public void RetirarVoluntariamente_CuandoYaEstaRetirada_LanzaTransicionInvalida409()
    {
        // Arrange
        var postulacion = CrearPostulacionEnVerificacion();
        postulacion.RetirarVoluntariamente(_usuarioPostulanteId, _ahoraUtc.AddMinutes(20));

        // Act
        var accion = () => postulacion.RetirarVoluntariamente(_usuarioPostulanteId, _ahoraUtc.AddMinutes(25));

        // Assert
        accion.Should()
            .Throw<TransicionPostulacionInvalidaException>()
            .Where(ex => ex.EstadoHttp == 409 && ex.Codigo == "TRANSICION_INVALIDA");
        postulacion.Estado.Should().Be(EstadoPostulacion.Retirada);
        postulacion.HistorialEstados.Should().HaveCount(2);
        postulacion.HistorialEstados.Select(h => (h.EstadoAnterior, h.EstadoNuevo))
            .Should().Equal(
                (EstadoPostulacion.Recibida, EstadoPostulacion.EnVerificacion),
                (EstadoPostulacion.EnVerificacion, EstadoPostulacion.Retirada));
    }

    [Fact]
    public void AccesoRetiroPostulacionDenegadoException_CodigoYEstadoHttp_CumpleContrato403()
    {
        // Arrange & Act
        var excepcion = new AccesoRetiroPostulacionDenegadoException();

        // Assert
        excepcion.EstadoHttp.Should().Be(403);
        excepcion.Codigo.Should().Be("ACCESO_RETIRO_POSTULACION_DENEGADO");
    }

    private static Postulacion CrearPostulacionRecibida()
    {
        var (_, convocatoria, postulacion, _) = CrearEscenarioBase(promedio: 17.50m);
        _ = convocatoria;
        return postulacion;
    }

    private static Postulacion CrearPostulacionEnVerificacion()
        => CrearPostulacionEvaluada(promedio: 17.50m);

    private static Postulacion CrearPostulacionNoElegiblePorRegla()
        => CrearPostulacionEvaluada(promedio: 13.00m);

    private static Postulacion CrearPostulacionNoElegiblePorDocumentacion()
    {
        var postulacion = CrearPostulacionEvaluada(promedio: 17.50m);
        postulacion.RechazarDocumento(
            _reqId,
            "Documento ilegible",
            _ahoraUtc.AddDays(2),
            _coordinadorId,
            _ahoraUtc.AddHours(1));
        postulacion.VencerSubsanacion(_ahoraUtc.AddDays(3), UsuarioSistema.Id);
        return postulacion;
    }

    private static Postulacion CrearPostulacionEvaluada(decimal promedio)
    {
        var (postulante, convocatoria, postulacion, universidad) = CrearEscenarioBase(promedio);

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

    private static (
        Postulante Postulante,
        ConvocatoriaInformacion Convocatoria,
        Postulacion Postulacion,
        UniversidadAliadaCatalogo Universidad) CrearEscenarioBase(decimal promedio)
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

        var postulacion = Postulacion.CrearDesdeBorrador(
            borrador,
            convocatoria.DocumentosRequeridos,
            _usuarioPostulanteId,
            _ahoraUtc);

        var universidad = new UniversidadAliadaCatalogo(
            _universidadId,
            "Universidad Central",
            EstadoUniversidadAliada.Activa,
            true,
            [new CarreraCatalogo(_carreraId, "Ingeniería", true)]);

        return (postulante, convocatoria, postulacion, universidad);
    }
}
