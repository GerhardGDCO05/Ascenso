using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Rubricas.Agregados;
using Ascenso.Postulaciones.Domain.Rubricas.Entidades;
using Ascenso.Postulaciones.Domain.Tests.TestingApi;

namespace Ascenso.Postulaciones.Domain.Tests.HistoriasUsuario.RF07_Rubricas;

// RF-07 (HU 7.1 y HU 7.2): Ciclo de vida, invariantes de criterios, publicación, bloqueo e inmutabilidad de rúbricas.
public sealed class RubricasCicloVidaDominioTests
{
    public static IEnumerable<object[]> DatosInvalidosCreacionRubrica()
    {
        var valido = UuidV7.Nuevo();
        yield return [Guid.Empty, valido, "Rúbrica 2026"];
        yield return [valido, Guid.Empty, "Rúbrica 2026"];
        yield return [valido, valido, string.Empty];
        yield return [valido, valido, "   "];
        yield return [valido, valido, new string('R', RubricaEvaluacion.LongitudMaximaNombre + 1)];
    }

    public static IEnumerable<object[]> DatosInvalidosCriterio()
    {
        yield return [string.Empty, "Descripción válida", 50.00m, 0.00m, 20.00m];
        yield return [new string('N', CriterioEvaluacion.LongitudMaximaNombre + 1), "Descripción válida", 50.00m, 0.00m, 20.00m];
        yield return ["   ", "Descripción válida", 50.00m, 0.00m, 20.00m];
        yield return ["Nombre válido", string.Empty, 50.00m, 0.00m, 20.00m];
        yield return ["Nombre válido", new string('D', CriterioEvaluacion.LongitudMaximaDescripcion + 1), 50.00m, 0.00m, 20.00m];
        yield return ["Nombre válido", "Descripción válida", 0.00m, 0.00m, 20.00m];
        yield return ["Nombre válido", "Descripción válida", -5.00m, 0.00m, 20.00m];
        yield return ["Nombre válido", "Descripción válida", 100.01m, 0.00m, 20.00m];
        yield return ["Nombre válido", "Descripción válida", 33.333m, 0.00m, 20.00m];
        yield return ["Nombre válido", "Descripción válida", 50.00m, -0.01m, 20.00m];
        yield return ["Nombre válido", "Descripción válida", 50.00m, 0.123m, 20.00m];
        yield return ["Nombre válido", "Descripción válida", 50.00m, 0.00m, 1000.01m];
        yield return ["Nombre válido", "Descripción válida", 50.00m, 0.00m, 20.123m];
        yield return ["Nombre válido", "Descripción válida", 50.00m, 10.00m, 10.00m];
        yield return ["Nombre válido", "Descripción válida", 50.00m, 15.00m, 10.00m];
    }

    public static IEnumerable<object[]> PesosInvalidosParaPublicar()
    {
        yield return [Array.Empty<decimal>(), 100.00m, "faltan 100.00"];
        yield return [new[] { 50.00m, 49.99m }, 0.01m, "faltan 0.01"];
        yield return [new[] { 60.00m, 40.01m }, -0.01m, "excede por 0.01"];
    }

    public static IEnumerable<object[]> OperacionesSobreEstadosInmutables()
    {
        string[] operaciones = ["Agregar", "Editar", "Eliminar", "Publicar"];
        EstadoRubrica[] estados = [EstadoRubrica.Publicada, EstadoRubrica.Bloqueada];

        foreach (var estado in estados)
        {
            foreach (var operacion in operaciones)
            {
                yield return [estado, operacion];
            }
        }
    }

    // HU 7.1 (RF-07 / RN-POS-05): Una rúbrica nueva nace en estado BORRADOR, con nombre normalizado y sin criterios.
    [Fact]
    public void Debe_CrearRubricaEnBorradorConNombreNormalizado_Cuando_DatosSonValidos()
    {
        // Given: identificadores válidos de programa y convocatoria y un nombre con espacios laterales
        var programaBecaId = UuidV7.Nuevo();
        var convocatoriaId = UuidV7.Nuevo();
        var escenario = new RubricaDominioTestApi();

        // When: el coordinador crea la rúbrica de evaluación
        escenario.CuandoSeCreaRubrica(programaBecaId, convocatoriaId, "  Rúbrica General 2026-II  ");

        // Then: nace en BORRADOR con UUIDv7, nombre recortado, suma de pesos 0 y diferencia 100
        escenario.EntoncesNaceEnBorradorConNombreNormalizado(
            programaBecaId,
            convocatoriaId,
            "Rúbrica General 2026-II");
    }

