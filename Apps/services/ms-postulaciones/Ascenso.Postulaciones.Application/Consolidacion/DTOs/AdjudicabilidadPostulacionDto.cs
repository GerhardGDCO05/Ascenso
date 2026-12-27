using System.Text.Json.Serialization;

namespace Ascenso.Postulaciones.Application.Consolidacion.DTOs;

public sealed record class AdjudicabilidadPostulacionDto(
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
    Guid? ProgramaBecaId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? PeriodoAcademicoId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? UniversidadAliadaId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? CarreraId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? PostulanteEstudianteId = null,
    string? NombreEstudiante = null,
    string? NumeroDocumentoEstudiante = null);
