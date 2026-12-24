namespace Ascenso.Becas.Domain.Ports;

/// <summary>
/// Respuesta del servicio de postulaciones sobre la adjudicabilidad. Incluye
/// los datos mínimos para crear la beca y la carta de otorgamiento sin exponer
/// información socioeconómica.
/// </summary>
public sealed record ResultadoAdjudicabilidad(
    Guid PostulacionId,
    Guid ConvocatoriaOrigenId,
    bool Adjudicable,
    string? MotivoNoAdjudicable,
    string EstadoConfirmacionRanking,
    string? Clasificacion,
    int? PosicionRanking,
    decimal? MontoEstimadoBeca,
    DateTimeOffset? FechaConfirmacionRanking,
    bool PromovidaDeListaEspera = false,
    string? EstadoListaEspera = null,
    int? PosicionListaEspera = null,
    DateTimeOffset? FechaPromocionListaEspera = null,
    Guid? ProgramaBecaId = null)
{
    public Guid PeriodoAcademicoId { get; init; }

    public string PeriodoCodigo { get; init; } = string.Empty;

    public Guid UniversidadAliadaId { get; init; }

    public Guid CarreraId { get; init; }

    public Guid PostulanteEstudianteId { get; init; }

    public string NombreEstudiante { get; init; } = string.Empty;

    public string NumeroDocumentoEstudiante { get; init; } = string.Empty;

    public ResultadoAdjudicabilidad(
        Guid postulacionId,
        bool adjudicable,
        Guid programaBecaId,
        Guid periodoAcademicoId,
        string periodoCodigo,
        Guid universidadAliadaId,
        Guid carreraId,
        Guid postulanteEstudianteId,
        string nombreEstudiante,
        string numeroDocumentoEstudiante,
        Guid convocatoriaOrigenId,
        string? motivoNoAdjudicable = null)
        : this(
            postulacionId,
            convocatoriaOrigenId,
            adjudicable,
            motivoNoAdjudicable,
            string.Empty,
            null,
            null,
            null,
            null,
            false,
            null,
            null,
            null,
            programaBecaId == Guid.Empty ? null : programaBecaId)
    {
        PeriodoAcademicoId = periodoAcademicoId;
        PeriodoCodigo = periodoCodigo;
        UniversidadAliadaId = universidadAliadaId;
        CarreraId = carreraId;
        PostulanteEstudianteId = postulanteEstudianteId;
        NombreEstudiante = nombreEstudiante;
        NumeroDocumentoEstudiante = numeroDocumentoEstudiante;
    }
}
