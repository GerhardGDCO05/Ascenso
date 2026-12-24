namespace Ascenso.Auditoria.Infrastructure.Adapters.Mensajeria;

/// <summary>
/// Datos de conexión a RabbitMQ (sección <c>RabbitMq</c> de la configuración).
/// </summary>
public sealed record class OpcionesRabbitMq
{
    public string Host { get; init; } = "localhost";

    public ushort Puerto { get; init; } = 5672;

    public string VirtualHost { get; init; } = "/";

    public string Usuario { get; init; } = "guest";

    public string Clave { get; init; } = "guest";
}
