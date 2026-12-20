using Ascenso.Plataforma.Application.Mensajeria.DTOs;
using Ascenso.Plataforma.Application.Mensajeria.Interfaces;
using Ascenso.Plataforma.Application.Mensajeria.Servicios;
using Ascenso.Plataforma.Domain.Mensajeria.Enums;
using Microsoft.AspNetCore.SignalR;

namespace Ascenso.Plataforma.Api.Hubs;

/// <summary>
/// Implementación SignalR del puerto <see cref="INotificadorTiempoRealConsulta"/>.
/// Difunde mensajes y transiciones de estado exclusivamente al grupo autorizado de la consulta.
/// </summary>
public sealed class NotificadorTiempoRealConsultasSignalR : INotificadorTiempoRealConsulta
{
    private readonly IHubContext<ConsultasHub> _hubContext;

    public NotificadorTiempoRealConsultasSignalR(IHubContext<ConsultasHub> hubContext)
    {
        ArgumentNullException.ThrowIfNull(hubContext);
        _hubContext = hubContext;
    }

    public async Task NotificarMensajeRecibidoAsync(
        Guid consultaId,
        MensajeConsultaDto mensaje,
        EstadoConsulta estadoAnterior,
        EstadoConsulta estadoActual,
        int versionConsulta,
        DateTimeOffset fechaActualizacionUtc,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(mensaje);

        var grupo = _hubContext.Clients.Group(ConsultasHub.NombreGrupo(consultaId));

        if (estadoAnterior != estadoActual)
        {
            var cambioEstado = new EstadoConsultaActualizadoDto(
                consultaId,
                ConsultaMapeador.FormatearEstado(estadoAnterior),
                ConsultaMapeador.FormatearEstado(estadoActual),
                fechaActualizacionUtc,
                versionConsulta);

            await grupo.SendAsync(ConsultasHub.EventoEstadoConsultaActualizado, cambioEstado, ct);
        }

        await grupo.SendAsync(ConsultasHub.EventoMensajeRecibido, mensaje, ct);
    }

    public async Task NotificarConsultaCerradaAsync(
        Guid consultaId,
        EstadoConsulta estadoAnterior,
        int versionConsulta,
        DateTimeOffset fechaCierreUtc,
        CancellationToken ct = default)
    {
        var grupo = _hubContext.Clients.Group(ConsultasHub.NombreGrupo(consultaId));
        var cambioEstado = new EstadoConsultaActualizadoDto(
            consultaId,
            ConsultaMapeador.FormatearEstado(estadoAnterior),
            ConsultaMapeador.EstadoCerrada,
            fechaCierreUtc,
            versionConsulta);

        await grupo.SendAsync(ConsultasHub.EventoEstadoConsultaActualizado, cambioEstado, ct);
    }
}
