using Ascenso.Postulaciones.Application.Tests.TestingApi;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;

namespace Ascenso.Postulaciones.Application.Tests.HistoriasUsuario.RF07_Rubricas;

// RF-07 (HU 7.1, HU 7.2 y HU 7.3): Orquestación de casos de uso, autorización, validación y persistencia de rúbricas.
public sealed class RubricasAplicacionTests
{
    // HU 7.1 (RF-07 / RN-POS-05): Crear una rúbrica nueva persiste el agregado en borrador con nombre normalizado.
    [Fact]
    public async Task Debe_CrearYPersistirRubricaEnBorrador_Cuando_NoExisteOtraParaProgramaYConvocatoria()
    {
        // Given: un programa de beca y una convocatoria sin rúbrica previa registrada
        var programaBecaId = UuidV7.Nuevo();
        var convocatoriaId = UuidV7.Nuevo();
        var escenario = new RubricasAplicacionTestApi();

        // When: el coordinador solicita crear la rúbrica de evaluación
        await escenario.CuandoSeCreaRubricaAsync(programaBecaId, convocatoriaId, "  Rúbrica Beca 2026-II  ");

        // Then: se persiste la nueva rúbrica en BORRADOR y se confirma en la unidad de trabajo
        await escenario.EntoncesPersisteRubricaNuevaEnBorradorAsync(
            programaBecaId,
            convocatoriaId,
            "Rúbrica Beca 2026-II");
    }

    // HU 7.1 (RF-07 / RN-POS-05): No se permite crear una segunda rúbrica para el mismo programa y convocatoria.
    [Fact]
    public async Task Debe_RechazarCreacionConRubricaDuplicadaYSinPersistir_Cuando_YaExisteEnProgramaYConvocatoria()
    {
        // Given: un programa de beca y convocatoria que ya cuentan con una rúbrica registrada
        var escenario = new RubricasAplicacionTestApi()
            .DadoQueYaExisteRubricaEnProgramaYConvocatoria();

        // When: el coordinador intenta crear una rúbrica duplicada
        await escenario.CuandoSeCreaRubricaAsync();

        // Then: se rechaza con 409 rúbrica duplicada sin persistir cambios
        await escenario.EntoncesFallaConRubricaDuplicadaYSinPersistirAsync();
    }

    // HU 7.1 (RF-07): Consultar una rúbrica existente devuelve sus criterios ordenados y totales calculados.
    [Fact]
    public async Task Debe_RetornarRubricaConCriteriosOrdenados_Cuando_SeConsultaUnaRubricaExistente()
    {
        // Given: una rúbrica publicada existente con dos criterios ordenados
        var escenario = new RubricasAplicacionTestApi()
            .DadaUnaRubricaPublicada();

        // When: un usuario autorizado consulta la rúbrica por su identificador
        await escenario.CuandoSeConsultaRubricaAsync();

        // Then: se retorna el detalle con criterios ordenados, suma de pesos 100% y marca de solo lectura
        escenario.EntoncesRetornaRubricaConCriteriosOrdenados();
    }

    // HU 7.1 (RF-07): Agregar, editar y eliminar criterios en borrador coordina el agregado y confirma cambios.
    [Theory]
    [InlineData("Agregar", 3, 115.00)]
    [InlineData("Editar", 2, 95.00)]
    [InlineData("Eliminar", 1, 40.00)]
    public async Task Debe_PersistirCambiosDeCriterio_Cuando_SeGestionaCriterioEnRubricaEnBorrador(
        string operacion,
        int cantidadCriteriosEsperada,
        decimal sumaPesosEsperada)
    {
        // Given: una rúbrica en borrador con dos criterios (60% y 40%)
        var escenario = new RubricasAplicacionTestApi()
            .DadaUnaRubricaEnBorrador();

        // When: el coordinador ejecuta la operación de mantenimiento sobre criterios
        await escenario.CuandoSeGestionaCriterioEnBorradorAsync(operacion);

        // Then: los cambios se persisten en la unidad de trabajo y el resultado refleja los nuevos totales
        await escenario.EntoncesPersisteMutacionDeCriterioAsync(cantidadCriteriosEsperada, sumaPesosEsperada);
    }

    // HU 7.1 (RF-07 / RN-POS-05): Publicar una rúbrica con pesos que suman 100% persiste el cambio con la hora del reloj.
    [Fact]
    public async Task Debe_PublicarYPersistirRubricaConFechaDelReloj_Cuando_SusPesosSuman100()
    {
        // Given: una rúbrica en borrador cuyos criterios suman exactamente 100%
        var escenario = new RubricasAplicacionTestApi()
            .DadaUnaRubricaEnBorrador();

        // When: el coordinador publica la rúbrica
        await escenario.CuandoSePublicaRubricaAsync();

        // Then: se guarda en estado PUBLICADA con la fecha UTC del reloj inyectado
        await escenario.EntoncesPersisteRubricaPublicadaConRelojFijoAsync();
    }

