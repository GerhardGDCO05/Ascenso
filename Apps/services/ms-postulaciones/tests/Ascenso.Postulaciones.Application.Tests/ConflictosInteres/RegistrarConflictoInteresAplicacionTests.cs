using Ascenso.Postulaciones.Application.Tests.TestingApi;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;

namespace Ascenso.Postulaciones.Application.Tests.ConflictosInteres;

public sealed class RegistrarConflictoInteresAplicacionTests
{
    [Fact]
    public async Task Debe_PersistirConflictoYReemplazoEnUnaTransaccionSinIpOrigen_Cuando_EvaluadorConAsignacionPendienteDeclara()
    {
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();
        var evaluadorC = UuidV7.Nuevo();

        var escenario = new RegistrarConflictoInteresAplicacionTestApi()
            .DadoUnComiteActivoConMiembros(evaluadorA, evaluadorB, evaluadorC)
            .DadoEvaluadorAutenticado(evaluadorA)
            .DadoAsignacionPendientePara(evaluadorA)
            .DadoAsignacionPendientePara(evaluadorB);

        await escenario.CuandoSeRegistraElConflictoAsync();

        await escenario.EntoncesPersisteEnUnaSolaTransaccionYRespondeDtoSinIpOrigenAsync("REEMPLAZADO");
        await escenario.EntoncesPersisteAsignacionDeReemplazoParaAsync(evaluadorC);
    }

    [Fact]
    public async Task Debe_InvalidarEvaluacionDefinitivaYAsignacionEnUnaSolaTransaccion_Cuando_EvaluadorYaEnvioEvaluacion()
    {
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();
        var evaluadorC = UuidV7.Nuevo();

        var escenario = new RegistrarConflictoInteresAplicacionTestApi()
            .DadoUnComiteActivoConMiembros(evaluadorA, evaluadorB, evaluadorC)
            .DadoEvaluadorAutenticado(evaluadorA)
            .DadoAsignacionCompletadaConEvaluacionDefinitivaPara(evaluadorA, puntajeDefinitivo: 80.00m)
            .DadoAsignacionPendientePara(evaluadorB);

        await escenario.CuandoSeRegistraElConflictoAsync();

        await escenario.EntoncesPersisteEnUnaSolaTransaccionYRespondeDtoSinIpOrigenAsync("REEMPLAZADO");
        escenario.EntoncesLaAsignacionYEvaluacionDelDeclaranteQuedanInvalidadas(80.00m);
        await escenario.EntoncesPersisteAsignacionDeReemplazoParaAsync(evaluadorC);
    }

    [Fact]
    public async Task Debe_PersistirConflictoComoReemplazoPendienteSinNuevasAsignaciones_Cuando_NoHayCandidatoElegible()
    {
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();

        var escenario = new RegistrarConflictoInteresAplicacionTestApi()
            .DadoUnComiteActivoConMiembros(evaluadorA, evaluadorB)
            .DadoEvaluadorAutenticado(evaluadorA)
            .DadoAsignacionCompletadaConEvaluacionDefinitivaPara(evaluadorA, puntajeDefinitivo: 80.00m)
            .DadoAsignacionPendientePara(evaluadorB);

        await escenario.CuandoSeRegistraElConflictoAsync();

        await escenario.EntoncesPersisteEnUnaSolaTransaccionYRespondeDtoSinIpOrigenAsync("REEMPLAZO_PENDIENTE");
        escenario.EntoncesLaAsignacionYEvaluacionDelDeclaranteQuedanInvalidadas(80.00m);
        await escenario.EntoncesNoCreaNuevasAsignacionesAsync();
    }

