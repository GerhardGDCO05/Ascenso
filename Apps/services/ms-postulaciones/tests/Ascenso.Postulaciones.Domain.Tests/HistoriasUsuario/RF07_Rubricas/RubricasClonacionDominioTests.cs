using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Rubricas.Agregados;
using Ascenso.Postulaciones.Domain.Tests.TestingApi;

namespace Ascenso.Postulaciones.Domain.Tests.HistoriasUsuario.RF07_Rubricas;

// RF-07 (HU 7.3): Clonación de rúbricas publicadas o bloqueadas con independencia estructural y trazabilidad de origen.
public sealed class RubricasClonacionDominioTests
{
    public static IEnumerable<object?[]> DatosInvalidosClonacion()
    {
        var convocatoriaValida = UuidV7.Nuevo();
        yield return [Guid.Empty, null, null];
        yield return [convocatoriaValida, Guid.Empty, null];
        yield return [convocatoriaValida, null, string.Empty];
        yield return [convocatoriaValida, null, "   "];
        yield return [convocatoriaValida, null, new string('A', RubricaEvaluacion.LongitudMaximaNombre + 1)];
    }

    // HU 7.3 (RF-07 / RN-POS-05): Clonar una rúbrica publicada sin personalizaciones crea un borrador heredando programa, nombre y criterios.
    [Fact]
    public void Debe_ClonarRubricaPublicadaEnBorradorHeredandoProgramaYNombre_Cuando_NoSePersonalizan()
    {
        // Given: una rúbrica publicada con criterios completos y una convocatoria destino
        var convocatoriaDestinoId = UuidV7.Nuevo();
        var escenario = new RubricaDominioTestApi()
            .DadaUnaRubricaPublicada("Rúbrica Excelencia 2026-I");

        // When: el coordinador clona la rúbrica sin indicar programa ni nombre personalizados
        escenario.CuandoSeClona(convocatoriaDestinoId: convocatoriaDestinoId);

        // Then: el clon nace en BORRADOR con trazabilidad al origen, criterios independientes y sin alterar el origen
        escenario
            .EntoncesNaceClonEnBorradorHeredandoProgramaYNombre(convocatoriaDestinoId)
            .EntoncesElClonTieneCriteriosIndependientesConMismoOrden()
            .EntoncesLaRubricaPermaneceIntacta();
    }

    // HU 7.3 (RF-07 / RN-POS-05): Clonar una rúbrica bloqueada limpia los datos de bloqueo y aplica el programa y nombre personalizados.
    [Fact]
    public void Debe_ClonarRubricaBloqueadaSinDatosDeBloqueoHaciaOtroPrograma_Cuando_SePersonalizaDestinoYNombre()
    {
        // Given: una rúbrica bloqueada y un nuevo programa, convocatoria y nombre con espacios
        var programaDestinoId = UuidV7.Nuevo();
        var convocatoriaDestinoId = UuidV7.Nuevo();
        var escenario = new RubricaDominioTestApi()
            .DadaUnaRubricaBloqueada(MotivoBloqueoRubrica.PrimeraCalificacion, "Rúbrica Original 2026-I");

        // When: el coordinador clona la rúbrica personalizando destino y nombre
        escenario.CuandoSeClona(
            convocatoriaDestinoId: convocatoriaDestinoId,
            programaBecaDestinoId: programaDestinoId,
            nombrePersonalizado: "  Rúbrica Beca Posgrado 2027-I  ");

        // Then: nace en BORRADOR sin datos de bloqueo, con nombre normalizado y criterios independientes
        escenario
            .EntoncesNaceClonEnBorradorConDestinoYNombrePersonalizado(
                programaDestinoId,
                convocatoriaDestinoId,
                "Rúbrica Beca Posgrado 2027-I")
            .EntoncesElClonTieneCriteriosIndependientesConMismoOrden()
            .EntoncesLaRubricaPermaneceIntacta();
    }

    // HU 7.3 (RF-07): La clonación preserva exactamente los números de orden de los criterios aun cuando existan huecos previos.
    [Fact]
    public void Debe_PreservarOrdenExactoDeCriterios_Cuando_RubricaOrigenTieneHuecosDeOrden()
    {
        // Given: una rúbrica publicada con criterios en órdenes 1 y 3 tras una eliminación previa
        var escenario = new RubricaDominioTestApi()
            .DadaUnaRubricaPublicadaConHuecoDeOrden();

        // When: se clona la rúbrica hacia una nueva convocatoria
        escenario.CuandoSeClona();

        // Then: el clon conserva los criterios independientes con los órdenes exactos 1 y 3
        escenario
            .EntoncesElClonTieneCriteriosIndependientesConMismoOrden()
            .EntoncesLosOrdenesDeCriteriosDelClonSon(1, 3);
    }

