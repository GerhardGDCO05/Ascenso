using Ascenso.Postulaciones.Application.Tests.TestingApi;
using Ascenso.Postulaciones.Domain.Comun;

namespace Ascenso.Postulaciones.Application.Tests.ConflictosInteres;

public sealed class AutorizarExcepcionEvaluadorUnicoConflictoTests
{
    [Fact]
    public async Task Debe_BloquearCon403ConflictoDecisorYSinPersistir_Cuando_CoordinadorTieneConflictoSobreLaPostulacion()
    {
        var coordinadorId = UuidV7.Nuevo();
        var postulacionP = UuidV7.Nuevo();

        var escenario = new AutorizarExcepcionConflictoTestApi()
            .DadoCoordinadorAutenticado(coordinadorId)
            .DadoPostulacionConUnicaAsignacionVigente(postulacionP)
            .DadoConflictoDeclaradoPorCoordinadorSobre(postulacionP);

        await escenario.CuandoAutorizaExcepcionSobreAsync(postulacionP);

        await escenario.EntoncesBloqueaCon403ConflictoDecisorYSinPersistirAsync();
    }

    [Fact]
    public async Task Debe_PermitirExcepcionSobreOtraPostulacion_Cuando_CoordinadorSoloTieneConflictoEnP()
    {
        var coordinadorId = UuidV7.Nuevo();
        var postulacionP = UuidV7.Nuevo();
        var postulacionQ = UuidV7.Nuevo();

        var escenario = new AutorizarExcepcionConflictoTestApi()
            .DadoCoordinadorAutenticado(coordinadorId)
            .DadoPostulacionConUnicaAsignacionVigente(postulacionP)
            .DadoPostulacionConUnicaAsignacionVigente(postulacionQ)
            .DadoConflictoDeclaradoPorCoordinadorSobre(postulacionP);

        await escenario.CuandoAutorizaExcepcionSobreAsync(postulacionQ);

        await escenario.EntoncesAutorizaYPersisteNormalmenteAsync(postulacionQ);
    }

    [Fact]
    public async Task Debe_BloquearCon403ConflictoDecisorYSinPersistir_Cuando_CoordinadorTieneConflictoYPostulacionTieneCeroAsignacionesVigentes()
    {
        var coordinadorId = UuidV7.Nuevo();
        var postulacionReasignada = UuidV7.Nuevo();

        var escenario = new AutorizarExcepcionConflictoTestApi()
            .DadoCoordinadorAutenticado(coordinadorId)
            .DadoPostulacionSinAsignacionesVigentesConContexto(postulacionReasignada)
            .DadoConflictoDeclaradoPorCoordinadorSobre(postulacionReasignada);

        await escenario.CuandoAutorizaExcepcionSobreAsync(postulacionReasignada);

        await escenario.EntoncesBloqueaCon403ConflictoDecisorYSinPersistirAsync();
    }

    [Fact]
    public async Task Debe_PermitirExcepcionSinAsignacionesVigentes_Cuando_CoordinadorNoTieneConflictoSobreLaPostulacion()
    {
        var coordinadorId = UuidV7.Nuevo();
        var postulacionSinVigentes = UuidV7.Nuevo();

        var escenario = new AutorizarExcepcionConflictoTestApi()
            .DadoCoordinadorAutenticado(coordinadorId)
            .DadoPostulacionSinAsignacionesVigentesConContexto(postulacionSinVigentes);

        await escenario.CuandoAutorizaExcepcionSobreAsync(postulacionSinVigentes);

        await escenario.EntoncesAutorizaYPersisteNormalmenteAsync(postulacionSinVigentes);
    }
}
