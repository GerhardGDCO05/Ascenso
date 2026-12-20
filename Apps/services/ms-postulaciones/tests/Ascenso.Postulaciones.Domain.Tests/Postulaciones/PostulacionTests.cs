using Ascenso.Postulaciones.Domain.Borradores.Agregados;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using Ascenso.Postulaciones.Domain.Postulaciones.Agregados;
using Ascenso.Postulaciones.Domain.Postulaciones.Eventos;
using FluentAssertions;

namespace Ascenso.Postulaciones.Domain.Tests.Postulaciones;

public sealed class PostulacionTests
{
    private static readonly DateTimeOffset _fechaCreacionBorrador = new(2026, 12, 5, 14, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _fechaEnvio = new(2026, 12, 7, 18, 30, 0, TimeSpan.Zero);
    private static readonly Guid _usuarioId = Guid.Parse("01900000-0000-7000-8000-000000000001");
    private static readonly Guid _postulanteId = Guid.Parse("01900000-0000-7000-8000-000000000002");
    private static readonly Guid _convocatoriaId = Guid.Parse("01900000-0000-7000-8000-000000000003");
    private static readonly Guid _programaId = Guid.Parse("01900000-0000-7000-8000-000000000004");
    private static readonly Guid _periodoId = Guid.Parse("01900000-0000-7000-8000-000000000005");
    private static readonly Guid _reqCedulaId = Guid.Parse("01900000-0000-7000-8000-000000000010");
    private static readonly Guid _reqNotasId = Guid.Parse("01900000-0000-7000-8000-000000000011");
    private static readonly Guid _reqCartaOpcionalId = Guid.Parse("01900000-0000-7000-8000-000000000012");

    [Fact]
    public void CrearDesdeBorrador_ConTodosLosObligatoriosCargados_CreaPostulacionRecibidaConCodigoYFechaExacta()
    {
        var borrador = CrearBorradorConDocumentos(_reqCedulaId, _reqNotasId);
        var requisitos = CrearRequisitos();

        var postulacion = Postulacion.CrearDesdeBorrador(borrador, requisitos, _usuarioId, _fechaEnvio);

        postulacion.Id.Should().NotBeEmpty();
        postulacion.CodigoPostulacion.Should().MatchRegex("^POST-2026-[0-9A-F]{8}$");
        postulacion.BorradorPostulacionId.Should().Be(borrador.Id);
        postulacion.PostulanteId.Should().Be(_postulanteId);
        postulacion.ConvocatoriaId.Should().Be(_convocatoriaId);
        postulacion.ProgramaBecaId.Should().Be(_programaId);
        postulacion.PeriodoAcademicoId.Should().Be(_periodoId);
        postulacion.Estado.Should().Be(EstadoPostulacion.Recibida);
        postulacion.FechaEnvio.Should().Be(new DateTimeOffset(2026, 12, 7, 18, 30, 0, TimeSpan.Zero));
    }

    [Fact]
    public void CrearDesdeBorrador_ConDocumentosCargados_CongelaTodosLosDocumentosEnSoloLectura()
    {
        var borrador = CrearBorradorConDocumentos(_reqCedulaId, _reqNotasId);
        var requisitos = CrearRequisitos();

        var postulacion = Postulacion.CrearDesdeBorrador(borrador, requisitos, _usuarioId, _fechaEnvio);

        postulacion.Documentos.Should().HaveCount(2);
        postulacion.Documentos.Should().OnlyContain(d =>
            d.PostulacionId == postulacion.Id
            && d.Congelado
            && d.Estado == EstadoDocumentoPostulacion.Cargado
            && d.VersionActual == 1
            && d.Historial.Count == 1);

        var cedula = postulacion.Documentos.Single(d => d.DocumentoRequeridoId == _reqCedulaId);
        cedula.NombreArchivoOriginal.Should().Be($"doc-{_reqCedulaId:N}.pdf");
        cedula.TipoMime.Should().Be("application/pdf");
        cedula.TamanioBytes.Should().Be(2048);
        cedula.RutaAlmacenamiento.Should().Be($"gs://bucket/borradores/{_reqCedulaId:N}.pdf");
        cedula.HashSha256.Should().Be(new string('a', 64));
    }

    [Fact]
    public void CrearDesdeBorrador_ConOpcionalOmitido_PermiteEnvioYCongelaSoloLosCargados()
    {
        var borrador = CrearBorradorConDocumentos(_reqCedulaId, _reqNotasId);
        var requisitos = CrearRequisitos();

        var postulacion = Postulacion.CrearDesdeBorrador(borrador, requisitos, _usuarioId, _fechaEnvio);

        postulacion.Documentos.Select(d => d.DocumentoRequeridoId)
            .Should().BeEquivalentTo([_reqCedulaId, _reqNotasId]);
    }

    [Fact]
    public void CrearDesdeBorrador_ConOpcionalCargado_IncluyeYCongelaTambienElOpcional()
    {
        var borrador = CrearBorradorConDocumentos(_reqCedulaId, _reqNotasId, _reqCartaOpcionalId);
        var requisitos = CrearRequisitos();

        var postulacion = Postulacion.CrearDesdeBorrador(borrador, requisitos, _usuarioId, _fechaEnvio);

        postulacion.Documentos.Select(d => d.DocumentoRequeridoId)
            .Should().BeEquivalentTo([_reqCedulaId, _reqNotasId, _reqCartaOpcionalId]);
        postulacion.Documentos.Should().OnlyContain(d => d.Congelado);
    }

    [Fact]
    public void CrearDesdeBorrador_ConObligatorioFaltante_LanzaDocumentosObligatoriosIncompletosConNombreExacto()
    {
        var borrador = CrearBorradorConDocumentos(_reqCedulaId);
        var requisitos = CrearRequisitos();

        var accion = () => Postulacion.CrearDesdeBorrador(borrador, requisitos, _usuarioId, _fechaEnvio);

        var excepcion = accion.Should()
            .Throw<DocumentosObligatoriosIncompletosException>()
            .Which;
        excepcion.Codigo.Should().Be("DOCUMENTOS_OBLIGATORIOS_INCOMPLETOS");
        excepcion.EstadoHttp.Should().Be(422);
        excepcion.DocumentosFaltantes.Should().Equal("Certificado de Notas");
        excepcion.Message.Should().Contain("Certificado de Notas");
    }

    [Fact]
    public void CrearDesdeBorrador_ConVariosObligatoriosFaltantes_ListaTodosOrdenadosSinIncluirOpcionales()
    {
        var borrador = CrearBorradorConDocumentos();
        var requisitos = CrearRequisitos();

        var accion = () => Postulacion.CrearDesdeBorrador(borrador, requisitos, _usuarioId, _fechaEnvio);

        var excepcion = accion.Should()
            .Throw<DocumentosObligatoriosIncompletosException>()
            .Which;
        excepcion.DocumentosFaltantes.Should().Equal("Certificado de Notas", "Cédula de Identidad");
    }

    [Fact]
    public void CrearDesdeBorrador_CuandoBorradorYaFueEnviado_LanzaBorradorNoEditableException()
    {
        var borrador = CrearBorradorConDocumentos(_reqCedulaId, _reqNotasId);
        borrador.MarcarComoEnviado(_usuarioId, _fechaEnvio.AddMinutes(-5));

        var accion = () => Postulacion.CrearDesdeBorrador(borrador, CrearRequisitos(), _usuarioId, _fechaEnvio);

        accion.Should()
            .Throw<BorradorNoEditableException>()
            .Where(ex => ex.Codigo == "BORRADOR_NO_EDITABLE" && ex.EstadoHttp == 409);
    }

    [Fact]
    public void CrearDesdeBorrador_ConUsuarioVacio_LanzaArgumentException()
    {
        var borrador = CrearBorradorConDocumentos(_reqCedulaId, _reqNotasId);

        var accion = () => Postulacion.CrearDesdeBorrador(borrador, CrearRequisitos(), Guid.Empty, _fechaEnvio);

        accion.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void CrearDesdeBorrador_Exitoso_RegistraEventoPostulacionRecibidaConDatosExactos()
    {
        var borrador = CrearBorradorConDocumentos(_reqCedulaId, _reqNotasId);

        var postulacion = Postulacion.CrearDesdeBorrador(borrador, CrearRequisitos(), _usuarioId, _fechaEnvio);

        var evento = postulacion.EventosDominio.Should().ContainSingle()
            .Which.Should().BeOfType<PostulacionRecibidaEvento>().Subject;
        evento.PostulacionId.Should().Be(postulacion.Id);
        evento.CodigoPostulacion.Should().Be(postulacion.CodigoPostulacion);
        evento.PostulanteId.Should().Be(_postulanteId);
        evento.ConvocatoriaId.Should().Be(_convocatoriaId);
        evento.ProgramaBecaId.Should().Be(_programaId);
        evento.PeriodoAcademicoId.Should().Be(_periodoId);
        evento.FechaEnvio.Should().Be(new DateTimeOffset(2026, 12, 7, 18, 30, 0, TimeSpan.Zero));
    }

    [Fact]
    public void CrearDesdeBorrador_EnBordeDeAnioUtcMenos4_GeneraCodigoConAnioLocalUtcMenos4()
    {
        var borrador = CrearBorradorConDocumentos(_reqCedulaId, _reqNotasId);
        var fechaBordeUtc = new DateTimeOffset(2027, 1, 1, 2, 0, 0, TimeSpan.Zero);

        var postulacion = Postulacion.CrearDesdeBorrador(borrador, CrearRequisitos(), _usuarioId, fechaBordeUtc);

        postulacion.CodigoPostulacion.Should().StartWith("POST-2026-");
    }

    [Fact]
    public void ObtenerDocumentosObligatoriosFaltantes_ConUnObligatorioYOpcionalFaltante_DevuelveSoloObligatorio()
    {
        var borrador = CrearBorradorConDocumentos(_reqNotasId);

        var faltantes = Postulacion.ObtenerDocumentosObligatoriosFaltantes(borrador, CrearRequisitos());

        faltantes.Should().ContainSingle();
        faltantes[0].Id.Should().Be(_reqCedulaId);
        faltantes[0].Nombre.Should().Be("Cédula de Identidad");
    }

    [Fact]
    public void CodigoEnum_EstadoPostulacionYEstadoDocumento_TraducenCodigosExactosDelPrdYDdd()
    {
        EstadoPostulacion.Recibida.ACodigo().Should().Be("RECIBIDA");
        EstadoPostulacion.EnVerificacion.ACodigo().Should().Be("EN_VERIFICACION");
        EstadoPostulacion.EnEvaluacion.ACodigo().Should().Be("EN_EVALUACION");
        EstadoPostulacion.NoElegible.ACodigo().Should().Be("NO_ELEGIBLE");
        EstadoPostulacion.Otorgada.ACodigo().Should().Be("OTORGADA");
        EstadoPostulacion.Rechazada.ACodigo().Should().Be("RECHAZADA");
        EstadoPostulacion.Retirada.ACodigo().Should().Be("RETIRADA");

        EstadoDocumentoPostulacion.Cargado.ACodigo().Should().Be("CARGADO");
        EstadoDocumentoPostulacion.EnRevision.ACodigo().Should().Be("EN_REVISION");
        EstadoDocumentoPostulacion.Aprobado.ACodigo().Should().Be("APROBADO");
        EstadoDocumentoPostulacion.Rechazado.ACodigo().Should().Be("RECHAZADO");
        EstadoDocumentoPostulacion.Corregido.ACodigo().Should().Be("CORREGIDO");
        EstadoDocumentoPostulacion.NoSubsanado.ACodigo().Should().Be("NO_SUBSANADO");

        CausaNoElegibilidad.ReglaElegibilidad.ACodigo().Should().Be("REGLA_ELEGIBILIDAD");
        CausaNoElegibilidad.DocumentacionNoSubsanada.ACodigo().Should().Be("DOCUMENTACION_NO_SUBSANADA");
    }

    private static BorradorPostulacion CrearBorradorConDocumentos(params Guid[] requisitosCargados)
    {
        var borrador = BorradorPostulacion.Crear(
            _postulanteId,
            _convocatoriaId,
            _programaId,
            _periodoId,
            _usuarioId,
            _fechaCreacionBorrador);

        foreach (var reqId in requisitosCargados)
        {
            borrador.RegistrarOReemplazarDocumento(
                reqId,
                $"doc-{reqId:N}.pdf",
                "application/pdf",
                2048,
                $"gs://bucket/borradores/{reqId:N}.pdf",
                new string('a', 64),
                _usuarioId,
                _fechaCreacionBorrador.AddMinutes(10));
        }

        return borrador;
    }

    private static IReadOnlyList<DocumentoRequeridoConvocatoria> CrearRequisitos() =>
    [
        new DocumentoRequeridoConvocatoria(
            _reqNotasId,
            "NOTAS",
            "Certificado de Notas",
            "Último semestre",
            true,
            ["application/pdf"],
            5),
        new DocumentoRequeridoConvocatoria(
            _reqCedulaId,
            "CEDULA",
            "Cédula de Identidad",
            "Anverso y reverso",
            true,
            ["application/pdf"],
            5),
        new DocumentoRequeridoConvocatoria(
            _reqCartaOpcionalId,
            "CARTA",
            "Carta de Recomendación",
            "Opcional",
            false,
            ["application/pdf"],
            5)
    ];
}
