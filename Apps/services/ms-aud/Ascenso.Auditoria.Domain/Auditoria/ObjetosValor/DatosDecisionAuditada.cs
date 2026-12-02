using Ascenso.Auditoria.Domain.Auditoria.Enums;
using Ascenso.Auditoria.Domain.Comun;
using Ascenso.Auditoria.Domain.Excepciones;

namespace Ascenso.Auditoria.Domain.Auditoria.ObjetosValor;

/// <summary>
/// Datos de una decisión que debe quedar registrada en la bitácora (HU-35A).
/// Se valida completamente al construirse: una decisión sin usuario resolutor,
/// rol, justificación, entidad afectada o evento de origen es rechazada.
/// </summary>
public sealed record class DatosDecisionAuditada : ValueObject
{
    public const int LongitudMaximaJustificacion = 2000;

    public DatosDecisionAuditada(
        Guid eventoOrigenId,
        Guid correlacionId,
        string microservicioOrigen,
        DateTimeOffset fechaHoraExacta,
        Guid usuarioAutorId,
        string rolAutor,
        string nombreAutor,
        TipoAccionAuditoria tipoAccion,
        string entidadAfectada,
        Guid idEntidadAfectada,
        string? estadoAnterior,
        string estadoNuevo,
        string motivoJustificado,
        Guid? postulanteEstudianteId = null,
        Guid? becaId = null,
        Guid? programaBecaId = null,
        bool operacionCriticaConOtp = false)
    {
        EventoOrigenId = Requerir(eventoOrigenId, "eventoOrigenId");
        CorrelacionId = Requerir(correlacionId, "correlacionId");
        MicroservicioOrigen = Requerir(microservicioOrigen, "microservicioOrigen");
        FechaHoraExacta = fechaHoraExacta == default
            ? throw new DecisionAuditadaInvalidaException("fechaHoraExacta", "es obligatoria")
            : TruncarAMicrosegundos(fechaHoraExacta.ToUniversalTime());
        UsuarioAutorId = Requerir(usuarioAutorId, "usuarioAutorId");
        RolAutor = Requerir(rolAutor, "rolAutor");
        NombreAutor = Requerir(nombreAutor, "nombreAutor");
        TipoAccion = Enum.IsDefined(tipoAccion)
            ? tipoAccion
            : throw new DecisionAuditadaInvalidaException("tipoAccion", "no es un tipo de decisión válido");
        EntidadAfectada = Requerir(entidadAfectada, "entidadAfectada");
        IdEntidadAfectada = Requerir(idEntidadAfectada, "idEntidadAfectada");
        EstadoAnterior = string.IsNullOrWhiteSpace(estadoAnterior) ? null : estadoAnterior.Trim();
        EstadoNuevo = Requerir(estadoNuevo, "estadoNuevo");
        MotivoJustificado = Requerir(motivoJustificado, "motivoJustificado");
        if (MotivoJustificado.Length > LongitudMaximaJustificacion)
        {
            throw new DecisionAuditadaInvalidaException(
                "motivoJustificado",
                $"no puede superar {LongitudMaximaJustificacion} caracteres");
        }

        PostulanteEstudianteId = postulanteEstudianteId == Guid.Empty ? null : postulanteEstudianteId;
        BecaId = becaId == Guid.Empty ? null : becaId;
        ProgramaBecaId = programaBecaId == Guid.Empty ? null : programaBecaId;
        OperacionCriticaConOtp = operacionCriticaConOtp;
    }

    public Guid EventoOrigenId { get; }

    public Guid CorrelacionId { get; }

    public string MicroservicioOrigen { get; }

    public DateTimeOffset FechaHoraExacta { get; }

    public Guid UsuarioAutorId { get; }

    public string RolAutor { get; }

    public string NombreAutor { get; }

    public TipoAccionAuditoria TipoAccion { get; }

    public string EntidadAfectada { get; }

    public Guid IdEntidadAfectada { get; }

    public string? EstadoAnterior { get; }

    public string EstadoNuevo { get; }

    public string MotivoJustificado { get; }

    public Guid? PostulanteEstudianteId { get; }

    public Guid? BecaId { get; }

    public Guid? ProgramaBecaId { get; }

    public bool OperacionCriticaConOtp { get; }

    // PostgreSQL guarda las fechas con precisión de microsegundos; se trunca aquí
    // para que el hash calculado al registrar coincida con el recalculado al leer.
    private static DateTimeOffset TruncarAMicrosegundos(DateTimeOffset fecha)
        => fecha.AddTicks(-(fecha.Ticks % TimeSpan.TicksPerMicrosecond));

    private static Guid Requerir(Guid valor, string campo)
        => valor == Guid.Empty
            ? throw new DecisionAuditadaInvalidaException(campo, "es obligatorio")
            : valor;

    private static string Requerir(string? valor, string campo)
        => string.IsNullOrWhiteSpace(valor)
            ? throw new DecisionAuditadaInvalidaException(campo, "es obligatorio")
            : valor.Trim();
}
