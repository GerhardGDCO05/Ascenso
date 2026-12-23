namespace Ascenso.Auditoria.Domain.Historial.ObjetosValor;

/// <summary>
/// Códigos con los que MS-AUD proyecta en el historial del becario los hitos de pausa
/// o aplazamiento que publica MS-BEC (RF-27). Los estados reproducen <c>EstadoPausa</c>
/// de MS-BEC; los motivos son etiquetas controladas, nunca el texto libre de la solicitud.
/// </summary>
public static class HitosPausaBeca
{
    /// <summary>Tipo de entidad de los hitos de pausa en <c>evento_historial_becario</c>.</summary>
    public const string TipoEntidad = "PAUSA_APLAZAMIENTO";

    public const string EstadoSolicitada = "SOLICITADA";

    public const string EstadoAprobadaActiva = "APROBADA_ACTIVA";

    public const string EstadoReactivada = "REACTIVADA";

    public const string MotivoAprobacion = "PAUSA_APROBADA_DESEMBOLSOS_DETENIDOS";

    public const string MotivoReactivacion = "REACTIVACION_CON_EVALUACION_FAVORABLE";

    /// <summary>
    /// Autor registrado cuando el contrato no informa usuario. Los eventos de pausa de MS-BEC
    /// no transportan el autor; el coordinador que decide queda en el hecho de la beca
    /// (<c>ACTIVA → SUSPENDIDA</c>) que MS-BEC publica con la misma correlación.
    /// </summary>
    public static readonly Guid AutorSistemaMsBec = new("01950000-0000-7000-8000-00000000b3c0");

    /// <summary>Motivo de la solicitud según el tipo (<c>PAUSA</c> o <c>APLAZAMIENTO</c>).</summary>
    public static string MotivoSolicitud(string tipoPausa)
        => $"SOLICITUD_{tipoPausa?.Trim().ToUpperInvariant()}";
}
