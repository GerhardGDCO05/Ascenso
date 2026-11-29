using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;

namespace Ascenso.Postulaciones.Domain.ConflictosInteres.Agregados;

/// <summary>
/// Raíz de agregado que representa la declaración irreversible de un conflicto de interés
/// sobre una postulación por parte de un evaluador o un coordinador (RN-POS-06).
/// </summary>
public sealed class ConflictoInteres : AggregateRoot
{
    public const int LongitudMinimaMotivo = 10;

    public const int LongitudMaximaMotivo = 1000;

    public const int LongitudMaximaIpOrigen = 45;

    // Constructor requerido por los adaptadores de persistencia.
    private ConflictoInteres()
    {
    }

    private ConflictoInteres(
        Guid postulacionId,
        Guid convocatoriaId,
        Guid usuarioDeclaranteId,
        RolConflicto rolDeclarante,
        string motivoJustificado,
        string? ipOrigen,
        DateTimeOffset fechaDeclaracion,
        EstadoSeguimientoConflictoInteres estadoSeguimiento,
        Guid? asignacionReasignadaId,
        Guid? asignacionReemplazoId)
        : base(UuidV7.Nuevo(), fechaDeclaracion, usuarioDeclaranteId)
    {
        PostulacionId = postulacionId;
        ConvocatoriaId = convocatoriaId;
        UsuarioDeclaranteId = usuarioDeclaranteId;
        RolDeclarante = rolDeclarante;
        MotivoJustificado = motivoJustificado;
        FechaDeclaracion = FechaCreacion;
        IpOrigen = ipOrigen;
        Irreversible = true;
        EstadoSeguimiento = estadoSeguimiento;
        AsignacionReasignadaId = asignacionReasignadaId;
        AsignacionReemplazoId = asignacionReemplazoId;
    }

    public Guid PostulacionId { get; private set; }

    public Guid ConvocatoriaId { get; private set; }

    public Guid UsuarioDeclaranteId { get; private set; }

    public RolConflicto RolDeclarante { get; private set; }

    public string MotivoJustificado { get; private set; } = string.Empty;

    public DateTimeOffset FechaDeclaracion { get; private set; }

    public string? IpOrigen { get; private set; }

    public bool Irreversible { get; private set; }

    public EstadoSeguimientoConflictoInteres EstadoSeguimiento { get; private set; }

    public Guid? AsignacionReasignadaId { get; private set; }

    public Guid? AsignacionReemplazoId { get; private set; }

    public Guid? UsuarioReemplazoDelegadoId { get; private set; }

    public TipoDelegado? TipoDelegado { get; private set; }

    public DateTimeOffset? FechaDelegacion { get; private set; }

    public Guid? DelegadoPorUsuarioId { get; private set; }

    public static ConflictoInteres Registrar(
        Guid postulacionId,
        Guid convocatoriaId,
        Guid usuarioDeclaranteId,
        RolConflicto rolDeclarante,
        string motivoJustificado,
        string? ipOrigen,
        DateTimeOffset fechaDeclaracion,
        Guid? asignacionReasignadaId = null,
        Guid? asignacionReemplazoId = null)
    {
        ValidarArgumentosTemporalesYUsuario(fechaDeclaracion, usuarioDeclaranteId, nameof(usuarioDeclaranteId));

        if (postulacionId == Guid.Empty)
        {
            throw new ConflictoInteresInvalidoException(
                "El identificador de la postulación es obligatorio.");
        }

        if (convocatoriaId == Guid.Empty)
        {
            throw new ConflictoInteresInvalidoException(
                "El identificador de la convocatoria es obligatorio.");
        }

        if (!Enum.IsDefined(rolDeclarante))
        {
            throw new ConflictoInteresInvalidoException(
                "El rol declarante indicado no es válido.");
        }

        var motivoNormalizado = NormalizarYValidarMotivo(motivoJustificado);
        var ipNormalizada = NormalizarYValidarIpOrigen(ipOrigen);

        EstadoSeguimientoConflictoInteres estadoSeguimiento;
        if (rolDeclarante == RolConflicto.Evaluador)
        {
            if (!asignacionReasignadaId.HasValue || asignacionReasignadaId.Value == Guid.Empty)
            {
                throw new ConflictoInteresInvalidoException(
                    "Un conflicto de interés de evaluador debe referenciar la asignación reasignada.");
            }

            if (asignacionReemplazoId.HasValue)
            {
                if (asignacionReemplazoId.Value == Guid.Empty
                    || asignacionReemplazoId.Value == asignacionReasignadaId.Value)
                {
                    throw new ConflictoInteresInvalidoException(
                        "La asignación de reemplazo debe ser distinta y válida.");
                }

                estadoSeguimiento = EstadoSeguimientoConflictoInteres.Reemplazado;
            }
            else
            {
                estadoSeguimiento = EstadoSeguimientoConflictoInteres.ReemplazoPendiente;
            }
        }
        else
        {
            if (asignacionReasignadaId.HasValue || asignacionReemplazoId.HasValue)
            {
                throw new ConflictoInteresInvalidoException(
                    "Un conflicto de interés de coordinador no debe referenciar asignaciones de evaluación.");
            }

            estadoSeguimiento = EstadoSeguimientoConflictoInteres.DelegacionPendiente;
        }

        return new ConflictoInteres(
            postulacionId,
            convocatoriaId,
            usuarioDeclaranteId,
            rolDeclarante,
            motivoNormalizado,
            ipNormalizada,
            fechaDeclaracion,
            estadoSeguimiento,
            asignacionReasignadaId,
            asignacionReemplazoId);
    }