    [Fact]
    public async Task Debe_PersistirConflictoComoReemplazoPendienteSinAbortar_Cuando_NoExisteComiteActivo()
    {
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();
        var evaluadorC = UuidV7.Nuevo();

        var escenario = new RegistrarConflictoInteresAplicacionTestApi()
            .DadoUnComiteActivoConMiembros(evaluadorA, evaluadorB, evaluadorC)
            .DadoEvaluadorAutenticado(evaluadorA)
            .DadoAsignacionPendientePara(evaluadorA)
            .DadoAsignacionPendientePara(evaluadorB)
            .DadoSinComiteActivo();

        await escenario.CuandoSeRegistraElConflictoAsync();

        await escenario.EntoncesPersisteEnUnaSolaTransaccionYRespondeDtoSinIpOrigenAsync("REEMPLAZO_PENDIENTE");
        await escenario.EntoncesNoCreaNuevasAsignacionesAsync();
    }

    [Theory]
    [InlineData("")]
    [InlineData("         ")]
    [InlineData("   corto   ")]
    public async Task Debe_RechazarConValidacionFallidaYSinPersistir_Cuando_MotivoEsVacioOMenorA10Caracteres(
        string motivoInvalido)
    {
        var escenario = new RegistrarConflictoInteresAplicacionTestApi()
            .DadoMotivo(motivoInvalido);

        await escenario.CuandoSeRegistraElConflictoAsync();

        await escenario.EntoncesFallaValidacionYSinPersistirAsync();
    }

    [Fact]
    public async Task Debe_RechazarConValidacionFallidaYSinPersistir_Cuando_MotivoSupera1000Caracteres()
    {
        var escenario = new RegistrarConflictoInteresAplicacionTestApi()
            .DadoMotivo(new string('a', 1001));

        await escenario.CuandoSeRegistraElConflictoAsync();

        await escenario.EntoncesFallaValidacionYSinPersistirAsync();
    }

    [Fact]
    public async Task Debe_RechazarConValidacionFallidaYSinPersistir_Cuando_IpOrigenSupera45Caracteres()
    {
        var escenario = new RegistrarConflictoInteresAplicacionTestApi()
            .DadoIpOrigen(new string('1', 46));

        await escenario.CuandoSeRegistraElConflictoAsync();

        await escenario.EntoncesFallaValidacionYSinPersistirAsync();
    }

    [Fact]
    public async Task Debe_RechazarCon409YaDeclaradoYSinPersistir_Cuando_UsuarioYaDeclaroConflictoSobreLaPostulacion()
    {
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();

        var escenario = new RegistrarConflictoInteresAplicacionTestApi()
            .DadoUnComiteActivoConMiembros(evaluadorA, evaluadorB)
            .DadoEvaluadorAutenticado(evaluadorA)
            .DadoAsignacionPendientePara(evaluadorA)
            .DadoConflictoPrevioDelUsuario();

        await escenario.CuandoSeRegistraElConflictoAsync();

        await escenario.EntoncesFallaConNegocioYSinPersistirAsync<ConflictoInteresYaDeclaradoException>(
            "CONFLICTO_INTERES_YA_DECLARADO",
            409);
    }

    [Fact]
    public async Task Debe_RechazarCon404SinContextoEvaluacionYSinPersistir_Cuando_PostulacionNoTieneContextoLocal()
    {
        var escenario = new RegistrarConflictoInteresAplicacionTestApi()
            .DadoPostulacionSinContextoDeEvaluacion();

        await escenario.CuandoSeRegistraElConflictoAsync();

        await escenario.EntoncesFallaConNegocioYSinPersistirAsync<PostulacionSinContextoEvaluacionException>(
            "POSTULACION_SIN_CONTEXTO_EVALUACION",
            404);
    }

    [Fact]
    public async Task Debe_RechazarCon422EvaluadorSinAsignacionVigenteYSinPersistir_Cuando_EvaluadorNoEstaAsignado()
    {
        var evaluadorSinAsignacion = UuidV7.Nuevo();
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();

        var escenario = new RegistrarConflictoInteresAplicacionTestApi()
            .DadoUnComiteActivoConMiembros(evaluadorA, evaluadorB)
            .DadoEvaluadorAutenticado(evaluadorSinAsignacion)
            .DadoAsignacionPendientePara(evaluadorA);

        await escenario.CuandoSeRegistraElConflictoAsync();

        await escenario.EntoncesFallaConNegocioYSinPersistirAsync<EvaluadorSinAsignacionVigenteException>(
            "EVALUADOR_SIN_ASIGNACION_VIGENTE",
            422);
    }

