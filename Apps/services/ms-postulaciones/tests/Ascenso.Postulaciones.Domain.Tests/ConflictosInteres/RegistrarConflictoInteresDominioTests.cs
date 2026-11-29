using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Tests.TestingApi;

namespace Ascenso.Postulaciones.Domain.Tests.ConflictosInteres;

public sealed class RegistrarConflictoInteresDominioTests
{
    [Fact]
    public void Debe_ReasignarAsignacionPendienteSinCrearEvaluacion_Cuando_EvaluadorDeclaraConflictoSinEvaluacion()
    {
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();
        var evaluadorC = UuidV7.Nuevo();

        var escenario = new RegistrarConflictoInteresTestApi()
            .DadoUnComiteActivoConMiembros(evaluadorA, evaluadorB, evaluadorC)
            .DadoAsignacionPendientePara(evaluadorA)
            .DadoAsignacionPendientePara(evaluadorB);

        escenario.CuandoElEvaluadorDeclaraConflicto();

        escenario
            .EntoncesElConflictoSeRegistraConEstado(EstadoSeguimientoConflictoInteres.Reemplazado)
            .EntoncesLaAsignacionDelDeclaranteQuedaReasignadaPorConflicto()
            .EntoncesNoSeCreaNingunaEvaluacion();
    }

    [Fact]
    public void Debe_ReasignarAutomaticamenteAlCandidatoElegibleHeredandoPlazo_Cuando_ExisteMiembroDisponibleEnComite()
    {
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();
        var evaluadorC = UuidV7.Nuevo();

        var escenario = new RegistrarConflictoInteresTestApi()
            .DadoUnComiteActivoConMiembros(evaluadorA, evaluadorB, evaluadorC)
            .DadoAsignacionPendientePara(evaluadorA)
            .DadoAsignacionPendientePara(evaluadorB);

        escenario.CuandoElEvaluadorDeclaraConflicto();

        escenario
            .EntoncesElConflictoSeRegistraConEstado(EstadoSeguimientoConflictoInteres.Reemplazado)
            .EntoncesLaAsignacionDelDeclaranteQuedaReasignadaPorConflicto()
            .EntoncesSeCreaAsignacionDeReemplazoPara(evaluadorC);
    }

    [Fact]
    public void Debe_InvalidarBorradorYReasignarAsignacionEnProgreso_Cuando_EvaluadorConBorradorDeclaraConflicto()
    {
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();
        var evaluadorC = UuidV7.Nuevo();

        var escenario = new RegistrarConflictoInteresTestApi()
            .DadoUnComiteActivoConMiembros(evaluadorA, evaluadorB, evaluadorC)
            .DadoAsignacionEnProgresoConBorradorPara(evaluadorA)
            .DadoAsignacionPendientePara(evaluadorB);

        escenario.CuandoElEvaluadorDeclaraConflicto();

        escenario
            .EntoncesElConflictoSeRegistraConEstado(EstadoSeguimientoConflictoInteres.Reemplazado)
            .EntoncesLaAsignacionDelDeclaranteQuedaReasignadaPorConflicto()
            .EntoncesLaEvaluacionQuedaInvalidadaConservandoPuntaje(null);
    }

    [Fact]
    public void Debe_InvalidarEvaluacionDefinitivaConservandoPuntaje80YReasignarCompletada_Cuando_EvaluadorYaEnvioEvaluacion()
    {
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();
        var evaluadorC = UuidV7.Nuevo();

        var escenario = new RegistrarConflictoInteresTestApi()
            .DadoUnComiteActivoConMiembros(evaluadorA, evaluadorB, evaluadorC)
            .DadoAsignacionCompletadaConEvaluacionDefinitivaPara(evaluadorA, puntajeDefinitivo: 80.00m)
            .DadoAsignacionPendientePara(evaluadorB);

        escenario.CuandoElEvaluadorDeclaraConflicto();

        escenario
            .EntoncesElConflictoSeRegistraConEstado(EstadoSeguimientoConflictoInteres.Reemplazado)
            .EntoncesLaAsignacionDelDeclaranteQuedaReasignadaPorConflicto()
            .EntoncesLaEvaluacionQuedaInvalidadaConservandoPuntaje(80.00m)
            .EntoncesLaEvaluacionInvalidadaConservaFechaEnvioYIncrementaVersion(
                ObjectMothers.EvaluacionMother.FechaEvaluacionPorDefecto,
                versionEsperada: 3);
    }

