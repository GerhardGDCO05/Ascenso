using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Mensajeria.Enums;

namespace Ascenso.Plataforma.Domain.Mensajeria.Eventos;

/// <summary>
/// Evento de dominio emitido cuando un operador autorizado cierra definitivamente una consulta (RF-32).
/// No expone el texto de la nota interna ni PII sensible.
/// </summary>
public sealed record class ConsultaCerradaEvento : EventoDominio
{
    public ConsultaCerradaEvento(
        Guid consultaId,
        Guid usuarioSolicitanteId,
        Guid usuarioCierreId,
        TipoReferenciaConsulta tipoReferencia,
        Guid referenciaId,
        Guid programaId,
        EstadoConsulta estadoAnterior,
        bool tieneNotaInterna,
        int versionConsulta,
        DateTimeOffset fechaCierreUtc,
        Guid? eventoId = null)
        : base(consultaId, fechaCierreUtc, eventoId)
    {
        if (consultaId == Guid.Empty)
        {
            throw new ArgumentException("El identificador de la consulta es obligatorio.", nameof(consultaId));
        }

        if (usuarioSolicitanteId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del solicitante es obligatorio.", nameof(usuarioSolicitanteId));
        }

        if (usuarioCierreId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del usuario que cierra la consulta es obligatorio.", nameof(usuarioCierreId));
        }

        if (referenciaId == Guid.Empty)
        {
            throw new ArgumentException("El identificador de la referencia es obligatorio.", nameof(referenciaId));
        }

        if (programaId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del programa es obligatorio.", nameof(programaId));
        }

        ConsultaId = consultaId;
        UsuarioSolicitanteId = usuarioSolicitanteId;
        UsuarioCierreId = usuarioCierreId;
        TipoReferencia = tipoReferencia;
        ReferenciaId = referenciaId;
        ProgramaId = programaId;
        EstadoAnterior = estadoAnterior;
        TieneNotaInterna = tieneNotaInterna;
        VersionConsulta = versionConsulta;
        FechaCierreUtc = fechaCierreUtc.ToUniversalTime();
    }

    public Guid ConsultaId { get; }

    public Guid UsuarioSolicitanteId { get; }

    public Guid UsuarioCierreId { get; }

    public TipoReferenciaConsulta TipoReferencia { get; }

    public Guid ReferenciaId { get; }

    public Guid ProgramaId { get; }

    public EstadoConsulta EstadoAnterior { get; }

    public bool TieneNotaInterna { get; }

    public int VersionConsulta { get; }

    public DateTimeOffset FechaCierreUtc { get; }
}