    [Fact]
    public async Task Debe_RechazarCon422RolRequeridoYSinPersistir_Cuando_UsuarioConAmbosRolesNoIndicaRolDeclarante()
    {
        var usuarioDual = UuidV7.Nuevo();

        var escenario = new RegistrarConflictoInteresAplicacionTestApi()
            .DadoUsuarioConRoles(usuarioDual, esMiembroComite: true, esCoordinador: true)
            .DadoRolSolicitado(null);

        await escenario.CuandoSeRegistraElConflictoAsync();

        await escenario.EntoncesFallaConNegocioYSinPersistirAsync<RolDeclaranteRequeridoException>(
            "ROL_DECLARANTE_REQUERIDO",
            422);
    }

    [Fact]
    public async Task Debe_RechazarCon403RolNoAutorizadoYSinPersistir_Cuando_UsuarioSolicitaRolQueNoPosee()
    {
        var evaluador = UuidV7.Nuevo();

        var escenario = new RegistrarConflictoInteresAplicacionTestApi()
            .DadoUsuarioConRoles(evaluador, esMiembroComite: true, esCoordinador: false)
            .DadoRolSolicitado(RolConflicto.Coordinador);

        await escenario.CuandoSeRegistraElConflictoAsync();

        await escenario.EntoncesFallaConNegocioYSinPersistirAsync<RolDeclaranteNoAutorizadoException>(
            "ROL_DECLARANTE_NO_AUTORIZADO",
            403);
    }

    [Fact]
    public async Task Debe_AplicarFlujoEvaluador_Cuando_UsuarioConAmbosRolesIndicaRolEvaluador()
    {
        var usuarioDual = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();
        var evaluadorC = UuidV7.Nuevo();

        var escenario = new RegistrarConflictoInteresAplicacionTestApi()
            .DadoUnComiteActivoConMiembros(usuarioDual, evaluadorB, evaluadorC)
            .DadoUsuarioConRoles(usuarioDual, esMiembroComite: true, esCoordinador: true)
            .DadoRolSolicitado(RolConflicto.Evaluador)
            .DadoAsignacionPendientePara(usuarioDual)
            .DadoAsignacionPendientePara(evaluadorB);

        await escenario.CuandoSeRegistraElConflictoAsync();

        await escenario.EntoncesPersisteEnUnaSolaTransaccionYRespondeDtoSinIpOrigenAsync("REEMPLAZADO");
        await escenario.EntoncesPersisteAsignacionDeReemplazoParaAsync(evaluadorC);
    }

    [Fact]
    public async Task Debe_RechazarCon409ConsolidacionCerradaYSinPersistir_Cuando_ElRankingEstaConfirmado()
    {
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();

        var escenario = new RegistrarConflictoInteresAplicacionTestApi()
            .DadoUnComiteActivoConMiembros(evaluadorA, evaluadorB)
            .DadoEvaluadorAutenticado(evaluadorA)
            .DadoAsignacionCompletadaConEvaluacionDefinitivaPara(evaluadorA, puntajeDefinitivo: 80.00m)
            .DadoAsignacionCompletadaConEvaluacionDefinitivaPara(evaluadorB, puntajeDefinitivo: 90.00m)
            .DadoResultadoConsolidadoConfirmado();

        await escenario.CuandoSeRegistraElConflictoAsync();

        await escenario.EntoncesFallaConNegocioYSinPersistirAsync<ConsolidacionCerradaException>(
            "CONSOLIDACION_CERRADA",
            409);
        escenario.EntoncesLaAsignacionYEvaluacionDelDeclarantePermanecenIntactas();
    }

