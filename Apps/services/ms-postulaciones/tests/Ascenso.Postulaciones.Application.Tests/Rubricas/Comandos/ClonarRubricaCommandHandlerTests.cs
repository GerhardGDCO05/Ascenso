using Ascenso.Postulaciones.Application.Tests.TestingApi;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Rubricas.Agregados;

namespace Ascenso.Postulaciones.Application.Tests.Rubricas.Comandos;

public sealed class ClonarRubricaCommandHandlerTests
{
    [Fact]
    public async Task Debe_ClonarRubricaPublicadaHeredandoProgramaYNombre_CuandoNoSeEnvianOpcionales()
    {
        var convocatoriaDestinoId = UuidV7.Nuevo();
        var escenario = new ClonarRubricaCommandTestApi()
            .DadaUnaRubricaPublicada("Rúbrica Excelencia 2026-I");

        await escenario.CuandoSeClonaAsync(convocatoriaDestinoId: convocatoriaDestinoId);

        await escenario.EntoncesPersisteClonEnBorradorHeredandoProgramaYNombreAsync(convocatoriaDestinoId);
    }

    [Fact]
    public async Task Debe_ClonarRubricaBloqueadaHaciaOtroProgramaConNombrePersonalizado_CuandoSeEnvianOpcionales()
    {
        var programaDestinoId = UuidV7.Nuevo();
        var convocatoriaDestinoId = UuidV7.Nuevo();
        var escenario = new ClonarRubricaCommandTestApi()
            .DadaUnaRubricaBloqueada(MotivoBloqueoRubrica.PrimeraCalificacion, "Rúbrica Base 2026-I");

        await escenario.CuandoSeClonaAsync(
            convocatoriaDestinoId: convocatoriaDestinoId,
            programaBecaDestinoId: programaDestinoId,
            nombrePersonalizado: "  Rúbrica Posgrado 2027-I  ");

        await escenario.EntoncesPersisteClonEnBorradorConDestinoYNombrePersonalizadoAsync(
            programaDestinoId,
            convocatoriaDestinoId,
            "Rúbrica Posgrado 2027-I");
    }

    [Fact]
    public async Task Debe_RechazarConNoEncontradaYSinPersistir_CuandoLaRubricaOrigenNoExiste()
    {
        var escenario = new ClonarRubricaCommandTestApi()
            .DadaUnaRubricaInexistente();

        await escenario.CuandoSeClonaAsync();

        await escenario.EntoncesFallaConRubricaNoEncontradaYSinPersistirAsync();
    }

    [Fact]
    public async Task Debe_RechazarConRubricaOrigenNoClonableYSinPersistir_CuandoLaRubricaOrigenEstaEnBorrador()
    {
        var escenario = new ClonarRubricaCommandTestApi()
            .DadaUnaRubricaEnBorrador();

        await escenario.CuandoSeClonaAsync();

        await escenario.EntoncesFallaConRubricaOrigenNoClonableYSinPersistirAsync();
    }

    [Fact]
    public async Task Debe_RechazarConRubricaOrigenNoClonableYNoDuplicada_CuandoSeClonaUnBorradorSobreSuMismaConvocatoria()
    {
        var escenario = new ClonarRubricaCommandTestApi()
            .DadaUnaRubricaEnBorrador()
            .DadoQueYaExisteUnaRubricaEnElDestino();

        await escenario.CuandoSeClonaSobreLaMismaConvocatoriaDeOrigenAsync();

        await escenario.EntoncesFallaConRubricaOrigenNoClonableYSinPersistirAsync();
    }

    [Fact]
    public async Task Debe_RechazarConRubricaDuplicadaYSinPersistir_CuandoYaExisteRubricaEnDestino()
    {
        var escenario = new ClonarRubricaCommandTestApi()
            .DadaUnaRubricaPublicada()
            .DadoQueYaExisteUnaRubricaEnElDestino();

        await escenario.CuandoSeClonaAsync();

        await escenario.EntoncesFallaConRubricaDuplicadaYSinPersistirAsync();
    }

    [Fact]
    public async Task Debe_RechazarConRubricaDuplicadaYSinPersistir_CuandoSeClonaRubricaPublicadaSobreSuMismaConvocatoria()
    {
        var escenario = new ClonarRubricaCommandTestApi()
            .DadaUnaRubricaPublicada()
            .DadoQueYaExisteUnaRubricaEnElDestino();

        await escenario.CuandoSeClonaSobreLaMismaConvocatoriaDeOrigenAsync();

        await escenario.EntoncesFallaConRubricaDuplicadaYSinPersistirAsync();
    }

    [Fact]
    public async Task Debe_RechazarConValidacionFallidaYSinPersistir_CuandoRubricaOrigenIdEsVacio()
    {
        var escenario = new ClonarRubricaCommandTestApi()
            .DadaUnaRubricaPublicada();

        await escenario.CuandoSeClonaAsync(rubricaOrigenIdExplicita: Guid.Empty);

        await escenario.EntoncesFallaValidacionConCodigoYSinPersistirAsync();
    }

    [Fact]
    public async Task Debe_RechazarConValidacionFallidaYSinPersistir_CuandoConvocatoriaDestinoIdEsVacio()
    {
        var escenario = new ClonarRubricaCommandTestApi()
            .DadaUnaRubricaPublicada();

        await escenario.CuandoSeClonaAsync(convocatoriaDestinoId: Guid.Empty);

        await escenario.EntoncesFallaValidacionConCodigoYSinPersistirAsync();
    }

    [Fact]
    public async Task Debe_RechazarConValidacionFallidaYSinPersistir_CuandoProgramaBecaDestinoIdEsVacio()
    {
        var escenario = new ClonarRubricaCommandTestApi()
            .DadaUnaRubricaPublicada();

        await escenario.CuandoSeClonaAsync(programaBecaDestinoId: Guid.Empty);

        await escenario.EntoncesFallaValidacionConCodigoYSinPersistirAsync();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Debe_RechazarConValidacionFallidaYSinPersistir_CuandoNombrePersonalizadoEstaVacioOSoloEspacios(
        string nombreInvalido)
    {
        var escenario = new ClonarRubricaCommandTestApi()
            .DadaUnaRubricaPublicada();

        await escenario.CuandoSeClonaAsync(nombrePersonalizado: nombreInvalido);

        await escenario.EntoncesFallaValidacionConCodigoYSinPersistirAsync();
    }

    [Fact]
    public async Task Debe_RechazarConValidacionFallidaYSinPersistir_CuandoNombrePersonalizadoSuperaLongitudMaxima()
    {
        var nombreExcedido = new string('B', RubricaEvaluacion.LongitudMaximaNombre + 1);
        var escenario = new ClonarRubricaCommandTestApi()
            .DadaUnaRubricaPublicada();

        await escenario.CuandoSeClonaAsync(nombrePersonalizado: nombreExcedido);

        await escenario.EntoncesFallaValidacionConCodigoYSinPersistirAsync();
    }
}