    // HU 7.1 (RF-07 / RN-POS-05): No se puede crear una rúbrica con programa vacío, convocatoria vacía o nombre inválido.
    [Theory]
    [MemberData(nameof(DatosInvalidosCreacionRubrica))]
    public void Debe_RechazarCreacionDeRubrica_Cuando_IdentificadoresONombreSonInvalidos(
        Guid programaBecaId,
        Guid convocatoriaId,
        string nombreInvalido)
    {
        // Given: datos de creación que incumplen los requisitos mínimos de la rúbrica
        var escenario = new RubricaDominioTestApi();

        // When: se intenta crear la rúbrica con los datos inválidos
        escenario.CuandoSeCreaRubrica(programaBecaId, convocatoriaId, nombreInvalido);

        // Then: el dominio rechaza la creación con código de rúbrica inválida
        escenario.EntoncesFallaConRubricaInvalida();
    }

    // HU 7.1 (RF-07 / RN-POS-05): Los criterios agregados en borrador reciben orden correlativo y suman con precisión decimal exacta.
    [Fact]
    public void Debe_AgregarCriteriosConOrdenCorrelativoYSumaExacta_Cuando_RubricaEstaEnBorrador()
    {
        // Given: una rúbrica en borrador sin criterios
        var escenario = new RubricaDominioTestApi()
            .DadaUnaRubricaEnBorradorSinCriterios();

        // When: se agregan tres criterios con pesos 33.33%, 33.33% y 33.34%
        escenario.CuandoSeAgreganTresCriteriosConPesosDecimalesQueSuman100();

        // Then: se asignan órdenes 1, 2 y 3, los textos se normalizan y la suma exacta es 100.00%
        escenario.EntoncesTieneCriteriosConOrdenesYSumaExacta(100.00m, 0.00m, 1, 2, 3);
    }

    // HU 7.1 (RF-07 / RN-POS-05): Todo criterio con texto, peso porcentual o rango de puntaje inválido es rechazado sin mutar la rúbrica.
    [Theory]
    [MemberData(nameof(DatosInvalidosCriterio))]
    public void Debe_RechazarCriterioInvalido_Cuando_TextoPesoOPuntajeIncumpleInvariantes(
        string nombre,
        string descripcion,
        decimal pesoPorcentual,
        decimal puntajeMinimo,
        decimal puntajeMaximo)
    {
        // Given: una rúbrica en borrador lista para recibir criterios
        var escenario = new RubricaDominioTestApi()
            .DadaUnaRubricaEnBorradorSinCriterios();

        // When: se intenta agregar un criterio con datos que violan las invariantes de dominio
        escenario.CuandoSeAgregaCriterio(nombre, descripcion, pesoPorcentual, puntajeMinimo, puntajeMaximo);

        // Then: se rechaza con error de criterio inválido y la rúbrica permanece intacta
        escenario
            .EntoncesFallaConCriterioInvalido()
            .EntoncesLaRubricaPermaneceIntacta();
    }

    // HU 7.1 (RF-07 / RN-POS-05): Editar un criterio en borrador actualiza sus atributos y pesos conservando su orden original.
    [Fact]
    public void Debe_EditarCriterioConservandoOrdenYRecalculandoPesos_Cuando_RubricaEstaEnBorrador()
    {
        // Given: una rúbrica en borrador con criterios que suman 100% (60% y 40%)
        var escenario = new RubricaDominioTestApi()
            .DadaUnaRubricaEnBorrador();

        // When: el coordinador actualiza el primer criterio con peso 50.50% y nuevos puntajes
        escenario.CuandoSeEditaElPrimerCriterio(
            "  Mérito Académico Actualizado  ",
            "  Promedio ponderado general verificado.  ",
            50.50m,
            1.00m,
            25.00m);

        // Then: el criterio conserva orden 1, normaliza texto y recalcula suma 90.50% con diferencia 9.50%
        escenario.EntoncesElCriterioEditadoConservaOrdenYActualizaPesos(
            "Mérito Académico Actualizado",
            "Promedio ponderado general verificado.",
            50.50m,
            1.00m,
            25.00m,
            90.50m,
            9.50m);
    }