    [Fact]
    public async Task Debe_RechazarCon409ConsolidacionCerradaYSinPersistir_Cuando_ElProvisionalTieneDecisionDeCasoLimite()
    {
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();

        var escenario = new RegistrarConflictoInteresAplicacionTestApi()
            .DadoUnComiteActivoConMiembros(evaluadorA, evaluadorB)
            .DadoEvaluadorAutenticado(evaluadorA)
            .DadoAsignacionCompletadaConEvaluacionDefinitivaPara(evaluadorA, puntajeDefinitivo: 80.00m)
            .DadoAsignacionCompletadaConEvaluacionDefinitivaPara(evaluadorB, puntajeDefinitivo: 90.00m)
            .DadoResultadoConsolidadoProvisionalConCasoLimite();

        await escenario.CuandoSeRegistraElConflictoAsync();

        await escenario.EntoncesFallaConNegocioYSinPersistirAsync<ConsolidacionCerradaException>(
            "CONSOLIDACION_CERRADA",
            409);
        escenario.EntoncesLaAsignacionYEvaluacionDelDeclarantePermanecenIntactas();
    }

    [Fact]
    public async Task Debe_EliminarProvisionalEnLaMismaTransaccionYSolicitarRecalculoTrasCommit_Cuando_RankingEsProvisional()
    {
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();
        var evaluadorC = UuidV7.Nuevo();

        var escenario = new RegistrarConflictoInteresAplicacionTestApi()
            .DadoUnComiteActivoConMiembros(evaluadorA, evaluadorB, evaluadorC)
            .DadoEvaluadorAutenticado(evaluadorA)
            .DadoAsignacionCompletadaConEvaluacionDefinitivaPara(evaluadorA, puntajeDefinitivo: 80.00m)
            .DadoAsignacionCompletadaConEvaluacionDefinitivaPara(evaluadorB, puntajeDefinitivo: 90.00m)
            .DadoResultadoConsolidadoProvisional();

        await escenario.CuandoSeRegistraElConflictoAsync();

        await escenario.EntoncesPersisteEnUnaSolaTransaccionYRespondeDtoSinIpOrigenAsync("REEMPLAZADO");
        await escenario.EntoncesEliminaProvisionalEnTransaccionYSolicitaRecalculoTrasCommitAsync();
    }

    [Fact]
    public async Task Debe_NoDejarResultadoProvisionalObsoletoConConsolidadorReal_Cuando_QuedanMenosDeDosEvaluacionesDefinitivas()
    {
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();

        var escenario = new RegistrarConflictoInteresAplicacionTestApi()
            .DadoUnComiteActivoConMiembros(evaluadorA, evaluadorB)
            .DadoEvaluadorAutenticado(evaluadorA)
            .DadoAsignacionCompletadaConEvaluacionDefinitivaPara(evaluadorA, puntajeDefinitivo: 80.00m)
            .DadoAsignacionCompletadaConEvaluacionDefinitivaPara(evaluadorB, puntajeDefinitivo: 90.00m)
            .DadoResultadoConsolidadoProvisional(puntajePrevio: 85.00m, cantidadEvaluacionesValidas: 2)
            .DadoConsolidadorReal();

        await escenario.CuandoSeRegistraElConflictoAsync();

        await escenario.EntoncesPersisteEnUnaSolaTransaccionYRespondeDtoSinIpOrigenAsync("REEMPLAZO_PENDIENTE");
        escenario.EntoncesNoQuedaResultadoConsolidadoProvisionalObsoleto();
    }

    [Fact]
    public async Task Debe_RecrearProvisionalLimpioConConsolidadorReal_Cuando_QuedanDosEvaluacionesDefinitivasSinPendientes()
    {
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();
        var evaluadorC = UuidV7.Nuevo();

        var escenario = new RegistrarConflictoInteresAplicacionTestApi()
            .DadoUnComiteActivoConMiembros(evaluadorA, evaluadorB, evaluadorC)
            .DadoEvaluadorAutenticado(evaluadorA)
            .DadoAsignacionCompletadaConEvaluacionDefinitivaPara(evaluadorA, puntajeDefinitivo: 60.00m)
            .DadoAsignacionCompletadaConEvaluacionDefinitivaPara(evaluadorB, puntajeDefinitivo: 90.00m)
            .DadoAsignacionCompletadaConEvaluacionDefinitivaPara(evaluadorC, puntajeDefinitivo: 80.00m)
            .DadoResultadoConsolidadoProvisional(puntajePrevio: 76.67m, cantidadEvaluacionesValidas: 3)
            .DadoConsolidadorReal();

        await escenario.CuandoSeRegistraElConflictoAsync();

        await escenario.EntoncesPersisteEnUnaSolaTransaccionYRespondeDtoSinIpOrigenAsync("REEMPLAZO_PENDIENTE");
        escenario.EntoncesSeRecreaResultadoConsolidadoProvisionalCon(
            puntajeEsperado: 85.00m,
            cantidadEvaluacionesValidasEsperada: 2);
    }

