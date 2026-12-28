namespace Ascenso.Plataforma.Application.Comunicaciones.Comandos.ProcesarHitosPostulante;

/// <summary><c>MS-POS</c>: el postulante envió formalmente su postulación (HU-29A, hito "postulación recibida").</summary>
public sealed record NotificarPostulacionRecibidaCommand(
    Guid EventId,
    Guid CorrelationId,
    Guid PostulacionId,
    string CodigoPostulacion,
    Guid PostulanteId,
    Guid ProgramaBecaId,
    Guid PeriodoAcademicoId);

/// <summary><c>MS-POS</c>: la coordinación rechazó un documento y abrió un plazo de subsanación (hito "documentos faltantes").</summary>
public sealed record NotificarDocumentoRechazadoCommand(
    Guid EventId,
    Guid CorrelationId,
    Guid PostulacionId,
    string CodigoPostulacion,
    Guid PostulanteId,
    Guid DocumentoPostulacionId,
    string MotivoRechazo,
    DateTimeOffset FechaLimiteCorreccion);

/// <summary><c>MS-POS</c>: el postulante subsanó un documento; se cierra su plazo (RN-PLT-06).</summary>
public sealed record RegistrarDocumentoSubsanadoCommand(
    Guid EventId,
    Guid CorrelationId,
    Guid PostulacionId,
    Guid PostulanteId,
    Guid DocumentoPostulacionId);

/// <summary><c>MS-POS</c>: la coordinación reabrió la subsanación de uno o varios documentos con una nueva fecha.</summary>
public sealed record NotificarSubsanacionReabiertaCommand(
    Guid EventId,
    Guid CorrelationId,
    Guid PostulacionId,
    string CodigoPostulacion,
    Guid PostulanteId,
    DateTimeOffset NuevaFechaLimiteCorreccion,
    IReadOnlyList<Guid> DocumentosReabiertosIds);

/// <summary><c>MS-POS</c>: resultado de la verificación de elegibilidad (hito "resultado de evaluación").</summary>
public sealed record NotificarResultadoElegibilidadCommand(
    Guid EventId,
    Guid CorrelationId,
    Guid PostulacionId,
    string CodigoPostulacion,
    Guid PostulanteId,
    bool Elegible,
    string? ResumenSinPii = null);

/// <summary>
/// <c>MS-BEC</c>: transición de estado registrada en el historial del becario (beca, oferta o compromiso).
/// Cubre activación, suspensión, reactivación, renovación, revocación, conclusión y compromiso rechazado.
/// </summary>
public sealed record ProcesarHechoHistorialBecarioCommand(
    Guid EventId,
    Guid CorrelationId,
    Guid PostulanteId,
    Guid BecaId,
    Guid ProgramaBecaId,
    Guid PeriodoAcademicoId,
    string TipoEntidad,
    Guid EntidadReferenciaId,
    string? EstadoAnterior,
    string EstadoNuevo);

/// <summary><c>MS-BEC</c>: se emitió una oferta de beca con fecha límite de aceptación (hito "oferta").</summary>
public sealed record NotificarOfertaBecaEmitidaCommand(
    Guid EventId,
    Guid CorrelationId,
    Guid BecaId,
    Guid OfertaId,
    Guid PostulacionId,
    Guid ProgramaBecaId,
    Guid PeriodoAcademicoId,
    DateTimeOffset FechaVencimientoAceptacion);

/// <summary><c>MS-BEC</c>: resultado de un desembolso de la beca (hito "desembolso").</summary>
public sealed record NotificarDesembolsoCommand(
    Guid EventId,
    Guid CorrelationId,
    Guid BecaId,
    Guid DesembolsoId,
    bool Exitoso);

/// <summary><c>MS-BEC</c>: el becario solicitó la renovación; se cierra su plazo de solicitud (RN-PLT-06).</summary>
public sealed record RegistrarRenovacionSolicitadaCommand(
    Guid EventId,
    Guid CorrelationId,
    Guid BecaId);

/// <summary>Controla el plazo de revisión, sin repetir la notificación del historial.</summary>
public sealed record ProcesarRevisionSuspensionCommand(
    Guid EventId,
    Guid CorrelationId,
    Guid BecaId,
    Guid SuspensionId,
    Guid ProgramaBecaId,
    Guid PeriodoAcademicoId,
    DateOnly? FechaRevisionProgramada,
    bool Reanudada);

public sealed record ProcesarRevisionPausaCommand(
    Guid EventId,
    Guid CorrelationId,
    Guid BecaId,
    Guid PausaId,
    Guid SuspensionId,
    DateOnly? FechaRevisionObligatoria,
    bool Reactivada);
