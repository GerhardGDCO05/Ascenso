using Ascenso.Postulaciones.Application.Consolidacion.DTOs;
using Ascenso.Postulaciones.Application.Tests.ObjectMothers;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using FluentAssertions;

namespace Ascenso.Postulaciones.Application.Tests.RF09_Consolidacion;

// RF-09 (HU 9.1): ConsolidacionMapeador — filtrado defensivo de evaluaciones no definitivas, ordenamiento y proyección de códigos de estado.
public sealed class ConsolidacionMapeadorTests
{
    private static readonly DateTimeOffset _fechaBase =
        ResultadoConsolidadoMother.FechaBase;

    // HU 9.1 (RF-09): ADetalleDto filtra defensivamente borradores, invalidadas y nulos, y ordena por FechaEnvio ascendente.
    [Fact]
    public void ADetalleDto_ConEvaluacionesMixtas_FiltraNoDefinitivasYOrdenaPorFechaEnvio()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var agregado = ResultadoConsolidadoMother.ProvisionalConDiscrepancia(
            convocatoriaId, postulacionId, puntajeConsolidado: 85.50m, diferencia: 21.00m);

        var fechaTemprana = _fechaBase.AddDays(5);
        var fechaTardia = _fechaBase.AddDays(6);
        var (_, evalTardia) = ResultadoConsolidadoMother.EvaluacionCompleta(
            convocatoriaId, postulacionId, 96.00m, fechaEnvio: fechaTardia, comentarios: "Excelente perfil.");
        var (_, evalTemprana) = ResultadoConsolidadoMother.EvaluacionCompleta(
            convocatoriaId, postulacionId, 75.00m, fechaEnvio: fechaTemprana, comentarios: "Cumple criterios.");
        var borrador = ResultadoConsolidadoMother.EvaluacionBorrador(convocatoriaId, postulacionId, 40.00m);
        var invalidada = ResultadoConsolidadoMother.EvaluacionInvalidada(
            convocatoriaId, postulacionId, 20.00m, fechaEnvio: fechaTemprana.AddHours(-1));

        // Act
        var detalle = agregado.ADetalleDto([evalTardia, null!, borrador, invalidada, evalTemprana]);

        // Assert
        detalle.EstadoConfirmacionRanking.Should().Be("PROVISIONAL");
        detalle.Evaluaciones.Select(e => (e.EvaluacionId, e.PuntajeTotalPonderado, e.ComentariosGenerales)).Should().Equal(
            (evalTemprana.Id, 75.00m, "Cumple criterios."),
            (evalTardia.Id, 96.00m, "Excelente perfil."));
    }

    // HU 9.1 (RF-09): ADetalleDto desempata el orden de notas individuales por EvaluacionId cuando comparten FechaEnvio.
    [Fact]
    public void ADetalleDto_ConMismaFechaEnvio_DesempataOrdenPorEvaluacionId()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var agregado = ResultadoConsolidadoMother.Provisional(convocatoriaId, postulacionId);
        var mismaFecha = _fechaBase.AddDays(5);
        var (_, evalA) = ResultadoConsolidadoMother.EvaluacionCompleta(convocatoriaId, postulacionId, 80.00m, fechaEnvio: mismaFecha);
        var (_, evalB) = ResultadoConsolidadoMother.EvaluacionCompleta(convocatoriaId, postulacionId, 90.00m, fechaEnvio: mismaFecha);
        var ordenEsperado = new[] { evalA.Id, evalB.Id }.OrderBy(id => id).ToArray();

        // Act
        var detalle = agregado.ADetalleDto([evalB, evalA]);

        // Assert
        detalle.Evaluaciones.Select(e => e.EvaluacionId).Should().Equal(ordenEsperado);
    }

    // HU 9.1 (RF-09): ANotaIndividualDto rechaza evaluaciones en borrador con InvalidOperationException.
    [Fact]
    public void ANotaIndividualDto_ConEvaluacionEnBorrador_LanzaInvalidOperationException()
    {
        // Arrange
        var borrador = ResultadoConsolidadoMother.EvaluacionBorrador(UuidV7.Nuevo(), UuidV7.Nuevo(), 50.00m);

        // Act
        var accion = () => borrador.ANotaIndividualDto();

        // Assert
        accion.Should().Throw<InvalidOperationException>();
    }

    // HU 9.2 (RF-09): ADto y ADetalleDto proyectan códigos de estado y clasificación según el estado Confirmado vs Provisional.
    [Fact]
    public void ADtoYADetalleDto_ConResultadoConfirmado_ProyectaCodigoConfirmadoYClasificacion()
    {
        // Arrange
        var fechaConf = _fechaBase.AddDays(8);
        var confirmadorId = UuidV7.Nuevo();
        var confirmado = ResultadoConsolidadoMother.ConfirmadoConDetalle(
            puntajeConsolidado: 94.50m,
            posicionRanking: 1,
            montoEstimadoBeca: 1500.00m,
            clasificacion: ClasificacionRanking.DentroDeCupo,
            fechaConfirmacion: fechaConf,
            confirmadorId: confirmadorId);

        // Act
        var dto = confirmado.ADto();
        var detalle = confirmado.ADetalleDto([]);

        // Assert
        dto.EstadoConfirmacionRanking.Should().Be("CONFIRMADO");
        dto.Clasificacion.Should().Be("DENTRO_DE_CUPO");
        dto.PosicionRanking.Should().Be(1);
        dto.ConfirmadoPorUsuarioId.Should().Be(confirmadorId);

        detalle.EstadoConfirmacionRanking.Should().Be("CONFIRMADO");
        detalle.Clasificacion.Should().Be("DENTRO_DE_CUPO");
        detalle.FechaConfirmacionRanking.Should().Be(fechaConf);
    }
}
