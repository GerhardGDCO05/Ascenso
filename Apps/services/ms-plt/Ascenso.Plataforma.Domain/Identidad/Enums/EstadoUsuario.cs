namespace Ascenso.Plataforma.Domain.Identidad.Enums;

/// <summary>
/// Ciclo de vida operativo de un usuario interno o enlace institucional en MS-PLT.
/// </summary>
public enum EstadoUsuario
{
    PendienteActivacion = 1,
    Activo = 2,
    Inactivo = 3
}
