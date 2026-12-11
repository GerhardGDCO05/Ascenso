using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.ListaEspera.Agregados;

namespace Ascenso.Postulaciones.Domain.Tests.ObjectMothers;

/// <summary>
/// Object Mother para fabricar instancias frescas de <see cref="EntradaListaEspera"/>
/// en estados clave del ciclo de vida de la lista de espera (RF-10 / HU 10.2).
/// </summary>
public static class EntradaListaEsperaMother
{
    public static readonly DateTimeOffset FechaIngresoPorDefecto =
        new(2026, 11, 27, 14, 0, 0, TimeSpan.Zero);

    public static readonly DateTimeOffset FechaElegibilidadPorDefecto =
        new(2026, 11, 28, 16, 30, 0, TimeSpan.Zero);

    public static readonly DateTimeOffset FechaPromocionPorDefecto =
        new(2026, 11, 29, 19, 0, 0, TimeSpan.Zero);

    public static EntradaListaEspera EnEspera(
        Guid? convocatoriaId = null,
        Guid? programaBecaId = null,
        Guid? postulacionId = null,
        int posicionOrden = 1,
        decimal montoEstimadoBecaSnapshot = 1500.00m,
        DateTimeOffset? fechaIngreso = null,
        Guid? actorId = null)
        => EntradaListaEspera.Crear(
            convocatoriaId ?? UuidV7.Nuevo(),
            programaBecaId ?? UuidV7.Nuevo(),
            postulacionId ?? UuidV7.Nuevo(),
            posicionOrden,
            montoEstimadoBecaSnapshot,
            fechaIngreso ?? FechaIngresoPorDefecto,
            actorId ?? UuidV7.Nuevo());

    public static EntradaListaEspera ElegiblePorVacante(
        Guid? convocatoriaId = null,
        Guid? programaBecaId = null,
        Guid? postulacionId = null,
        int posicionOrden = 1,
        decimal montoEstimadoBecaSnapshot = 1500.00m,
        DateTimeOffset? fechaIngreso = null,
        DateTimeOffset? fechaElegibilidad = null,
        Guid? actorId = null)
    {
        var entrada = EnEspera(
            convocatoriaId,
            programaBecaId,
            postulacionId,
            posicionOrden,
            montoEstimadoBecaSnapshot,
            fechaIngreso,
            actorId);

        entrada.MarcarElegiblePorVacante(
            fechaElegibilidad ?? FechaElegibilidadPorDefecto,
            actorId ?? UuidV7.Nuevo());

        return entrada;
    }

    public static EntradaListaEspera Promovida(
        Guid? convocatoriaId = null,
        Guid? programaBecaId = null,
        Guid? postulacionId = null,
        int posicionOrden = 1,
        decimal montoEstimadoBecaSnapshot = 1500.00m,
        DateTimeOffset? fechaIngreso = null,
        DateTimeOffset? fechaPromocion = null,
        Guid? promovidoPorUsuarioId = null,
        string? motivoPromocion = "Vacante confirmada por liberación de cupo.")
    {
        var entrada = EnEspera(
            convocatoriaId,
            programaBecaId,
            postulacionId,
            posicionOrden,
            montoEstimadoBecaSnapshot,
            fechaIngreso);

        entrada.Promover(
            fechaPromocion ?? FechaPromocionPorDefecto,
            promovidoPorUsuarioId ?? UuidV7.Nuevo(),
            motivoPromocion);

        return entrada;
    }
}