    // HU 7.1 (RF-07): Al eliminar un criterio en borrador el orden del siguiente criterio continúa sobre el máximo existente.
    [Fact]
    public void Debe_EliminarCriterioYAsignarSiguienteOrdenSobreElMaximo_Cuando_RubricaEstaEnBorrador()
    {
        // Given: una rúbrica en borrador con criterios de orden 1 y 2
        var escenario = new RubricaDominioTestApi()
            .DadaUnaRubricaEnBorrador();

        // When: se elimina el primer criterio y se agrega uno nuevo
        escenario.CuandoSeEliminaElPrimerCriterioYSeAgregaUnoNuevo();

        // Then: los criterios vigentes conservan los órdenes 2 y 3 sin reutilizar el orden eliminado
        escenario.EntoncesLosOrdenesDeCriteriosSon(2, 3);
    }

    // HU 7.1 (RF-07): Editar o eliminar un criterio que no pertenece a la rúbrica falla con criterio no encontrado.
    [Theory]
    [InlineData("Editar")]
    [InlineData("Eliminar")]
    public void Debe_RechazarOperacionSobreCriterioInexistente_Cuando_SeEditaOElimina(string operacion)
    {
        // Given: una rúbrica en borrador sin el criterio consultado
        var escenario = new RubricaDominioTestApi()
            .DadaUnaRubricaEnBorradorSinCriterios();

        // When: se intenta ejecutar la operación sobre un identificador de criterio inexistente
        escenario.CuandoSeOperaSobreCriterioInexistente(operacion);

        // Then: se rechaza con 404 criterio no encontrado y la rúbrica permanece intacta
        escenario
            .EntoncesFallaConCriterioNoEncontrado()
            .EntoncesLaRubricaPermaneceIntacta();
    }

    // HU 7.1 (RF-07 / RN-POS-05): Una rúbrica en borrador se publica cuando la suma de pesos de sus criterios es exactamente 100%.
    [Fact]
    public void Debe_PublicarRubricaConFechaPublicacion_Cuando_SusPesosSumanExactamente100()
    {
        // Given: una rúbrica en borrador cuyos criterios suman exactamente 100%
        var escenario = new RubricaDominioTestApi()
            .DadaUnaRubricaEnBorradorConPesos(60.00m, 40.00m);

        // When: el coordinador publica la rúbrica
        escenario.CuandoSePublica();

        // Then: transiciona a PUBLICADA registrando fecha de publicación y auditoría
        escenario.EntoncesQuedaPublicadaConAuditoria();
    }

    // HU 7.1 (RF-07 / RN-POS-05): No se puede publicar una rúbrica sin criterios o cuya suma de pesos difiera de 100%.
    [Theory]
    [MemberData(nameof(PesosInvalidosParaPublicar))]
    public void Debe_RechazarPublicacionConPesosInvalidos_Cuando_SumaEsDistintaDe100(
        decimal[] pesos,
        decimal diferenciaEsperada,
        string fragmentoMensajeEsperado)
    {
        // Given: una rúbrica en borrador cuyos pesos no suman 100%
        var escenario = new RubricaDominioTestApi()
            .DadaUnaRubricaEnBorradorConPesos(pesos);

        // When: el coordinador intenta publicar la rúbrica
        escenario.CuandoSePublica();

        // Then: se rechaza con 422 pesos inválidos informando la diferencia exacta y permanece en borrador
        escenario
            .EntoncesFallaConPesosInvalidos(diferenciaEsperada, fragmentoMensajeEsperado)
            .EntoncesLaRubricaPermaneceIntacta();
    }

    // HU 7.2 (RF-07 / RN-POS-05): Una rúbrica publicada se bloquea automáticamente al iniciar evaluación o registrar la primera calificación.
    [Theory]
    [InlineData(MotivoBloqueoRubrica.InicioEvaluacion)]
    [InlineData(MotivoBloqueoRubrica.PrimeraCalificacion)]
    public void Debe_BloquearRubricaPublicadaConMotivoYFechaUtc_Cuando_OcurreEventoDeEvaluacion(
        MotivoBloqueoRubrica motivo)
    {
        // Given: una rúbrica en estado PUBLICADA y una fecha de evento con offset local UTC-4
        var fechaBloqueoConOffset = new DateTimeOffset(2026, 11, 22, 10, 15, 0, TimeSpan.FromHours(-4));
        var escenario = new RubricaDominioTestApi()
            .DadaUnaRubricaPublicada();

        // When: el sistema bloquea la rúbrica por el evento de evaluación
        escenario.CuandoSeBloquea(motivo, fechaBloqueoConOffset);

        // Then: transiciona a BLOQUEADA con motivo, fecha normalizada a UTC y auditoría del sistema
        escenario.EntoncesQuedaBloqueadaConMotivoYFechaUtc(motivo, fechaBloqueoConOffset);
    }