    // HU 7.1 (RF-07 / RN-POS-05): Si la publicación viola la suma de pesos 100%, no se persiste ningún cambio.
    [Fact]
    public async Task Debe_RechazarPublicacionConPesosInvalidosYSinPersistir_Cuando_LosPesosNoSuman100()
    {
        // Given: una rúbrica en borrador cuyos criterios suman menos de 100%
        var escenario = new RubricasAplicacionTestApi()
            .DadaUnaRubricaEnBorradorConPesosIncompletos();

        // When: el coordinador intenta publicar la rúbrica incompleta
        await escenario.CuandoSePublicaRubricaAsync();

        // Then: se rechaza con 422 pesos inválidos y no se persiste nada
        await escenario.EntoncesFallaConPesosInvalidosYSinPersistirAsync();
    }

    // HU 7.1, 7.2 y 7.3 (RF-07): Todos los casos de uso sobre una rúbrica inexistente fallan con 404 sin persistir.
    [Theory]
    [InlineData("Obtener")]
    [InlineData("AgregarCriterio")]
    [InlineData("EditarCriterio")]
    [InlineData("EliminarCriterio")]
    [InlineData("Publicar")]
    [InlineData("Bloquear")]
    [InlineData("Clonar")]
    public async Task Debe_RechazarConRubricaNoEncontradaYSinPersistir_Cuando_LaRubricaNoExiste(string casoDeUso)
    {
        // Given: un identificador que no corresponde a ninguna rúbrica registrada
        var escenario = new RubricasAplicacionTestApi()
            .DadaUnaRubricaInexistente();

        // When: se invoca el caso de uso sobre la rúbrica inexistente
        await escenario.CuandoSeEjecutaCasoDeUsoAsync(casoDeUso);

        // Then: se rechaza con 404 rúbrica no encontrada sin persistir cambios
        await escenario.EntoncesFallaConRubricaNoEncontradaYSinPersistirAsync();
    }

    // HU 7.1 y 7.3 (RF-07): Todos los casos de uso de usuario requieren identidad autenticada y rechazan con 401 sin persistir.
    [Theory]
    [InlineData("Crear")]
    [InlineData("Obtener")]
    [InlineData("AgregarCriterio")]
    [InlineData("EditarCriterio")]
    [InlineData("EliminarCriterio")]
    [InlineData("Publicar")]
    [InlineData("Clonar")]
    public async Task Debe_RechazarConNoAutenticadoYSinPersistir_Cuando_ElUsuarioNoEstaAutenticado(string casoDeUso)
    {
        // Given: una solicitud sin usuario autenticado en el contexto actual
        var escenario = new RubricasAplicacionTestApi()
            .DadaUnaRubricaEnBorrador()
            .DadoUsuarioNoAutenticado();

        // When: se intenta ejecutar el caso de uso de rúbricas
        await escenario.CuandoSeEjecutaCasoDeUsoAsync(casoDeUso);

        // Then: se rechaza con 401 no autenticado y sin persistir cambios
        await escenario.EntoncesFallaConNoAutenticadoYSinPersistirAsync();
    }

    // HU 7.1 y 7.3 (RF-07): Las entradas inválidas y los identificadores Guid.Empty fallan con VALIDACION_FALLIDA sin persistir.
    [Theory]
    [InlineData("CrearNombreVacio")]
    [InlineData("AgregarCriterioInvalido")]
    [InlineData("EditarCriterioInvalido")]
    [InlineData("ClonarOrigenVacio")]
    [InlineData("ClonarNombreVacio")]
    [InlineData("ObtenerRubricaIdVacio")]
    [InlineData("EliminarRubricaIdVacio")]
    [InlineData("EliminarCriterioIdVacio")]
    [InlineData("PublicarRubricaIdVacio")]
    public async Task Debe_RechazarConValidacionFallidaYSinPersistir_Cuando_SeEnvianIdentificadoresVaciosODatosInvalidos(
        string escenarioInvalido)
    {
        // Given: una rúbrica existente y un caso de entrada con datos inválidos o Guid.Empty
        var escenario = new RubricasAplicacionTestApi()
            .DadaUnaRubricaPublicada();

        // When: se invoca el caso de uso con la entrada inválida
        await escenario.CuandoSeEnviaEntradaInvalidaAsync(escenarioInvalido);

        // Then: se rechaza con ValidationException de código VALIDACION_FALLIDA y sin persistir cambios
        await escenario.EntoncesFallaValidacionFallidaYSinPersistirAsync();
    }

