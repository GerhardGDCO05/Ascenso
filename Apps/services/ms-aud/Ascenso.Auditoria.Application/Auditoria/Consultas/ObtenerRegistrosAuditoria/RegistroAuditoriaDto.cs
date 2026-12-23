namespace Ascenso.Auditoria.Application.Auditoria.Consultas.ObtenerRegistrosAuditoria;

/// <summary>
/// Fila de la bitácora: fecha, hora, responsable, estado asignado y justificación (HU-35B).
/// </summary>
public sealed record RegistroAuditoriaDto(
    long Secuencia,
    DateTimeOffset FechaHoraExacta,
    string MicroservicioOrigen,
    Guid UsuarioAutorId,
    string RolAutor,
    string NombreAutor,
    string TipoAccion,
    string EntidadAfectada,
    Guid IdEntidadAfectada,
    string? EstadoAnterior,
    string EstadoNuevo,
    string MotivoJustificado,
    Guid? PostulanteEstudianteId,
    Guid? BecaId,
    Guid? ProgramaBecaId,
    bool OperacionCriticaConOtp,
    string HashRegistro);
