namespace Ascenso.Auditoria.Domain.Historial.ObjetosValor;

/// <summary>
/// Códigos con los que MS-AUD proyecta en el historial del becario los hitos de seguimiento
/// académico que publica MS-BEC (BC-07): entrega del reporte, evaluación de permanencia y
/// consecuencia aplicada. Son hitos informativos: el estado vigente de la beca solo cambia con
/// los hechos <c>BECA</c> que MS-BEC publica en <c>HechoHistorialBecario</c>. Un llamado de
/// atención, por ejemplo, nunca se registra como suspensión.
/// </summary>
public static class HitosSeguimientoAcademico
{
    /// <summary>Tipo de entidad de la entrega del reporte académico del periodo.</summary>
    public const string TipoEntidadReporte = "REPORTE_ACADEMICO";

    /// <summary>Tipo de entidad de la evaluación de permanencia y su consecuencia.</summary>
    public const string TipoEntidadEvaluacion = "EVALUACION_PERMANENCIA";

    public const string EstadoEntregado = "ENTREGADO";

    public const string EstadoCumpleCondiciones = "CUMPLE_CONDICIONES";

    public const string EstadoNoCumpleCondiciones = "NO_CUMPLE_CONDICIONES";

    public const string EstadoConsecuenciaAplicada = "CONSECUENCIA_APLICADA";

    public const string MotivoEntregaEnPlazo = "ENTREGA_EN_PLAZO";

    public const string MotivoEntregaTardia = "ENTREGA_TARDIA";

    public const string MotivoSinConsecuencia = "SIN_CONSECUENCIA";

    /// <summary>Estado resultante de la evaluación de permanencia.</summary>
    public static string EstadoEvaluacion(bool cumpleCondiciones)
        => cumpleCondiciones ? EstadoCumpleCondiciones : EstadoNoCumpleCondiciones;

    /// <summary>Motivo de la entrega según si llegó después de la fecha límite.</summary>
    public static string MotivoEntrega(bool entregaTardia)
        => entregaTardia ? MotivoEntregaTardia : MotivoEntregaEnPlazo;

    /// <summary>Motivo de la evaluación: la consecuencia recomendada o ninguna.</summary>
    public static string MotivoEvaluacion(string? consecuenciaRecomendada)
        => string.IsNullOrWhiteSpace(consecuenciaRecomendada)
            ? MotivoSinConsecuencia
            : $"CONSECUENCIA_RECOMENDADA_{Normalizar(consecuenciaRecomendada)}";

    /// <summary>Motivo de la consecuencia aplicada (<c>LLAMADO_ATENCION</c>, <c>SUSPENSION</c> o <c>REVOCACION</c>).</summary>
    public static string MotivoConsecuencia(string consecuenciaAplicada)
        => $"CONSECUENCIA_{Normalizar(consecuenciaAplicada)}";

    private static string Normalizar(string codigo) => codigo.Trim().ToUpperInvariant();
}
