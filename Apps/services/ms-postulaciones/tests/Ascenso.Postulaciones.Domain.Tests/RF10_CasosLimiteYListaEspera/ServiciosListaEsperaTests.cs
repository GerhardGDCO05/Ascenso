using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Consolidacion.Agregados;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.ListaEspera.Servicios;
using Ascenso.Postulaciones.Domain.Tests.ObjectMothers;
using FluentAssertions;

namespace Ascenso.Postulaciones.Domain.Tests.RF10_CasosLimiteYListaEspera;

// RF-10 (HU 10.2): Servicios de dominio puros ServicioConstruccionListaEspera y ServicioPromocionListaEspera.
public sealed class ServiciosListaEsperaTests
{
    private static readonly DateTimeOffset _fechaBase = new(2026, 11, 27, 14, 0, 0, TimeSpan.Zero);

    // HU 10.2 (RF-10): Construye cola secuencial 1..M ordenada por PosicionRanking ASC solo para clasificados en LISTA_DE_ESPERA.
    [Fact]
    public void ConstruirDesdeResultadosConfirmados_ConResultadosEnListaEspera_OrdenaSecuencialmentePorPosicion()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var programaBecaId = UuidV7.Nuevo();
        var actorId = UuidV7.Nuevo();
        var r4 = ResultadoConsolidadoMother.Confirmado(convocatoriaId, puntaje: 70.00m, posicionRanking: 4, montoEstimadoBeca: 1200.00m, clasificacion: ClasificacionRanking.ListaDeEspera);
        var r2 = ResultadoConsolidadoMother.Confirmado(convocatoriaId, puntaje: 85.00m, posicionRanking: 2, montoEstimadoBeca: 1800.00m, clasificacion: ClasificacionRanking.ListaDeEspera);
        var r1 = ResultadoConsolidadoMother.Confirmado(convocatoriaId, puntaje: 95.00m, posicionRanking: 1, montoEstimadoBeca: 1500.00m, clasificacion: ClasificacionRanking.DentroDeCupo);
        var r3 = ResultadoConsolidadoMother.Confirmado(convocatoriaId, puntaje: 80.00m, posicionRanking: 3, montoEstimadoBeca: 900.00m, clasificacion: ClasificacionRanking.DentroDeCupo);

        // Act
        var entradas = ServicioConstruccionListaEspera.ConstruirDesdeResultadosConfirmados(
            convocatoriaId,
            programaBecaId,
            [r4, r1, r2, r3],
            _fechaBase,
            actorId);

        // Assert
        entradas.Should().HaveCount(2);
        entradas[0].PosicionOrden.Should().Be(1);
        entradas[0].PostulacionId.Should().Be(r2.PostulacionId);
        entradas[0].MontoEstimadoBecaSnapshot.Should().Be(1800.00m);
        entradas[0].ProgramaBecaId.Should().Be(programaBecaId);
        entradas[0].Estado.Should().Be(EstadoListaEspera.EnEspera);
        entradas[0].FechaIngreso.Should().Be(_fechaBase);

