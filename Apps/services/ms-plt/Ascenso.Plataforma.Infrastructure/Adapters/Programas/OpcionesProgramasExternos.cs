using Microsoft.Extensions.Configuration;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Programas;

/// <summary>
/// Configuración del cliente interno hacia <c>MS-PRG</c> para validar programas existentes.
/// </summary>
public sealed class OpcionesProgramasExternos
{
    public const string Seccion = "ServiciosExternos:Programas";

    public bool Habilitado { get; set; }

    public string UrlBase { get; set; } = "http://localhost:5002";

    public bool UsaServiceToken { get; set; }

    public int TimeoutSegundos { get; set; } = 3;

    public static OpcionesProgramasExternos Leer(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var opciones = new OpcionesProgramasExternos();
        configuration.GetSection(Seccion).Bind(opciones);

        if (opciones.TimeoutSegundos <= 0)
        {
            opciones.TimeoutSegundos = 3;
        }

        return opciones;
    }
}