    // HU 7.2 (RF-07 / RN-POS-05): Bloquear una rúbrica publicada persiste el estado BLOQUEADA con el motivo y la hora del reloj.
    [Theory]
    [InlineData(MotivoBloqueoRubrica.InicioEvaluacion, "INICIO_EVALUACION")]
    [InlineData(MotivoBloqueoRubrica.PrimeraCalificacion, "PRIMERA_CALIFICACION")]
    public async Task Debe_BloquearYPersistirRubricaPublicada_Cuando_OcurreEventoDeEvaluacion(
        MotivoBloqueoRubrica motivo,
        string codigoMotivoEsperado)
    {
        // Given: una rúbrica en estado PUBLICADA lista para la etapa de evaluación
        var escenario = new RubricasAplicacionTestApi()
            .DadaUnaRubricaPublicada();

        // When: el sistema ejecuta el bloqueo automático por el evento de evaluación
        await escenario.CuandoSeBloqueaRubricaAsync(motivo);

        // Then: se persiste en estado BLOQUEADA con el motivo y marca temporal del reloj fijo
        await escenario.EntoncesPersisteRubricaBloqueadaAsync(codigoMotivoEsperado);
    }

    // HU 7.2 (RF-07 / RN-POS-05): Bloquear una rúbrica que ya está bloqueada responde de forma idempotente sin guardar.
    [Fact]
    public async Task Debe_ResponderDeFormaIdempotenteSinGuardar_Cuando_LaRubricaYaEstaBloqueada()
    {
        // Given: una rúbrica previamente bloqueada por inicio de evaluación
        var fechaBloqueoOriginal = new DateTimeOffset(2026, 11, 21, 16, 0, 0, TimeSpan.Zero);
        var escenario = new RubricasAplicacionTestApi()
            .DadaUnaRubricaBloqueada(
                MotivoBloqueoRubrica.InicioEvaluacion,
                fechaBloqueo: fechaBloqueoOriginal);

        // When: llega una nueva solicitud de bloqueo por primera calificación
        await escenario.CuandoSeBloqueaRubricaAsync(MotivoBloqueoRubrica.PrimeraCalificacion);

        // Then: devuelve el bloqueo original intacto sin volver a invocar la unidad de trabajo
        await escenario.EntoncesRespondeBloqueoIdempotenteSinGuardarAsync("INICIO_EVALUACION", fechaBloqueoOriginal);
    }

    // HU 7.2 (RF-07 / RN-POS-05): No se puede bloquear una rúbrica que todavía está en borrador.
    [Fact]
    public async Task Debe_RechazarBloqueoConRubricaNoPublicadaYSinPersistir_Cuando_LaRubricaEstaEnBorrador()
    {
        // Given: una rúbrica que aún permanece en estado BORRADOR
        var escenario = new RubricasAplicacionTestApi()
            .DadaUnaRubricaEnBorrador();

        // When: se intenta bloquear automáticamente la rúbrica
        await escenario.CuandoSeBloqueaRubricaAsync(MotivoBloqueoRubrica.InicioEvaluacion);

        // Then: se rechaza con 409 rúbrica no publicada sin persistir cambios
        await escenario.EntoncesFallaConRubricaNoPublicadaYSinPersistirAsync();
    }

    // HU 7.2 (RF-07 / C1): Ante conflicto de concurrencia confirmado por un bloqueo ganador, resuelve idempotentemente y limpia el seguimiento obsoleto.
    [Fact]
    public async Task Debe_ResolverIdempotentementeYDescartarCambiosPendientes_Cuando_ConflictoConcurrenciaConfirmaBloqueoPrevio()
    {
        // Given: una rúbrica publicada que compite concurrentemente con otro bloqueo ya confirmado en base de datos
        var fechaGanadora = new DateTimeOffset(2026, 11, 29, 15, 29, 55, TimeSpan.Zero);
        var escenario = new RubricasAplicacionTestApi()
            .DadaUnaRubricaPublicada()
            .DadoConflictoConcurrenciaConBloqueoGanador(MotivoBloqueoRubrica.InicioEvaluacion, fechaGanadora);

        // When: el segundo proceso intenta bloquear la misma rúbrica concurrentemente
        await escenario.CuandoSeBloqueaRubricaAsync(MotivoBloqueoRubrica.PrimeraCalificacion);

        // Then: descarta la entidad obsoleta del seguimiento y devuelve el estado ganador bloqueado
        await escenario.EntoncesResuelveBloqueoConcurrenteYDescartaCambiosPendientesAsync(
            "INICIO_EVALUACION",
            fechaGanadora);
    }

