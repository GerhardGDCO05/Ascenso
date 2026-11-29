using Ascenso.Postulaciones.Domain.Asignaciones.Agregados;
using Ascenso.Postulaciones.Domain.Comites.Agregados;
using Ascenso.Postulaciones.Domain.Comun;

namespace Ascenso.Postulaciones.Application.Tests.ObjectMothers;

/// <summary>
/// Object Mother para fabricar instancias frescas de <see cref="AsignacionEvaluacion"/> en pruebas de aplicación.
/// </summary>
public static class AsignacionEvaluacionMother
{
    public static readonly DateTimeOffset FechaAsignacionPorDefecto =
        new(2026, 11, 21, 10, 0, 0, TimeSpan.Zero);

    public static readonly DateTimeOffset FechaLimitePorDefecto =
        new(2026, 12, 10, 23, 59, 59, TimeSpan.Zero);

    public static AsignacionEvaluacion Pendiente(
        ComiteEvaluador comite,
        Guid usuarioEvaluadorId,
        Guid? postulacionId = null,
        DateTimeOffset? fechaAsignacion = null,
        DateTimeOffset? fechaLimite = null,
        Guid? usuarioAsignaId = null)
    {
        ArgumentNullException.ThrowIfNull(comite);

        var miembro = comite.Miembros.First(m => m.Activo && m.UsuarioEvaluadorId == usuarioEvaluadorId);

        return AsignacionEvaluacion.Crear(
            comite,
            miembro.Id,
            postulacionId ?? UuidV7.Nuevo(),
            fechaAsignacion ?? FechaAsignacionPorDefecto,
            fechaLimite ?? FechaLimitePorDefecto,
            usuarioAsignaId ?? UuidV7.Nuevo());
    }

    public static AsignacionEvaluacion EnProgreso(
        ComiteEvaluador comite,
        Guid usuarioEvaluadorId,
        Guid? postulacionId = null,
        DateTimeOffset? fechaAsignacion = null,
        DateTimeOffset? fechaLimite = null)
    {
        var fecha = fechaAsignacion ?? FechaAsignacionPorDefecto;
        var asignacion = Pendiente(comite, usuarioEvaluadorId, postulacionId, fecha, fechaLimite);
        asignacion.IniciarEvaluacion(fecha.AddHours(1), usuarioEvaluadorId);
        return asignacion;
    }
}
