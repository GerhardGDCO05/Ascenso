using Ascenso.Postulaciones.Application.Tests.TestingApi;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;

namespace Ascenso.Postulaciones.Application.Tests.ConflictosInteres;

public sealed class AsignarDelegadoConflictoInteresAplicacionTests
{
    [Fact]
    public async Task Debe_AsignarDelegadoYPersistirUnaSolaVez_Cuando_DireccionAsignaDelegadoElegible()
    {
        var direccionId = UuidV7.Nuevo();
        var delegadoId = UuidV7.Nuevo();

        var escenario = new AsignarDelegadoAplicacionTestApi()
            .DadoConflictoDeCoordinadorPendiente()
            .DadoInvocador(direccionId);

        await escenario.CuandoSeAsignaDelegadoAsync(delegadoId, TipoDelegado.Direccion);

        await escenario.EntoncesPersisteUnaSolaVezYRespondeDelegadoAsync(delegadoId, "DIRECCION");
    }

    [Fact]
    public async Task Debe_AsignarDelegado_Cuando_OtroCoordinadorSinConflictoDelega()
    {
        var otroCoordinadorId = UuidV7.Nuevo();
        var delegadoId = UuidV7.Nuevo();

        var escenario = new AsignarDelegadoAplicacionTestApi()
            .DadoConflictoDeCoordinadorPendiente()
            .DadoInvocador(otroCoordinadorId);

        await escenario.CuandoSeAsignaDelegadoAsync(delegadoId, TipoDelegado.Coordinador);

        await escenario.EntoncesPersisteUnaSolaVezYRespondeDelegadoAsync(delegadoId, "COORDINADOR");
    }

    [Fact]
    public async Task Debe_RechazarCon404YSinPersistir_Cuando_ConflictoNoExiste()
    {
        var escenario = new AsignarDelegadoAplicacionTestApi()
            .DadoConflictoInexistente();

        await escenario.CuandoSeAsignaDelegadoAsync(UuidV7.Nuevo(), TipoDelegado.Direccion);

        await escenario.EntoncesFallaConNegocioYSinPersistirAsync<ConflictoInteresNoEncontradoException>(
            "CONFLICTO_INTERES_NO_ENCONTRADO",
            404);
    }

    [Fact]
    public async Task Debe_RechazarCon404YSinPersistir_Cuando_ConflictoPerteneceAOtraPostulacion()
    {
        var escenario = new AsignarDelegadoAplicacionTestApi()
            .DadoConflictoDeCoordinadorPendiente()
            .DadoSolicitudConOtraPostulacion();

        await escenario.CuandoSeAsignaDelegadoAsync(UuidV7.Nuevo(), TipoDelegado.Direccion);

        await escenario.EntoncesFallaConNegocioYSinPersistirAsync<ConflictoInteresNoEncontradoException>(
            "CONFLICTO_INTERES_NO_ENCONTRADO",
            404);
    }

    [Fact]
    public async Task Debe_RechazarCon403ConflictoDecisorYSinPersistir_Cuando_InvocadorEsElCoordinadorDeclarante()
    {
        var escenario = new AsignarDelegadoAplicacionTestApi()
            .DadoConflictoDeCoordinadorPendiente();
        escenario.DadoInvocador(escenario.DeclaranteId);

        await escenario.CuandoSeAsignaDelegadoAsync(UuidV7.Nuevo(), TipoDelegado.Coordinador);

        await escenario.EntoncesFallaConNegocioYSinPersistirAsync<ConflictoInteresDecisorDelegacionException>(
            "CONFLICTO_INTERES_DECISOR",
            403);
    }

    [Fact]
    public async Task Debe_RechazarCon403ConflictoDecisorYSinPersistir_Cuando_InvocadorTieneConflictoSobreLaPostulacion()
    {
        var invocadorConConflicto = UuidV7.Nuevo();

        var escenario = new AsignarDelegadoAplicacionTestApi()
            .DadoConflictoDeCoordinadorPendiente()
            .DadoInvocador(invocadorConConflicto)
            .DadoUsuarioConConflictoEnLaPostulacion(invocadorConConflicto);

        await escenario.CuandoSeAsignaDelegadoAsync(UuidV7.Nuevo(), TipoDelegado.Coordinador);

        await escenario.EntoncesFallaConNegocioYSinPersistirAsync<ConflictoInteresDecisorDelegacionException>(
            "CONFLICTO_INTERES_DECISOR",
            403);
    }

