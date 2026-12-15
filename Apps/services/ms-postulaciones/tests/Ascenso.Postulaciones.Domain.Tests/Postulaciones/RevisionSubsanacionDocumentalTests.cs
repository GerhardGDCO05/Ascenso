using Ascenso.Postulaciones.Domain.Borradores.Agregados;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using Ascenso.Postulaciones.Domain.Postulaciones.Agregados;
using Ascenso.Postulaciones.Domain.Postulaciones.Eventos;
using FluentAssertions;

namespace Ascenso.Postulaciones.Domain.Tests.Postulaciones;

public sealed class RevisionSubsanacionDocumentalTests
{
    private static readonly DateTimeOffset _fechaEnvio = new(2026, 12, 7, 18, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _fechaRevision = new(2026, 12, 8, 14, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _fechaLimite = new(2026, 12, 12, 3, 59, 59, TimeSpan.Zero);
    private static readonly Guid _postulanteUsuarioId = Guid.Parse("01900000-0000-7000-8000-000000000301");
    private static readonly Guid _coordinadorId = Guid.Parse("01900000-0000-7000-8000-000000000302");
    private static readonly Guid _sistemaId = Guid.Parse("01900000-0000-7000-8000-000000000399");
    private static readonly Guid _reqCedulaId = Guid.Parse("01900000-0000-7000-8000-000000000310");
    private static readonly Guid _reqNotasId = Guid.Parse("01900000-0000-7000-8000-000000000311");
    private static readonly Guid _reqOpcionalId = Guid.Parse("01900000-0000-7000-8000-000000000312");

    [Fact]
    public void RechazarDocumento_EnVerificacionConElegibilidadAprobada_CambiaARechazadoAsignaPlazoYEmiteEvento()
    {
        var postulacion = CrearPostulacionEnVerificacion(EstadoElegibilidadAutomatica.Aprobada);

        var documento = postulacion.RechazarDocumento(
            _reqCedulaId,
            "La imagen está borrosa y no se distingue el número de documento.",
            _fechaLimite,
            _coordinadorId,
            _fechaRevision);

        documento.Estado.Should().Be(EstadoDocumentoPostulacion.Rechazado);
        documento.Congelado.Should().BeFalse();
        documento.MotivoRechazo.Should().Be("La imagen está borrosa y no se distingue el número de documento.");
        documento.FechaLimiteCorreccion.Should().Be(_fechaLimite);
        documento.PuedeSubsanarseEn(_fechaLimite).Should().BeTrue();

        postulacion.EventosDominio.OfType<DocumentoPostulacionRechazadoEvento>()
            .Should().ContainSingle(e =>
                e.PostulacionId == postulacion.Id
                && e.DocumentoRequeridoId == _reqCedulaId
                && e.FechaLimiteCorreccion == _fechaLimite);
    }

    [Fact]
    public void RechazarDocumento_CuandoPostulacionEstaEnRecibida_LanzaPostulacionNoEnVerificacion()
    {
        var postulacion = CrearPostulacionRecibida();

        var accion = () => postulacion.RechazarDocumento(
            _reqCedulaId,
            "Documento ilegible.",
            _fechaLimite,
            _coordinadorId,
            _fechaRevision);

        accion.Should()
            .Throw<PostulacionNoEnVerificacionException>()
            .Where(ex => ex.Codigo == "POSTULACION_NO_EN_VERIFICACION" && ex.EstadoHttp == 409);
    }

    [Fact]
    public void RechazarDocumento_CuandoElegibilidadAutomaticaEstaPendiente_LanzaElegibilidadPreviaRequerida()
    {
        var postulacion = CrearPostulacionEnVerificacion(EstadoElegibilidadAutomatica.Pendiente);

        var accion = () => postulacion.RechazarDocumento(
            _reqCedulaId,
            "Documento ilegible.",
            _fechaLimite,
            _coordinadorId,
            _fechaRevision);

        accion.Should()
            .Throw<ElegibilidadPreviaRequeridaException>()
            .Where(ex => ex.Codigo == "ELEGIBILIDAD_PREVIA_REQUERIDA" && ex.EstadoHttp == 409);
    }

    [Fact]
    public void RechazarDocumento_SinMotivo_LanzaMotivoRechazoInvalido()
    {
        var postulacion = CrearPostulacionEnVerificacion(EstadoElegibilidadAutomatica.Aprobada);

        var accion = () => postulacion.RechazarDocumento(
            _reqCedulaId,
            "   ",
            _fechaLimite,
            _coordinadorId,
            _fechaRevision);

        accion.Should()
            .Throw<MotivoRechazoInvalidoException>()
            .Where(ex => ex.Codigo == "MOTIVO_RECHAZO_INVALIDO" && ex.EstadoHttp == 422);
    }

    [Fact]
    public void RechazarDocumento_ConFechaLimiteNoFutura_LanzaMotivoRechazoInvalido()
    {
        var postulacion = CrearPostulacionEnVerificacion(EstadoElegibilidadAutomatica.Aprobada);

        var accion = () => postulacion.RechazarDocumento(
            _reqCedulaId,
            "Documento incompleto.",
            _fechaRevision,
            _coordinadorId,
            _fechaRevision);

        accion.Should()
            .Throw<MotivoRechazoInvalidoException>()
            .Where(ex => ex.EstadoHttp == 422);
    }

    [Fact]
    public void SubsanarDocumento_EnSegundoExactoFechaLimite_CreaVersion2EnHistorialPasaACorregidoYEmiteEvento()
    {
        var postulacion = CrearPostulacionEnVerificacion(EstadoElegibilidadAutomatica.Aprobada);
        postulacion.RechazarDocumento(_reqCedulaId, "Ilegible.", _fechaLimite, _coordinadorId, _fechaRevision);

        var documento = postulacion.SubsanarDocumento(
            _reqCedulaId,
            "cedula_v2.pdf",
            "application/pdf",
            3072,
            "gs://bucket/postulaciones/cedula_v2.pdf",
            new string('b', 64),
            _postulanteUsuarioId,
            _fechaLimite);

        documento.Estado.Should().Be(EstadoDocumentoPostulacion.Corregido);
        documento.Congelado.Should().BeTrue();
        documento.VersionActual.Should().Be(2);
        documento.NombreArchivoOriginal.Should().Be("cedula_v2.pdf");
        documento.RutaAlmacenamiento.Should().Be("gs://bucket/postulaciones/cedula_v2.pdf");
        documento.Historial.Should().HaveCount(2);
        documento.Historial.Select(h => h.NumeroVersion).Should().Equal(1, 2);
        documento.Historial.First().RutaAlmacenamiento.Should().Contain(_reqCedulaId.ToString("N"));
        documento.Historial.Last().Estado.Should().Be(EstadoDocumentoPostulacion.Corregido);

        postulacion.EventosDominio.OfType<DocumentoPostulacionSubsanadoEvento>()
            .Should().ContainSingle(e =>
                e.DocumentoRequeridoId == _reqCedulaId
                && e.NuevaVersion == 2
                && e.HashSha256 == new string('b', 64));
    }

    [Fact]
    public void SubsanarDocumento_UnSegundoDespuesDeFechaLimite_LanzaPlazoSubsanacionVencido()
    {
        var postulacion = CrearPostulacionEnVerificacion(EstadoElegibilidadAutomatica.Aprobada);
        postulacion.RechazarDocumento(_reqCedulaId, "Ilegible.", _fechaLimite, _coordinadorId, _fechaRevision);

        var accion = () => postulacion.SubsanarDocumento(
            _reqCedulaId,
            "cedula_tardia.pdf",
            "application/pdf",
            2048,
            "gs://bucket/postulaciones/tardia.pdf",
            new string('c', 64),
            _postulanteUsuarioId,
            _fechaLimite.AddSeconds(1));

        accion.Should()
            .Throw<PlazoSubsanacionVencidoException>()
            .Where(ex => ex.Codigo == "PLAZO_SUBSANACION_VENCIDO" && ex.EstadoHttp == 409);
    }

    [Fact]
    public void SubsanarDocumento_CuandoDocumentoEstaCargado_LanzaDocumentoNoSubsanable()
    {
        var postulacion = CrearPostulacionEnVerificacion(EstadoElegibilidadAutomatica.Aprobada);

        var accion = () => postulacion.SubsanarDocumento(
            _reqCedulaId,
            "cedula_v2.pdf",
            "application/pdf",
            2048,
            "gs://bucket/postulaciones/v2.pdf",
            new string('c', 64),
            _postulanteUsuarioId,
            _fechaRevision.AddHours(1));

        accion.Should()
            .Throw<DocumentoNoSubsanableException>()
            .Where(ex => ex.Codigo == "DOCUMENTO_NO_SUBSANABLE" && ex.EstadoHttp == 409);
    }

    [Fact]
    public void VencerSubsanacion_ConDocumentoRechazadoVencido_PasaANoSubsanadoYPostulacionANoElegiblePorCausaDocumental()
    {
        var postulacion = CrearPostulacionEnVerificacion(EstadoElegibilidadAutomatica.Aprobada);
        postulacion.RechazarDocumento(_reqCedulaId, "Ilegible.", _fechaLimite, _coordinadorId, _fechaRevision);

        var vencio = postulacion.VencerSubsanacion(_fechaLimite.AddSeconds(1), _sistemaId);

        vencio.Should().BeTrue();
        postulacion.Estado.Should().Be(EstadoPostulacion.NoElegible);
        postulacion.CausaNoElegibilidad.Should().Be(CausaNoElegibilidad.DocumentacionNoSubsanada);

        var cedula = postulacion.Documentos.Single(d => d.DocumentoRequeridoId == _reqCedulaId);
        cedula.Estado.Should().Be(EstadoDocumentoPostulacion.NoSubsanado);
        cedula.Congelado.Should().BeTrue();

        var notas = postulacion.Documentos.Single(d => d.DocumentoRequeridoId == _reqNotasId);
        notas.Estado.Should().Be(EstadoDocumentoPostulacion.Cargado);
    }

    [Fact]
    public void VencerSubsanacion_CuandoPlazoSigueVigente_NoModificaPostulacionYRetornaFalse()
    {
        var postulacion = CrearPostulacionEnVerificacion(EstadoElegibilidadAutomatica.Aprobada);
        postulacion.RechazarDocumento(_reqCedulaId, "Ilegible.", _fechaLimite, _coordinadorId, _fechaRevision);

        var vencio = postulacion.VencerSubsanacion(_fechaLimite, _sistemaId);

        vencio.Should().BeFalse();
        postulacion.Estado.Should().Be(EstadoPostulacion.EnVerificacion);
        postulacion.CausaNoElegibilidad.Should().BeNull();
    }

    [Fact]
    public void ReabrirSubsanacionDocumental_SobreNoElegiblePorCausaDocumental_DevuelveAEnVerificacionYHabilitaSoloNoSubsanados()
    {
        var postulacion = CrearPostulacionEnVerificacion(EstadoElegibilidadAutomatica.Aprobada);
        postulacion.AprobarDocumento(_reqNotasId, _coordinadorId, [_reqCedulaId, _reqNotasId], _fechaRevision);
        postulacion.RechazarDocumento(_reqCedulaId, "Ilegible.", _fechaLimite, _coordinadorId, _fechaRevision);
        postulacion.VencerSubsanacion(_fechaLimite.AddHours(1), _sistemaId);

        var momentoReapertura = _fechaLimite.AddHours(2);
        var nuevaFecha = _fechaLimite.AddDays(3);

        var reabiertos = postulacion.ReabrirSubsanacionDocumental(
            "Falla documentada en el servicio de carga durante el último día.",
            nuevaFecha,
            _coordinadorId,
            momentoReapertura);

        reabiertos.Should().Equal(_reqCedulaId);
        postulacion.Estado.Should().Be(EstadoPostulacion.EnVerificacion);
        postulacion.CausaNoElegibilidad.Should().BeNull();
        postulacion.JustificacionUltimaReapertura.Should().Be("Falla documentada en el servicio de carga durante el último día.");

        var cedula = postulacion.Documentos.Single(d => d.DocumentoRequeridoId == _reqCedulaId);
        cedula.Estado.Should().Be(EstadoDocumentoPostulacion.NoSubsanado);
        cedula.Congelado.Should().BeFalse();
        cedula.FechaLimiteCorreccion.Should().Be(nuevaFecha);
        cedula.PuedeSubsanarseEn(momentoReapertura.AddHours(1)).Should().BeTrue();

        var notas = postulacion.Documentos.Single(d => d.DocumentoRequeridoId == _reqNotasId);
        notas.Estado.Should().Be(EstadoDocumentoPostulacion.Aprobado);
        notas.Congelado.Should().BeTrue();

        postulacion.EventosDominio.OfType<SubsanacionDocumentalReabiertaEvento>()
            .Should().ContainSingle(e =>
                e.PostulacionId == postulacion.Id
                && e.NuevaFechaLimiteCorreccion == nuevaFecha
                && e.DocumentosReabiertosIds.SequenceEqual(new[] { _reqCedulaId }));
    }

    [Fact]
    public void ReabrirSubsanacionDocumental_LuegoPermiteTransicionNoSubsanadoACorregido()
    {
        var postulacion = CrearPostulacionEnVerificacion(EstadoElegibilidadAutomatica.Aprobada);
        postulacion.RechazarDocumento(_reqCedulaId, "Ilegible.", _fechaLimite, _coordinadorId, _fechaRevision);
        postulacion.VencerSubsanacion(_fechaLimite.AddHours(1), _sistemaId);

        var nuevaFecha = _fechaLimite.AddDays(2);
        postulacion.ReabrirSubsanacionDocumental(
            "Se concede prórroga excepcional por caída de red.",
            nuevaFecha,
            _coordinadorId,
            _fechaLimite.AddHours(2));

        var corregido = postulacion.SubsanarDocumento(
            _reqCedulaId,
            "cedula_reabierta.pdf",
            "application/pdf",
            4096,
            "gs://bucket/postulaciones/reabierta.pdf",
            new string('d', 64),
            _postulanteUsuarioId,
            _fechaLimite.AddHours(5));

        corregido.Estado.Should().Be(EstadoDocumentoPostulacion.Corregido);
        corregido.Congelado.Should().BeTrue();
        corregido.VersionActual.Should().Be(2);
    }

    [Fact]
    public void ReabrirSubsanacionDocumental_SobreNoElegiblePorReglaElegibilidad_LanzaReaperturaInvalida409()
    {
        var postulacion = CrearPostulacionRecibida();
        postulacion.HabilitarVerificacionDocumental(
            EstadoElegibilidadAutomatica.Rechazada,
            _sistemaId,
            _fechaRevision);

        var accion = () => postulacion.ReabrirSubsanacionDocumental(
            "Intento de usar reapertura sobre causa de elegibilidad.",
            _fechaLimite.AddDays(2),
            _coordinadorId,
            _fechaRevision.AddHours(1));

        accion.Should()
            .Throw<ReaperturaSubsanacionInvalidaException>()
            .Where(ex => ex.Codigo == "REAPERTURA_SUBSANACION_INVALIDA" && ex.EstadoHttp == 409);
    }

    [Fact]
    public void ReabrirSubsanacionDocumental_ConJustificacionDe9Caracteres_LanzaReaperturaInvalida422()
    {
        var postulacion = CrearPostulacionNoElegibleDocumental();

        var accion = () => postulacion.ReabrirSubsanacionDocumental(
            "123456789",
            _fechaLimite.AddDays(2),
            _coordinadorId,
            _fechaLimite.AddHours(2));

        accion.Should()
            .Throw<ReaperturaSubsanacionInvalidaException>()
            .Where(ex => ex.EstadoHttp == 422);
    }

    [Fact]
    public void ReabrirSubsanacionDocumental_ConJustificacionExactaDe10Caracteres_PermiteReapertura()
    {
        var postulacion = CrearPostulacionNoElegibleDocumental();

        var reabiertos = postulacion.ReabrirSubsanacionDocumental(
            "1234567890",
            _fechaLimite.AddDays(2),
            _coordinadorId,
            _fechaLimite.AddHours(2));

        reabiertos.Should().ContainSingle();
        postulacion.Estado.Should().Be(EstadoPostulacion.EnVerificacion);
    }

    [Fact]
    public void AprobarDocumento_AlAprobarUltimoObligatorioConElegibilidadAprobada_TransicionaAutomaticamenteAEnEvaluacion()
    {
        var postulacion = CrearPostulacionEnVerificacion(EstadoElegibilidadAutomatica.Aprobada);

        postulacion.AprobarDocumento(_reqCedulaId, _coordinadorId, [_reqCedulaId, _reqNotasId], _fechaRevision);
        postulacion.Estado.Should().Be(EstadoPostulacion.EnVerificacion);

        postulacion.AprobarDocumento(_reqNotasId, _coordinadorId, [_reqCedulaId, _reqNotasId], _fechaRevision.AddMinutes(5));
        postulacion.Estado.Should().Be(EstadoPostulacion.EnEvaluacion);
    }

    [Fact]
    public void AprobarDocumento_AlAprobarUltimoObligatorioConElegibilidadAnuladaPorExcepcion_TransicionaAEnEvaluacion()
    {
        var postulacion = CrearPostulacionEnVerificacion(EstadoElegibilidadAutomatica.AnuladaPorExcepcion);

        postulacion.AprobarDocumento(_reqCedulaId, _coordinadorId, [_reqCedulaId, _reqNotasId], _fechaRevision);
        postulacion.AprobarDocumento(_reqNotasId, _coordinadorId, [_reqCedulaId, _reqNotasId], _fechaRevision.AddMinutes(5));

        postulacion.Estado.Should().Be(EstadoPostulacion.EnEvaluacion);
    }

    [Fact]
    public void AprobarDocumento_SobreDocumentoRechazadoSinSubsanar_LanzaDocumentoNoSubsanable()
    {
        var postulacion = CrearPostulacionEnVerificacion(EstadoElegibilidadAutomatica.Aprobada);
        postulacion.RechazarDocumento(_reqCedulaId, "Ilegible.", _fechaLimite, _coordinadorId, _fechaRevision);

        var accion = () => postulacion.AprobarDocumento(
            _reqCedulaId,
            _coordinadorId,
            [_reqCedulaId, _reqNotasId],
            _fechaRevision.AddMinutes(5));

        accion.Should().Throw<DocumentoNoSubsanableException>();
    }

    private static Postulacion CrearPostulacionRecibida()
    {
        var borrador = BorradorPostulacion.Crear(
            Guid.Parse("01900000-0000-7000-8000-000000000320"),
            Guid.Parse("01900000-0000-7000-8000-000000000321"),
            Guid.Parse("01900000-0000-7000-8000-000000000322"),
            Guid.Parse("01900000-0000-7000-8000-000000000323"),
            _postulanteUsuarioId,
            _fechaEnvio.AddHours(-2));

        foreach (var reqId in new[] { _reqCedulaId, _reqNotasId, _reqOpcionalId })
        {
            borrador.RegistrarOReemplazarDocumento(
                reqId,
                $"doc-{reqId:N}.pdf",
                "application/pdf",
                2048,
                $"gs://bucket/borradores/{reqId:N}.pdf",
                new string('a', 64),
                _postulanteUsuarioId,
                _fechaEnvio.AddHours(-1));
        }

        IReadOnlyList<DocumentoRequeridoConvocatoria> requisitos =
        [
            new DocumentoRequeridoConvocatoria(_reqCedulaId, "CEDULA", "Cédula", null, true, ["application/pdf"], 5),
            new DocumentoRequeridoConvocatoria(_reqNotasId, "NOTAS", "Notas", null, true, ["application/pdf"], 5),
            new DocumentoRequeridoConvocatoria(_reqOpcionalId, "CARTA", "Carta", null, false, ["application/pdf"], 5)
        ];

        return Postulacion.CrearDesdeBorrador(borrador, requisitos, _postulanteUsuarioId, _fechaEnvio);
    }

    private static Postulacion CrearPostulacionEnVerificacion(EstadoElegibilidadAutomatica elegibilidad)
    {
        var postulacion = CrearPostulacionRecibida();
        postulacion.HabilitarVerificacionDocumental(elegibilidad, _sistemaId, _fechaEnvio.AddMinutes(1));
        return postulacion;
    }

    private static Postulacion CrearPostulacionNoElegibleDocumental()
    {
        var postulacion = CrearPostulacionEnVerificacion(EstadoElegibilidadAutomatica.Aprobada);
        postulacion.RechazarDocumento(_reqCedulaId, "Ilegible.", _fechaLimite, _coordinadorId, _fechaRevision);
        postulacion.VencerSubsanacion(_fechaLimite.AddHours(1), _sistemaId);
        return postulacion;
    }
}
