using Ascenso.Postulaciones.Domain.Borradores.Agregados;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using Ascenso.Postulaciones.Domain.Postulaciones.Agregados;
using Ascenso.Postulaciones.Domain.Postulaciones.Eventos;
using FluentAssertions;

namespace Ascenso.Postulaciones.Domain.Tests.Postulaciones;

// RF-15 (Tabla 3.1): Transición terminal EN_EVALUACION → OTORGADA, idempotencia y evento puro en Postulacion.
public sealed class OtorgamientoPostulacionTests
{
    private static readonly DateTimeOffset _fechaBaseUtc = new(2026, 12, 20, 14, 0, 0, TimeSpan.Zero);
    private static readonly Guid _usuarioPostulanteId = Guid.Parse("01900000-0000-7000-8000-000000002001");
    private static readonly Guid _coordinadorId = Guid.Parse("01900000-0000-7000-8000-000000002002");
    private static readonly Guid _actorServicioId = Guid.Parse("01900000-0000-7000-8000-000000002003");
    private static readonly Guid _correlacionId = Guid.Parse("01900000-0000-7000-8000-000000002099");
    private static readonly Guid _programaId = Guid.Parse("01900000-0000-7000-8000-000000002040");
    private static readonly Guid _periodoId = Guid.Parse("01900000-0000-7000-8000-000000002030");
    private static readonly Guid _reqId = Guid.Parse("01900000-0000-7000-8000-000000002050");

    // RF-15 (Tabla 3.1): Desde EN_EVALUACION transiciona a OTORGADA, persiste historial con clave/correlación y emite evento.
    [Fact]
    public void Otorgar_DesdeEnEvaluacionConClaveValida_TransicionaAOtorgadaRegistraHistorialYEvento()
    {
        // Arrange
        var postulacion = CrearPostulacionEnEstado(EstadoPostulacion.EnEvaluacion);
        var versionInicial = postulacion.Version;
        var fechaOtorgamiento = _fechaBaseUtc.AddHours(2);
        const string clave = "otorgar-oferta-001";

        // Act
        var transiciono = postulacion.Otorgar(_actorServicioId, _correlacionId, $"  {clave}  ", fechaOtorgamiento);

        // Assert
        transiciono.Should().BeTrue();
        postulacion.Estado.Should().Be(EstadoPostulacion.Otorgada);
        postulacion.Version.Should().Be(versionInicial + 1);
        postulacion.HistorialEstados.Should().ContainSingle(h =>
            h.EstadoAnterior == EstadoPostulacion.EnEvaluacion
            && h.EstadoNuevo == EstadoPostulacion.Otorgada
            && h.Motivo == "Otorgamiento confirmado por MS-BEC [Idempotency-Key: otorgar-oferta-001]"
            && h.UsuarioAutorId == _actorServicioId
            && h.CorrelacionId == _correlacionId
            && h.FechaCambio == fechaOtorgamiento);

        postulacion.EventosDominio.OfType<PostulacionOtorgadaEvento>()
            .Should().ContainSingle(e =>
                e.EventId != Guid.Empty
                && e.PostulacionId == postulacion.Id
                && e.CodigoPostulacion == postulacion.CodigoPostulacion
                && e.PostulanteId == postulacion.PostulanteId
                && e.ConvocatoriaId == postulacion.ConvocatoriaId
                && e.ProgramaBecaId == postulacion.ProgramaBecaId
                && e.PeriodoAcademicoId == postulacion.PeriodoAcademicoId
                && e.UsuarioActorId == _actorServicioId
                && e.CorrelacionId == _correlacionId
                && e.ClaveIdempotencia == clave
                && e.VersionAgregado == postulacion.Version
                && e.FechaOtorgamiento == fechaOtorgamiento);
    }

    // RF-15: Una clave en el límite exacto de 128 caracteres es aceptada y registrada íntegra.
    [Fact]
    public void Otorgar_ConClaveEnLimiteDe128Caracteres_TransicionaAOtorgada()
    {
        // Arrange
        var postulacion = CrearPostulacionEnEstado(EstadoPostulacion.EnEvaluacion);
        var claveLimite = new string('k', Postulacion.LongitudMaximaClaveIdempotencia);
        var fechaOtorgamiento = _fechaBaseUtc.AddHours(1);

        // Act
        var transiciono = postulacion.Otorgar(UsuarioSistema.Id, postulacion.Id, claveLimite, fechaOtorgamiento);

        // Assert
        transiciono.Should().BeTrue();
        postulacion.Estado.Should().Be(EstadoPostulacion.Otorgada);
        postulacion.HistorialEstados.Should().ContainSingle(h =>
            h.Motivo == $"Otorgamiento confirmado por MS-BEC [Idempotency-Key: {claveLimite}]");
    }

