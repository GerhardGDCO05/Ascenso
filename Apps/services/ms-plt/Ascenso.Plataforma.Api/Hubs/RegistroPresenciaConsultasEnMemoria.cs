using System.Collections.Concurrent;
using Ascenso.Plataforma.Application.Mensajeria.Interfaces;

namespace Ascenso.Plataforma.Api.Hubs;

/// <summary>
/// Registro thread-safe en memoria de conexiones SignalR activas por consulta para detectar
/// si algún miembro del equipo responsable o el solicitante titular se encuentran conectados al hilo (RF-32).
/// </summary>
public sealed class RegistroPresenciaConsultasEnMemoria : IRegistroPresenciaConsultas
{
    private readonly ConcurrentDictionary<Guid, ConcurrentDictionary<string, (Guid UsuarioId, bool EsEquipoFundacion)>> _porConsulta = new();
    private readonly ConcurrentDictionary<string, ConcurrentDictionary<Guid, byte>> _porConexion = new();

    public void RegistrarConexion(string connectionId, Guid consultaId, Guid usuarioId, bool esEquipoFundacion)
    {
        if (string.IsNullOrWhiteSpace(connectionId) || consultaId == Guid.Empty)
        {
            return;
        }

        var conexiones = _porConsulta.GetOrAdd(
            consultaId,
            static _ => new ConcurrentDictionary<string, (Guid UsuarioId, bool EsEquipoFundacion)>(StringComparer.Ordinal));
        conexiones[connectionId] = (usuarioId, esEquipoFundacion);

        var consultas = _porConexion.GetOrAdd(connectionId, static _ => new ConcurrentDictionary<Guid, byte>());
        consultas[consultaId] = 0;
    }

    public void DesregistrarConexionDeConsulta(string connectionId, Guid consultaId)
    {
        if (string.IsNullOrWhiteSpace(connectionId) || consultaId == Guid.Empty)
        {
            return;
        }

        if (_porConsulta.TryGetValue(consultaId, out var conexiones))
        {
            conexiones.TryRemove(connectionId, out _);
            if (conexiones.IsEmpty)
            {
                _porConsulta.TryRemove(consultaId, out _);
            }
        }

        if (_porConexion.TryGetValue(connectionId, out var consultas))
        {
            consultas.TryRemove(consultaId, out _);
            if (consultas.IsEmpty)
            {
                _porConexion.TryRemove(connectionId, out _);
            }
        }
    }

    public void DesregistrarConexion(string connectionId)
    {
        if (string.IsNullOrWhiteSpace(connectionId))
        {
            return;
        }

        if (!_porConexion.TryRemove(connectionId, out var consultas))
        {
            return;
        }

        foreach (var consultaId in consultas.Keys)
        {
            if (_porConsulta.TryGetValue(consultaId, out var conexiones))
            {
                conexiones.TryRemove(connectionId, out _);
                if (conexiones.IsEmpty)
                {
                    _porConsulta.TryRemove(consultaId, out _);
                }
            }
        }
    }

    public bool HayEquipoConectadoEnConsulta(Guid consultaId)
    {
        if (consultaId == Guid.Empty || !_porConsulta.TryGetValue(consultaId, out var conexiones))
        {
            return false;
        }

        return conexiones.Values.Any(entrada => entrada.EsEquipoFundacion);
    }

    public bool HaySolicitanteConectadoEnConsulta(Guid consultaId, Guid usuarioSolicitanteId)
    {
        if (consultaId == Guid.Empty
            || usuarioSolicitanteId == Guid.Empty
            || !_porConsulta.TryGetValue(consultaId, out var conexiones))
        {
            return false;
        }

        return conexiones.Values.Any(entrada => entrada.UsuarioId == usuarioSolicitanteId);
    }
}
