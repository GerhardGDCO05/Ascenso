using Ascenso.Plataforma.Api.Seguridad;
using Ascenso.Plataforma.Application.Mensajeria.Comandos.EnviarMensajeConsulta;
using Ascenso.Plataforma.Application.Mensajeria.Consultas.ObtenerConsulta;
using Ascenso.Plataforma.Application.Mensajeria.DTOs;
using Ascenso.Plataforma.Application.Mensajeria.Interfaces;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Rbac.Servicios;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Ascenso.Plataforma.Api.Hubs;

/// <summary>
/// Hub de SignalR para mensajería en tiempo real del lado postulante/becario (RF-32).
/// Autenticado por JWT de Keycloak y con validación estricta de titularidad en cada método.
/// </summary>
[Authorize]
public sealed class ConsultasHub : Hub
{
    public const string Ruta = "/hubs/consultas";
    public const string EventoMensajeRecibido = "MensajeRecibido";
    public const string EventoEstadoConsultaActualizado = "EstadoConsultaActualizado";

    private readonly ObtenerConsultaQueryHandler _obtenerConsultaHandler;
    private readonly EnviarMensajeConsultaCommandHandler _enviarMensajeHandler;
    private readonly IRegistroPresenciaConsultas _registroPresencia;

    public ConsultasHub(
        ObtenerConsultaQueryHandler obtenerConsultaHandler,
        EnviarMensajeConsultaCommandHandler enviarMensajeHandler,
        IRegistroPresenciaConsultas registroPresencia)
    {
        ArgumentNullException.ThrowIfNull(obtenerConsultaHandler);
        ArgumentNullException.ThrowIfNull(enviarMensajeHandler);
        ArgumentNullException.ThrowIfNull(registroPresencia);

        _obtenerConsultaHandler = obtenerConsultaHandler;
        _enviarMensajeHandler = enviarMensajeHandler;
        _registroPresencia = registroPresencia;
    }

    public static string NombreGrupo(Guid consultaId)
        => $"consulta:{consultaId:D}";

    public async Task UnirseAConsulta(Guid consultaId)
    {
        using var _ = ContextoPrincipalSignalR.Usar(Context.User);

        try
        {
            await _obtenerConsultaHandler.EjecutarAsync(
                new ObtenerConsultaQuery(consultaId),
                Context.ConnectionAborted);
        }
        catch (DomainException ex)
        {
            throw new HubException(ex.Codigo);
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, NombreGrupo(consultaId), Context.ConnectionAborted);

        var esEquipo = Context.User is not null
            && (PoliticasPermisosPlataforma.TienePermiso(
                    Context.User,
                    CatalogoRbacSistema.PermisoMensajeriaAtenderPostulaciones)
                || PoliticasPermisosPlataforma.TienePermiso(
                    Context.User,
                    CatalogoRbacSistema.PermisoMensajeriaAtenderBecas));

        _registroPresencia.RegistrarConexion(Context.ConnectionId, consultaId, esEquipo);
    }

    public async Task SalirDeConsulta(Guid consultaId)
    {
        _registroPresencia.DesregistrarConexionDeConsulta(Context.ConnectionId, consultaId);
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, NombreGrupo(consultaId), Context.ConnectionAborted);
    }

    public async Task<MensajeConsultaDto> EnviarMensaje(Guid consultaId, string contenido)
    {
        using var _ = ContextoPrincipalSignalR.Usar(Context.User);

        try
        {
            return await _enviarMensajeHandler.EjecutarAsync(
                new EnviarMensajeConsultaCommand(consultaId, contenido),
                Context.ConnectionAborted);
        }
        catch (DomainException ex)
        {
            throw new HubException(ex.Codigo);
        }
        catch (ValidationException ex)
        {
            var codigo = ex.Errors
                .Select(e => e.ErrorCode)
                .FirstOrDefault(c => !string.IsNullOrWhiteSpace(c))
                ?? MensajeConsultaInvalidoException.CodigoError;

            throw new HubException(codigo);
        }
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        _registroPresencia.DesregistrarConexion(Context.ConnectionId);
        return base.OnDisconnectedAsync(exception);
    }
}
