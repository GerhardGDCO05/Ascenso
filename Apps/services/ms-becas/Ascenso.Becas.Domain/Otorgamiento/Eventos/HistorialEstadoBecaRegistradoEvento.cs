using Ascenso.Becas.Domain.Comun;
using Ascenso.Becas.Domain.Enums;
using Ascenso.Becas.Domain.Otorgamiento.Entidades;

namespace Ascenso.Becas.Domain.Otorgamiento.Eventos;

/// <summary>Hecho local para alimentar el historial transversal de MS-AUD.</summary>
public sealed record class HistorialEstadoBecaRegistradoEvento : DomainEvent
{
    public HistorialEstadoBecaRegistradoEvento(HistorialEstadoBeca historial,
        Guid postulanteEstudianteId, Guid cadenaBecaId,
        Guid programaBecaId, Guid periodoAcademicoId)
        : base(historial?.CorrelacionId ?? throw new ArgumentNullException(nameof(historial)),
            historial.FechaCambio)
    {
        HistorialId = historial.Id;
        PostulanteEstudianteId = postulanteEstudianteId;
        CadenaBecaId = cadenaBecaId;
        BecaId = historial.BecaId;
        ProgramaBecaId = programaBecaId;
        PeriodoAcademicoId = periodoAcademicoId;
        TipoEntidad = historial.TipoEntidad.ACodigo();
        EntidadReferenciaId = historial.TipoEntidad switch
        {
            TipoEntidadHistorial.Beca => historial.BecaId,
            TipoEntidadHistorial.OfertaBeca => historial.OfertaBecaId!.Value,
            TipoEntidadHistorial.CompromisoBecario => historial.CompromisoBecarioId!.Value,
            _ => throw new ArgumentOutOfRangeException(nameof(historial))
        };
        EstadoAnterior = historial.TipoEntidad switch
        {
            TipoEntidadHistorial.Beca => historial.EstadoBecaAnterior?.ACodigo(),
            TipoEntidadHistorial.OfertaBeca => historial.EstadoOfertaAnterior?.ACodigo(),
            TipoEntidadHistorial.CompromisoBecario => historial.EstadoCompromisoAnterior?.ACodigo(),
            _ => null
        };
        EstadoNuevo = historial.TipoEntidad switch
        {
            TipoEntidadHistorial.Beca => historial.EstadoBecaNuevo!.Value.ACodigo(),
            TipoEntidadHistorial.OfertaBeca => historial.EstadoOfertaNuevo!.Value.ACodigo(),
            TipoEntidadHistorial.CompromisoBecario => historial.EstadoCompromisoNuevo!.Value.ACodigo(),
            _ => throw new ArgumentOutOfRangeException(nameof(historial))
        };
        UsuarioAutorId = historial.UsuarioAutorId;
        MotivoJustificado = historial.Motivo;
        TieneJustificacionDetallada = historial.JustificacionDetallada is not null;
        AutorizacionOtpId = historial.AutorizacionOtpId;
        EstadoTerminalIrreversible = historial.EstadoTerminalIrreversible;
    }

    public Guid HistorialId { get; }
    public Guid PostulanteEstudianteId { get; }
    public Guid CadenaBecaId { get; }
    public Guid BecaId { get; }
    public Guid ProgramaBecaId { get; }
    public Guid PeriodoAcademicoId { get; }
    public string TipoEntidad { get; }
    public Guid EntidadReferenciaId { get; }
    public string? EstadoAnterior { get; }
    public string EstadoNuevo { get; }
    public Guid UsuarioAutorId { get; }
    public string MotivoJustificado { get; }
    public bool TieneJustificacionDetallada { get; }
    public Guid? AutorizacionOtpId { get; }
    public bool EstadoTerminalIrreversible { get; }
}
