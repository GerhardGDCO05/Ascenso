namespace Ascenso.Auditoria.Infrastructure.Adapters.Mensajeria;

/// <summary>
/// Nombres de intercambios y colas de RabbitMQ usados por MS-AUD.
/// </summary>
public static class NombresMensajeria
{
    public const string IntercambioSeguridadOtp = "Ascenso.Plataforma:EventoSeguridadOTP";
    public const string ColaSeguridadOtp = "ms-aud.seguridad-otp";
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

    /// <summary>Intercambios de MS-BEC con los hitos de seguimiento académico (BC-07).</summary>
    public static readonly IReadOnlyList<string> IntercambiosSeguimientoAcademico =
    [
        "Ascenso.Becas:ReporteAcademicoEntregado",
        "Ascenso.Becas:EvaluacionPermanenciaRegistrada",
        "Ascenso.Becas:ConsecuenciaPermanenciaAplicada",
    ];

    public const string ColaSeguimientoAcademico = "ms-aud.seguimiento-academico";

    /// <summary>Intercambio donde MS-POS, MS-BEC y MS-PRG publican hechos de reportería (RF-34).</summary>
    public const string IntercambioHechoReportable = "Ascenso.Auditoria:HechoReportable";

    public const string ColaReporteInstitucional = "ms-aud.reporte-institucional";

    /// <summary>Cola dedicada para las proyecciones en tiempo real de indicadores de Dirección (RF-40).</summary>
    public const string ColaIndicadoresDireccion = "ms-aud.indicadores-direccion";

    /// <summary>Los cinco intercambios existentes en MS-AUD que alimentan RF-40.</summary>
    public static readonly IReadOnlyList<string> IntercambiosIndicadoresDireccion =
    [
        IntercambioHechoReportable,
        IntercambioHechoHistorialBecario,
        "Ascenso.Becas:ReporteAcademicoEntregado",
        "Ascenso.Becas:EvaluacionPermanenciaRegistrada",
        "Ascenso.Becas:ConsecuenciaPermanenciaAplicada",
    ];
}
