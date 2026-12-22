using System.Text.Json.Serialization;

namespace Ascenso.Contratos.Auditoria;

/// <summary>
/// Códigos de <see cref="HechoReportable.TipoHecho"/> publicados por MS-PRG hacia MS-AUD (RF-33A y RF-34).
/// </summary>
public static class TiposHechoReportableProgramas
{
    public const string ProductorProgramas = "ms-prg";

    public const string PresupuestoAsignado = "PRESUPUESTO_ASIGNADO";

    public const string FondoDonanteAsignado = "FONDO_DONANTE_ASIGNADO";
}

/// <summary>
/// Contrato local del payload <c>HechoReportable</c> consumido por MS-AUD (sin compartir ensamblados).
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
