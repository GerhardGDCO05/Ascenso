using Microsoft.Extensions.Configuration;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Correo;

/// <summary>
/// Configuración SMTP para el envío de correos electrónicos desde <c>MS-PLT</c>.
/// </summary>
public sealed class OpcionesSmtp
{
    public const string Seccion = "Smtp";

    public bool Habilitado { get; set; }

    public string Host { get; set; } = "localhost";

    public int Puerto { get; set; } = 25;

    public bool UsarSsl { get; set; }

    public string? Usuario { get; set; }

    public string? Contrasena { get; set; }

    public string RemitenteDireccion { get; set; } = "notificaciones@ascenso.edu";

    public string RemitenteNombre { get; set; } = "Plataforma ASCENSO";

    public int TimeoutSegundos { get; set; } = 10;

    public static OpcionesSmtp Leer(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var opciones = new OpcionesSmtp();
        configuration.GetSection(Seccion).Bind(opciones);
        return opciones;
    }
}
