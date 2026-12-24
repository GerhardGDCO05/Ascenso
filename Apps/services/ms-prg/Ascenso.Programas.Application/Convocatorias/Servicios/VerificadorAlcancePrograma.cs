using Ascenso.Programas.Domain.Excepciones;

namespace Ascenso.Programas.Application.Convocatorias.Servicios;

/// <summary>
/// Valida de forma fail-closed el alcance <c>programa_ids</c> para actores no globales.
/// </summary>
internal static class VerificadorAlcancePrograma
{
    public static void AsegurarAcceso(
        Guid programaBecaId,
        bool esAccesoGlobal,
        IReadOnlyCollection<Guid>? programasAutorizados)
    {
        if (esAccesoGlobal)
        {
            return;
        }

        if (programasAutorizados is not { Count: > 0 }
            || !programasAutorizados.Contains(programaBecaId))
        {
            throw new ProgramaNoAutorizadoConvocatoriaException();
        }
    }
}