    // HU 7.2 (RF-07 / RN-POS-05): Bloquear una rúbrica ya bloqueada es idempotente y conserva el motivo, fecha y versión originales.
    [Fact]
    public void Debe_ConservarBloqueoOriginalDeFormaIdempotente_Cuando_SeBloqueaUnaRubricaYaBloqueada()
    {
        // Given: una rúbrica ya bloqueada por inicio de evaluación
        var escenario = new RubricaDominioTestApi()
            .DadaUnaRubricaBloqueada(MotivoBloqueoRubrica.InicioEvaluacion);

        // When: llega un segundo intento de bloqueo con otro motivo y fecha posterior
        escenario.CuandoSeBloquea(
            MotivoBloqueoRubrica.PrimeraCalificacion,
            new DateTimeOffset(2026, 11, 23, 18, 0, 0, TimeSpan.Zero),
            UuidV7.Nuevo());

        // Then: retorna sin aplicar cambios preservando intacto el bloqueo original
        escenario.EntoncesElBloqueoEsIdempotenteYConservaDatosOriginales();
    }

    // HU 7.2 (RF-07 / RN-POS-05): Una rúbrica en borrador no puede bloquearse antes de haber sido publicada.
    [Fact]
    public void Debe_RechazarBloqueoConRubricaNoPublicada_Cuando_RubricaEstaEnBorrador()
    {
        // Given: una rúbrica que aún permanece en estado BORRADOR
        var escenario = new RubricaDominioTestApi()
            .DadaUnaRubricaEnBorrador();

        // When: el sistema intenta bloquear la rúbrica
        escenario.CuandoSeBloquea(MotivoBloqueoRubrica.InicioEvaluacion);

        // Then: se rechaza con 409 rúbrica no publicada y su estado permanece intacto
        escenario
            .EntoncesFallaConRubricaNoPublicada()
            .EntoncesLaRubricaPermaneceIntacta();
    }

    // HU 7.2 (RF-07): El bloqueo exige un motivo definido, una fecha válida y un identificador de usuario no vacío.
    [Theory]
    [InlineData("MotivoInvalido")]
    [InlineData("FechaPorDefecto")]
    [InlineData("UsuarioVacio")]
    public void Debe_RechazarBloqueo_Cuando_ParametrosDeBloqueoSonInvalidos(string casoInvalido)
    {
        // Given: una rúbrica publicada lista para evaluación
        var escenario = new RubricaDominioTestApi()
            .DadaUnaRubricaPublicada();

        // When: se intenta bloquear con un parámetro obligatorio inválido
        escenario.CuandoSeBloqueaConParametroInvalido(casoInvalido);

        // Then: se rechaza por argumento inválido y la rúbrica permanece publicada e intacta
        escenario
            .EntoncesFallaConArgumentoInvalido()
            .EntoncesLaRubricaPermaneceIntacta();
    }

    // HU 7.1 y HU 7.2 (RF-07 / RN-POS-05): Una rúbrica publicada o bloqueada es inmutable ante cualquier modificación o republicación.
    [Theory]
    [MemberData(nameof(OperacionesSobreEstadosInmutables))]
    public void Debe_ImpedirMutacionesDeEstructuraOPublicacion_Cuando_RubricaEstaPublicadaOBloqueada(
        EstadoRubrica estadoInmutable,
        string operacion)
    {
        // Given: una rúbrica en estado inmutable (PUBLICADA o BLOQUEADA)
        var escenario = new RubricaDominioTestApi()
            .DadaUnaRubricaEnEstadoInmutable(estadoInmutable);

        // When: se intenta modificar su estructura o publicarla nuevamente
        escenario.CuandoSeIntentaMutarRubrica(operacion);

        // Then: se rechaza con 409 rúbrica bloqueada, mensaje contextual y estado completamente intacto
        escenario
            .EntoncesFallaConRubricaBloqueadaParaEstado(estadoInmutable)
            .EntoncesLaRubricaPermaneceIntacta();
    }
}
