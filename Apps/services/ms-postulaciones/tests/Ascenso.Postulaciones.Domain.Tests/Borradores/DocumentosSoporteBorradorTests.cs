using Ascenso.Postulaciones.Domain.Borradores.Agregados;
using Ascenso.Postulaciones.Domain.Borradores.Servicios;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using FluentAssertions;

namespace Ascenso.Postulaciones.Domain.Tests.Borradores;

public sealed class DocumentosSoporteBorradorTests
{
    private static readonly DateTimeOffset _fechaCreacion = new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _fechaCarga = new(2026, 12, 5, 13, 0, 0, TimeSpan.Zero);
    private static readonly byte[] _encabezadoPdf = [0x25, 0x50, 0x44, 0x46, 0x2D, 0x31, 0x2E, 0x37];
    private static readonly byte[] _encabezadoJpeg = [0xFF, 0xD8, 0xFF, 0xE0];
    private static readonly byte[] _encabezadoPng = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    [Theory]
    [InlineData(1L)]
    [InlineData(5L * 1024L * 1024L)]
    public void ValidadorArchivoSoporte_ConTamanioEnBordesValidos_RetornaMimeNormalizado(long tamanioBytes)
    {
        var requisito = CrearRequisito(tamanioMaximoMb: 5, "application/pdf");

        var mime = ValidadorArchivoSoporte.Validar(
            requisito,
            "notas.pdf",
            "APPLICATION/PDF",
            tamanioBytes,
            _encabezadoPdf);

        mime.Should().Be("application/pdf");
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(5L * 1024L * 1024L + 1L)]
    public void ValidadorArchivoSoporte_ConTamanioFueraDeRango_LanzaDocumentoSoporteInvalidoException(long tamanioBytes)
    {
        var requisito = CrearRequisito(tamanioMaximoMb: 5, "application/pdf");

        var accion = () => ValidadorArchivoSoporte.Validar(
            requisito,
            "notas.pdf",
            "application/pdf",
            tamanioBytes,
            _encabezadoPdf);

        accion.Should()
            .Throw<DocumentoSoporteInvalidoException>()
            .Where(ex => ex.Codigo == DocumentoSoporteInvalidoException.CodigoError && ex.EstadoHttp == 422);
    }

    [Fact]
    public void ValidadorArchivoSoporte_ConMimeNoPermitido_LanzaDocumentoSoporteInvalidoException()
    {
        var requisito = CrearRequisito(tamanioMaximoMb: 5, "application/pdf");

        var accion = () => ValidadorArchivoSoporte.Validar(
            requisito,
            "foto.png",
            "image/png",
            1024,
            _encabezadoPng);

        accion.Should()
            .Throw<DocumentoSoporteInvalidoException>()
            .Where(ex => ex.Codigo == DocumentoSoporteInvalidoException.CodigoError && ex.EstadoHttp == 422);
    }

    [Fact]
    public void ValidadorArchivoSoporte_ConPdfCorrupto_LanzaDocumentoSoporteInvalidoException()
    {
        var requisito = CrearRequisito(tamanioMaximoMb: 5, "application/pdf");
        byte[] contenidoCorrupto = [0x00, 0x01, 0x02, 0x03, 0x04];

        var accion = () => ValidadorArchivoSoporte.Validar(
            requisito,
            "falso.pdf",
            "application/pdf",
            1024,
            contenidoCorrupto);

        accion.Should()
            .Throw<DocumentoSoporteInvalidoException>()
            .Where(ex => ex.Codigo == DocumentoSoporteInvalidoException.CodigoError && ex.EstadoHttp == 422);
    }

    [Fact]
    public void ValidadorArchivoSoporte_ConJpegYCabeceraValida_AceptaImageJpgNormalizado()
    {
        var requisito = CrearRequisito(tamanioMaximoMb: 2, "image/jpeg");

        var mime = ValidadorArchivoSoporte.Validar(
            requisito,
            "cedula.jpg",
            "image/jpg",
            2048,
            _encabezadoJpeg);

        mime.Should().Be("image/jpeg");
    }

    [Fact]
    public void ValidadorArchivoSoporte_ConPngCorrupto_LanzaDocumentoSoporteInvalidoException()
    {
        var requisito = CrearRequisito(tamanioMaximoMb: 5, "image/png");

        var accion = () => ValidadorArchivoSoporte.Validar(
            requisito,
            "corrupto.png",
            "image/png",
            2048,
            _encabezadoJpeg);

        accion.Should()
            .Throw<DocumentoSoporteInvalidoException>()
            .Where(ex => ex.Codigo == DocumentoSoporteInvalidoException.CodigoError && ex.EstadoHttp == 422);
    }