    [Fact]
    public async Task Debe_RegistrarConflictoDeCoordinadorEnDelegacionPendienteSinTocarAsignaciones_Cuando_CoordinadorDeclara()
    {
        var coordinadorId = UuidV7.Nuevo();

        var escenario = new RegistrarConflictoInteresAplicacionTestApi()
            .DadoCoordinadorAutenticado(coordinadorId);

        await escenario.CuandoSeRegistraElConflictoAsync();

        await escenario.EntoncesPersisteEnUnaSolaTransaccionYRespondeDtoSinIpOrigenAsync("DELEGACION_PENDIENTE");
        await escenario.EntoncesRespuestaDeCoordinadorSinDelegadoYSinTocarAsignacionesAsync();
    }

    [Fact]
    public async Task Debe_PermitirDeclaracionDeCoordinadorAunqueRankingEsteConfirmado_Cuando_CoordinadorDeclara()
    {
        var coordinadorId = UuidV7.Nuevo();

        var escenario = new RegistrarConflictoInteresAplicacionTestApi()
            .DadoCoordinadorAutenticado(coordinadorId)
            .DadoResultadoConsolidadoConfirmado();

        await escenario.CuandoSeRegistraElConflictoAsync();

        await escenario.EntoncesPersisteEnUnaSolaTransaccionYRespondeDtoSinIpOrigenAsync("DELEGACION_PENDIENTE");
        await escenario.EntoncesRespuestaDeCoordinadorSinDelegadoYSinTocarAsignacionesAsync();
    }

    [Fact]
    public async Task Debe_PublicarEventoDeAuditoriaTrasCommitSinPii_Cuando_EvaluadorDeclaraConflictoValido()
    {
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();
        var evaluadorC = UuidV7.Nuevo();

        var escenario = new RegistrarConflictoInteresAplicacionTestApi()
            .DadoUnComiteActivoConMiembros(evaluadorA, evaluadorB, evaluadorC)
            .DadoEvaluadorAutenticado(evaluadorA)
            .DadoAsignacionPendientePara(evaluadorA)
            .DadoAsignacionPendientePara(evaluadorB);

        await escenario.CuandoSeRegistraElConflictoAsync();

        await escenario.EntoncesPersisteEnUnaSolaTransaccionYRespondeDtoSinIpOrigenAsync("REEMPLAZADO");
        await escenario.EntoncesPublicaEventoDeAuditoriaTrasCommitSinPiiAsync("EVALUADOR", "REEMPLAZADO");
    }

    [Fact]
    public async Task Debe_ConservarPersistenciaYRegistrarFalloEnLog_Cuando_PublicadorDeAuditoriaLanzaExcepcion()
    {
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();
        var evaluadorC = UuidV7.Nuevo();

        var escenario = new RegistrarConflictoInteresAplicacionTestApi()
            .DadoUnComiteActivoConMiembros(evaluadorA, evaluadorB, evaluadorC)
            .DadoEvaluadorAutenticado(evaluadorA)
            .DadoAsignacionPendientePara(evaluadorA)
            .DadoAsignacionPendientePara(evaluadorB)
            .DadoFalloEnPublicadorDeAuditoria(new InvalidOperationException("Broker no disponible."));

        await escenario.CuandoSeRegistraElConflictoAsync();

        await escenario.EntoncesPersisteEnUnaSolaTransaccionYRespondeDtoSinIpOrigenAsync("REEMPLAZADO");
        escenario.EntoncesRegistraFalloDeAuditoriaSinRevertir();
    }
}
