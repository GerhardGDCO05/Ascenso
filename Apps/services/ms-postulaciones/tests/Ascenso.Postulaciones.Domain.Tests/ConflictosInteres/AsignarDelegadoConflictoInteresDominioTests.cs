using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Tests.TestingApi;

namespace Ascenso.Postulaciones.Domain.Tests.ConflictosInteres;

public sealed class AsignarDelegadoConflictoInteresDominioTests
{
    [Fact]
    public void Debe_TransicionarADelegadoConservandoDatosOriginalesInmutables_Cuando_ConflictoDeCoordinadorEstaPendiente()
    {
        var delegadoId = UuidV7.Nuevo();
        var escenario = new DelegarConflictoInteresTestApi()
            .DadoConflictoDeCoordinadorPendienteDeDelegacion();

        escenario.CuandoSeAsignaDelegado(delegadoId, TipoDelegado.Direccion);

        escenario.EntoncesQuedaDelegadoConInmutabilidadDeOrigen(delegadoId, TipoDelegado.Direccion);
    }

    [Fact]
    public void Debe_RechazarCon409DelegacionYaAsignadaConservandoOriginal_Cuando_ConflictoYaEstaDelegado()
    {
        var delegadoOriginal = UuidV7.Nuevo();
        var nuevoDelegado = UuidV7.Nuevo();
        var escenario = new DelegarConflictoInteresTestApi()
            .DadoConflictoDeCoordinadorYaDelegado(delegadoOriginal);

        escenario.CuandoSeAsignaDelegado(nuevoDelegado, TipoDelegado.Coordinador);

        escenario.EntoncesFallaConYConservaEstadoOriginal<DelegacionYaAsignadaException>(
            "DELEGACION_YA_ASIGNADA",
            409);
    }

    [Fact]
    public void Debe_RechazarCon422NoRequiereDelegacion_Cuando_ConflictoEsDeEvaluador()
    {
        var delegadoId = UuidV7.Nuevo();
        var escenario = new DelegarConflictoInteresTestApi()
            .DadoConflictoDeEvaluador();

        escenario.CuandoSeAsignaDelegado(delegadoId, TipoDelegado.Coordinador);

        escenario.EntoncesFallaConYConservaEstadoOriginal<ConflictoNoRequiereDelegacionException>(
            "CONFLICTO_NO_REQUIERE_DELEGACION",
            422);
    }

    [Fact]
    public void Debe_RechazarCon422DelegadoInvalido_Cuando_DelegadoEsElPropioDeclarante()
    {
        var escenario = new DelegarConflictoInteresTestApi()
            .DadoConflictoDeCoordinadorPendienteDeDelegacion();

        escenario.CuandoSeAsignaDelegado(escenario.DeclaranteId, TipoDelegado.Coordinador);

        escenario.EntoncesFallaConYConservaEstadoOriginal<DelegadoInvalidoException>(
            "DELEGADO_INVALIDO",
            422);
    }

    [Fact]
    public void Debe_Mantener409DelegacionYaAsignada_Cuando_ConflictoYaEstaDelegadoYDelegadoPropuestoTieneConflicto()
    {
        var delegadoOriginal = UuidV7.Nuevo();
        var delegadoConConflicto = UuidV7.Nuevo();
        var escenario = new DelegarConflictoInteresTestApi()
            .DadoConflictoDeCoordinadorYaDelegado(delegadoOriginal);

        escenario.CuandoSeAsignaDelegado(
            delegadoConConflicto,
            TipoDelegado.Coordinador,
            delegadoTieneConflictoEnPostulacion: true);

        escenario.EntoncesFallaConYConservaEstadoOriginal<DelegacionYaAsignadaException>(
            "DELEGACION_YA_ASIGNADA",
            409);
    }

    [Fact]
    public void Debe_Mantener422NoRequiereDelegacion_Cuando_ConflictoEsDeEvaluadorYDelegadoPropuestoTieneConflicto()
    {
        var delegadoConConflicto = UuidV7.Nuevo();
        var escenario = new DelegarConflictoInteresTestApi()
            .DadoConflictoDeEvaluador();

        escenario.CuandoSeAsignaDelegado(
            delegadoConConflicto,
            TipoDelegado.Coordinador,
            delegadoTieneConflictoEnPostulacion: true);

        escenario.EntoncesFallaConYConservaEstadoOriginal<ConflictoNoRequiereDelegacionException>(
            "CONFLICTO_NO_REQUIERE_DELEGACION",
            422);
    }
}
