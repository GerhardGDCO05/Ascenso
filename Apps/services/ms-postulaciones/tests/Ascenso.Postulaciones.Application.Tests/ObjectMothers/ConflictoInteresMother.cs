using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.ConflictosInteres.Agregados;
using Ascenso.Postulaciones.Domain.Enums;

namespace Ascenso.Postulaciones.Application.Tests.ObjectMothers;

/// <summary>
/// Object Mother para fabricar instancias frescas de <see cref="ConflictoInteres"/> en pruebas de aplicación.
/// </summary>
public static class ConflictoInteresMother
{
    public const string MotivoValidoPorDefecto =
        "Vínculo familiar directo con la persona postulante en esta convocatoria.";

    public const string IpOrigenPorDefecto = "203.0.113.7";

    public static readonly DateTimeOffset FechaDeclaracionPorDefecto =
        new(2026, 11, 25, 15, 0, 0, TimeSpan.Zero);

    public static ConflictoInteres DeCoordinador(
        Guid? postulacionId = null,
        Guid? convocatoriaId = null,
        Guid? usuarioDeclaranteId = null,
        DateTimeOffset? fechaDeclaracion = null)
        => ConflictoInteres.Registrar(
            postulacionId ?? UuidV7.Nuevo(),
            convocatoriaId ?? UuidV7.Nuevo(),
            usuarioDeclaranteId ?? UuidV7.Nuevo(),
            RolConflicto.Coordinador,
            MotivoValidoPorDefecto,
            IpOrigenPorDefecto,
            fechaDeclaracion ?? FechaDeclaracionPorDefecto);

    public static ConflictoInteres ReemplazoPendiente(
        Guid? postulacionId = null,
        Guid? convocatoriaId = null,
        Guid? usuarioDeclaranteId = null,
        Guid? asignacionReasignadaId = null,
        DateTimeOffset? fechaDeclaracion = null)
        => ConflictoInteres.Registrar(
            postulacionId ?? UuidV7.Nuevo(),
            convocatoriaId ?? UuidV7.Nuevo(),
            usuarioDeclaranteId ?? UuidV7.Nuevo(),
            RolConflicto.Evaluador,
            MotivoValidoPorDefecto,
            IpOrigenPorDefecto,
            fechaDeclaracion ?? FechaDeclaracionPorDefecto,
            asignacionReasignadaId ?? UuidV7.Nuevo(),
            asignacionReemplazoId: null);

    public static ConflictoInteres DeEvaluador(
        Guid? postulacionId = null,
        Guid? convocatoriaId = null,
        Guid? usuarioDeclaranteId = null,
        Guid? asignacionReasignadaId = null,
        Guid? asignacionReemplazoId = null,
        DateTimeOffset? fechaDeclaracion = null)
        => ConflictoInteres.Registrar(
            postulacionId ?? UuidV7.Nuevo(),
            convocatoriaId ?? UuidV7.Nuevo(),
            usuarioDeclaranteId ?? UuidV7.Nuevo(),
            RolConflicto.Evaluador,
            MotivoValidoPorDefecto,
            IpOrigenPorDefecto,
            fechaDeclaracion ?? FechaDeclaracionPorDefecto,
            asignacionReasignadaId ?? UuidV7.Nuevo(),
            asignacionReemplazoId ?? UuidV7.Nuevo());

    public static ConflictoInteres Delegado(
        Guid? postulacionId = null,
        Guid? convocatoriaId = null,
        Guid? usuarioDeclaranteId = null,
        Guid? usuarioDelegadoId = null,
        TipoDelegado tipoDelegado = TipoDelegado.Direccion)
    {
        var conflicto = DeCoordinador(postulacionId, convocatoriaId, usuarioDeclaranteId);
        conflicto.AsignarDelegado(
            usuarioDelegadoId ?? UuidV7.Nuevo(),
            tipoDelegado,
            FechaDeclaracionPorDefecto.AddHours(1),
            UuidV7.Nuevo());
        return conflicto;
    }
}
