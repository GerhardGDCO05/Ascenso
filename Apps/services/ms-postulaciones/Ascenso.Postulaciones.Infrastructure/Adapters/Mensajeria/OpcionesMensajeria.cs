using Microsoft.Extensions.Configuration;

namespace Ascenso.Postulaciones.Infrastructure.Adapters.Mensajeria;

/// <summary>
/// Opciones de configuración de RabbitMQ/MassTransit para la publicación asíncrona de eventos de integración.
/// </summary>
public sealed class OpcionesMensajeria
{
    public const string Seccion = "Mensajeria";

    public bool Habilitada { get; set; }

    public string Host { get; set; } = "localhost";

    public ushort Puerto { get; set; } = 5672;

    public string VirtualHost { get; set; } = "/";

    public string Usuario { get; set; } = "guest";

    public string Contrasena { get; set; } = "guest";

    public static OpcionesMensajeria Leer(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var opciones = new OpcionesMensajeria();
        configuration.GetSection(Seccion).Bind(opciones);
        return opciones;
    }
}