    // RF-15: Reintento con exactamente la misma Idempotency-Key retorna false sin mutar versión, historial ni eventos.
    [Fact]
    public void Otorgar_ReintentoConMismaClaveIdempotencia_RetornaFalseSinMutarVersionHistorialNiEventos()
    {
        // Arrange
        var postulacion = CrearPostulacionEnEstado(EstadoPostulacion.EnEvaluacion);
        const string clave = "otorgar-oferta-002";
        postulacion.Otorgar(_actorServicioId, _correlacionId, clave, _fechaBaseUtc.AddHours(1));
        var versionTrasOtorgar = postulacion.Version;
        var totalHistorial = postulacion.HistorialEstados.Count;
        var totalEventos = postulacion.EventosDominio.OfType<PostulacionOtorgadaEvento>().Count();

        // Act
        var transiciono = postulacion.Otorgar(_actorServicioId, Guid.CreateVersion7(), $" {clave} ", _fechaBaseUtc.AddHours(2));

        // Assert
        transiciono.Should().BeFalse();
        postulacion.Estado.Should().Be(EstadoPostulacion.Otorgada);
        postulacion.Version.Should().Be(versionTrasOtorgar);
        postulacion.HistorialEstados.Should().HaveCount(totalHistorial);
        postulacion.EventosDominio.OfType<PostulacionOtorgadaEvento>().Should().HaveCount(totalEventos);
    }

    // RF-15: Si ya fue otorgada con otra clave (o prefijo/extensión), lanza 409 POSTULACION_YA_OTORGADA.
    [Theory]
    [InlineData("otorgar-oferta-002")]
    [InlineData("otorgar-oferta-0010")]
    [InlineData("otorgar-oferta-00")]
    public void Otorgar_CuandoYaEstaOtorgadaConClaveDistinta_LanzaPostulacionYaOtorgada409(string claveDistinta)
    {
        // Arrange
        var postulacion = CrearPostulacionEnEstado(EstadoPostulacion.EnEvaluacion);
        postulacion.Otorgar(_actorServicioId, _correlacionId, "otorgar-oferta-001", _fechaBaseUtc.AddHours(1));
        var versionTrasOtorgar = postulacion.Version;

        // Act
        var accion = () => postulacion.Otorgar(_actorServicioId, _correlacionId, claveDistinta, _fechaBaseUtc.AddHours(2));

        // Assert
        accion.Should()
            .Throw<PostulacionYaOtorgadaException>()
            .Where(ex => ex.EstadoHttp == 409 && ex.Codigo == PostulacionYaOtorgadaException.CodigoError);
        postulacion.Version.Should().Be(versionTrasOtorgar);
        postulacion.HistorialEstados.Should().HaveCount(3);
    }

    // RF-15 (Tabla 3.1): Estados distintos de EN_EVALUACION y OTORGADA rechazan con 409 TRANSICION_INVALIDA.
    [Theory]
    [InlineData(EstadoPostulacion.Recibida)]
    [InlineData(EstadoPostulacion.EnVerificacion)]
    [InlineData(EstadoPostulacion.NoElegible)]
    [InlineData(EstadoPostulacion.Retirada)]
    public void Otorgar_DesdeEstadoDistintoDeEnEvaluacionYOtorgada_LanzaTransicionInvalida409(EstadoPostulacion estadoInicial)
    {
        // Arrange
        var postulacion = CrearPostulacionEnEstado(estadoInicial);

        // Act
        var accion = () => postulacion.Otorgar(_actorServicioId, _correlacionId, "otorgar-oferta-003", _fechaBaseUtc.AddHours(1));

        // Assert
        accion.Should()
            .Throw<TransicionPostulacionInvalidaException>()
            .Where(ex => ex.EstadoHttp == 409 && ex.Codigo == TransicionPostulacionInvalidaException.CodigoError);
        postulacion.Estado.Should().Be(estadoInicial);
    }