    [Fact]
    public void Debe_RechazarNuevaReasignacion_Cuando_AsignacionYaEstaReasignadaPorConflicto()
    {
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();
        var evaluadorC = UuidV7.Nuevo();

        var escenario = new RegistrarConflictoInteresTestApi()
            .DadoUnComiteActivoConMiembros(evaluadorA, evaluadorB, evaluadorC)
            .DadoAsignacionPendientePara(evaluadorA)
            .DadoAsignacionPendientePara(evaluadorB)
            .CuandoElEvaluadorDeclaraConflicto();

        escenario.CuandoSeIntentaReasignarNuevamenteLaAsignacionYaReasignada();

        escenario
            .EntoncesFallaCon<AsignacionNoEvaluableException>("ASIGNACION_NO_EVALUABLE", 409)
            .EntoncesLaAsignacionDelDeclaranteQuedaReasignadaPorConflicto();
    }

    [Fact]
    public void Debe_RechazarIniciarEvaluacion_Cuando_AsignacionYaEstaReasignadaPorConflicto()
    {
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();
        var evaluadorC = UuidV7.Nuevo();

        var escenario = new RegistrarConflictoInteresTestApi()
            .DadoUnComiteActivoConMiembros(evaluadorA, evaluadorB, evaluadorC)
            .DadoAsignacionPendientePara(evaluadorA)
            .DadoAsignacionPendientePara(evaluadorB)
            .CuandoElEvaluadorDeclaraConflicto();

        escenario.CuandoSeIntentaIniciarLaAsignacionYaReasignada();

        escenario
            .EntoncesFallaCon<AsignacionNoEvaluableException>("ASIGNACION_NO_EVALUABLE", 409)
            .EntoncesLaAsignacionDelDeclaranteQuedaReasignadaPorConflicto();
    }

    [Fact]
    public void Debe_RechazarCompletarEvaluacion_Cuando_AsignacionYaEstaReasignadaPorConflicto()
    {
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();
        var evaluadorC = UuidV7.Nuevo();

        var escenario = new RegistrarConflictoInteresTestApi()
            .DadoUnComiteActivoConMiembros(evaluadorA, evaluadorB, evaluadorC)
            .DadoAsignacionPendientePara(evaluadorA)
            .DadoAsignacionPendientePara(evaluadorB)
            .CuandoElEvaluadorDeclaraConflicto();

        escenario.CuandoSeIntentaCompletarLaAsignacionYaReasignada();

        escenario
            .EntoncesFallaCon<AsignacionNoEvaluableException>("ASIGNACION_NO_EVALUABLE", 409)
            .EntoncesLaAsignacionDelDeclaranteQuedaReasignadaPorConflicto();
    }

    [Fact]
    public void Debe_RechazarSegundaInvalidacionCon409_Cuando_EvaluacionYaFueInvalidadaPorConflicto()
    {
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();
        var evaluadorC = UuidV7.Nuevo();

        var escenario = new RegistrarConflictoInteresTestApi()
            .DadoUnComiteActivoConMiembros(evaluadorA, evaluadorB, evaluadorC)
            .DadoAsignacionCompletadaConEvaluacionDefinitivaPara(evaluadorA, puntajeDefinitivo: 80.00m)
            .DadoAsignacionPendientePara(evaluadorB)
            .CuandoElEvaluadorDeclaraConflicto();

        escenario.CuandoSeIntentaInvalidarNuevamenteLaEvaluacionYaInvalidada();

        escenario
            .EntoncesFallaCon<EvaluacionInvalidadaException>("EVALUACION_INVALIDADA", 409);
    }

    [Fact]
    public void Debe_RegistrarComoReemplazoPendienteSinAbortar_Cuando_NoExisteCandidatoElegibleEnComite()
    {
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();

        var escenario = new RegistrarConflictoInteresTestApi()
            .DadoUnComiteActivoConMiembros(evaluadorA, evaluadorB)
            .DadoAsignacionCompletadaConEvaluacionDefinitivaPara(evaluadorA, puntajeDefinitivo: 80.00m)
            .DadoAsignacionPendientePara(evaluadorB);

        escenario.CuandoElEvaluadorDeclaraConflicto();

        escenario
            .EntoncesElConflictoSeRegistraConEstado(EstadoSeguimientoConflictoInteres.ReemplazoPendiente)
            .EntoncesLaAsignacionDelDeclaranteQuedaReasignadaPorConflicto()
            .EntoncesLaEvaluacionQuedaInvalidadaConservandoPuntaje(80.00m)
            .EntoncesNoSeCreaAsignacionDeReemplazo();
    }

