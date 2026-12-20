using Ascenso.Plataforma.Domain.Comun;

namespace Ascenso.Plataforma.Domain.Calendario.Eventos;

/// <summary>
/// Evento de dominio emitido al activar manualmente el siguiente periodo académico vigente (RF-35 / RF-38 / HU 38.2).
/// </summary>
public sealed record class PeriodoAcademicoActivadoEvento : EventoDominio
{
    public PeriodoAcademicoActivadoEvento(
        Guid periodoEntranteId,
        string codigoEntrante,
        string nombreEntrante,
        int ordenSecuenciaEntrante,
        Guid? periodoSalienteId,
        string? codigoSaliente,
        Guid usuarioActorId,
        DateTimeOffset fechaUtc,
        int versionEntrante,
        Guid? eventoId = null)
        : base(periodoEntranteId, fechaUtc, eventoId)
    {
        if (periodoEntranteId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del periodo entrante es obligatorio.", nameof(periodoEntranteId));
        }

        if (string.IsNullOrWhiteSpace(codigoEntrante))
        {
            throw new ArgumentException("El código del periodo entrante es obligatorio.", nameof(codigoEntrante));
        }

        if (string.IsNullOrWhiteSpace(nombreEntrante))
        {
            throw new ArgumentException("El nombre del periodo entrante es obligatorio.", nameof(nombreEntrante));
        }

        if (ordenSecuenciaEntrante < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(ordenSecuenciaEntrante), "El orden de secuencia debe ser positivo.");
        }

        if (usuarioActorId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del usuario actor es obligatorio.", nameof(usuarioActorId));
        }

        if (versionEntrante < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(versionEntrante), "La versión del periodo entrante debe ser positiva.");
        }

        if (periodoSalienteId.HasValue && periodoSalienteId.Value == Guid.Empty)
        {
            throw new ArgumentException("El identificador del periodo saliente no puede ser vacío.", nameof(periodoSalienteId));
        }

        if (periodoSalienteId.HasValue && string.IsNullOrWhiteSpace(codigoSaliente))
        {
            throw new ArgumentException("El código del periodo saliente es obligatorio cuando existe periodo saliente.", nameof(codigoSaliente));
        }

        if (!periodoSalienteId.HasValue && !string.IsNullOrWhiteSpace(codigoSaliente))
        {
            throw new ArgumentException("No debe indicarse código saliente cuando no existe periodo saliente.", nameof(codigoSaliente));
        }

        PeriodoEntranteId = periodoEntranteId;
        CodigoEntrante = codigoEntrante.Trim().ToUpperInvariant();
        NombreEntrante = nombreEntrante.Trim();
        OrdenSecuenciaEntrante = ordenSecuenciaEntrante;
        PeriodoSalienteId = periodoSalienteId;
        CodigoSaliente = string.IsNullOrWhiteSpace(codigoSaliente) ? null : codigoSaliente.Trim().ToUpperInvariant();
        UsuarioActorId = usuarioActorId;
        FechaUtc = fechaUtc.ToUniversalTime();
        VersionEntrante = versionEntrante;
    }

    public Guid PeriodoEntranteId { get; }

    public string CodigoEntrante { get; }

    public string NombreEntrante { get; }

    public int OrdenSecuenciaEntrante { get; }

    public Guid? PeriodoSalienteId { get; }

    public string? CodigoSaliente { get; }

    public Guid UsuarioActorId { get; }

    public DateTimeOffset FechaUtc { get; }

    public int VersionEntrante { get; }
}
