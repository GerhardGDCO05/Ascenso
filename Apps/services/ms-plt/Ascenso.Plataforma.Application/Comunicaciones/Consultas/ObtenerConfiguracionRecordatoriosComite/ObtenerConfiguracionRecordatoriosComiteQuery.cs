using Ascenso.Plataforma.Domain.Comunicaciones.Enums;

namespace Ascenso.Plataforma.Application.Comunicaciones.Consultas.ObtenerConfiguracionRecordatoriosComite;

public sealed record ObtenerConfiguracionRecordatoriosComiteQuery(
    Guid ProgramaBecaId,
    TipoPlazoVencimiento TipoPlazo = TipoPlazoVencimiento.EvaluacionComite);
