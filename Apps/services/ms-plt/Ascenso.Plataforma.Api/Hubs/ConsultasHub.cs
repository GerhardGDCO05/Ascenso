using System.Security.Claims;
using Ascenso.Plataforma.Api.Seguridad;
using Ascenso.Plataforma.Application.Interfaces;
using Ascenso.Plataforma.Application.Mensajeria.Comandos.CerrarConsulta;
using Ascenso.Plataforma.Application.Mensajeria.Comandos.EnviarMensajeConsulta;
using Ascenso.Plataforma.Application.Mensajeria.Comandos.ResponderConsultaEquipo;
using Ascenso.Plataforma.Application.Mensajeria.Consultas.ObtenerConsulta;
using Ascenso.Plataforma.Application.Mensajeria.Consultas.ObtenerConsultaEquipo;
using Ascenso.Plataforma.Application.Mensajeria.DTOs;
using Ascenso.Plataforma.Application.Mensajeria.Interfaces;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Rbac.Servicios;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Ascenso.Plataforma.Api.Hubs;

/// <summary>
/// Hub de SignalR para mensajería en tiempo real entre postulantes/becarios y el equipo de la Fundación (RF-32).
/// Autenticado por JWT de Keycloak con validación de titularidad (solicitante) o PBAC + 2FA + alcance (equipo).
/// </summary>
[Authorize]
public sealed class ConsultasHub : Hub
{
    public const string Ruta = "/hubs/consultas";
    public const string EventoMensajeRecibido = "MensajeRecibido";
    public const string EventoEstadoConsultaActualizado = "EstadoConsultaActualizado";

    private readonly ObtenerConsultaQueryHandler _obtenerConsultaHandler;
    private readonly EnviarMensajeConsultaCommandHandler _enviarMensajeHandler;
    private readonly ObtenerConsultaEquipoQueryHandler _obtenerConsultaEquipoHandler;
    private readonly ResponderConsultaEquipoCommandHandler _responderEquipoHandler;
    private readonly CerrarConsultaCommandHandler _cerrarConsultaHandler;
    private readonly IUsuarioActual _usuarioActual;
    private readonly IRegistroPresenciaConsultas _registroPresencia;
    private readonly OpcionesSeguridadPlataforma _opcionesSeguridad;

    public ConsultasHub(
        ObtenerConsultaQueryHandler obtenerConsultaHandler,
        EnviarMensajeConsultaCommandHandler enviarMensajeHandler,
        ObtenerConsultaEquipoQueryHandler obtenerConsultaEquipoHandler,
        ResponderConsultaEquipoCommandHandler responderEquipoHandler,
        CerrarConsultaCommandHandler cerrarConsultaHandler,
        IUsuarioActual usuarioActual,
        IRegistroPresenciaConsultas registroPresencia,
        OpcionesSeguridadPlataforma opcionesSeguridad)
    {
        ArgumentNullException.ThrowIfNull(obtenerConsultaHandler);
        ArgumentNullException.ThrowIfNull(enviarMensajeHandler);
        ArgumentNullException.ThrowIfNull(obtenerConsultaEquipoHandler);
        ArgumentNullException.ThrowIfNull(responderEquipoHandler);
        ArgumentNullException.ThrowIfNull(cerrarConsultaHandler);
        ArgumentNullException.ThrowIfNull(usuarioActual);
        ArgumentNullException.ThrowIfNull(registroPresencia);
        ArgumentNullException.ThrowIfNull(opcionesSeguridad);

        _obtenerConsultaHandler = obtenerConsultaHandler;
        _enviarMensajeHandler = enviarMensajeHandler;
        _obtenerConsultaEquipoHandler = obtenerConsultaEquipoHandler;
        _responderEquipoHandler = responderEquipoHandler;
        _cerrarConsultaHandler = cerrarConsultaHandler;
        _usuarioActual = usuarioActual;
        _registroPresencia = registroPresencia;
        _opcionesSeguridad = opcionesSeguridad;
    }

    public static string NombreGrupo(Guid consultaId)
        => $"consulta:{consultaId:D}";

