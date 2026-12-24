using Ascenso.Programas.Domain.Comun;

namespace Ascenso.Programas.Domain.Convocatorias.Eventos;

/// <summary>
/// Evento de dominio emitido cuando una convocatoria es cancelada desde borrador o publicada.
/// </summary>
public sealed record class ConvocatoriaCanceladaDominioEvent : EventoDominio
{
    public ConvocatoriaCanceladaDominioEvent(
        Guid convocatoriaId,
        Guid programaBecaId,
        string codigo,
        string? motivo,
        Guid correlacionId,
        DateTimeOffset ocurridoEn)
        : base(correlacionId, ocurridoEn)
    {
        ConvocatoriaId = convocatoriaId;
        ProgramaBecaId = programaBecaId;
        Codigo = codigo;
        Motivo = motivo;
    }

    public Guid ConvocatoriaId { get; }

    public Guid ProgramaBecaId { get; }

    public string Codigo { get; }

    public string? Motivo { get; }
}
