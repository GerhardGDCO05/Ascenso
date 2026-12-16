namespace Ascenso.Plataforma.Domain.Excepciones;

/// <summary>
/// Se lanza cuando se intenta eliminar un rol base del sistema o vulnerar una protección obligatoria (como 2FA en RN-PLT-01).
/// </summary>
public sealed class RolSistemaProtegidoException : DomainException
{
    public const string CodigoError = "ROL_SISTEMA_PROTEGIDO";

    public RolSistemaProtegidoException(string mensaje)
        : base(CodigoError, 409, mensaje)
    {
    }
}
