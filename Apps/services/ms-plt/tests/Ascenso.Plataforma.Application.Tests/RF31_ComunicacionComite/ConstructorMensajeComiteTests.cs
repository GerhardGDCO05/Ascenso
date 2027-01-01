using Ascenso.Plataforma.Application.Comunicaciones.Opciones;
using Ascenso.Plataforma.Application.Comunicaciones.Servicios;
using Ascenso.Plataforma.Application.IntegracionEventos;
using Ascenso.Plataforma.Application.Tests.RF31_ComunicacionComite.ObjectMothers;
using Ascenso.Plataforma.Domain.Comunicaciones.Agregados;
using FluentAssertions;

namespace Ascenso.Plataforma.Application.Tests.RF31_ComunicacionComite;

// RF-31 (HU 31.1 / HU 31.2 / RN-PLT-05): Composición de textos y enlaces sin datos personales del postulante.
public sealed class ConstructorMensajeComiteTests
{
    private static ConstructorMensajeComite CrearSut(OpcionesComunicaciones? opciones = null) =>
        new(opciones ?? ComunicacionAplicacionMother.OpcionesPorDefecto());

    // HU 31.1 (RF-31 / RN-PLT-05): Incluye códigos de expediente ordenados, programa, fecha límite y URL a la rúbrica sin PII.
    [Fact]
    public void ConstruirAsignacion_ConMultiplesExpedientes_IncluyeDatosPermitidosYEnlaceRubrica()
    {
        // Arrange
        var sut = CrearSut();

        // Act
        var resultado = sut.ConstruirAsignacion(
            "Beca Excelencia",
            ComunicacionAplicacionMother.ProgramaId,
            ComunicacionAplicacionMother.ConvocatoriaId,
            ComunicacionAplicacionMother.FechaLimiteCincoDias,
            EvaluadoresAsignadosAPostulacionPayload.MotivoAsignacionInicial,
            ["EXP-2026-003", "EXP-2026-001", "EXP-2026-002"]);

        // Assert
        resultado.Titulo.Should().Contain("Beca Excelencia");
        resultado.Mensaje.Should().Contain("EXP-2026-001, EXP-2026-002, EXP-2026-003");
        resultado.Mensaje.Should().Contain("2026-11-15");
        resultado.UrlAccion.Should().Be("https://plataforma.ascenso.edu/rubricas");
        resultado.Titulo.Should().NotMatchRegex(@"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}");
        resultado.Mensaje.Should().NotMatchRegex(@"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}");
        resultado.Mensaje.Should().NotMatchRegex(@"(?<![0-9a-fA-F])[0-9a-fA-F]{32}(?![0-9a-fA-F])");
        resultado.Mensaje.Should().NotContain("/evaluaciones/convocatorias/");
        resultado.Mensaje.Should().NotContainAny("cédula", "ingreso", "postulante");
    }

    // HU 31.1 (RF-31): Distingue en el mensaje cuando la operación corresponde a reasignación por conflicto.
    [Fact]
    public void ConstruirAsignacion_PorReasignacionConflicto_IndicaReasignacion()
    {
        // Arrange
        var sut = CrearSut();

        // Act
        var resultado = sut.ConstruirAsignacion(
            "Beca Ingeniería",
            ComunicacionAplicacionMother.ProgramaId,
            ComunicacionAplicacionMother.ConvocatoriaId,
            ComunicacionAplicacionMother.FechaLimiteCincoDias,
            EvaluadoresAsignadosAPostulacionPayload.MotivoReasignacionConflicto,
            ["EXP-2026-099"]);

        // Assert
        resultado.Titulo.Should().StartWith("Reasignación");
        resultado.Mensaje.Should().Contain("reasignado 1 expediente");
        resultado.Mensaje.Should().Contain("EXP-2026-099");
    }

