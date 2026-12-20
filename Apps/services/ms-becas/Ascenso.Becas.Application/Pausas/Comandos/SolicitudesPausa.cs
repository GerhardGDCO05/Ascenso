using Ascenso.Becas.Application.Despacho;
using Ascenso.Becas.Domain.Pausas.Datos;

namespace Ascenso.Becas.Application.Pausas.Comandos;

public sealed record SolicitarPausaCommand(DatosSolicitudPausa Datos) : ICommand<Guid>;

public sealed record EvaluarPausaCommand(Guid PausaId, bool Aprobar,
    string JustificacionDictamen, DateOnly? FechaRevisionObligatoria) : ICommand<Guid>;

public sealed record ReactivarPausaCommand(Guid PausaId, Guid ReporteAcademicoId,
    string Justificacion) : ICommand<Guid>;
