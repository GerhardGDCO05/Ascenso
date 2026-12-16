namespace Ascenso.Plataforma.Application.Auditoria.Interfaces;

/// <summary>
/// Puerto ligero de registro de fallos no fatales al publicar eventos de auditoría post-commit,
/// permitiendo usar ILogger en Infrastructure sin acoplar Application a paquetes de logging externos.
/// </summary>
public interface IRegistradorFalloAuditoria
{
    void RegistrarErrorPublicacion(string accion, Guid entidadId, Exception excepcion);
}
