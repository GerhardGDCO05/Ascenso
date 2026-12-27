namespace Ascenso.Plataforma.Application.Identidad.Comandos.ProcesarBecaActivada;

/// <summary>
/// Comando interno disparado al consumir el evento de integración <c>BecaActivada</c> de <c>MS-BEC</c>.
/// </summary>
public sealed record ProcesarBecaActivadaCommand(
    Guid EventId,
    Guid CorrelationId,
    Guid BecaId,
    Guid OfertaId,
    Guid PostulacionId,
    Guid ProgramaBecaId,
    Guid PeriodoAcademicoId,
    Guid? PostulanteEstudianteId);

/// <summary>
/// Resultado del procesamiento idempotente de <c>BecaActivada</c>.
/// </summary>
public sealed record ProcesarBecaActivadaResultado(
    bool Procesado,
    bool OmitidoPorDuplicado,
    bool RolAsignado,
    string? CodigoAdvertencia = null)
{
    public const string AdvertenciaPostulanteAusente = "POSTULANTE_ID_AUSENTE";
    public const string AdvertenciaUsuarioNoEncontrado = "USUARIO_KEYCLOAK_NO_ENCONTRADO";
}
