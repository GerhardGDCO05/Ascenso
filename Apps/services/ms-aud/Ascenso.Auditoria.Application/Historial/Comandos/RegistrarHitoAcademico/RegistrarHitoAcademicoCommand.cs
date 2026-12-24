namespace Ascenso.Auditoria.Application.Historial.Comandos.RegistrarHitoAcademico;

/// <summary>
/// Hito de seguimiento académico recibido de MS-BEC: entrega del reporte, evaluación de
/// permanencia o consecuencia aplicada. Solo trae identificadores y códigos controlados, sin
/// calificaciones; el resto de las claves se toma del historial de la beca. El periodo se
/// toma del evento cuando lo informa (entrega del reporte) y, si no, del último hecho de la beca.
/// </summary>
public sealed record RegistrarHitoAcademicoCommand(
    Guid EventoOrigenId,
    Guid CorrelacionId,
    DateTimeOffset FechaHecho,
    Guid BecaId,
    string TipoEntidad,
    Guid EntidadReferenciaId,
    string? EstadoAnterior,
    string EstadoNuevo,
    string MotivoJustificado,
    Guid? PeriodoAcademicoId = null);