    [Fact]
    public void Debe_RegistrarComoReemplazoPendienteSinAbortar_Cuando_NoExisteComiteActivo()
    {
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();
        var evaluadorC = UuidV7.Nuevo();

        var escenario = new RegistrarConflictoInteresTestApi()
            .DadoUnComiteActivoConMiembros(evaluadorA, evaluadorB, evaluadorC)
            .DadoAsignacionPendientePara(evaluadorA)
            .DadoAsignacionPendientePara(evaluadorB)
            .DadoSinComiteActivo();

        escenario.CuandoElEvaluadorDeclaraConflicto();

        escenario
            .EntoncesElConflictoSeRegistraConEstado(EstadoSeguimientoConflictoInteres.ReemplazoPendiente)
            .EntoncesLaAsignacionDelDeclaranteQuedaReasignadaPorConflicto()
            .EntoncesNoSeCreaAsignacionDeReemplazo();
    }

    [Fact]
    public void Debe_RegistrarComoReemplazoPendienteSinAbortar_Cuando_ElComiteEstaInactivo()
    {
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();
        var evaluadorC = UuidV7.Nuevo();

        var escenario = new RegistrarConflictoInteresTestApi()
            .DadoUnComiteActivoConMiembros(evaluadorA, evaluadorB, evaluadorC)
            .DadoAsignacionPendientePara(evaluadorA)
            .DadoAsignacionPendientePara(evaluadorB)
            .DadoUnComiteInactivoConMiembros(evaluadorA, evaluadorB, evaluadorC);

        escenario.CuandoElEvaluadorDeclaraConflicto();

        escenario
            .EntoncesElConflictoSeRegistraConEstado(EstadoSeguimientoConflictoInteres.ReemplazoPendiente)
            .EntoncesLaAsignacionDelDeclaranteQuedaReasignadaPorConflicto()
            .EntoncesNoSeCreaAsignacionDeReemplazo();
    }

    [Fact]
    public void Debe_RegistrarComoReemplazoPendiente_Cuando_FechaLimiteEvaluacionYaVencio()
    {
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();
        var evaluadorC = UuidV7.Nuevo();
        var fechaLimitePasada = new DateTimeOffset(2026, 11, 24, 23, 59, 59, TimeSpan.Zero);
        var ahora = new DateTimeOffset(2026, 11, 25, 15, 0, 0, TimeSpan.Zero);

        var escenario = new RegistrarConflictoInteresTestApi()
            .DadoUnComiteActivoConMiembros(evaluadorA, evaluadorB, evaluadorC)
            .DadoFechaLimiteEvaluacion(fechaLimitePasada)
            .DadoInstanteActual(ahora)
            .DadoAsignacionPendientePara(evaluadorA)
            .DadoAsignacionPendientePara(evaluadorB);

        escenario.CuandoElEvaluadorDeclaraConflicto();

        escenario
            .EntoncesElConflictoSeRegistraConEstado(EstadoSeguimientoConflictoInteres.ReemplazoPendiente)
            .EntoncesLaAsignacionDelDeclaranteQuedaReasignadaPorConflicto()
            .EntoncesNoSeCreaAsignacionDeReemplazo();
    }

    [Fact]
    public void Debe_OmitirCandidatoConConflictoPrevioYAsignarAlSiguienteElegible_Cuando_ExisteOtroMiembroDisponible()
    {
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();
        var evaluadorCConConflicto = UuidV7.Nuevo();
        var evaluadorD = UuidV7.Nuevo();

        var escenario = new RegistrarConflictoInteresTestApi()
            .DadoUnComiteActivoConMiembros(evaluadorA, evaluadorB, evaluadorCConConflicto, evaluadorD)
            .DadoAsignacionPendientePara(evaluadorA)
            .DadoAsignacionPendientePara(evaluadorB)
            .DadoUsuarioConConflictoPrevio(evaluadorCConConflicto);

        escenario.CuandoElEvaluadorDeclaraConflicto();

        escenario
            .EntoncesElConflictoSeRegistraConEstado(EstadoSeguimientoConflictoInteres.Reemplazado)
            .EntoncesSeCreaAsignacionDeReemplazoPara(evaluadorD);
    }

