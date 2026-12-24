using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Identidad.Enums;

namespace Ascenso.Plataforma.Domain.Identidad.Servicios;

/// <summary>
/// Máquina de estados declarativa para el ciclo de vida de una cuenta de usuario interno.
/// </summary>
public static class MaquinaEstadosUsuario
{
    private static readonly Dictionary<EstadoUsuario, EstadoUsuario[]> _transicionesPermitidas =
        new()
        {
            [EstadoUsuario.PendienteActivacion] = [EstadoUsuario.Activo, EstadoUsuario.Inactivo],
            [EstadoUsuario.Activo] = [EstadoUsuario.Inactivo],
            [EstadoUsuario.Inactivo] = [EstadoUsuario.Activo]
        };

    public static bool EsTransicionValida(EstadoUsuario origen, EstadoUsuario destino)
        => _transicionesPermitidas.TryGetValue(origen, out var destinos)
            && Array.IndexOf(destinos, destino) >= 0;

    public static void ValidarTransicion(EstadoUsuario origen, EstadoUsuario destino)
    {
        if (EsTransicionValida(origen, destino))
        {
            return;
        }

        throw new TransicionEstadoUsuarioInvalidaException(
            destino == EstadoUsuario.Activo
                ? "La cuenta de usuario ya se encuentra activa."
                : destino == EstadoUsuario.Inactivo
                    ? "La cuenta de usuario ya se encuentra inactiva."
                    : "La transición de estado solicitada no está permitida para esta cuenta.");
    }
}
