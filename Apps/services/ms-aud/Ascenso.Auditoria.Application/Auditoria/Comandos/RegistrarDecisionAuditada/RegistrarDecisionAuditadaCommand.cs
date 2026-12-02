using Ascenso.Auditoria.Domain.Auditoria.Enums;

namespace Ascenso.Auditoria.Application.Auditoria.Comandos.RegistrarDecisionAuditada;

/// <summary>
/// Solicita registrar en la bitácora una decisión tomada en otro microservicio (HU-35A).
/// </summary>
public sealed record RegistrarDecisionAuditadaCommand(
    Guid EventoOrigenId,
    Guid CorrelacionId,
    string MicroservicioOrigen,
    DateTimeOffset FechaHoraExacta,
    Guid UsuarioAutorId,
    string RolAutor,
    string NombreAutor,
    TipoAccionAuditoria TipoAccion,
    string EntidadAfectada,
    Guid IdEntidadAfectada,
    string? EstadoAnterior,
    string EstadoNuevo,
    string MotivoJustificado,
    Guid? PostulanteEstudianteId = null,
    Guid? BecaId = null,
    Guid? ProgramaBecaId = null,
    bool OperacionCriticaConOtp = false);
