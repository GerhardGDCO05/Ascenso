using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Mensajeria.Enums;

namespace Ascenso.Plataforma.Domain.Mensajeria.Eventos;

/// <summary>
/// Evento de dominio emitido cuando un postulante o becario inicia una nueva consulta contextual (RF-32).
/// No expone datos socioeconómicos ni PII sensible.
/// </summary>
public sealed record class ConsultaCreadaEvento : EventoDominio
{
    public ConsultaCreadaEvento(
        Guid consultaId,
        Guid usuarioSolicitanteId,
        TipoReferenciaConsulta tipoReferencia,
        Guid referenciaId,
        Guid programaId,
        Guid mensajeInicialId,
        bool equipoConectadoEnHilo,
        int versionConsulta,
        DateTimeOffset ocurridoEnUtc,
        Guid? eventoId = null)
        : base(consultaId, ocurridoEnUtc, eventoId)
    {
        if (consultaId == Guid.Empty)
        {
            throw new ArgumentException("El identificador de la consulta es obligatorio.", nameof(consultaId));
        }

        if (usuarioSolicitanteId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del solicitante es obligatorio.", nameof(usuarioSolicitanteId));
        }

        if (referenciaId == Guid.Empty)
        {
            throw new ArgumentException("El identificador de la referencia es obligatorio.", nameof(referenciaId));
        }

        if (programaId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del programa es obligatorio.", nameof(programaId));
        }

        if (mensajeInicialId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del mensaje inicial es obligatorio.", nameof(mensajeInicialId));
        }

        ConsultaId = consultaId;
        UsuarioSolicitanteId = usuarioSolicitanteId;
        TipoReferencia = tipoReferencia;
        ReferenciaId = referenciaId;
        ProgramaId = programaId;
        MensajeInicialId = mensajeInicialId;
        EquipoConectadoEnHilo = equipoConectadoEnHilo;
        VersionConsulta = versionConsulta;
    }

    public Guid ConsultaId { get; }

    public Guid UsuarioSolicitanteId { get; }

    public TipoReferenciaConsulta TipoReferencia { get; }

    public Guid ReferenciaId { get; }

    public Guid ProgramaId { get; }

    public Guid MensajeInicialId { get; }

    public bool EquipoConectadoEnHilo { get; }

    public int VersionConsulta { get; }
}
