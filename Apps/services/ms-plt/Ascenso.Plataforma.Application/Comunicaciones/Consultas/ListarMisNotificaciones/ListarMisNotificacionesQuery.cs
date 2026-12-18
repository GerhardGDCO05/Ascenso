namespace Ascenso.Plataforma.Application.Comunicaciones.Consultas.ListarMisNotificaciones;

public sealed record ListarMisNotificacionesQuery(
    bool SoloNoLeidas = false,
    int Pagina = 1,
    int TamanoPagina = 20);
