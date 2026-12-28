using Ascenso.Plataforma.Domain.Comunicaciones.Enums;

namespace Ascenso.Plataforma.Application.Comunicaciones.Comandos.ConfigurarRecordatoriosComite;

public sealed record ConfigurarRecordatoriosComiteCommand(
    Guid ProgramaBecaId,
    IReadOnlyList<int>? DiasAnticipacion,
    bool? Activo,
    TipoPlazoVencimiento TipoPlazo = TipoPlazoVencimiento.EvaluacionComite);
