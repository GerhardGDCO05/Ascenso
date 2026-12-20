using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;

namespace Ascenso.Postulaciones.Domain.Borradores.Servicios;

/// <summary>
/// Evalúa las invariantes de no doble beneficio (DEC-05) antes de iniciar o retomar un borrador.
/// </summary>
public static class ValidadorNoDobleBeneficio
{
    private const string EstadoBecaActiva = "ACTIVA";

    public static void Validar(
        ProgramaBecaPolitica programaDestino,
        Guid periodoAcademicoConvocatoriaId,
        IReadOnlyList<BecaActivaInformacion> becasActuales)
    {
        ArgumentNullException.ThrowIfNull(programaDestino);
        ArgumentNullException.ThrowIfNull(becasActuales);

        var becasActivas = becasActuales
            .Where(beca => string.Equals(beca.Estado, EstadoBecaActiva, StringComparison.OrdinalIgnoreCase))
            .ToArray();

        if (becasActivas.Length == 0)
        {
            return;
        }

        if (programaDestino.ModalidadCobertura == ModalidadCobertura.Total
            && becasActivas.Any(beca => beca.ModalidadCobertura == ModalidadCobertura.Total))
        {
            throw new DobleBeneficioException(
                "No puede postular a un programa de cobertura total porque ya posee una beca activa de cobertura total.");
        }

        var becaIncompatibleMismoPeriodo = becasActivas.FirstOrDefault(beca =>
            beca.PeriodoAcademicoId == periodoAcademicoConvocatoriaId
            && !(beca.PermiteAcumulacion && programaDestino.PermiteAcumulacion));

        if (becaIncompatibleMismoPeriodo is not null)
        {
            throw new DobleBeneficioException(
                "No puede postular en este periodo académico porque ya posee una beca activa y los programas no permiten acumulación.");
        }
    }
}
