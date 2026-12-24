using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;

namespace Ascenso.Postulaciones.Domain.Postulaciones.Politicas;

/// <summary>
/// Máquina de estados declarativa que gobierna las transiciones válidas del agregado
/// <c>Postulacion</c> según la Tabla 3.1 del PRD y DDD V7.
/// </summary>
public static class MaquinaEstadosPostulacion
{
    private static readonly Dictionary<EstadoPostulacion, IReadOnlySet<EstadoPostulacion>> _transicionesPermitidas =
        new()
        {
            [EstadoPostulacion.Recibida] = new HashSet<EstadoPostulacion>
            {
                EstadoPostulacion.EnVerificacion,
                EstadoPostulacion.EnEvaluacion,
                EstadoPostulacion.NoElegible,
                EstadoPostulacion.Retirada
            },
            [EstadoPostulacion.EnVerificacion] = new HashSet<EstadoPostulacion>
            {
                EstadoPostulacion.EnEvaluacion,
                EstadoPostulacion.NoElegible,
                EstadoPostulacion.Retirada
            },
            [EstadoPostulacion.NoElegible] = new HashSet<EstadoPostulacion>
            {
                EstadoPostulacion.EnVerificacion,
                EstadoPostulacion.EnEvaluacion
            },
            [EstadoPostulacion.EnEvaluacion] = new HashSet<EstadoPostulacion>
            {
                EstadoPostulacion.Otorgada,
                EstadoPostulacion.Rechazada
            },
            [EstadoPostulacion.Otorgada] = new HashSet<EstadoPostulacion>(),
            [EstadoPostulacion.Rechazada] = new HashSet<EstadoPostulacion>(),
            [EstadoPostulacion.Retirada] = new HashSet<EstadoPostulacion>()
        };

    public static bool EsTransicionValida(EstadoPostulacion origen, EstadoPostulacion destino)
        => _transicionesPermitidas.TryGetValue(origen, out var destinos) && destinos.Contains(destino);

    public static bool EsEstadoTerminal(EstadoPostulacion estado)
        => !_transicionesPermitidas.TryGetValue(estado, out var destinos) || destinos.Count == 0;

    public static IReadOnlyCollection<EstadoPostulacion> ObtenerDestinosPermitidos(EstadoPostulacion origen)
        => _transicionesPermitidas.TryGetValue(origen, out var destinos)
            ? destinos
            : [];

    public static void AsegurarTransicionValida(EstadoPostulacion origen, EstadoPostulacion destino)
    {
        if (!EsTransicionValida(origen, destino))
        {
            throw new TransicionPostulacionInvalidaException(
                $"No es posible transicionar la postulación desde {origen.ACodigo()} hacia {destino.ACodigo()}.");
        }
    }
}
