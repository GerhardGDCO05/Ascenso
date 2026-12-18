using Ascenso.Plataforma.Application.Comunicaciones.Opciones;
using Ascenso.Plataforma.Application.Comunicaciones.Servicios;
using Ascenso.Plataforma.Application.IntegracionEventos;
using Ascenso.Plataforma.Application.Tests.RF31_ComunicacionComite.ObjectMothers;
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
        resultado.UrlAccion.Should().Be(
            $"https://plataforma.ascenso.edu/evaluaciones/convocatorias/{ComunicacionAplicacionMother.ConvocatoriaId}/rubrica");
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
        resultado.UrlAccion.Should().Be(
            $"https://plataforma.ascenso.edu/evaluaciones/convocatorias/{ComunicacionAplicacionMother.ConvocatoriaId}");
    }
}
