using Microsoft.Extensions.Configuration;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Referencias;

public sealed class OpcionesServicioReferencia
{
    public bool Habilitado { get; set; }

    public string UrlBase { get; set; } = string.Empty;

    public bool UsaServiceToken { get; set; }

    public int TimeoutSegundos { get; set; } = 3;
}

/// <summary>
/// Configuración de clientes internos hacia <c>MS-POS</c> y <c>MS-BEC</c> para validar titularidad (RF-32).
/// </summary>
public sealed class OpcionesReferenciasExternas
{
    public const string SeccionPostulaciones = "ServiciosExternos:Postulaciones";
    public const string SeccionBecas = "ServiciosExternos:Becas";

    public OpcionesServicioReferencia Postulaciones { get; set; } = new()
    {
        UrlBase = "http://localhost:5001",
        TimeoutSegundos = 3
    };

    public OpcionesServicioReferencia Becas { get; set; } = new()
    {
        UrlBase = "http://localhost:5003",
        TimeoutSegundos = 3
    };

    public static OpcionesReferenciasExternas Leer(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var opciones = new OpcionesReferenciasExternas();
        configuration.GetSection(SeccionPostulaciones).Bind(opciones.Postulaciones);
        configuration.GetSection(SeccionBecas).Bind(opciones.Becas);

        if (opciones.Postulaciones.TimeoutSegundos <= 0)
        {
            opciones.Postulaciones.TimeoutSegundos = 3;
        }

        if (opciones.Becas.TimeoutSegundos <= 0)
        {
            opciones.Becas.TimeoutSegundos = 3;
        }

        return opciones;
    }
}