    // HU 7.2 (RF-07 / C1): Si tras un conflicto de concurrencia la relectura no confirma bloqueo, limpia el seguimiento y propaga el conflicto.
    [Theory]
    [InlineData("SiguePublicada")]
    [InlineData("NoEncontrada")]
    public async Task Debe_PropagarConflictoConcurrenciaYDescartarCambiosPendientes_Cuando_RelecturaNoConfirmaBloqueo(
        string estadoRelectura)
    {
        // Given: una rúbrica publicada cuyo guardado falla por concurrencia sin quedar bloqueada al releer
        var escenario = new RubricasAplicacionTestApi()
            .DadaUnaRubricaPublicada()
            .DadoConflictoConcurrenciaSinBloqueoConfirmado(estadoRelectura);

        // When: se ejecuta el comando de bloqueo
        await escenario.CuandoSeBloqueaRubricaAsync(MotivoBloqueoRubrica.InicioEvaluacion);

        // Then: descarta cambios pendientes de la entidad obsoleta y propaga el conflicto original
        await escenario.EntoncesPropagaConflictoConcurrenciaYDescartaCambiosPendientesAsync();
    }

    // HU 7.3 (RF-07 / RN-POS-05): Clonar una rúbrica publicada o bloqueada persiste un borrador independiente con trazabilidad.
    [Theory]
    [InlineData("PublicadaHeredando", "Rúbrica Excelencia 2026-I", true)]
    [InlineData("BloqueadaPersonalizada", "Rúbrica Posgrado 2027-I", false)]
    public async Task Debe_ClonarYPersistirRubricaEnBorrador_Cuando_OrigenEsPublicadaOBloqueada(
        string variante,
        string nombreEsperado,
        bool heredaProgramaDeOrigen)
    {
        // Given: una rúbrica origen elegible para clonación (publicada o bloqueada) sin conflicto en destino
        var escenario = new RubricasAplicacionTestApi()
            .DadaUnaRubricaElegibleParaClonacion(variante);

        // When: el coordinador ejecuta la clonación de la rúbrica
        await escenario.CuandoSeClonaConEscenarioValidoAsync(variante);

        // Then: se persiste el nuevo borrador con criterios independientes y trazabilidad al origen
        await escenario.EntoncesPersisteClonEnBorradorAsync(nombreEsperado, heredaProgramaDeOrigen);
    }

    // HU 7.3 (RF-07 / RN-POS-05): Clonar un borrador falla con 422 incluso si el destino ya existe, y clonar hacia destino ocupado falla con 409 sin persistir.
    [Fact]
    public async Task Debe_RechazarClonacionConOrigenNoClonableYSinPersistir_Cuando_OrigenEsBorradorAunConDestinoExistente()
    {
        // Given: una rúbrica origen en BORRADOR cuya convocatoria destino ya contiene una rúbrica
        var escenario = new RubricasAplicacionTestApi()
            .DadaUnaRubricaEnBorrador()
            .DadoQueYaExisteRubricaEnProgramaYConvocatoria();

        // When: se intenta clonar el borrador sobre su misma convocatoria
        await escenario.CuandoSeClonaSobreMismaConvocatoriaDeOrigenAsync();

        // Then: prevalece la regla 422 origen no clonable sobre duplicidad y no se persiste nada
        await escenario.EntoncesFallaConRubricaOrigenNoClonableYSinPersistirAsync();
    }

    // HU 7.3 (RF-07 / RN-POS-05): Clonar una rúbrica elegible hacia un programa y convocatoria que ya tiene rúbrica falla con 409 sin persistir.
    [Fact]
    public async Task Debe_RechazarClonacionConRubricaDuplicadaYSinPersistir_Cuando_DestinoYaTieneRubrica()
    {
        // Given: una rúbrica publicada y un par programa-convocatoria destino que ya posee rúbrica
        var escenario = new RubricasAplicacionTestApi()
            .DadaUnaRubricaPublicada()
            .DadoQueYaExisteRubricaEnProgramaYConvocatoria();

        // When: el coordinador intenta clonar hacia el destino ocupado
        await escenario.CuandoSeClonaRubricaAsync();

        // Then: se rechaza con 409 rúbrica duplicada y sin persistir ningún cambio
        await escenario.EntoncesFallaConRubricaDuplicadaYSinPersistirAsync();
    }
}
