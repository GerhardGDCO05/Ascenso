using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Tests.TestingApi;

namespace Ascenso.Postulaciones.Domain.Tests.ConflictosInteres;

public sealed class AsignacionEvaluadoresConflictoDominioTests
{
    [Fact]
    public void Debe_RechazarCon422EvaluadorConConflicto_Cuando_SeleccionManualIncluyeUsuarioConConflicto()
    {
        var evaluadorConConflicto = UuidV7.Nuevo();
        var evaluadorElegible = UuidV7.Nuevo();

        var escenario = new AsignacionEvaluadoresConflictoTestApi()
            .DadoUnComiteActivoConMiembros(evaluadorConConflicto, evaluadorElegible)
            .DadoEvaluadorConConflictoSobreLaPostulacion(evaluadorConConflicto);

        escenario.CuandoSeAsignanManualmente(evaluadorConConflicto, evaluadorElegible);

        escenario.EntoncesFallaCon<EvaluadorConConflictoInteresException>(
            "EVALUADOR_CON_CONFLICTO_INTERES",
            422);
    }

    [Fact]
    public void Debe_OmitirEvaluadorConConflictoYAsignarSoloElegibles_Cuando_SeleccionEsAutomatica()
    {
        var evaluadorConConflicto = UuidV7.Nuevo();
        var evaluadorElegible1 = UuidV7.Nuevo();
        var evaluadorElegible2 = UuidV7.Nuevo();

        var escenario = new AsignacionEvaluadoresConflictoTestApi()
            .DadoUnComiteActivoConMiembros(evaluadorConConflicto, evaluadorElegible1, evaluadorElegible2)
            .DadoEvaluadorConConflictoSobreLaPostulacion(evaluadorConConflicto);

        escenario.CuandoSeAsignanAutomaticamente(2);

        escenario.EntoncesSeAsignanExclusivamente(evaluadorElegible1, evaluadorElegible2);
    }

    [Fact]
    public void Debe_RechazarCon422EvaluacionesInsuficientes_Cuando_DescartadosLosConflictosNoAlcanzanElegibles()
    {
        var evaluadorConConflicto = UuidV7.Nuevo();
        var evaluadorElegible = UuidV7.Nuevo();

        var escenario = new AsignacionEvaluadoresConflictoTestApi()
            .DadoUnComiteActivoConMiembros(evaluadorConConflicto, evaluadorElegible)
            .DadoEvaluadorConConflictoSobreLaPostulacion(evaluadorConConflicto);

        escenario.CuandoSeAsignanAutomaticamente(2);

        escenario.EntoncesFallaCon<EvaluadoresInsuficientesException>(
            "EVALUACIONES_INSUFICIENTES",
            422);
    }

    [Fact]
    public void Debe_CerrarConflictoPendienteConservandoDatosOriginalesInmutables_Cuando_SeMarcaReemplazado()
    {
        var nuevaAsignacionId = UuidV7.Nuevo();

        var escenario = new AsignacionEvaluadoresConflictoTestApi()
            .DadoConflictoEnReemplazoPendiente();

        escenario.CuandoSeCierraReemplazoPendienteCon(nuevaAsignacionId);

        escenario.EntoncesElConflictoQuedaReemplazadoConservandoOrigenInmutable(nuevaAsignacionId);
    }
}
