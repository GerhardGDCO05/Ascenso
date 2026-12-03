namespace Ascenso.Postulaciones.Domain.Excepciones;

/// <summary>
/// Se produce cuando un postulante intenta iniciar un borrador sin tener su perfil completo.
/// </summary>
public sealed class PerfilIncompletoException : ExcepcionReglaNegocio
{
    public const string CodigoError = "PERFIL_INCOMPLETO";

    public PerfilIncompletoException(string? mensaje = null)
        : base(
            CodigoError,
            string.IsNullOrWhiteSpace(mensaje)
                ? "Debe completar su perfil antes de iniciar una postulación."
                : mensaje,
            422)
    {
    }
}
