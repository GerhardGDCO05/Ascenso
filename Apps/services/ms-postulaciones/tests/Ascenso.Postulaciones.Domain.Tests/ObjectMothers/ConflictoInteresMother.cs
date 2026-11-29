using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.ConflictosInteres.Agregados;
using Ascenso.Postulaciones.Domain.Enums;

namespace Ascenso.Postulaciones.Domain.Tests.ObjectMothers;

/// <summary>
/// Object Mother para fabricar instancias frescas de <see cref="ConflictoInteres"/> en los estados clave del negocio.
/// </summary>
public static class ConflictoInteresMother
{
    public const string MotivoValidoPorDefecto =
        "Vínculo familiar directo con la persona postulante en esta convocatoria.";

    public const string IpOrigenPorDefecto = "203.0.113.7";

    public static readonly DateTimeOffset FechaDeclaracionPorDefecto =
        new(2026, 11, 25, 15, 0, 0, TimeSpan.Zero);

    public static ConflictoInteres DeEvaluador(
        Guid? postulacionId = null,
        Guid? convocatoriaId = null,
        Guid? usuarioDeclaranteId = null,
        Guid? asignacionReasignadaId = null,
        Guid? asignacionReemplazoId = null,
        string motivo = MotivoValidoPorDefecto,
        string? ipOrigen = IpOrigenPorDefecto,
        DateTimeOffset? fechaDeclaracion = null)
        => ConflictoInteres.Registrar(
            postulacionId ?? UuidV7.Nuevo(),
            convocatoriaId ?? UuidV7.Nuevo(),
            usuarioDeclaranteId ?? UuidV7.Nuevo(),
            RolConflicto.Evaluador,
            motivo,
            ipOrigen,
            fechaDeclaracion ?? FechaDeclaracionPorDefecto,
            asignacionReasignadaId ?? UuidV7.Nuevo(),
            asignacionReemplazoId ?? UuidV7.Nuevo());

    public static ConflictoInteres ReemplazoPendiente(
        Guid? postulacionId = null,
        Guid? convocatoriaId = null,
        Guid? usuarioDeclaranteId = null,
        Guid? asignacionReasignadaId = null,
        string motivo = MotivoValidoPorDefecto,
        string? ipOrigen = IpOrigenPorDefecto,
        DateTimeOffset? fechaDeclaracion = null)
        => ConflictoInteres.Registrar(
            postulacionId ?? UuidV7.Nuevo(),
            convocatoriaId ?? UuidV7.Nuevo(),
            usuarioDeclaranteId ?? UuidV7.Nuevo(),
            RolConflicto.Evaluador,
            motivo,
            ipOrigen,
            fechaDeclaracion ?? FechaDeclaracionPorDefecto,
            asignacionReasignadaId ?? UuidV7.Nuevo(),
            asignacionReemplazoId: null);

    public static ConflictoInteres DeCoordinador(
        Guid? postulacionId = null,
        Guid? convocatoriaId = null,
        Guid? usuarioDeclaranteId = null,
        string motivo = MotivoValidoPorDefecto,
        string? ipOrigen = IpOrigenPorDefecto,
        DateTimeOffset? fechaDeclaracion = null)
        => ConflictoInteres.Registrar(
            postulacionId ?? UuidV7.Nuevo(),
            convocatoriaId ?? UuidV7.Nuevo(),
            usuarioDeclaranteId ?? UuidV7.Nuevo(),
            RolConflicto.Coordinador,
            motivo,
            ipOrigen,
            fechaDeclaracion ?? FechaDeclaracionPorDefecto);

    public static ConflictoInteres Delegado(
        Guid? postulacionId = null,
        Guid? convocatoriaId = null,
        Guid? usuarioDeclaranteId = null,
        Guid? usuarioDelegadoId = null,
        TipoDelegado tipoDelegado = TipoDelegado.Direccion,
        Guid? usuarioActorId = null,
        DateTimeOffset? fechaDeclaracion = null,
        DateTimeOffset? fechaDelegacion = null)
    {
        var fecha = fechaDeclaracion ?? FechaDeclaracionPorDefecto;
        var conflicto = DeCoordinador(
            postulacionId,
            convocatoriaId,
            usuarioDeclaranteId,
            fechaDeclaracion: fecha);

        conflicto.AsignarDelegado(
            usuarioDelegadoId ?? UuidV7.Nuevo(),
            tipoDelegado,
            fechaDelegacion ?? fecha.AddHours(1),
            usuarioActorId ?? UuidV7.Nuevo());

        return conflicto;
    }
}
