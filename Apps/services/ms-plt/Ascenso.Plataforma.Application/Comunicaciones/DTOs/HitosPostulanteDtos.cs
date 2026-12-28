namespace Ascenso.Plataforma.Application.Comunicaciones.DTOs;

/// <summary>
/// Resultado observable del procesamiento idempotente de un hito del postulante o becario (RF-29 / RF-30).
/// </summary>
public sealed record ResultadoProcesamientoHitoPostulante(
    bool Procesado,
    bool OmitidoPorDuplicado,
    int NotificacionesGeneradas,
    int PlazosRegistrados,
    int PlazosCerrados,
    string? CodigoAdvertencia = null)
{
    public const string AdvertenciaHitoSinNotificacion = "HITO_SIN_NOTIFICACION";
    public const string AdvertenciaUsuarioNoResuelto = "USUARIO_NO_RESUELTO";
    public const string AdvertenciaUsuarioSinCorreo = "USUARIO_SIN_CORREO";

    public static ResultadoProcesamientoHitoPostulante Duplicado() =>
        new(Procesado: false, OmitidoPorDuplicado: true, 0, 0, 0);
}
