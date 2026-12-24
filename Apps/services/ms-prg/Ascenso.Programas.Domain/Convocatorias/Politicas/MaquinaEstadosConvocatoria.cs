using Ascenso.Programas.Domain.Enums;
using Ascenso.Programas.Domain.Excepciones;

namespace Ascenso.Programas.Domain.Convocatorias.Politicas;

/// <summary>
/// Matriz declarativa de transiciones permitidas del agregado <c>Convocatoria</c>.
/// </summary>
public static class MaquinaEstadosConvocatoria
{
    private static readonly Dictionary<EstadoConvocatoria, EstadoConvocatoria[]> _transicionesPermitidas = new()
    {
        [EstadoConvocatoria.Borrador] =
        [
            EstadoConvocatoria.Publicada,
            EstadoConvocatoria.Cancelada
        ],
        [EstadoConvocatoria.Publicada] =
        [
            EstadoConvocatoria.Cerrada,
            EstadoConvocatoria.Cancelada
        ],
        [EstadoConvocatoria.Cerrada] = [],
        [EstadoConvocatoria.Cancelada] = []
    };

    public static bool PuedeTransicionar(EstadoConvocatoria actual, EstadoConvocatoria destino)
        => _transicionesPermitidas.TryGetValue(actual, out var permitidos)
            && permitidos.Contains(destino);

    public static IReadOnlyList<EstadoConvocatoria> ObtenerDestinosPermitidos(EstadoConvocatoria actual)
        => _transicionesPermitidas.TryGetValue(actual, out var permitidos)
            ? permitidos
            : [];

    public static void AsegurarTransicionValida(
        Guid convocatoriaId,
        EstadoConvocatoria actual,
        EstadoConvocatoria destino)
    {
        if (!PuedeTransicionar(actual, destino))
        {
            throw new ConvocatoriaNoEditableException(convocatoriaId, actual);
        }
    }
}
