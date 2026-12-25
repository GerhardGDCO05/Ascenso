using Ascenso.Auditoria.Api.Seguridad;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Ascenso.Auditoria.Api.Hubs;

/// <summary>
/// Hub SignalR que difunde señales ligeras de actualización del panel de Dirección (RF-40 / HU 40.1).
/// Protegido con <c>PoliticaIndicadoresDireccion</c> (<c>reportes:leer_institucional</c> + 2FA).
/// </summary>
[Authorize(Policy = PoliticasIndicadoresDireccion.PoliticaIndicadoresDireccion)]
public sealed class IndicadoresDireccionHub : Hub
{
    public const string Ruta = "/hubs/indicadores-direccion";

    public const string EventoIndicadoresActualizados = "IndicadoresDireccionActualizados";
}