    [Fact]
    public void Debe_SeleccionarCandidatoConMenorCargaAbierta_Cuando_ExistenVariosCandidatosElegibles()
    {
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();
        var evaluadorCarga3 = UuidV7.Nuevo();
        var evaluadorCarga1 = UuidV7.Nuevo();

        var escenario = new RegistrarConflictoInteresTestApi()
            .DadoUnComiteActivoConMiembros(evaluadorA, evaluadorB, evaluadorCarga3, evaluadorCarga1)
            .DadoAsignacionPendientePara(evaluadorA)
            .DadoAsignacionPendientePara(evaluadorB)
            .DadoCargaAbiertaParaUsuario(evaluadorCarga3, 3)
            .DadoCargaAbiertaParaUsuario(evaluadorCarga1, 1);

        escenario.CuandoElEvaluadorDeclaraConflicto();

        escenario
            .EntoncesElConflictoSeRegistraConEstado(EstadoSeguimientoConflictoInteres.Reemplazado)
            .EntoncesSeCreaAsignacionDeReemplazoPara(evaluadorCarga1);
    }

    [Theory]
    [InlineData(true, false, null, RolConflicto.Evaluador)]
    [InlineData(true, false, RolConflicto.Evaluador, RolConflicto.Evaluador)]
    [InlineData(false, true, null, RolConflicto.Coordinador)]
    [InlineData(false, true, RolConflicto.Coordinador, RolConflicto.Coordinador)]
    [InlineData(true, true, RolConflicto.Evaluador, RolConflicto.Evaluador)]
    [InlineData(true, true, RolConflicto.Coordinador, RolConflicto.Coordinador)]
    public void Debe_ResolverElRolDeclaranteDesdeLosRolesDelToken_Cuando_LaCombinacionEsValida(
        bool esMiembroComite,
        bool esCoordinador,
        RolConflicto? rolSolicitado,
        RolConflicto rolEsperado)
    {
        var escenario = new RegistrarConflictoInteresTestApi();

        escenario.CuandoSeResuelveElRolDeclarante(esMiembroComite, esCoordinador, rolSolicitado);

        escenario.EntoncesElRolResueltoEs(rolEsperado);
    }

    [Fact]
    public void Debe_RechazarCon422RolRequerido_Cuando_UsuarioPoseeAmbosRolesYNoIndicaCual()
    {
        var escenario = new RegistrarConflictoInteresTestApi();

        escenario.CuandoSeResuelveElRolDeclarante(
            esMiembroComite: true,
            esCoordinador: true,
            rolSolicitado: null);

        escenario.EntoncesFallaCon<RolDeclaranteRequeridoException>("ROL_DECLARANTE_REQUERIDO", 422);
    }

    [Theory]
    [InlineData(true, false, RolConflicto.Coordinador)]
    [InlineData(false, true, RolConflicto.Evaluador)]
    [InlineData(false, false, null)]
    [InlineData(false, false, RolConflicto.Evaluador)]
    public void Debe_RechazarCon403RolNoAutorizado_Cuando_SolicitaUnRolQueNoPosee(
        bool esMiembroComite,
        bool esCoordinador,
        RolConflicto? rolSolicitado)
    {
        var escenario = new RegistrarConflictoInteresTestApi();

        escenario.CuandoSeResuelveElRolDeclarante(esMiembroComite, esCoordinador, rolSolicitado);

        escenario.EntoncesFallaCon<RolDeclaranteNoAutorizadoException>("ROL_DECLARANTE_NO_AUTORIZADO", 403);
    }

    [Fact]
    public void Debe_RegistrarConflictoDeCoordinadorEnDelegacionPendienteSinAsignaciones_Cuando_CoordinadorDeclara()
    {
        var coordinadorId = UuidV7.Nuevo();
        var escenario = new RegistrarConflictoInteresTestApi();

        escenario.CuandoElCoordinadorDeclaraConflicto(coordinadorId);

        escenario.EntoncesElConflictoDeCoordinadorQuedaPendienteDeDelegacion();
    }
}
