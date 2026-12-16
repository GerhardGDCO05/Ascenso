namespace Ascenso.Plataforma.Domain.Excepciones;

/// <summary>
/// Se produce cuando una dependencia externa indispensable (como Keycloak Admin API)
/// no responde y la operación debe fallar cerrada (HTTP 503).
/// </summary>
public sealed class DependenciaNoDisponibleException : ExcepcionReglaNegocio
{
    public const string CodigoError = "DEPENDENCIA_NO_DISPONIBLE";

    public DependenciaNoDisponibleException(string? mensaje = null)
        : base(
            CodigoError,
            string.IsNullOrWhiteSpace(mensaje)
                ? "Una dependencia externa indispensable no se encuentra disponible."
                : mensaje,
            503)
    {
    }
}