    public void AsignarDelegado(
        Guid usuarioDelegadoId,
        TipoDelegado tipoDelegado,
        DateTimeOffset fechaDelegacion,
        Guid usuarioActorId,
        bool delegadoTieneConflictoEnPostulacion = false)
    {
        ValidarArgumentosTemporalesYUsuario(fechaDelegacion, usuarioActorId, nameof(usuarioActorId));

        if (RolDeclarante != RolConflicto.Coordinador)
        {
            throw new ConflictoNoRequiereDelegacionException();
        }

        if (EstadoSeguimiento == EstadoSeguimientoConflictoInteres.Delegado)
        {
            throw new DelegacionYaAsignadaException();
        }

        if (EstadoSeguimiento != EstadoSeguimientoConflictoInteres.DelegacionPendiente)
        {
            throw new ConflictoNoRequiereDelegacionException();
        }

        if (usuarioDelegadoId == Guid.Empty || usuarioDelegadoId == UsuarioDeclaranteId)
        {
            throw new DelegadoInvalidoException(
                "El usuario delegado debe ser válido y distinto del coordinador declarante.");
        }

        if (delegadoTieneConflictoEnPostulacion)
        {
            throw new DelegadoInvalidoException(
                "El usuario propuesto como delegado presenta un conflicto de interés declarado sobre esta postulación.");
        }

        if (!Enum.IsDefined(tipoDelegado))
        {
            throw new DelegadoInvalidoException("El tipo de delegado indicado no es válido.");
        }

        var fechaUtc = fechaDelegacion.ToUniversalTime();
        UsuarioReemplazoDelegadoId = usuarioDelegadoId;
        TipoDelegado = tipoDelegado;
        FechaDelegacion = fechaUtc;
        DelegadoPorUsuarioId = usuarioActorId;
        EstadoSeguimiento = EstadoSeguimientoConflictoInteres.Delegado;
        ActualizarAuditoria(usuarioActorId, fechaUtc);
    }

    public void MarcarReemplazado(
        Guid asignacionReemplazoId,
        DateTimeOffset fechaModificacion,
        Guid usuarioActorId)
    {
        ValidarArgumentosTemporalesYUsuario(fechaModificacion, usuarioActorId, nameof(usuarioActorId));

        if (RolDeclarante != RolConflicto.Evaluador
            || EstadoSeguimiento != EstadoSeguimientoConflictoInteres.ReemplazoPendiente)
        {
            throw new ConflictoInteresInvalidoException(
                "Solo un conflicto de evaluador en estado REEMPLAZO_PENDIENTE puede cerrarse con una asignación de reemplazo.");
        }

        if (asignacionReemplazoId == Guid.Empty || asignacionReemplazoId == AsignacionReasignadaId)
        {
            throw new ConflictoInteresInvalidoException(
                "La asignación de reemplazo debe ser válida y distinta de la asignación reasignada.");
        }

        var fechaUtc = fechaModificacion.ToUniversalTime();
        AsignacionReemplazoId = asignacionReemplazoId;
        EstadoSeguimiento = EstadoSeguimientoConflictoInteres.Reemplazado;
        ActualizarAuditoria(usuarioActorId, fechaUtc);
    }

    internal static string NormalizarYValidarMotivo(string motivoJustificado)
    {
        if (string.IsNullOrWhiteSpace(motivoJustificado))
        {
            throw new ConflictoInteresInvalidoException(
                $"El motivo justificado es obligatorio y debe tener entre {LongitudMinimaMotivo} y {LongitudMaximaMotivo} caracteres.");
        }

        var normalizado = motivoJustificado.Trim();
        if (normalizado.Length < LongitudMinimaMotivo || normalizado.Length > LongitudMaximaMotivo)
        {
            throw new ConflictoInteresInvalidoException(
                $"El motivo justificado debe tener entre {LongitudMinimaMotivo} y {LongitudMaximaMotivo} caracteres.");
        }

        return normalizado;
    }

    internal static string? NormalizarYValidarIpOrigen(string? ipOrigen)
    {
        if (string.IsNullOrWhiteSpace(ipOrigen))
        {
            return null;
        }

        var normalizada = ipOrigen.Trim();
        if (normalizada.Length > LongitudMaximaIpOrigen)
        {
            throw new ConflictoInteresInvalidoException(
                $"La dirección IP de origen no puede superar los {LongitudMaximaIpOrigen} caracteres.");
        }

        return normalizada;
    }

    private static void ValidarArgumentosTemporalesYUsuario(
        DateTimeOffset fechaOperacion,
        Guid usuarioId,
        string nombreParametroUsuario)
    {
        if (fechaOperacion == default)
        {
            throw new ArgumentException("La fecha de operación es obligatoria.", nameof(fechaOperacion));
        }

        if (usuarioId == Guid.Empty)
        {
            throw new ArgumentException("El usuario de la operación es obligatorio.", nombreParametroUsuario);
        }
    }
}