        entradas[1].PosicionOrden.Should().Be(2);
        entradas[1].PostulacionId.Should().Be(r4.PostulacionId);
        entradas[1].MontoEstimadoBecaSnapshot.Should().Be(1200.00m);
        entradas[1].Estado.Should().Be(EstadoListaEspera.EnEspera);
    }

    // HU 10.2 (RF-10): Retorna colección vacía cuando todos los resultados confirmados están DENTRO_DE_CUPO.
    [Fact]
    public void ConstruirDesdeResultadosConfirmados_CuandoTodosEstanDentroDeCupo_RetornaListaVacia()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var r1 = ResultadoConsolidadoMother.Confirmado(convocatoriaId, puntaje: 95.00m, posicionRanking: 1, clasificacion: ClasificacionRanking.DentroDeCupo);
        var r2 = ResultadoConsolidadoMother.Confirmado(convocatoriaId, puntaje: 90.00m, posicionRanking: 2, clasificacion: ClasificacionRanking.DentroDeCupo);

        // Act
        var entradas = ServicioConstruccionListaEspera.ConstruirDesdeResultadosConfirmados(
            convocatoriaId,
            UuidV7.Nuevo(),
            [r1, r2],
            _fechaBase,
            UuidV7.Nuevo());

        // Assert
        entradas.Should().BeEmpty();
    }

    // HU 10.2 (RF-10): Rechaza convocatoriaId vacío o programaBecaId vacío al construir lista de espera.
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void ConstruirDesdeResultadosConfirmados_ConIdentificadorVacio_LanzaListaEsperaInvalida(
        bool convocatoriaVacia,
        bool programaVacio)
    {
        // Arrange
        var convocatoriaId = convocatoriaVacia ? Guid.Empty : UuidV7.Nuevo();
        var programaId = programaVacio ? Guid.Empty : UuidV7.Nuevo();

        // Act
        var accion = () => ServicioConstruccionListaEspera.ConstruirDesdeResultadosConfirmados(
            convocatoriaId,
            programaId,
            [],
            _fechaBase,
            UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<ListaEsperaInvalidaException>();
    }

    // HU 10.2 (RF-10): Colección nula de resultados lanza ArgumentNullException.
    [Fact]
    public void ConstruirDesdeResultadosConfirmados_ConResultadosNulos_LanzaArgumentNullException()
    {
        // Arrange & Act
        var accion = () => ServicioConstruccionListaEspera.ConstruirDesdeResultadosConfirmados(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            null!,
            _fechaBase,
            UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<ArgumentNullException>();
    }

    // HU 10.2 (RF-10): Elemento nulo dentro de la colección de resultados lanza ListaEsperaInvalidaException.
    [Fact]
    public void ConstruirDesdeResultadosConfirmados_ConElementoNuloEnColeccion_LanzaListaEsperaInvalida()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var confirmado = ResultadoConsolidadoMother.Confirmado(convocatoriaId, clasificacion: ClasificacionRanking.ListaDeEspera);
        var resultados = new ResultadoConsolidadoRanking[] { confirmado, null! };

        // Act
        var accion = () => ServicioConstruccionListaEspera.ConstruirDesdeResultadosConfirmados(
            convocatoriaId,
            UuidV7.Nuevo(),
            resultados,
            _fechaBase,
            UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<ListaEsperaInvalidaException>();
    }

    // HU 10.2 (RF-10): Resultado en estado PROVISIONAL lanza ListaEsperaInvalidaException.
    [Fact]
    public void ConstruirDesdeResultadosConfirmados_ConResultadoProvisional_LanzaListaEsperaInvalida()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var provisional = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntaje: 85.00m);

        // Act
        var accion = () => ServicioConstruccionListaEspera.ConstruirDesdeResultadosConfirmados(
            convocatoriaId,
            UuidV7.Nuevo(),
            [provisional],
            _fechaBase,
            UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<ListaEsperaInvalidaException>();
    }

    // HU 10.2 (RF-10): Resultado perteneciente a otra convocatoria lanza ListaEsperaInvalidaException.
    [Fact]
    public void ConstruirDesdeResultadosConfirmados_ConResultadoDeOtraConvocatoria_LanzaListaEsperaInvalida()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var otraConvocatoria = ResultadoConsolidadoMother.Confirmado(
            convocatoriaId: UuidV7.Nuevo(),
            clasificacion: ClasificacionRanking.ListaDeEspera);

        // Act
        var accion = () => ServicioConstruccionListaEspera.ConstruirDesdeResultadosConfirmados(
            convocatoriaId,
            UuidV7.Nuevo(),
            [otraConvocatoria],
            _fechaBase,
            UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<ListaEsperaInvalidaException>();
    }

    // HU 10.2 (RF-10): SeleccionarSiguienteParaVacante elige el candidato de menor posición en EN_ESPERA aunque la lista llegue desordenada.
    [Fact]
    public void SeleccionarSiguienteParaVacante_ConEntradasDesordenadas_EligeMenorPosicionEnEspera()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var e1 = EntradaListaEsperaMother.ElegiblePorVacante(convocatoriaId, posicionOrden: 1);
        var e2 = EntradaListaEsperaMother.EnEspera(convocatoriaId, posicionOrden: 2);
        var e3 = EntradaListaEsperaMother.EnEspera(convocatoriaId, posicionOrden: 3);

        // Act
        var seleccionado = ServicioPromocionListaEspera.SeleccionarSiguienteParaVacante([e3, e1, e2]);

        // Assert
        seleccionado.Id.Should().Be(e2.Id);
    }

    // HU 10.2 (RF-10): Si no hay entradas en estado EN_ESPERA lanza ListaEsperaSinCandidatosException.
    [Fact]
    public void SeleccionarSiguienteParaVacante_SinEntradasEnEspera_LanzaSinCandidatos()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var promovida = EntradaListaEsperaMother.Promovida(convocatoriaId, posicionOrden: 1);
        var elegible = EntradaListaEsperaMother.ElegiblePorVacante(convocatoriaId, posicionOrden: 2);

        // Act
        var sinEntradas = () => ServicioPromocionListaEspera.SeleccionarSiguienteParaVacante([]);
        var sinEnEspera = () => ServicioPromocionListaEspera.SeleccionarSiguienteParaVacante([promovida, elegible]);

        // Assert
        sinEntradas.Should().Throw<ListaEsperaSinCandidatosException>();
        sinEnEspera.Should().Throw<ListaEsperaSinCandidatosException>();
    }

    // HU 10.2 (RF-10): ResolverCandidatoAPromover selecciona estrictamente al primero pendiente en orden FIFO (por null o por su ID).
    [Fact]
    public void ResolverCandidatoAPromover_EnOrdenFifo_RetornaSiguientePendientePorNullOPorId()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var e1 = EntradaListaEsperaMother.Promovida(convocatoriaId, posicionOrden: 1);
        var e2 = EntradaListaEsperaMother.ElegiblePorVacante(convocatoriaId, posicionOrden: 2);
        var e3 = EntradaListaEsperaMother.EnEspera(convocatoriaId, posicionOrden: 3);

        // Act
        var porSiguiente = ServicioPromocionListaEspera.ResolverCandidatoAPromover([e3, e1, e2], null);
        var porId = ServicioPromocionListaEspera.ResolverCandidatoAPromover([e3, e1, e2], e2.Id);

        // Assert
        porSiguiente.Id.Should().Be(e2.Id);
        porId.Id.Should().Be(e2.Id);
    }

    // HU 10.2 (RF-10): Intentar saltar un candidato anterior pendiente lanza OrdenListaEsperaVioladoException (409).
    [Fact]
    public void ResolverCandidatoAPromover_SaltandoCandidatoAnteriorPendiente_LanzaOrdenViolado()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var e1 = EntradaListaEsperaMother.Promovida(convocatoriaId, posicionOrden: 1);
        var e2 = EntradaListaEsperaMother.EnEspera(convocatoriaId, posicionOrden: 2);
        var e3 = EntradaListaEsperaMother.EnEspera(convocatoriaId, posicionOrden: 3);

        // Act
        var accion = () => ServicioPromocionListaEspera.ResolverCandidatoAPromover([e1, e2, e3], e3.Id);

        // Assert
        accion.Should().Throw<OrdenListaEsperaVioladoException>().Which.EstadoHttp.Should().Be(409);
    }

    // HU 10.2 (RF-10): Intentar promover una entrada ya promovida lanza EntradaListaEsperaYaPromovidaException (409).
    [Fact]
    public void ResolverCandidatoAPromover_ConEntradaYaPromovida_LanzaYaPromovida()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var e1 = EntradaListaEsperaMother.Promovida(convocatoriaId, posicionOrden: 1);
        var e2 = EntradaListaEsperaMother.EnEspera(convocatoriaId, posicionOrden: 2);

        // Act
        var accion = () => ServicioPromocionListaEspera.ResolverCandidatoAPromover([e1, e2], e1.Id);

        // Assert
        accion.Should().Throw<EntradaListaEsperaYaPromovidaException>().Which.EstadoHttp.Should().Be(409);
    }

    // HU 10.2 (RF-10): Solicitar un ID inexistente en la convocatoria lanza EntradaListaEsperaNoEncontradaException (404).
    [Fact]
    public void ResolverCandidatoAPromover_ConIdInexistente_LanzaEntradaNoEncontrada()
    {
        // Arrange
        var e1 = EntradaListaEsperaMother.EnEspera(posicionOrden: 1);

        // Act
        var accion = () => ServicioPromocionListaEspera.ResolverCandidatoAPromover([e1], UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<EntradaListaEsperaNoEncontradaException>().Which.EstadoHttp.Should().Be(404);
    }

    // HU 10.2 (RF-10): Sin pendientes al pedir el siguiente candidato lanza ListaEsperaSinCandidatosException (404).
    [Fact]
    public void ResolverCandidatoAPromover_CuandoTodosEstanPromovidos_LanzaSinCandidatos()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var e1 = EntradaListaEsperaMother.Promovida(convocatoriaId, posicionOrden: 1);
        var e2 = EntradaListaEsperaMother.Promovida(convocatoriaId, posicionOrden: 2);

        // Act
        var accion = () => ServicioPromocionListaEspera.ResolverCandidatoAPromover([e1, e2], null);

        // Assert
        accion.Should().Throw<ListaEsperaSinCandidatosException>().Which.EstadoHttp.Should().Be(404);
    }

    // HU 10.2 (RF-10): Disponibilidad con 1 cupo y presupuesto exacto al monto de beca es válida.
    [Fact]
    public void ValidarDisponibilidadParaPromocion_ConCupoYPresupuestoExacto_NoLanzaExcepcion()
    {
        // Arrange
        var disponible = ResultadoConsolidadoMother.Disponibilidad(
            cuposAsignados: 2,
            cuposPrograma: 1,
            presupuestoBruto: 3000.00m,
            comprometidoRenovaciones: 1000.00m);

        // Act
        var accion = () => ServicioPromocionListaEspera.ValidarDisponibilidadParaPromocion(disponible, 2000.00m);

        // Assert
        accion.Should().NotThrow();
    }

    // HU 10.2 (RF-10): Presupuesto efectivo inferior al monto estimado lanza PresupuestoInsuficientePromocionException (422).
    [Fact]
    public void ValidarDisponibilidadParaPromocion_ConPresupuestoInsuficiente_LanzaPresupuestoInsuficiente()
    {
        // Arrange
        var disponible = ResultadoConsolidadoMother.Disponibilidad(
            cuposAsignados: 2,
            cuposPrograma: 1,
            presupuestoBruto: 3000.00m,
            comprometidoRenovaciones: 1000.00m);

        // Act
        var accion = () => ServicioPromocionListaEspera.ValidarDisponibilidadParaPromocion(disponible, 2000.01m);

        // Assert
        var ex = accion.Should().Throw<PresupuestoInsuficientePromocionException>().Which;
        ex.EstadoHttp.Should().Be(422);
        ex.Codigo.Should().Be(PresupuestoInsuficientePromocionException.CodigoError);
    }

    // HU 10.2 (RF-10): Sin cupo disponible efectivo lanza SinCupoDisponiblePromocionException (409) con precedencia sobre presupuesto.
    [Fact]
    public void ValidarDisponibilidadParaPromocion_SinCupoEfectivo_LanzaSinCupoDisponible()
    {
        // Arrange
        var sinCupo = ResultadoConsolidadoMother.Disponibilidad(
            cuposAsignados: 2,
            cuposPrograma: 0,
            presupuestoBruto: 5000.00m,
            comprometidoRenovaciones: 0.00m);

        // Act
        var accion = () => ServicioPromocionListaEspera.ValidarDisponibilidadParaPromocion(sinCupo, 1000.00m);

        // Assert
        var ex = accion.Should().Throw<SinCupoDisponiblePromocionException>().Which;
        ex.EstadoHttp.Should().Be(409);
        ex.Codigo.Should().Be(SinCupoDisponiblePromocionException.CodigoError);
    }

    // HU 10.2 (RF-10): Monto estimado <= 0 o con más de dos decimales lanza ListaEsperaInvalidaException.
    [Theory]
    [InlineData(0.00)]
    [InlineData(-50.00)]
    [InlineData(100.123)]
    public void ValidarDisponibilidadParaPromocion_ConMontoInvalido_LanzaListaEsperaInvalida(double montoDouble)
    {
        // Arrange
        var disponible = ResultadoConsolidadoMother.Disponibilidad(cuposAsignados: 2, cuposPrograma: 2, presupuestoBruto: 5000.00m);

        // Act
        var accion = () => ServicioPromocionListaEspera.ValidarDisponibilidadParaPromocion(disponible, (decimal)montoDouble);

        // Assert
        accion.Should().Throw<ListaEsperaInvalidaException>();
    }
}
