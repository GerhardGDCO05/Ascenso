namespace Ascenso.Becas.Infrastructure.Adapters.Mensajeria;

/// <summary>
/// Configuración del transporte RabbitMQ para eventos salientes.
/// </summary>
public sealed class RabbitMqOptions
{
    public bool Habilitada { get; init; } = true;

    public string Host { get; init; } = "localhost";

    public ushort Port { get; init; } = 5672;

    public string VirtualHost { get; init; } = "/";

    public string Username { get; init; } = "guest";

    public string Password { get; init; } = "guest";

}

/// <summary>
/// Nombre estable de los intercambios salientes de MS-BEC.
/// </summary>
public static class NombresMensajeria
{
    public const string PrefijoIntercambioSalida = "Ascenso.Becas:";

    public static string IntercambioSalida(string evento)
        => $"{PrefijoIntercambioSalida}{evento}";
}
