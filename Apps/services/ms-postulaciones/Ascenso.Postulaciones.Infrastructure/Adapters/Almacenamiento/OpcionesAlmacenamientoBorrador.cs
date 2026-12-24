using Microsoft.Extensions.Configuration;

namespace Ascenso.Postulaciones.Infrastructure.Adapters.Almacenamiento;

/// <summary>
/// Configuración del almacenamiento de documentos de soporte de postulación.
/// </summary>
public sealed class OpcionesAlmacenamientoBorrador
{
    public const string Seccion = "Almacenamiento";
    public const string ProveedorLocal = "Local";
    public const string ProveedorFirebase = "Firebase";

    public string Proveedor { get; init; } = ProveedorLocal;

    public OpcionesAlmacenamientoLocalBorrador Local { get; init; } = new();

    public OpcionesAlmacenamientoFirebaseBorrador Firebase { get; init; } = new();

    public static OpcionesAlmacenamientoBorrador Leer(IConfiguration configuracion)
    {
        ArgumentNullException.ThrowIfNull(configuracion);

        var seccion = configuracion.GetSection(Seccion);

        return new OpcionesAlmacenamientoBorrador
        {
            Proveedor = seccion["Proveedor"] ?? ProveedorLocal,
            Local = new OpcionesAlmacenamientoLocalBorrador
            {
                RutaBase = seccion["Local:RutaBase"] ?? "almacenamiento-postulaciones",
                UrlBase = VacioComoNulo(seccion["Local:UrlBase"])
            },
            Firebase = new OpcionesAlmacenamientoFirebaseBorrador
            {
                Bucket = seccion["Firebase:Bucket"] ?? string.Empty,
                RutaCredenciales = VacioComoNulo(seccion["Firebase:RutaCredenciales"]),
                EmulatorHost = VacioComoNulo(seccion["Firebase:EmulatorHost"]),
                EmulatorPublicHost = VacioComoNulo(seccion["Firebase:EmulatorPublicHost"])
            }
        };
    }

    private static string? VacioComoNulo(string? valor)
        => string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();
}

public sealed class OpcionesAlmacenamientoLocalBorrador
{
    public string RutaBase { get; init; } = "almacenamiento-postulaciones";

    public string? UrlBase { get; init; }
}

public sealed class OpcionesAlmacenamientoFirebaseBorrador
{
    public string Bucket { get; init; } = string.Empty;

    public string? RutaCredenciales { get; init; }

    public string? EmulatorHost { get; init; }

    public string? EmulatorPublicHost { get; init; }
}
