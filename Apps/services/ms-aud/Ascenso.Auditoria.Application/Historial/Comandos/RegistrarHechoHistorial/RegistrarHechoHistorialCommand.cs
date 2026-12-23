namespace Ascenso.Auditoria.Application.Historial.Comandos.RegistrarHechoHistorial;

/// <summary>
/// Datos de un <c>HechoHistorialBecario</c> recibido de MS-BEC (RF-28).
/// </summary>
public sealed record RegistrarHechoHistorialCommand(
    Guid EventoOrigenId,
    Guid CorrelacionId,
    DateTimeOffset FechaHecho,
    Guid HistorialId,
    Guid PostulanteEstudianteId,
    Guid CadenaBecaId,
    Guid BecaId,
    Guid ProgramaBecaId,
    Guid PeriodoAcademicoId,
    string TipoEntidad,
    Guid EntidadReferenciaId,
    string? EstadoAnterior,
    string EstadoNuevo,
    Guid UsuarioAutorId,
    string MotivoJustificado,
    bool TieneJustificacionDetallada,
    Guid? AutorizacionOtpId,
    bool EstadoTerminalIrreversible);
