namespace Ascenso.Programas.Api.Seguridad;

/// <summary>
/// Catálogo de permisos PBAC usados por el módulo de programas y reservas internas.
/// </summary>
public static class PermisosPrograma
{
    public const string Prefijo = "programas:";

    public const string Crear = Prefijo + "crear";

    public const string Leer = Prefijo + "leer";

    public const string Editar = Prefijo + "editar";

    public const string AsignarCupos = Prefijo + "asignar_cupos";

    public static bool EsPoliticaPrograma(string? politica)
        => !string.IsNullOrWhiteSpace(politica)
            && politica.StartsWith(Prefijo, StringComparison.OrdinalIgnoreCase);
}
