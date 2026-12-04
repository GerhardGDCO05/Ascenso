using Ascenso.Postulaciones.Domain.Asignaciones.Agregados;
using Ascenso.Postulaciones.Domain.ConflictosInteres.Agregados;
using Ascenso.Postulaciones.Domain.Evaluaciones.Agregados;

namespace Ascenso.Postulaciones.Domain.ConflictosInteres.ObjetosValor;

/// <summary>
/// Resultado inmutable de la coordinación de dominio al registrar un conflicto de interés.
/// </summary>
public sealed record class ResultadoRegistroConflicto
{
    public ResultadoRegistroConflicto(
        ConflictoInteres conflicto,
        AsignacionEvaluacion? asignacionReasignada,
        Evaluacion? evaluacionInvalidada,
        AsignacionEvaluacion? asignacionReemplazo)
    {
        Conflicto = conflicto ?? throw new ArgumentNullException(nameof(conflicto));
        AsignacionReasignada = asignacionReasignada;
        EvaluacionInvalidada = evaluacionInvalidada;
        AsignacionReemplazo = asignacionReemplazo;
    }

    public ConflictoInteres Conflicto { get; }

    public AsignacionEvaluacion? AsignacionReasignada { get; }

    public Evaluacion? EvaluacionInvalidada { get; }

    public AsignacionEvaluacion? AsignacionReemplazo { get; }
}