    // RF-15: Argumentos inválidos de dominio (clave vacía/excesiva, actor vacío, correlación vacía o fecha por defecto) son rechazados.
    [Fact]
    public void Otorgar_ConArgumentosInvalidos_LanzaArgumentExceptionSinMutarEstado()
    {
        // Arrange
        var postulacion = CrearPostulacionEnEstado(EstadoPostulacion.EnEvaluacion);
        var fecha = _fechaBaseUtc.AddHours(1);
        var claveExcesiva = new string('x', Postulacion.LongitudMaximaClaveIdempotencia + 1);

        // Act & Assert
        var sinActor = () => postulacion.Otorgar(Guid.Empty, _correlacionId, "clave-1", fecha);
        var sinCorrelacion = () => postulacion.Otorgar(_actorServicioId, Guid.Empty, "clave-1", fecha);
        var sinFecha = () => postulacion.Otorgar(_actorServicioId, _correlacionId, "clave-1", default);
        var claveVacia = () => postulacion.Otorgar(_actorServicioId, _correlacionId, "   ", fecha);
        var claveLarga = () => postulacion.Otorgar(_actorServicioId, _correlacionId, claveExcesiva, fecha);

        sinActor.Should().Throw<ArgumentException>();
        sinCorrelacion.Should().Throw<ArgumentException>();
        sinFecha.Should().Throw<ArgumentException>();
        claveVacia.Should().Throw<ArgumentException>();
        claveLarga.Should().Throw<ArgumentException>();
        postulacion.Estado.Should().Be(EstadoPostulacion.EnEvaluacion);
        postulacion.HistorialEstados.Should().ContainSingle(h => h.EstadoNuevo == EstadoPostulacion.EnEvaluacion);
    }

    private static Postulacion CrearPostulacionEnEstado(EstadoPostulacion estado)
    {
        var borrador = BorradorPostulacion.Crear(
            UuidV7.Nuevo(_fechaBaseUtc),
            UuidV7.Nuevo(_fechaBaseUtc),
            _programaId,
            _periodoId,
            _usuarioPostulanteId,
            _fechaBaseUtc.AddHours(-2));

        borrador.RegistrarOReemplazarDocumento(
            _reqId,
            "cedula.pdf",
            "application/pdf",
            1024,
            "gs://ascenso/borradores/cedula.pdf",
            new string('a', 64),
            _usuarioPostulanteId,
            _fechaBaseUtc.AddHours(-1));

        IReadOnlyCollection<DocumentoRequeridoConvocatoria> requisitos =
        [
            new DocumentoRequeridoConvocatoria(_reqId, "CEDULA", "Cédula", null, true, ["application/pdf"], 5)
        ];

        var postulacion = Postulacion.CrearDesdeBorrador(borrador, requisitos, _usuarioPostulanteId, _fechaBaseUtc);

        switch (estado)
        {
            case EstadoPostulacion.Recibida:
                return postulacion;

            case EstadoPostulacion.EnVerificacion:
                postulacion.HabilitarVerificacionDocumental(
                    EstadoElegibilidadAutomatica.Aprobada,
                    UsuarioSistema.Id,
                    _fechaBaseUtc.AddMinutes(1));
                return postulacion;

            case EstadoPostulacion.EnEvaluacion:
                postulacion.HabilitarVerificacionDocumental(
                    EstadoElegibilidadAutomatica.Aprobada,
                    UsuarioSistema.Id,
                    _fechaBaseUtc.AddMinutes(1));
                postulacion.AprobarDocumento(_reqId, _coordinadorId, [_reqId], _fechaBaseUtc.AddMinutes(2));
                return postulacion;

            case EstadoPostulacion.NoElegible:
                postulacion.HabilitarVerificacionDocumental(
                    EstadoElegibilidadAutomatica.Rechazada,
                    UsuarioSistema.Id,
                    _fechaBaseUtc.AddMinutes(1));
                return postulacion;

            case EstadoPostulacion.Retirada:
                postulacion.RetirarVoluntariamente(_usuarioPostulanteId, _fechaBaseUtc.AddMinutes(1));
                return postulacion;

            default:
                throw new ArgumentOutOfRangeException(nameof(estado), estado, "Estado no soportado.");
        }
    }
}