    // HU 31.2 (RF-31 / RN-PLT-05): El recordatorio incluye cantidad de pendientes, fecha límite y enlace al formulario de calificación.
    [Theory]
    [InlineData(5, "5 días")]
    [InlineData(1, "1 día")]
    public void ConstruirRecordatorio_ConPendientes_IncluyeCantidadFechaYUrlFormulario(
        int diasRestantes,
        string textoDiasEsperado)
    {
        // Arrange
        var opciones = new OpcionesComunicaciones
        {
            UrlBaseFrontend = "https://plataforma.ascenso.edu/",
            RutaFormularioCalificacion = "evaluaciones/convocatorias/{convocatoriaId}"
        };
        var sut = CrearSut(opciones);

        // Act
        var resultado = sut.ConstruirRecordatorio(
            "Beca Talento",
            ComunicacionAplicacionMother.ProgramaId,
            ComunicacionAplicacionMother.ConvocatoriaId,
            ComunicacionAplicacionMother.FechaLimiteCincoDias,
            cantidadPendientes: 3,
            diasRestantes: diasRestantes);

        // Assert
        resultado.Titulo.Should().Contain(textoDiasEsperado);
        resultado.Mensaje.Should().Contain("3 postulación(es) pendiente(s)");
        resultado.Mensaje.Should().Contain("2026-11-15");
        resultado.UrlAccion.Should().Be("https://plataforma.ascenso.edu/evaluaciones");
        resultado.Titulo.Should().NotMatchRegex(@"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}");
        resultado.Mensaje.Should().NotMatchRegex(@"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}");
        resultado.Mensaje.Should().NotMatchRegex(@"(?<![0-9a-fA-F])[0-9a-fA-F]{32}(?![0-9a-fA-F])");
        resultado.Mensaje.Should().NotContain("/evaluaciones/convocatorias/");
    }

    // HU 31.1 (RF-31): Ante nombre de programa de 200 caracteres y lote extenso, acota título/mensaje conservando fecha límite y URL.
    [Fact]
    public void ConstruirAsignacion_ConNombreProgramaYLoteExtensos_RespetaLimitesYConservaFechaYUrl()
    {
        // Arrange
        var sut = CrearSut();
        var nombreLargo = new string('P', 200);
        var expedientes = Enumerable.Range(1, 150)
            .Select(i => $"EXP-2026-{i:000000}")
            .ToArray();

        // Act
        var resultado = sut.ConstruirAsignacion(
            nombreLargo,
            ComunicacionAplicacionMother.ProgramaId,
            ComunicacionAplicacionMother.ConvocatoriaId,
            ComunicacionAplicacionMother.FechaLimiteCincoDias,
            EvaluadoresAsignadosAPostulacionPayload.MotivoAsignacionInicial,
            expedientes);

        // Assert
        resultado.Titulo.Length.Should().BeLessOrEqualTo(Notificacion.LongitudMaximaTitulo);
        resultado.Mensaje.Length.Should().BeLessOrEqualTo(Notificacion.LongitudMaximaMensaje);
        resultado.Mensaje.Should().Contain("2026-11-15");
        resultado.Mensaje.Should().Contain(resultado.UrlAccion);
        resultado.Mensaje.Should().Contain("más)");
    }

    // HU 31.2 (RF-31): Ante nombre de programa de 200 caracteres en recordatorio, acota título sin exceder 200 caracteres.
    [Fact]
    public void ConstruirRecordatorio_ConNombreProgramaExtenso_RespetaLimiteDeTitulo()
    {
        // Arrange
        var sut = CrearSut();
        var nombreLargo = new string('R', 200);

        // Act
        var resultado = sut.ConstruirRecordatorio(
            nombreLargo,
            ComunicacionAplicacionMother.ProgramaId,
            ComunicacionAplicacionMother.ConvocatoriaId,
            ComunicacionAplicacionMother.FechaLimiteCincoDias,
            cantidadPendientes: 4,
            diasRestantes: 2);

        // Assert
        resultado.Titulo.Length.Should().BeLessOrEqualTo(Notificacion.LongitudMaximaTitulo);
        resultado.Mensaje.Length.Should().BeLessOrEqualTo(Notificacion.LongitudMaximaMensaje);
    }
}
