using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Rubricas.Agregados;
using Ascenso.Postulaciones.Domain.Tests.TestingApi;

namespace Ascenso.Postulaciones.Domain.Tests.Rubricas.Agregados;

public sealed class ClonarRubricaTests
{
    [Fact]
    public void Debe_ClonarRubricaPublicadaEnBorradorHeredandoProgramaYNombre_CuandoNoSePersonalizan()
    {
        var convocatoriaDestinoId = UuidV7.Nuevo();
        var escenario = new ClonacionRubricaTestApi()
            .DadaUnaRubricaPublicada("Rúbrica Excelencia 2026-I");

        escenario.CuandoSeClona(convocatoriaDestinoId: convocatoriaDestinoId);

        escenario
            .EntoncesNaceEnBorradorConTrazabilidadHeredandoProgramaYNombre(convocatoriaDestinoId)
            .EntoncesTieneCriteriosIndependientesConMismoOrden()
            .EntoncesLaRubricaOrigenPermaneceIntacta();
    }

    [Fact]
    public void Debe_ClonarRubricaBloqueadaSinDatosDeBloqueoHaciaOtroPrograma_CuandoSePersonalizaDestinoYNombre()
    {
        var programaDestinoId = UuidV7.Nuevo();
        var convocatoriaDestinoId = UuidV7.Nuevo();
        var escenario = new ClonacionRubricaTestApi()
            .DadaUnaRubricaBloqueada(MotivoBloqueoRubrica.PrimeraCalificacion, "Rúbrica Original 2026-I");

        escenario.CuandoSeClona(
            convocatoriaDestinoId: convocatoriaDestinoId,
            programaBecaDestinoId: programaDestinoId,
            nombrePersonalizado: "  Rúbrica Beca Posgrado 2027-I  ");

        escenario
            .EntoncesNaceEnBorradorConDestinoYNombrePersonalizado(
                programaDestinoId,
                convocatoriaDestinoId,
                "Rúbrica Beca Posgrado 2027-I")
            .EntoncesTieneCriteriosIndependientesConMismoOrden()
            .EntoncesLaRubricaOrigenPermaneceIntacta();
    }

    [Fact]
    public void Debe_PreservarOrdenExactoDeCriterios_CuandoRubricaOrigenTieneHuecosDeOrden()
    {
        var escenario = new ClonacionRubricaTestApi()
            .DadaUnaRubricaPublicadaConHuecoDeOrden();

        escenario.CuandoSeClona();

        escenario
            .EntoncesTieneCriteriosIndependientesConMismoOrden()
            .EntoncesLosOrdenesDeCriteriosDelClonSon(1, 3);
    }

    [Fact]
    public void Debe_RechazarClonacionConRubricaOrigenNoClonable_CuandoRubricaOrigenEstaEnBorrador()
    {
        var escenario = new ClonacionRubricaTestApi()
            .DadaUnaRubricaEnBorrador();

        escenario.CuandoSeClona();

        escenario
            .EntoncesFallaConRubricaOrigenNoClonable()
            .EntoncesLaRubricaOrigenPermaneceIntacta();
    }

    [Fact]
    public void Debe_RechazarClonacionConRubricaInvalida_CuandoConvocatoriaDestinoEsVacia()
    {
        var escenario = new ClonacionRubricaTestApi()
            .DadaUnaRubricaPublicada();

        escenario.CuandoSeClonaConConvocatoriaVacia();

        escenario.EntoncesFallaConRubricaInvalida();
    }

    [Fact]
    public void Debe_RechazarClonacionConRubricaInvalida_CuandoProgramaDestinoEsVacio()
    {
        var escenario = new ClonacionRubricaTestApi()
            .DadaUnaRubricaPublicada();

        escenario.CuandoSeClonaConProgramaDestinoVacio();

        escenario.EntoncesFallaConRubricaInvalida();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Debe_RechazarClonacionConRubricaInvalida_CuandoNombrePersonalizadoEstaVacioOSoloEspacios(
        string nombreInvalido)
    {
        var escenario = new ClonacionRubricaTestApi()
            .DadaUnaRubricaPublicada();

        escenario.CuandoSeClona(nombrePersonalizado: nombreInvalido);

        escenario.EntoncesFallaConRubricaInvalida();
    }

    [Fact]
    public void Debe_RechazarClonacionConRubricaInvalida_CuandoNombrePersonalizadoSuperaLongitudMaxima()
    {
        var nombreExcedido = new string('A', RubricaEvaluacion.LongitudMaximaNombre + 1);
        var escenario = new ClonacionRubricaTestApi()
            .DadaUnaRubricaPublicada();

        escenario.CuandoSeClona(nombrePersonalizado: nombreExcedido);

        escenario.EntoncesFallaConRubricaInvalida();
    }

    [Fact]
    public void Debe_MantenerIntactaLaRubricaOrigen_CuandoSeEditanAgreganYEliminanCriteriosEnElClon()
    {
        var escenario = new ClonacionRubricaTestApi()
            .DadoUnClonDesdeRubricaPublicada();

        escenario.CuandoSeEditanAgreganYEliminanCriteriosDelClon();

        escenario
            .EntoncesElClonReflejaSusCambiosEnBorrador(sumaPesosEsperada: 100.00m, cantidadCriteriosEsperada: 2)
            .EntoncesLaRubricaOrigenPermaneceIntacta();
    }

    [Fact]
    public void Debe_RechazarPublicacionDelClonConPesosInvalidos_CuandoSusCriteriosNoSuman100()
    {
        var escenario = new ClonacionRubricaTestApi()
            .DadoUnClonConPesosIncompletos();

        escenario.CuandoSePublicaElClon();

        escenario
            .EntoncesFallaConPesosInvalidos()
            .EntoncesElClonPermaneceEnBorrador()
            .EntoncesLaRubricaOrigenPermaneceIntacta();
    }

    [Fact]
    public void Debe_PublicarElClon_CuandoSusCriteriosAjustadosSumanExactamente100()
    {
        var escenario = new ClonacionRubricaTestApi()
            .DadoUnClonConCriteriosAjustadosA100();

        escenario.CuandoSePublicaElClon();

        escenario
            .EntoncesElClonQuedaPublicado()
            .EntoncesLaRubricaOrigenPermaneceIntacta();
    }
}
