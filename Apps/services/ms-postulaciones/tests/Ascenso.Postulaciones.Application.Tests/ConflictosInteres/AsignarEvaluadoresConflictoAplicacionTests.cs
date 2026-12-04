using Ascenso.Postulaciones.Application.Tests.TestingApi;
using Ascenso.Postulaciones.Domain.Comun;

namespace Ascenso.Postulaciones.Application.Tests.ConflictosInteres;

public sealed class AsignarEvaluadoresConflictoAplicacionTests
{
    [Fact]
    public async Task Debe_RechazarCon422YSinPersistir_Cuando_AsignacionManualIncluyeEvaluadorConConflicto()
    {
        var evaluadorConConflicto = UuidV7.Nuevo();
        var evaluadorElegible = UuidV7.Nuevo();

        var escenario = new AsignarEvaluadoresConflictoTestApi()
            .DadoComiteActivoConMiembros(evaluadorConConflicto, evaluadorElegible)
            .DadoEvaluadorConConflicto(evaluadorConConflicto);

        await escenario.CuandoSeAsignanManualmenteAsync(evaluadorConConflicto, evaluadorElegible);

        await escenario.EntoncesRechazaCon422ConflictoYSinPersistirAsync();
    }

    [Fact]
    public async Task Debe_CerrarConflictoMasAntiguoEnLaMismaTransaccion_Cuando_AsignacionManualCreaReemplazo()
    {
        var evaluadorVigente = UuidV7.Nuevo();
        var evaluadorNuevo = UuidV7.Nuevo();
        var fechaBase = new DateTimeOffset(2026, 11, 25, 10, 0, 0, TimeSpan.Zero);

        var escenario = new AsignarEvaluadoresConflictoTestApi()
            .DadoComiteActivoConMiembros(evaluadorVigente, evaluadorNuevo)
            .DadoAsignacionVigentePara(evaluadorVigente)
            .DadoConflictoEnReemplazoPendiente(out var conflictoReciente, fechaBase.AddHours(1))
            .DadoConflictoEnReemplazoPendiente(out var conflictoAntiguo, fechaBase);

        await escenario.CuandoSeAsignanManualmenteAsync(evaluadorNuevo);

        await escenario.EntoncesPersisteEnUnaTransaccionYCierraConflictoConPrimeraAsignacionAsync(conflictoAntiguo);
        escenario.EntoncesConflictoPermanecePendiente(conflictoReciente);
    }

    [Fact]
    public async Task Debe_CerrarConflictoPendiente_Cuando_AsignacionAutomaticaCreaNuevasAsignaciones()
    {
        var evaluadorVigente = UuidV7.Nuevo();
        var evaluadorNuevo = UuidV7.Nuevo();

        var escenario = new AsignarEvaluadoresConflictoTestApi()
            .DadoComiteActivoConMiembros(evaluadorVigente, evaluadorNuevo)
            .DadoAsignacionVigentePara(evaluadorVigente)
            .DadoConflictoEnReemplazoPendiente(out var conflictoPendiente);

        await escenario.CuandoSeAsignanAutomaticamenteAsync(1);

        await escenario.EntoncesPersisteEnUnaTransaccionYCierraConflictoConPrimeraAsignacionAsync(conflictoPendiente);
    }

    [Fact]
    public async Task Debe_CerrarSoloElConflictoPendienteSinAlterarOtros_Cuando_HayMasAsignacionesNuevasQuePendientes()
    {
        var evaluadorNuevo1 = UuidV7.Nuevo();
        var evaluadorNuevo2 = UuidV7.Nuevo();

        var escenario = new AsignarEvaluadoresConflictoTestApi()
            .DadoComiteActivoConMiembros(evaluadorNuevo1, evaluadorNuevo2)
            .DadoConflictoEnReemplazoPendiente(out var unicoPendiente);

        await escenario.CuandoSeAsignanManualmenteAsync(evaluadorNuevo1, evaluadorNuevo2);

        await escenario.EntoncesPersisteEnUnaTransaccionYCierraConflictoConPrimeraAsignacionAsync(unicoPendiente);
    }
}
