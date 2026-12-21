using Ascenso.Auditoria.Domain.Historial.ObjetosValor;

namespace Ascenso.Auditoria.Domain.Historial.Servicios;

/// <summary>
/// Aplica la regla de no doble beneficio activo (HU-28B): una persona no puede
/// tener dos becas en estado <c>ACTIVA</c> dentro del mismo periodo académico.
/// </summary>
public static class DetectorDobleBeneficio
{
    public const string EstadoActiva = "ACTIVA";

    public static IReadOnlyList<AlertaDobleBeneficio> Detectar(IEnumerable<EstadoBecaVigente> becas)
    {
        ArgumentNullException.ThrowIfNull(becas);

        return becas
            .Where(beca => string.Equals(beca.EstadoActual, EstadoActiva, StringComparison.OrdinalIgnoreCase))
            .GroupBy(beca => beca.PeriodoAcademicoId)
            .Where(periodo => periodo.Select(beca => beca.BecaId).Distinct().Count() > 1)
            .Select(periodo => new AlertaDobleBeneficio(
                periodo.Key,
                periodo.Select(beca => beca.BecaId).Distinct().Order().ToList(),
                periodo.Select(beca => beca.ProgramaBecaId).Distinct().Order().ToList()))
            .OrderBy(alerta => alerta.PeriodoAcademicoId)
            .ToList();
    }
}
