using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;

namespace Ascenso.Postulaciones.Domain.Comites.Entidades;

/// <summary>
/// Membresía de un evaluador interno o externo dentro de un comité evaluador.
/// </summary>
public sealed class MiembroComite : EntidadAuditable
{
    // Constructor requerido por los adaptadores de persistencia.
    private MiembroComite()
    {
    }

    private MiembroComite(
        Guid comiteEvaluadorId,
        Guid usuarioEvaluadorId,
        TipoEvaluador tipo,
        RolMiembroComite rol,
        DateTimeOffset fechaAsignacion,
        Guid usuarioCreacionId)
        : base(UuidV7.Nuevo(), fechaAsignacion, usuarioCreacionId)
    {
        ComiteEvaluadorId = comiteEvaluadorId;
        UsuarioEvaluadorId = usuarioEvaluadorId;
        Tipo = tipo;
        Rol = rol;
        FechaAsignacion = DateOnly.FromDateTime(FechaCreacion.UtcDateTime);
        FechaDesvinculacion = null;
        Activo = true;
    }

    public Guid ComiteEvaluadorId { get; private set; }

    public Guid UsuarioEvaluadorId { get; private set; }

    public TipoEvaluador Tipo { get; private set; }

    public RolMiembroComite Rol { get; private set; }

    public DateOnly FechaAsignacion { get; private set; }

    public DateOnly? FechaDesvinculacion { get; private set; }

    public bool Activo { get; private set; }

    internal static MiembroComite Crear(
        Guid comiteEvaluadorId,
        Guid usuarioEvaluadorId,
        TipoEvaluador tipo,
        RolMiembroComite rol,
        DateTimeOffset fechaAsignacion,
        Guid usuarioCreacionId)
        => new(
            comiteEvaluadorId,
            usuarioEvaluadorId,
            tipo,
            rol,
            fechaAsignacion,
            usuarioCreacionId);

    internal bool Desvincular(DateTimeOffset fechaDesvinculacion, Guid usuarioModificacionId)
    {
        if (Rol == RolMiembroComite.Jefatura)
        {
            throw new JefaturaNoDesvinculableException();
        }

        if (!Activo)
        {
            return false;
        }

        var fechaDesvinculacionUtc = DateOnly.FromDateTime(fechaDesvinculacion.UtcDateTime);
        if (fechaDesvinculacionUtc < FechaAsignacion)
        {
            throw new ComiteEvaluadorInvalidoException(
                "La fecha de desvinculación no puede ser anterior a la fecha de asignación.");
        }

        ActualizarAuditoria(usuarioModificacionId, fechaDesvinculacion);
        Activo = false;
        FechaDesvinculacion = fechaDesvinculacionUtc;

        return true;
    }
}