    [Fact]
    public void RegistrarOReemplazarDocumento_CuandoNoExistePrevio_AgregaSinRutaAnterior()
    {
        var usuarioId = Guid.NewGuid();
        var requisitoId = Guid.NewGuid();
        var borrador = CrearBorrador(usuarioId);

        var (doc, rutaAnterior) = borrador.RegistrarOReemplazarDocumento(
            requisitoId,
            "notas.pdf",
            "application/pdf",
            1024,
            "borradores/1/notas.pdf",
            new string('a', 64),
            usuarioId,
            _fechaCarga);

        rutaAnterior.Should().BeNull();
        doc.DocumentoRequeridoId.Should().Be(requisitoId);
        borrador.Documentos.Should().ContainSingle();
        borrador.Version.Should().Be(2);
    }

    [Fact]
    public void RegistrarOReemplazarDocumento_CuandoYaExisteParaMismoRequisito_SustituyeSinDuplicarYRetornaRutaAnterior()
    {
        var usuarioId = Guid.NewGuid();
        var requisitoId = Guid.NewGuid();
        var borrador = CrearBorrador(usuarioId);

        var (primero, _) = borrador.RegistrarOReemplazarDocumento(
            requisitoId,
            "notas_v1.pdf",
            "application/pdf",
            1024,
            "borradores/1/v1.pdf",
            new string('a', 64),
            usuarioId,
            _fechaCarga);

        var (segundo, rutaAnterior) = borrador.RegistrarOReemplazarDocumento(
            requisitoId,
            "notas_v2.pdf",
            "application/pdf",
            2048,
            "borradores/1/v2.pdf",
            new string('b', 64),
            usuarioId,
            _fechaCarga.AddMinutes(5));

        rutaAnterior.Should().Be("borradores/1/v1.pdf");
        segundo.Id.Should().Be(primero.Id);
        segundo.NombreArchivoOriginal.Should().Be("notas_v2.pdf");
        segundo.RutaAlmacenamiento.Should().Be("borradores/1/v2.pdf");
        borrador.Documentos.Should().ContainSingle();
    }

    [Fact]
    public void EliminarDocumento_CuandoExisteEnBorradorEnProgreso_RemueveYRetornaRuta()
    {
        var usuarioId = Guid.NewGuid();
        var requisitoId = Guid.NewGuid();
        var borrador = CrearBorrador(usuarioId);
        borrador.RegistrarOReemplazarDocumento(
            requisitoId,
            "notas.pdf",
            "application/pdf",
            1024,
            "borradores/1/notas.pdf",
            new string('a', 64),
            usuarioId,
            _fechaCarga);

        var ruta = borrador.EliminarDocumento(requisitoId, usuarioId, _fechaCarga.AddMinutes(2));

        ruta.Should().Be("borradores/1/notas.pdf");
        borrador.Documentos.Should().BeEmpty();
    }

    [Fact]
    public void EliminarDocumento_CuandoNoExiste_LanzaDocumentoSoporteNoEncontradoException()
    {
        var usuarioId = Guid.NewGuid();
        var borrador = CrearBorrador(usuarioId);

        var accion = () => borrador.EliminarDocumento(Guid.NewGuid(), usuarioId, _fechaCarga);

        accion.Should()
            .Throw<DocumentoSoporteNoEncontradoException>()
            .Where(ex => ex.Codigo == DocumentoSoporteNoEncontradoException.CodigoError && ex.EstadoHttp == 404);
    }

    [Fact]
    public void RegistrarOReemplazarDocumento_EnBorradorEnviado_LanzaBorradorNoEditableException()
    {
        var usuarioId = Guid.NewGuid();
        var borrador = CrearBorrador(usuarioId);
        borrador.MarcarComoEnviado(usuarioId, _fechaCarga);

        var accion = () => borrador.RegistrarOReemplazarDocumento(
            Guid.NewGuid(),
            "notas.pdf",
            "application/pdf",
            1024,
            "borradores/1/notas.pdf",
            new string('a', 64),
            usuarioId,
            _fechaCarga.AddMinutes(1));

        accion.Should()
            .Throw<BorradorNoEditableException>()
            .Where(ex => ex.Codigo == BorradorNoEditableException.CodigoError && ex.EstadoHttp == 409);
    }

    private static BorradorPostulacion CrearBorrador(Guid usuarioId)
        => BorradorPostulacion.Crear(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            usuarioId,
            _fechaCreacion);

    private static DocumentoRequeridoConvocatoria CrearRequisito(
        int tamanioMaximoMb,
        params string[] mimes)
        => new(
            Guid.NewGuid(),
            "CERTIFICADO_NOTAS",
            "Certificado de Notas",
            "PDF legible",
            true,
            mimes,
            tamanioMaximoMb);
}
