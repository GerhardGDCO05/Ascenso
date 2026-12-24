namespace Ascenso.Plataforma.Application.Comunicaciones.DTOs;

/// <summary>
/// Resultado observable del procesamiento idempotente de un evento académico de <c>MS-BEC</c>.
/// </summary>
public sealed record ResultadoProcesamientoEventoAcademico(
    bool Procesado,
    bool OmitidoPorDuplicado,
    int PlazosCerrados,
    int NotificacionesGeneradas,
    bool OmitidoPorCorrelacion = false,
    string? CodigoAdvertencia = null)
{
    public const string AdvertenciaDestinatarioNoResoluble = "DESTINATARIO_NO_RESOLUBLE";
    public const string AdvertenciaSinCoordinadoresActivos = "SIN_COORDINADORES_ACTIVOS";
    public const string AdvertenciaProgramaBecaNoInformado = "PROGRAMA_BECA_NO_INFORMADO";
    public const string AdvertenciaConsecuenciaNoReconocida = "CONSECUENCIA_NO_RECONOCIDA";
}
