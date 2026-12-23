namespace Ascenso.Auditoria.Application.Historial.Consultas;

/// <summary>
/// Hecho del historial tal como se muestra en la línea de tiempo (RF-28).
/// No contiene datos personales: solo identificadores, estados y etiquetas controladas.
/// </summary>
public sealed record HechoHistorialDto(
    DateTimeOffset FechaHecho,
    string TipoEntidad,
    Guid EntidadReferenciaId,
    Guid BecaId,
    Guid CadenaBecaId,
    Guid ProgramaBecaId,
    Guid PeriodoAcademicoId,
    string? EstadoAnterior,
    string EstadoNuevo,
    string MotivoJustificado,
    bool EstadoTerminalIrreversible,
    Guid UsuarioAutorId,
    bool OperacionConOtp);
