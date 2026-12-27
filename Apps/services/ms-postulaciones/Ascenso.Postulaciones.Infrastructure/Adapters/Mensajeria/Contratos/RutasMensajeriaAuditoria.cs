namespace Ascenso.Postulaciones.Infrastructure.Adapters.Mensajeria.Contratos;

/// <summary>
/// Nombres de exchanges RabbitMQ y constantes de contrato compartidas con <c>MS-AUD</c>
/// (<c>RF-34</c>, <c>RF-35</c>, <c>RF-39</c>, <c>RF-40</c>).
/// </summary>
public static class RutasMensajeriaAuditoria
{
    public const string ExchangeDecisionAuditable = "Ascenso.Auditoria:DecisionAuditable";

    public const string ExchangeHechoReportable = "Ascenso.Auditoria:HechoReportable";

    public const string NombreProductor = "ms-postulaciones";

    public const string TipoHechoPostulacionRecibida = "POSTULACION_RECIBIDA";
}
