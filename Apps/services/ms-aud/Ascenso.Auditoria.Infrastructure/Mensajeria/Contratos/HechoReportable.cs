using System.Text.Json.Serialization;

namespace Ascenso.Contratos.Auditoria;

/// <summary>
/// Payload que MS-POS, MS-BEC y MS-PRG publican para la reportería de MS-AUD (RF-33 y
/// RF-34). Solo lleva identificadores, dimensiones, montos, el código del rango de ingreso
/// y el promedio académico: ningún dato personal ni el ingreso exacto.
/// </summary>
public sealed record HechoReportable(
    [property: JsonPropertyName("tipoHecho")] string TipoHecho,
    [property: JsonPropertyName("programaBecaId")] Guid ProgramaBecaId,
    [property: JsonPropertyName("periodoAcademicoId")] Guid PeriodoAcademicoId,
    [property: JsonPropertyName("universidadAliadaId")] Guid? UniversidadAliadaId,
    [property: JsonPropertyName("carreraId")] Guid? CarreraId,
    [property: JsonPropertyName("postulanteEstudianteId")] Guid? PostulanteEstudianteId,
    [property: JsonPropertyName("becaId")] Guid? BecaId,
    [property: JsonPropertyName("monto")] decimal? Monto,
    [property: JsonPropertyName("moneda")] string? Moneda,
    [property: JsonPropertyName("donanteId")] Guid? DonanteId = null,
    [property: JsonPropertyName("rangoIngresoFamiliar")] string? RangoIngresoFamiliar = null,
    [property: JsonPropertyName("promedioAcademico")] decimal? PromedioAcademico = null);