    public async Task UnirseAConsulta(Guid consultaId)
    {
        using var _ = ContextoPrincipalSignalR.Usar(Context.User);

        var esEquipo = false;

        try
        {
            await _obtenerConsultaHandler.EjecutarAsync(
                new ObtenerConsultaQuery(consultaId),
                Context.ConnectionAborted);
        }
        catch (AccesoConsultaDenegadoException)
        {
            if (!TienePermisoAtencionMensajeria(Context.User))
            {
                throw new HubException(AccesoConsultaDenegadoException.CodigoError);
            }

            ValidarSegundoFactorEquipo();

            try
            {
                await _obtenerConsultaEquipoHandler.EjecutarAsync(
                    new ObtenerConsultaEquipoQuery(consultaId),
                    Context.ConnectionAborted);
                esEquipo = true;
            }
            catch (DomainException ex)
            {
                throw new HubException(ex.Codigo);
            }
        }
        catch (DomainException ex)
        {
            throw new HubException(ex.Codigo);
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, NombreGrupo(consultaId), Context.ConnectionAborted);
        _registroPresencia.RegistrarConexion(Context.ConnectionId, consultaId, _usuarioActual.UsuarioId, esEquipo);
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
            throw CrearHubExceptionValidacion(ex);
        }
    }

    public async Task<MensajeConsultaDto> ResponderComoEquipo(
        Guid consultaId,
        string contenido,
        int? versionEsperada = null)
    {
        using var _ = ContextoPrincipalSignalR.Usar(Context.User);

        if (!TienePermisoAtencionMensajeria(Context.User))
        {
            throw new HubException(AccesoConsultaDenegadoException.CodigoError);
        }

        ValidarSegundoFactorEquipo();

        try
        {
            return await _responderEquipoHandler.EjecutarAsync(
                new ResponderConsultaEquipoCommand(consultaId, contenido, versionEsperada),
                Context.ConnectionAborted);
        }
        catch (DomainException ex)
        {
            throw new HubException(ex.Codigo);
        }
        catch (ValidationException ex)
        {
            throw CrearHubExceptionValidacion(ex);
        }
    }

    public async Task<ConsultaDetalleEquipoDto> CerrarConsultaComoEquipo(
        Guid consultaId,
        int? versionEsperada = null,
        string? notaInterna = null)
    {
        using var _ = ContextoPrincipalSignalR.Usar(Context.User);

        if (!TienePermisoAtencionMensajeria(Context.User))
        {
            throw new HubException(AccesoConsultaDenegadoException.CodigoError);
        }

        ValidarSegundoFactorEquipo();

        try
        {
            return await _cerrarConsultaHandler.EjecutarAsync(
                new CerrarConsultaCommand(consultaId, versionEsperada, notaInterna),
                Context.ConnectionAborted);
        }
        catch (DomainException ex)
        {
            throw new HubException(ex.Codigo);
        }
        catch (ValidationException ex)
        {
            throw CrearHubExceptionValidacion(ex);
        }
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        _registroPresencia.DesregistrarConexion(Context.ConnectionId);
        return base.OnDisconnectedAsync(exception);
    }

    private void ValidarSegundoFactorEquipo()
    {
        if (!_opcionesSeguridad.Validar2Fa)
        {
            return;
        }

        if (Context.User is null || !VerificadorSegundoFactorJwt.TieneSegundoFactorActivo(Context.User))
        {
            throw new HubException(SegundoFactorRequeridoException.CodigoError);
        }
    }

    private static bool TienePermisoAtencionMensajeria(ClaimsPrincipal? usuario)
        => usuario is not null
            && PoliticasPermisosPlataforma.TieneRolAdministrativo(usuario)
            && (PoliticasPermisosPlataforma.TienePermiso(
                    usuario,
                    CatalogoRbacSistema.PermisoMensajeriaAtenderPostulaciones)
                || PoliticasPermisosPlataforma.TienePermiso(
                    usuario,
                    CatalogoRbacSistema.PermisoMensajeriaAtenderBecas));

    private static HubException CrearHubExceptionValidacion(ValidationException ex)
    {
        var codigo = ex.Errors
            .Select(e => e.ErrorCode)
            .FirstOrDefault(c => !string.IsNullOrWhiteSpace(c))
            ?? MensajeConsultaInvalidoException.CodigoError;

        return new HubException(codigo);
    }
}