    // HU 7.3 (RF-07 / RN-POS-05): Solo se pueden clonar rúbricas publicadas o bloqueadas; una rúbrica en borrador no es clonable.
    [Fact]
    public void Debe_RechazarClonacionConRubricaOrigenNoClonable_Cuando_RubricaOrigenEstaEnBorrador()
    {
        // Given: una rúbrica que todavía se encuentra en estado BORRADOR
        var escenario = new RubricaDominioTestApi()
            .DadaUnaRubricaEnBorrador();

        // When: se intenta clonar la rúbrica en borrador
        escenario.CuandoSeClona();

        // Then: se rechaza con 422 origen no clonable y la rúbrica original queda intacta
        escenario
            .EntoncesFallaConRubricaOrigenNoClonable()
            .EntoncesLaRubricaPermaneceIntacta();
    }

    // HU 7.3 (RF-07): La clonación rechaza convocatoria destino vacía, programa destino vacío o nombre personalizado inválido.
    [Theory]
    [MemberData(nameof(DatosInvalidosClonacion))]
    public void Debe_RechazarClonacionConRubricaInvalida_Cuando_DestinoONombrePersonalizadoSonInvalidos(
        Guid convocatoriaDestinoId,
        Guid? programaBecaDestinoId,
        string? nombrePersonalizado)
    {
        // Given: una rúbrica publicada válida como origen
        var escenario = new RubricaDominioTestApi()
            .DadaUnaRubricaPublicada();

        // When: se intenta clonar con parámetros de destino o nombre inválidos
        escenario.CuandoSeClona(convocatoriaDestinoId, programaBecaDestinoId, nombrePersonalizado);

        // Then: el dominio rechaza la clonación con 400 rúbrica inválida
        escenario.EntoncesFallaConRubricaInvalida();
    }

    // HU 7.3 (RF-07): Editar, eliminar o agregar criterios sobre el clon no altera la rúbrica origen.
    [Fact]
    public void Debe_MantenerIntactaLaRubricaOrigen_Cuando_SeEditanAgreganYEliminanCriteriosEnElClon()
    {
        // Given: un clon en borrador creado desde una rúbrica publicada
        var escenario = new RubricaDominioTestApi()
            .DadoUnClonDesdeRubricaPublicada();

        // When: el coordinador edita, elimina y agrega criterios en el clon
        escenario.CuandoSeEditanAgreganYEliminanCriteriosDelClon();

        // Then: el clon refleja sus cambios en borrador mientras la rúbrica origen permanece intacta
        escenario
            .EntoncesElClonReflejaSusCambiosEnBorrador(sumaPesosEsperada: 100.00m, cantidadCriteriosEsperada: 2)
            .EntoncesLaRubricaPermaneceIntacta();
    }

    // HU 7.3 (RF-07 / RN-POS-05): Un clon con pesos modificados que no suman 100% no puede publicarse.
    [Fact]
    public void Debe_RechazarPublicacionDelClonConPesosInvalidos_Cuando_SusCriteriosNoSuman100()
    {
        // Given: un clon en borrador cuyos pesos fueron reducidos por debajo de 100%
        var escenario = new RubricaDominioTestApi()
            .DadoUnClonConPesosIncompletos();

        // When: el coordinador intenta publicar el clon
        escenario.CuandoSePublicaElClon();

        // Then: se rechaza con 422 pesos inválidos manteniendo el clon en borrador y el origen intacto
        escenario
            .EntoncesFallaConPesosInvalidos()
            .EntoncesElClonPermaneceEnBorrador()
            .EntoncesLaRubricaPermaneceIntacta();
    }

    // HU 7.3 (RF-07 / RN-POS-05): Un clon ajustado cuyos criterios suman exactamente 100% se publica sin afectar el origen.
    [Fact]
    public void Debe_PublicarElClonSinAfectarOrigen_Cuando_SusCriteriosAjustadosSumanExactamente100()
    {
        // Given: un clon en borrador cuyos criterios ajustados vuelven a sumar 100%
        var escenario = new RubricaDominioTestApi()
            .DadoUnClonConCriteriosAjustadosA100();

        // When: el coordinador publica el clon
        escenario.CuandoSePublicaElClon();

        // Then: el clon pasa a PUBLICADA manteniendo intacta la rúbrica origen
        escenario
            .EntoncesElClonQuedaPublicado()
            .EntoncesLaRubricaPermaneceIntacta();
    }
}
