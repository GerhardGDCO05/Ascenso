using Ascenso.Plataforma.Application.Mensajeria.DTOs;
using Ascenso.Plataforma.Domain.Mensajeria.Enums;

namespace Ascenso.Plataforma.Application.Mensajeria.Interfaces;

/// <summary>
/// Puerto saliente para difundir mensajes y cambios de estado de una consulta en tiempo real (SignalR).
/// </summary>
public interface INotificadorTiempoRealConsulta
{
    Task NotificarMensajeRecibidoAsync(
        Guid consultaId,
        MensajeConsultaDto mensaje,
        EstadoConsulta estadoAnterior,
        EstadoConsulta estadoActual,
        int versionConsulta,
        DateTimeOffset fechaActualizacionUtc,
        CancellationToken ct = default);

    Task NotificarConsultaCerradaAsync(
        Guid consultaId,
        EstadoConsulta estadoAnterior,
        int versionConsulta,
        DateTimeOffset fechaCierreUtc,
        CancellationToken ct = default);
}
