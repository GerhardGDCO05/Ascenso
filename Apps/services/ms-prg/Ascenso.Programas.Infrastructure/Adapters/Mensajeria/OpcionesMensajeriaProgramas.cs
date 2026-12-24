namespace Ascenso.Programas.Infrastructure.Adapters.Mensajeria;

public sealed class OpcionesMensajeriaProgramas
{
    public const string Seccion = "Mensajeria";
    public const string TransporteRabbitMq = "RabbitMq";
    public const string TransporteInMemory = "InMemory";

    public string Transporte { get; set; } = TransporteInMemory;
}

public sealed class OpcionesRabbitMqProgramas
{
    public const string Seccion = "RabbitMq";

    public string Host { get; set; } = string.Empty;

    public ushort Port { get; set; } = 5672;

    public string VirtualHost { get; set; } = "/";

    public string Username { get; set; } = string.Empty;

    public string Password { get; set; } = string.Empty;
}
