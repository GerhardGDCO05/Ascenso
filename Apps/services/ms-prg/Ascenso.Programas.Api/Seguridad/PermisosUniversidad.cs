namespace Ascenso.Programas.Api.Seguridad;

/// <summary>
/// Catálogo de permisos PBAC usados por el módulo de universidades aliadas.
/// </summary>
public static class PermisosUniversidad
{
    public const string Prefijo = "universidades:";

    public const string Leer = Prefijo + "leer";

    public static bool EsPoliticaUniversidad(string? politica)
        => !string.IsNullOrWhiteSpace(politica)
            && politica.StartsWith(Prefijo, StringComparison.OrdinalIgnoreCase);
}
