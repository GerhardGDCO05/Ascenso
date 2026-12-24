namespace Ascenso.Auditoria.Infrastructure.Adapters.Mensajeria;

/// <summary>
/// Nombres de intercambios y colas de RabbitMQ usados por MS-AUD.
/// </summary>
public static class NombresMensajeria
{
    public const string IntercambioDecisionAuditable = "Ascenso.Auditoria:DecisionAuditable";

    public const string ColaRegistroAuditoria = "ms-aud.registro-auditoria";

    /// <summary>Intercambio publicado por MS-BEC con cada hecho del historial (RF-28).</summary>
    public const string IntercambioHechoHistorialBecario = "Ascenso.Becas:HechoHistorialBecario";

    public const string ColaHistorialBecario = "ms-aud.historial-becario";

    /// <summary>Intercambios de MS-BEC con los hitos de pausa o aplazamiento (RF-27).</summary>
    public static readonly IReadOnlyList<string> IntercambiosPausaBeca =
    [
        "Ascenso.Becas:PausaBecaSolicitada",
        "Ascenso.Becas:PausaBecaAprobada",
        "Ascenso.Becas:BecaReactivadaTrasPausa",
    ];

    public const string ColaPausasBeca = "ms-aud.pausas-beca";

    /// <summary>Intercambio donde MS-POS, MS-BEC y MS-PRG publican hechos de reportería (RF-34).</summary>
    public const string IntercambioHechoReportable = "Ascenso.Auditoria:HechoReportable";

    public const string ColaReporteInstitucional = "ms-aud.reporte-institucional";
}
