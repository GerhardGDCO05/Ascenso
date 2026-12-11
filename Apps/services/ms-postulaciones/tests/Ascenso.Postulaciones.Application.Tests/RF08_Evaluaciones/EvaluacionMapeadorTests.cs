using Ascenso.Postulaciones.Application.Evaluaciones.DTOs;
using Ascenso.Postulaciones.Application.Tests.ObjectMothers;
using Ascenso.Postulaciones.Domain.Evaluaciones.Agregados;
using Ascenso.Postulaciones.Domain.Evaluaciones.ObjetosValor;
using FluentAssertions;

namespace Ascenso.Postulaciones.Application.Tests.RF08_Evaluaciones;

// RF-08 (HU 8.1 / HU 8.2): EvaluacionMapeador — orden determinista de calificaciones y guarda de estado para coevaluadores.
public sealed class EvaluacionMapeadorTests
{
    private static readonly DateTimeOffset _fechaOperacion =
        new(2026, 11, 23, 10, 0, 0, TimeSpan.Zero);

    // HU 8.1 (RF-08): Mapear a DTO ordena de forma determinista las calificaciones por CriterioEvaluacionId ascendente.
    [Fact]
    public void ADto_ConCalificacionesDesordenadas_OrdenaPorCriterioEvaluacionIdAscendente()
    {
        // Arrange
        var (_, asignacion, rubrica, c1, c2, evaluadorId) = EvaluacionMother.EscenarioEvaluable();
        var criterioMayor = c1.Id.CompareTo(c2.Id) > 0 ? c1 : c2;
        var criterioMenor = c1.Id.CompareTo(c2.Id) > 0 ? c2 : c1;
        var evaluacion = Evaluacion.CrearBorrador(
            asignacion,
            rubrica,
            [
                new DatosCalificacionCriterio(criterioMayor.Id, 10.00m, "Mayor"),
                new DatosCalificacionCriterio(criterioMenor.Id, 8.00m, "Menor")
            ],
            "Comentarios",
            _fechaOperacion,
            evaluadorId);

        // Act
        var dto = evaluacion.ADto();

        // Assert
        dto.Calificaciones.Select(c => c.CriterioEvaluacionId)
            .Should().ContainInOrder(criterioMenor.Id, criterioMayor.Id);
        dto.Estado.Should().Be("BORRADOR");
    }

    // HU 8.2 (RF-08 / RN-POS-08): ACoevaluadorDto proyecta una evaluación definitiva con calificaciones ordenadas y puntaje final.
    [Fact]
    public void ACoevaluadorDto_ConEvaluacionEnviadaDefinitiva_ProyectaCalificacionesOrdenadasYPuntajeFinal()
    {
        // Arrange
        var (_, asignacion, rubrica, c1, c2, evaluadorId) = EvaluacionMother.EscenarioEvaluable();
        var criterioMayor = c1.Id.CompareTo(c2.Id) > 0 ? c1 : c2;
        var criterioMenor = c1.Id.CompareTo(c2.Id) > 0 ? c2 : c1;
        var evaluacion = Evaluacion.CrearBorrador(
            asignacion,
            rubrica,
            [
                new DatosCalificacionCriterio(criterioMayor.Id, criterioMayor.PuntajeMaximo, "Mayor"),
                new DatosCalificacionCriterio(criterioMenor.Id, criterioMenor.PuntajeMaximo / 2m, "Menor")
            ],
            "Evaluación definitiva consistente.",
            _fechaOperacion,
            evaluadorId);
        var fechaEnvio = _fechaOperacion.AddHours(2);
        evaluacion.EnviarDefinitiva(rubrica, asignacion.FechaLimiteEvaluacion, fechaEnvio, evaluadorId);

        // Act
        var dto = evaluacion.ACoevaluadorDto();

        // Assert
        dto.EvaluacionId.Should().Be(evaluacion.Id);
        dto.RubricaEvaluacionId.Should().Be(rubrica.Id);
        dto.Estado.Should().Be("ENVIADA_DEFINITIVA");
        dto.FechaEnvio.Should().Be(fechaEnvio);
        dto.PuntajeTotalPonderado.Should().Be(evaluacion.PuntajeTotalPonderado!.Value);
        dto.ComentariosGenerales.Should().Be("Evaluación definitiva consistente.");
        dto.Calificaciones.Select(c => c.CriterioEvaluacionId)
            .Should().ContainInOrder(criterioMenor.Id, criterioMayor.Id);
    }

    // HU 8.2 (RF-08 / RN-POS-08): ACoevaluadorDto rechaza evaluaciones en BORRADOR para impedir filtrar evaluaciones en curso.
    [Fact]
    public void ACoevaluadorDto_ConEvaluacionEnBorrador_LanzaInvalidOperationException()
    {
        // Arrange
        var (_, _, _, borrador, _) = EvaluacionMother.EscenarioConBorrador(completo: false);

        // Act
        var accion = () => borrador.ACoevaluadorDto();

        // Assert
        accion.Should().Throw<InvalidOperationException>();
    }

    // HU 8.2 (RF-08 / RN-POS-08): ACoevaluadorDto rechaza evaluaciones invalidadas por conflicto de interés.
    [Fact]
    public void ACoevaluadorDto_ConEvaluacionInvalidadaPorConflicto_LanzaInvalidOperationException()
    {
        // Arrange
        var (_, asignacion, rubrica, evaluacion, evaluadorId) = EvaluacionMother.EscenarioConBorrador(completo: true);
        evaluacion.EnviarDefinitiva(rubrica, asignacion.FechaLimiteEvaluacion, _fechaOperacion.AddHours(1), evaluadorId);
        evaluacion.InvalidarPorConflicto("Conflicto declarado", _fechaOperacion.AddHours(2), evaluadorId);

        // Act
        var accion = () => evaluacion.ACoevaluadorDto();

        // Assert
        accion.Should().Throw<InvalidOperationException>();
    }
}
