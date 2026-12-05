using Ascenso.Programas.Domain.Convocatorias.Agregados;
using Ascenso.Programas.Domain.Convocatorias.ObjetosValor;
using Ascenso.Programas.Domain.Enums;
using Ascenso.Programas.Domain.Excepciones;
using FluentAssertions;

namespace Ascenso.Programas.Domain.Tests.Convocatorias;

public sealed class DocumentoRequeridoHu31Tests
{
    private static readonly DateTimeOffset _fechaCreacion = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _fechaApertura = new(2026, 12, 10, 4, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _fechaCierre = new(2026, 12, 20, 3, 59, 59, TimeSpan.Zero);
    private static readonly DateTimeOffset _fechaSubsanacion = new(2026, 12, 22, 3, 59, 59, TimeSpan.Zero);
    private static readonly DateTimeOffset _fechaInicioEvaluacion = new(2026, 12, 22, 4, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _fechaCierreEvaluacion = new(2026, 12, 30, 3, 59, 59, TimeSpan.Zero);

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    public void AgregarDocumento_ConTamanioEnBordesValidos_RegistraDocumento(int tamanioMaximoMb)
    {
        var convocatoria = CrearConvocatoriaBorrador();
        var usuarioId = Guid.NewGuid();

        var documento = convocatoria.AgregarDocumento(
            "CERTIFICADO_NOTAS",
            "Certificado de Notas",
            "Formato PDF legible",
            obligatorio: true,
            ["application/pdf"],
            tamanioMaximoMb,
            usuarioId,
            _fechaCreacion);

        documento.TamanioMaximoMb.Should().Be(tamanioMaximoMb);
        convocatoria.DocumentosRequeridos.Should().ContainSingle();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(6)]
    public void AgregarDocumento_ConTamanioFueraDeRango_LanzaDocumentoRequeridoInvalidoException(int tamanioMaximoMb)
    {
        var convocatoria = CrearConvocatoriaBorrador();
        var usuarioId = Guid.NewGuid();

        var accion = () => convocatoria.AgregarDocumento(
            "CERTIFICADO_NOTAS",
            "Certificado de Notas",
            null,
            obligatorio: true,
            ["application/pdf"],
            tamanioMaximoMb,
            usuarioId,
            _fechaCreacion);

        accion.Should()
            .Throw<DocumentoRequeridoInvalidoException>()
            .Where(ex => ex.Codigo == DocumentoRequeridoInvalidoException.CodigoError);
    }

    [Fact]
    public void AgregarDocumento_SoloConFormatosEnBlanco_LanzaDocumentoRequeridoInvalidoException()
    {
        var convocatoria = CrearConvocatoriaBorrador();
        var usuarioId = Guid.NewGuid();

        var accion = () => convocatoria.AgregarDocumento(
            "IDENTIDAD",
            "Cédula",
            null,
            obligatorio: true,
            [" ", ""],
            3,
            usuarioId,
            _fechaCreacion);

        accion.Should()
            .Throw<DocumentoRequeridoInvalidoException>()
            .Where(ex => ex.Codigo == DocumentoRequeridoInvalidoException.CodigoError);
    }

    [Theory]
    [InlineData("Certificado de Notas")]
    [InlineData("  certificado de notas  ")]
    public void AgregarDocumento_ConNombreDuplicadoEnMismaConvocatoria_LanzaDocumentoRequeridoDuplicadoException(
        string nombreDuplicado)
    {
        var convocatoria = CrearConvocatoriaBorrador();
        var usuarioId = Guid.NewGuid();
        convocatoria.AgregarDocumento(
            "CERTIFICADO_NOTAS",
            "Certificado de Notas",
            null,
            obligatorio: true,
            ["application/pdf"],
            5,
            usuarioId,
            _fechaCreacion);

        var accion = () => convocatoria.AgregarDocumento(
            "OTRO_TIPO",
            nombreDuplicado,
            null,
            obligatorio: false,
            ["image/jpeg"],
            2,
            usuarioId,
            _fechaCreacion.AddMinutes(1));

        accion.Should()
            .Throw<DocumentoRequeridoDuplicadoException>()
            .Where(ex => ex.Codigo == DocumentoRequeridoDuplicadoException.CodigoError && ex.EstadoHttp == 409);
    }

    [Fact]
    public void EditarDocumento_EnEstadoBorrador_ActualizaPropiedadesConservandoIdentidad()
    {
        var convocatoria = CrearConvocatoriaBorrador();
        var usuarioId = Guid.NewGuid();
        var documento = convocatoria.AgregarDocumento(
            "CERTIFICADO_NOTAS",
            "Certificado de Notas",
            "Versión inicial",
            obligatorio: true,
            ["application/pdf"],
            5,
            usuarioId,
            _fechaCreacion);

        var editado = convocatoria.EditarDocumento(
            documento.Id,
            " constancia_notas ",
            " Certificado de Notas ",
            " Debe incluir sello oficial ",
            obligatorio: false,
            ["IMAGE/PNG", "application/pdf"],
            3,
            usuarioId,
            new DateTimeOffset(2026, 12, 1, 13, 0, 0, TimeSpan.Zero));

        editado.Id.Should().Be(documento.Id);
        editado.TipoDocumento.Should().Be("CONSTANCIA_NOTAS");
        editado.Nombre.Should().Be("Certificado de Notas");
        editado.Descripcion.Should().Be("Debe incluir sello oficial");
        editado.Obligatorio.Should().BeFalse();
        editado.TiposMimePermitidos.Should().Equal("image/png", "application/pdf");
        editado.TamanioMaximoMb.Should().Be(3);
        editado.Version.Should().Be(2);
    }

    [Fact]
    public void EditarDocumento_ConNombreDeOtroDocumentoEnMismaConvocatoria_LanzaDocumentoRequeridoDuplicadoException()
    {
        var convocatoria = CrearConvocatoriaBorrador();
        var usuarioId = Guid.NewGuid();
        convocatoria.AgregarDocumento(
            "IDENTIDAD",
            "Cédula de Identidad",
            null,
            obligatorio: true,
            ["application/pdf"],
            2,
            usuarioId,
            _fechaCreacion);
        var segundo = convocatoria.AgregarDocumento(
            "INGRESOS",
            "Constancia de Ingresos",
            null,
            obligatorio: true,
            ["application/pdf"],
            3,
            usuarioId,
            _fechaCreacion.AddMinutes(1));

        var accion = () => convocatoria.EditarDocumento(
            segundo.Id,
            "INGRESOS",
            " cédula de identidad ",
            null,
            obligatorio: true,
            ["application/pdf"],
            3,
            usuarioId,
            _fechaCreacion.AddMinutes(2));

        accion.Should()
            .Throw<DocumentoRequeridoDuplicadoException>()
            .Where(ex => ex.Codigo == DocumentoRequeridoDuplicadoException.CodigoError && ex.EstadoHttp == 409);
    }

    [Fact]
    public void EditarDocumento_CuandoDocumentoNoExiste_LanzaDocumentoRequeridoNoEncontradoException()
    {
        var convocatoria = CrearConvocatoriaBorrador();
        var usuarioId = Guid.NewGuid();

        var accion = () => convocatoria.EditarDocumento(
            Guid.NewGuid(),
            "IDENTIDAD",
            "Cédula",
            null,
            obligatorio: true,
            ["application/pdf"],
            2,
            usuarioId,
            _fechaCreacion);

        accion.Should()
            .Throw<DocumentoRequeridoNoEncontradoException>()
            .Where(ex => ex.Codigo == DocumentoRequeridoNoEncontradoException.CodigoError && ex.EstadoHttp == 404);
    }

    [Theory]
    [InlineData(EstadoConvocatoria.Publicada)]
    [InlineData(EstadoConvocatoria.Cerrada)]
    public void EditarDocumento_EnConvocatoriaPublicadaOCerrada_LanzaConvocatoriaNoEditableException(
        EstadoConvocatoria estadoDestino)
    {
        var convocatoria = CrearConvocatoriaBorrador();
        var usuarioId = Guid.NewGuid();
        var documento = convocatoria.AgregarDocumento(
            "IDENTIDAD",
            "Cédula",
            null,
            obligatorio: true,
            ["application/pdf"],
            5,
            usuarioId,
            _fechaCreacion);

        convocatoria.Publicar(_fechaCreacion.AddHours(1), usuarioId);
        if (estadoDestino == EstadoConvocatoria.Cerrada)
        {
            convocatoria.Cerrar(_fechaCierre, usuarioId);
        }

        var accion = () => convocatoria.EditarDocumento(
            documento.Id,
            "IDENTIDAD",
            "Cédula Actualizada",
            null,
            obligatorio: false,
            ["application/pdf"],
            2,
            usuarioId,
            _fechaCierre.AddMinutes(1));

        accion.Should()
            .Throw<ConvocatoriaNoEditableException>()
            .Where(ex => ex.Codigo == ConvocatoriaNoEditableException.CodigoError && ex.EstadoHttp == 409);
    }

    private static Convocatoria CrearConvocatoriaBorrador()
        => Convocatoria.CrearBorrador(
            Guid.NewGuid(),
            "2026-I",
            "CONV-HU31",
            "Convocatoria HU 3.1",
            _fechaApertura,
            _fechaCierre,
            _fechaSubsanacion,
            _fechaInicioEvaluacion,
            _fechaCierreEvaluacion,
            requiereRevisionDocumentalPrevia: true,
            cuposAsignados: 10,
            new CriteriosElegibilidadCiclo(15.00m, 18, 30, 1200.00m, [Guid.NewGuid()], [Guid.NewGuid()]),
            Guid.NewGuid(),
            _fechaCreacion);
}
