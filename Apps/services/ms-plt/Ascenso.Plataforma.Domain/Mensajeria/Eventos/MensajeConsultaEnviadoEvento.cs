using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Mensajeria.Enums;

namespace Ascenso.Plataforma.Domain.Mensajeria.Eventos;

/// <summary>
/// Evento de dominio emitido cuando se envía un nuevo mensaje inmutable dentro de una consulta (RF-32).
/// No expone datos socioeconómicos ni PII sensible.
/// </summary>
public sealed record class MensajeConsultaEnviadoEvento : EventoDominio
{
    public MensajeConsultaEnviadoEvento(
        Guid consultaId,
        Guid mensajeId,
        Guid usuarioRemitenteId,
        string rolRemitente,
        TipoReferenciaConsulta tipoReferencia,
        Guid referenciaId,
        Guid programaId,
        EstadoConsulta estadoAnterior,
        EstadoConsulta estadoActual,
        bool equipoConectadoEnHilo,
        int versionConsulta,
        DateTimeOffset ocurridoEnUtc,
        Guid? eventoId = null)
        : base(consultaId, ocurridoEnUtc, eventoId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rolRemitente);

        if (consultaId == Guid.Empty)
        {
            throw new ArgumentException("El identificador de la consulta es obligatorio.", nameof(consultaId));
        }

        if (mensajeId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del mensaje es obligatorio.", nameof(mensajeId));
        }

        if (usuarioRemitenteId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del remitente es obligatorio.", nameof(usuarioRemitenteId));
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
        MensajeId = mensajeId;
        UsuarioRemitenteId = usuarioRemitenteId;
        RolRemitente = rolRemitente;
        TipoReferencia = tipoReferencia;
        ReferenciaId = referenciaId;
        ProgramaId = programaId;
        EstadoAnterior = estadoAnterior;
        EstadoActual = estadoActual;
        EquipoConectadoEnHilo = equipoConectadoEnHilo;
        VersionConsulta = versionConsulta;
    }

    public Guid ConsultaId { get; }

    public Guid MensajeId { get; }

    public Guid UsuarioRemitenteId { get; }

    public string RolRemitente { get; }

    public TipoReferenciaConsulta TipoReferencia { get; }

    public Guid ReferenciaId { get; }

    public Guid ProgramaId { get; }

    public EstadoConsulta EstadoAnterior { get; }

    public EstadoConsulta EstadoActual { get; }

    public bool EquipoConectadoEnHilo { get; }

    public int VersionConsulta { get; }
}