    [Fact]
    public async Task Debe_RechazarCon422DelegadoInvalidoYSinPersistir_Cuando_DelegadoPropuestoTieneConflicto()
    {
        var delegadoConConflicto = UuidV7.Nuevo();

        var escenario = new AsignarDelegadoAplicacionTestApi()
            .DadoConflictoDeCoordinadorPendiente()
            .DadoUsuarioConConflictoEnLaPostulacion(delegadoConConflicto);

        await escenario.CuandoSeAsignaDelegadoAsync(delegadoConConflicto, TipoDelegado.Coordinador);

        await escenario.EntoncesFallaConNegocioYSinPersistirAsync<DelegadoInvalidoException>(
            "DELEGADO_INVALIDO",
            422);
    }

    [Fact]
    public async Task Debe_Mantener409DelegacionYaAsignadaYSinPersistir_Cuando_ConflictoYaEstaDelegadoYDelegadoPropuestoTieneConflicto()
    {
        var delegadoOriginal = UuidV7.Nuevo();
        var delegadoConConflicto = UuidV7.Nuevo();

        var escenario = new AsignarDelegadoAplicacionTestApi()
            .DadoConflictoDeCoordinadorYaDelegado(delegadoOriginal)
            .DadoUsuarioConConflictoEnLaPostulacion(delegadoConConflicto);

        await escenario.CuandoSeAsignaDelegadoAsync(delegadoConConflicto, TipoDelegado.Coordinador);

        await escenario.EntoncesFallaConNegocioYSinPersistirAsync<DelegacionYaAsignadaException>(
            "DELEGACION_YA_ASIGNADA",
            409);
    }

    [Fact]
    public async Task Debe_Mantener422NoRequiereDelegacionYSinPersistir_Cuando_ConflictoEsDeEvaluadorYDelegadoPropuestoTieneConflicto()
    {
        var delegadoConConflicto = UuidV7.Nuevo();

        var escenario = new AsignarDelegadoAplicacionTestApi()
            .DadoConflictoDeEvaluador()
            .DadoUsuarioConConflictoEnLaPostulacion(delegadoConConflicto);

        await escenario.CuandoSeAsignaDelegadoAsync(delegadoConConflicto, TipoDelegado.Coordinador);

        await escenario.EntoncesFallaConNegocioYSinPersistirAsync<ConflictoNoRequiereDelegacionException>(
            "CONFLICTO_NO_REQUIERE_DELEGACION",
            422);
    }

    [Fact]
    public async Task Debe_PublicarEventoDeDelegacionConIpDelActorTrasCommit_Cuando_DelegacionEsExitosa()
    {
        var direccionId = UuidV7.Nuevo();
        var delegadoId = UuidV7.Nuevo();
        const string ipActorDelegacion = "198.51.100.77";

        var escenario = new AsignarDelegadoAplicacionTestApi()
            .DadoConflictoDeCoordinadorPendiente()
            .DadoInvocador(direccionId)
            .DadoIpOrigenActor(ipActorDelegacion);

        await escenario.CuandoSeAsignaDelegadoAsync(delegadoId, TipoDelegado.Direccion);

        await escenario.EntoncesPersisteUnaSolaVezYRespondeDelegadoAsync(delegadoId, "DIRECCION");
        await escenario.EntoncesPublicaEventoDeDelegacionTrasCommitAsync(
            direccionId,
            delegadoId,
            "DIRECCION",
            ipActorDelegacion);
    }

    [Fact]
    public async Task Debe_ConservarDelegacionYRegistrarFallo_Cuando_PublicadorDeAuditoriaFalla()
    {
        var direccionId = UuidV7.Nuevo();
        var delegadoId = UuidV7.Nuevo();

        var escenario = new AsignarDelegadoAplicacionTestApi()
            .DadoConflictoDeCoordinadorPendiente()
            .DadoInvocador(direccionId)
            .DadoFalloEnPublicadorDeAuditoria(new InvalidOperationException("Transporte no disponible."));

        await escenario.CuandoSeAsignaDelegadoAsync(delegadoId, TipoDelegado.Direccion);

        await escenario.EntoncesPersisteUnaSolaVezYRespondeDelegadoAsync(delegadoId, "DIRECCION");
        escenario.EntoncesRegistraFalloDeAuditoriaSinRevertir();
    }
}
