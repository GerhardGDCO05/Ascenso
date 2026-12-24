using Ascenso.Plataforma.Domain.Calendario.Enums;
using Ascenso.Plataforma.Domain.Excepciones;

namespace Ascenso.Plataforma.Domain.Calendario.Servicios;

/// <summary>
/// Máquina de estados declarativa para el ciclo de vida de un periodo académico.
/// </summary>
public static class MaquinaEstadosPeriodoAcademico
{
    private static readonly Dictionary<EstadoPeriodo, EstadoPeriodo[]> _transicionesPermitidas =
        new()
        {
            [EstadoPeriodo.Programado] = [EstadoPeriodo.Vigente],
            [EstadoPeriodo.Vigente] = [EstadoPeriodo.Finalizado],
            [EstadoPeriodo.Finalizado] = []
        };

    public static bool EsTransicionValida(EstadoPeriodo origen, EstadoPeriodo destino)
        => _transicionesPermitidas.TryGetValue(origen, out var destinos)
            && Array.IndexOf(destinos, destino) >= 0;

    public static void ValidarTransicion(
        EstadoPeriodo origen,
        EstadoPeriodo destino,
        string? codigoPeriodo = null)
    {
        if (EsTransicionValida(origen, destino))
        {
            return;
        }

        var detallePeriodo = string.IsNullOrWhiteSpace(codigoPeriodo)
            ? string.Empty
            : $" para el periodo '{codigoPeriodo}'";

        throw new TransicionPeriodoInvalidaException(
            $"No se permite cambiar el estado{detallePeriodo} de {origen.ACodigo()} a {destino.ACodigo()}.");
    }
}
