using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Consolidacion.Agregados;
using Ascenso.Postulaciones.Domain.Consolidacion.ObjetosValor;
using Ascenso.Postulaciones.Domain.Consolidacion.Servicios;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Tests.ObjectMothers;
using FluentAssertions;

namespace Ascenso.Postulaciones.Domain.Tests.RF10_CasosLimiteYListaEspera;

// RF-10 (HU 10.1): Servicio de dominio puro ServicioResolucionCasoLimite y su integración con ServicioCalculoRankingCorte.
public sealed class ServicioResolucionCasoLimiteTests
{
    private static readonly DateTimeOffset _fechaBase = new(2026, 11, 26, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _fechaDecision = new(2026, 11, 26, 12, 0, 0, TimeSpan.Zero);
    private const string JustificacionValida = "Priorización por mayor vulnerabilidad socioeconómica acreditada.";

    // HU 10.1 (RF-10 / RN-POS-07): Resolver empate por cupo aplica decisión a todo el grupo y desbloquea confirmación reordenando al ganador.
    [Fact]
    public void AplicarResolucion_EmpatePorCupo_AplicaDecisionAlGrupoYDesbloqueaConfirmacion()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var decisorId = UuidV7.Nuevo();
        var r1 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntaje: 95.00m, fechaConsolidacion: _fechaBase);
        var rA = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntaje: 88.00m, fechaConsolidacion: _fechaBase.AddMinutes(1));
        var rB = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntaje: 88.00m, fechaConsolidacion: _fechaBase.AddMinutes(2));
        var r4 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntaje: 80.00m, fechaConsolidacion: _fechaBase.AddMinutes(3));
        var resultados = new[] { r1, rA, rB, r4 };
        var disponibilidad = ResultadoConsolidadoMother.Disponibilidad(
            convocatoriaId: convocatoriaId,
            cuposAsignados: 2,
            cuposPrograma: 2,
            presupuestoBruto: 10000.00m);
        var montos = resultados.ToDictionary(r => r.PostulacionId, _ => 1000.00m);
        var corteInicial = ServicioCalculoRankingCorte.Calcular(convocatoriaId, resultados, montos, disponibilidad);

        // Act
        var afectados = ServicioResolucionCasoLimite.AplicarResolucion(
            corteInicial,
            resultados,
            [rB.PostulacionId],
            JustificacionValida,
            _fechaDecision,
            decisorId);
        var corteResuelto = ServicioCalculoRankingCorte.Calcular(convocatoriaId, resultados, montos, disponibilidad);

        // Assert
        afectados.Should().HaveCount(2);
        r1.TieneDecisionCasoLimite.Should().BeFalse();
        r4.TieneDecisionCasoLimite.Should().BeFalse();
        rB.SeleccionadoEnCasoLimite.Should().BeTrue();
        rA.SeleccionadoEnCasoLimite.Should().BeFalse();
        rB.TipoCasoLimite.Should().Be(TipoCasoLimite.EmpatePorCupo);
        rB.DecididoPorUsuarioId.Should().Be(decisorId);
        rB.FechaDecisionCasoLimite.Should().Be(_fechaDecision);

        corteResuelto.TieneEmpateEnLineaDeCorte.Should().BeFalse();
        corteResuelto.TieneCasoLimiteActivo.Should().BeFalse();
        corteResuelto.TieneCasoLimiteResuelto.Should().BeTrue();
        corteResuelto.Elementos[1].PostulacionId.Should().Be(rB.PostulacionId);
        corteResuelto.Elementos[1].Clasificacion.Should().Be(ClasificacionRanking.DentroDeCupo);
        corteResuelto.Elementos[2].PostulacionId.Should().Be(rA.PostulacionId);
        corteResuelto.Elementos[2].Clasificacion.Should().Be(ClasificacionRanking.ListaDeEspera);
    }

    // HU 10.1 (RF-10 / RN-POS-07): Resolver empate por presupuesto cuando cupos alcanzan pero presupuesto no.
    [Fact]
    public void AplicarResolucion_EmpatePorPresupuesto_SeleccionaGanadorYDesbloqueaConfirmacion()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var r1 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntaje: 90.00m, fechaConsolidacion: _fechaBase);
        var r2 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntaje: 90.00m, fechaConsolidacion: _fechaBase.AddMinutes(1));
        var resultados = new[] { r1, r2 };
        var disponibilidad = ResultadoConsolidadoMother.Disponibilidad(
            convocatoriaId: convocatoriaId,
            cuposAsignados: 5,
            cuposPrograma: 5,
            presupuestoBruto: 3000.00m);
        var montos = new Dictionary<Guid, decimal>
        {
            [r1.PostulacionId] = 2000.00m,
            [r2.PostulacionId] = 2000.00m
        };
        var corteInicial = ServicioCalculoRankingCorte.Calcular(convocatoriaId, resultados, montos, disponibilidad);

        // Act
        ServicioResolucionCasoLimite.AplicarResolucion(
            corteInicial,
            resultados,
            [r2.PostulacionId],
            JustificacionValida,
            _fechaDecision,
            UuidV7.Nuevo());
        var corteResuelto = ServicioCalculoRankingCorte.Calcular(convocatoriaId, resultados, montos, disponibilidad);

        // Assert
        corteInicial.CasoLimiteActivo!.Tipo.Should().Be(TipoCasoLimite.EmpatePorPresupuesto);
        corteResuelto.TieneEmpateEnLineaDeCorte.Should().BeFalse();
        corteResuelto.TieneCasoLimiteResuelto.Should().BeTrue();
        corteResuelto.Elementos[0].PostulacionId.Should().Be(r2.PostulacionId);
        corteResuelto.Elementos[0].Clasificacion.Should().Be(ClasificacionRanking.DentroDeCupo);
        corteResuelto.Elementos[1].PostulacionId.Should().Be(r1.PostulacionId);
        corteResuelto.Elementos[1].Clasificacion.Should().Be(ClasificacionRanking.ListaDeEspera);
    }

    // HU 10.1 (RF-10): Resolver caso límite presupuestario sin empate promueve el saldo remanente preservando orden de mérito.
    [Fact]
    public void AplicarResolucion_CasoLimitePresupuestarioSinEmpate_PreservaOrdenDeMerito()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var r1 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntaje: 94.00m, fechaConsolidacion: _fechaBase);
        var r2 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntaje: 89.00m, fechaConsolidacion: _fechaBase.AddMinutes(1));
        var r3 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntaje: 80.00m, fechaConsolidacion: _fechaBase.AddMinutes(2));
        var resultados = new[] { r1, r2, r3 };
        var disponibilidad = ResultadoConsolidadoMother.Disponibilidad(
            convocatoriaId: convocatoriaId,
            cuposAsignados: 5,
            cuposPrograma: 5,
            presupuestoBruto: 2500.00m);
        var montos = new Dictionary<Guid, decimal>
        {
            [r1.PostulacionId] = 2000.00m,
            [r2.PostulacionId] = 2000.00m,
            [r3.PostulacionId] = 400.00m
        };
        var corteInicial = ServicioCalculoRankingCorte.Calcular(convocatoriaId, resultados, montos, disponibilidad);

        // Act
        var afectados = ServicioResolucionCasoLimite.AplicarResolucion(
            corteInicial,
            resultados,
            [r3.PostulacionId],
            JustificacionValida,
            _fechaDecision,
            UuidV7.Nuevo());
        var corteResuelto = ServicioCalculoRankingCorte.Calcular(convocatoriaId, resultados, montos, disponibilidad);

        // Assert
        corteInicial.CasoLimiteActivo!.Tipo.Should().Be(TipoCasoLimite.CasoLimitePresupuestario);
        afectados.Should().ContainSingle().Which.PostulacionId.Should().Be(r3.PostulacionId);
        corteResuelto.TieneCasoLimiteResuelto.Should().BeTrue();
        corteResuelto.TotalDentroDeCupo.Should().Be(2);
        corteResuelto.TotalListaDeEspera.Should().Be(1);
        corteResuelto.MontoTotalDentroDeCupo.Should().Be(2400.00m);
        corteResuelto.Elementos[1].PostulacionId.Should().Be(r2.PostulacionId);
        corteResuelto.Elementos[1].Clasificacion.Should().Be(ClasificacionRanking.ListaDeEspera);
        corteResuelto.Elementos[2].PostulacionId.Should().Be(r3.PostulacionId);
        corteResuelto.Elementos[2].Clasificacion.Should().Be(ClasificacionRanking.DentroDeCupo);
    }

    // HU 10.1 (RF-10): Si disminuyen los cupos tras resolver empate, el recálculo re-bloquea marcando decisión inválida por disponibilidad.
    [Fact]
    public void CalcularCorte_CuandoDisminuyenCuposTrasResolverEmpate_MarcaDecisionInvalidaYRebloquea()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var r1 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntaje: 88.00m, fechaConsolidacion: _fechaBase);
        var r2 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntaje: 88.00m, fechaConsolidacion: _fechaBase.AddMinutes(1));
        var r3 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntaje: 88.00m, fechaConsolidacion: _fechaBase.AddMinutes(2));
        var resultados = new[] { r1, r2, r3 };
        var montos = resultados.ToDictionary(r => r.PostulacionId, _ => 1000.00m);
        var corteInicial = ServicioCalculoRankingCorte.Calcular(
            convocatoriaId,
            resultados,
            montos,
            ResultadoConsolidadoMother.Disponibilidad(convocatoriaId, cuposAsignados: 2, cuposPrograma: 2, presupuestoBruto: 10000.00m));
        ServicioResolucionCasoLimite.AplicarResolucion(
            corteInicial,
            resultados,
            [r1.PostulacionId, r2.PostulacionId],
            JustificacionValida,
            _fechaDecision,
            UuidV7.Nuevo());

        // Act
        var corteReducido = ServicioCalculoRankingCorte.Calcular(
            convocatoriaId,
            resultados,
            montos,
            ResultadoConsolidadoMother.Disponibilidad(convocatoriaId, cuposAsignados: 1, cuposPrograma: 1, presupuestoBruto: 10000.00m));

        // Assert
        corteReducido.TieneEmpateEnLineaDeCorte.Should().BeTrue();
        corteReducido.TieneDecisionCasoLimiteInvalidaPorDisponibilidad.Should().BeTrue();
    }

    // HU 10.1 (RF-10): Si disminuye el presupuesto tras resolver caso límite presupuestario, el recálculo marca la decisión inválida.
    [Fact]
    public void CalcularCorte_CuandoDisminuyePresupuestoTrasResolverCasoLimite_MarcaDecisionInvalida()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var p1 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntaje: 94.00m, fechaConsolidacion: _fechaBase);
        var p2 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntaje: 89.00m, fechaConsolidacion: _fechaBase.AddMinutes(1));
        var p3 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntaje: 80.00m, fechaConsolidacion: _fechaBase.AddMinutes(2));
        var resultados = new[] { p1, p2, p3 };
        var montos = new Dictionary<Guid, decimal>
        {
            [p1.PostulacionId] = 2000.00m,
            [p2.PostulacionId] = 2000.00m,
            [p3.PostulacionId] = 400.00m
        };
        var corteInicial = ServicioCalculoRankingCorte.Calcular(
            convocatoriaId,
            resultados,
            montos,
            ResultadoConsolidadoMother.Disponibilidad(convocatoriaId, cuposAsignados: 5, cuposPrograma: 5, presupuestoBruto: 2500.00m));
        ServicioResolucionCasoLimite.AplicarResolucion(
            corteInicial,
            resultados,
            [p3.PostulacionId],
            JustificacionValida,
            _fechaDecision,
            UuidV7.Nuevo());

        // Act
        var corteReducido = ServicioCalculoRankingCorte.Calcular(
            convocatoriaId,
            resultados,
            montos,
            ResultadoConsolidadoMother.Disponibilidad(convocatoriaId, cuposAsignados: 5, cuposPrograma: 5, presupuestoBruto: 2200.00m));

        // Assert
        corteReducido.TieneEmpateEnLineaDeCorte.Should().BeFalse();
        corteReducido.TieneDecisionCasoLimiteInvalidaPorDisponibilidad.Should().BeTrue();
        corteReducido.Elementos[2].Clasificacion.Should().Be(ClasificacionRanking.ListaDeEspera);
    }

    // HU 10.1 (RF-10): Sin caso límite activo lanza CasoLimiteNoDetectadoException.
    [Fact]
    public void AplicarResolucion_SinCasoLimiteActivo_LanzaCasoLimiteNoDetectado()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var r1 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntaje: 95.00m, fechaConsolidacion: _fechaBase);
        var r2 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntaje: 88.00m, fechaConsolidacion: _fechaBase.AddMinutes(1));
        var resultados = new[] { r1, r2 };
        var montos = resultados.ToDictionary(r => r.PostulacionId, _ => 1000.00m);
        var corteSinCaso = ServicioCalculoRankingCorte.Calcular(
            convocatoriaId,
            resultados,
            montos,
            ResultadoConsolidadoMother.Disponibilidad(convocatoriaId, cuposAsignados: 5, cuposPrograma: 5, presupuestoBruto: 10000.00m));

        // Act
        var accion = () => ServicioResolucionCasoLimite.AplicarResolucion(
            corteSinCaso,
            resultados,
            [r2.PostulacionId],
            JustificacionValida,
            _fechaDecision,
            UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<CasoLimiteNoDetectadoException>();
    }

    // HU 10.1 (RF-10): Selección vacía lanza SeleccionCasoLimiteInvalidaException.
    [Fact]
    public void AplicarResolucion_ConSeleccionVacia_LanzaSeleccionInvalida()
    {
        // Arrange
        var (corte, resultados, _, _, _) = CrearEscenarioEmpatePorCupo();

        // Act
        var accion = () => ServicioResolucionCasoLimite.AplicarResolucion(
            corte,
            resultados,
            [],
            JustificacionValida,
            _fechaDecision,
            UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<SeleccionCasoLimiteInvalidaException>();
    }

    // HU 10.1 (RF-10): Selección con Guid.Empty lanza SeleccionCasoLimiteInvalidaException.
    [Fact]
    public void AplicarResolucion_ConPostulacionVaciaEnSeleccion_LanzaSeleccionInvalida()
    {
        // Arrange
        var (corte, resultados, _, _, _) = CrearEscenarioEmpatePorCupo();

        // Act
        var accion = () => ServicioResolucionCasoLimite.AplicarResolucion(
            corte,
            resultados,
            [Guid.Empty],
            JustificacionValida,
            _fechaDecision,
            UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<SeleccionCasoLimiteInvalidaException>();
    }

    // HU 10.1 (RF-10): Selección con postulaciones duplicadas lanza SeleccionCasoLimiteInvalidaException.
    [Fact]
    public void AplicarResolucion_ConSeleccionDuplicada_LanzaSeleccionInvalida()
    {
        // Arrange
        var (corte, resultados, _, r2, _) = CrearEscenarioEmpatePorCupo();

        // Act
        var accion = () => ServicioResolucionCasoLimite.AplicarResolucion(
            corte,
            resultados,
            [r2.PostulacionId, r2.PostulacionId],
            JustificacionValida,
            _fechaDecision,
            UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<SeleccionCasoLimiteInvalidaException>();
    }

    // HU 10.1 (RF-10): Selección de una postulación ajena al grupo afectado lanza SeleccionCasoLimiteInvalidaException.
    [Fact]
    public void AplicarResolucion_ConPostulacionAjenaAlGrupo_LanzaSeleccionInvalida()
    {
        // Arrange
        var (corte, resultados, r1, _, _) = CrearEscenarioEmpatePorCupo();

        // Act
        var accion = () => ServicioResolucionCasoLimite.AplicarResolucion(
            corte,
            resultados,
            [r1.PostulacionId],
            JustificacionValida,
            _fechaDecision,
            UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<SeleccionCasoLimiteInvalidaException>();
    }

    // HU 10.1 (RF-10): Selección que excede los cupos disponibles lanza SeleccionCasoLimiteExcedeDisponibilidadException.
    [Fact]
    public void AplicarResolucion_CuandoExcedeCuposDisponibles_LanzaExcedeDisponibilidad()
    {
        // Arrange
        var (corte, resultados, _, r2, r3) = CrearEscenarioEmpatePorCupo();

        // Act
        var accion = () => ServicioResolucionCasoLimite.AplicarResolucion(
            corte,
            resultados,
            [r2.PostulacionId, r3.PostulacionId],
            JustificacionValida,
            _fechaDecision,
            UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<SeleccionCasoLimiteExcedeDisponibilidadException>();
    }

    // HU 10.1 (RF-10): Selección que excede el presupuesto disponible lanza SeleccionCasoLimiteExcedeDisponibilidadException.
    [Fact]
    public void AplicarResolucion_CuandoExcedePresupuestoDisponible_LanzaExcedeDisponibilidad()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var r1 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntaje: 90.00m, fechaConsolidacion: _fechaBase);
        var r2 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntaje: 90.00m, fechaConsolidacion: _fechaBase.AddMinutes(1));
        var resultados = new[] { r1, r2 };
        var montos = new Dictionary<Guid, decimal>
        {
            [r1.PostulacionId] = 2000.00m,
            [r2.PostulacionId] = 2000.00m
        };
        var corte = ServicioCalculoRankingCorte.Calcular(
            convocatoriaId,
            resultados,
            montos,
            ResultadoConsolidadoMother.Disponibilidad(convocatoriaId, cuposAsignados: 5, cuposPrograma: 5, presupuestoBruto: 3000.00m));

        // Act
        var accion = () => ServicioResolucionCasoLimite.AplicarResolucion(
            corte,
            resultados,
            [r1.PostulacionId, r2.PostulacionId],
            JustificacionValida,
            _fechaDecision,
            UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<SeleccionCasoLimiteExcedeDisponibilidadException>();
    }

    // HU 10.1 (RF-10): Un resultado afectado ya en estado CONFIRMADO lanza RankingYaConfirmadoException.
    [Fact]
    public void AplicarResolucion_CuandoResultadoAfectadoEstaConfirmado_LanzaRankingYaConfirmado()
    {
        // Arrange
        var (corte, resultados, _, r2, _) = CrearEscenarioEmpatePorCupo();
        r2.ConfirmarRanking(
            posicionRanking: 2,
            montoEstimadoBeca: 1000.00m,
            clasificacion: ClasificacionRanking.DentroDeCupo,
            fechaConfirmacion: _fechaDecision,
            usuarioConfirmadorId: UuidV7.Nuevo());

        // Act
        var accion = () => ServicioResolucionCasoLimite.AplicarResolucion(
            corte,
            resultados,
            [r2.PostulacionId],
            JustificacionValida,
            _fechaDecision,
            UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<RankingYaConfirmadoException>();
    }

    // HU 10.1 (RF-10 / RN-AUD-01): Re-resolver sobre resultados con decisión previa lanza CasoLimiteYaResueltoException.
    [Fact]
    public void AplicarResolucion_CuandoGrupoYaTieneDecision_LanzaCasoLimiteYaResuelto()
    {
        // Arrange
        var (corte, resultados, _, r2, r3) = CrearEscenarioEmpatePorCupo();
        ServicioResolucionCasoLimite.AplicarResolucion(
            corte,
            resultados,
            [r2.PostulacionId],
            JustificacionValida,
            _fechaDecision,
            UuidV7.Nuevo());

        // Act
        var accion = () => ServicioResolucionCasoLimite.AplicarResolucion(
            corte,
            resultados,
            [r3.PostulacionId],
            "Intento de sobrescribir decisión inalterable.",
            _fechaDecision.AddHours(1),
            UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<CasoLimiteYaResueltoException>();
    }

    // HU 10.1 (RF-10): Colección de resultados con elemento nulo lanza CasoLimiteInvalidoException.
    [Fact]
    public void AplicarResolucion_ConElementoNuloEnResultados_LanzaCasoLimiteInvalido()
    {
        // Arrange
        var (corte, resultados, _, r2, _) = CrearEscenarioEmpatePorCupo();
        var resultadosConNulo = new ResultadoConsolidadoRanking[] { resultados[0], null!, resultados[2] };

        // Act
        var accion = () => ServicioResolucionCasoLimite.AplicarResolucion(
            corte,
            resultadosConNulo,
            [r2.PostulacionId],
            JustificacionValida,
            _fechaDecision,
            UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<CasoLimiteInvalidoException>();
    }

    // HU 10.1 (RF-10): Colección de resultados incompleta (falta una postulación del grupo afectado) lanza CasoLimiteInvalidoException.
    [Fact]
    public void AplicarResolucion_CuandoFaltaPostulacionDelGrupoEnResultados_LanzaCasoLimiteInvalido()
    {
        // Arrange
        var (corte, _, r1, r2, _) = CrearEscenarioEmpatePorCupo();

        // Act
        var accion = () => ServicioResolucionCasoLimite.AplicarResolucion(
            corte,
            [r1, r2],
            [r2.PostulacionId],
            JustificacionValida,
            _fechaDecision,
            UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<CasoLimiteInvalidoException>();
    }

    // HU 10.1 (RF-10): Justificación nula, vacía, espacios o menor al mínimo lanza JustificacionCasoLimiteInvalidaException sin mutar resultados.
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("corta")]
    public void AplicarResolucion_ConJustificacionInvalida_LanzaJustificacionInvalidaYSinMutar(string? justificacion)
    {
        // Arrange
        var (corte, resultados, _, r2, r3) = CrearEscenarioEmpatePorCupo();

        // Act
        var accion = () => ServicioResolucionCasoLimite.AplicarResolucion(
            corte,
            resultados,
            [r2.PostulacionId],
            justificacion!,
            _fechaDecision,
            UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<JustificacionCasoLimiteInvalidaException>();
        r2.TieneDecisionCasoLimite.Should().BeFalse();
        r3.TieneDecisionCasoLimite.Should().BeFalse();
    }

    // HU 10.1 (RF-10): Fecha de decisión default lanza ArgumentException.
    [Fact]
    public void AplicarResolucion_ConFechaDecisionDefault_LanzaArgumentException()
    {
        // Arrange
        var (corte, resultados, _, r2, _) = CrearEscenarioEmpatePorCupo();

        // Act
        var accion = () => ServicioResolucionCasoLimite.AplicarResolucion(
            corte,
            resultados,
            [r2.PostulacionId],
            JustificacionValida,
            default,
            UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<ArgumentException>();
    }

    // HU 10.1 (RF-10): Usuario decisor vacío lanza ArgumentException.
    [Fact]
    public void AplicarResolucion_ConUsuarioDecisorVacio_LanzaArgumentException()
    {
        // Arrange
        var (corte, resultados, _, r2, _) = CrearEscenarioEmpatePorCupo();

        // Act
        var accion = () => ServicioResolucionCasoLimite.AplicarResolucion(
            corte,
            resultados,
            [r2.PostulacionId],
            JustificacionValida,
            _fechaDecision,
            Guid.Empty);

        // Assert
        accion.Should().Throw<ArgumentException>();
    }

    private static (
        CorteRankingConvocatoria Corte,
        ResultadoConsolidadoRanking[] Resultados,
        ResultadoConsolidadoRanking Primero,
        ResultadoConsolidadoRanking EmpatadoA,
        ResultadoConsolidadoRanking EmpatadoB)
        CrearEscenarioEmpatePorCupo()
    {
        var convocatoriaId = UuidV7.Nuevo();
        var r1 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntaje: 95.00m, fechaConsolidacion: _fechaBase);
        var r2 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntaje: 88.00m, fechaConsolidacion: _fechaBase.AddMinutes(1));
        var r3 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntaje: 88.00m, fechaConsolidacion: _fechaBase.AddMinutes(2));
        var resultados = new[] { r1, r2, r3 };
        var montos = resultados.ToDictionary(r => r.PostulacionId, _ => 1000.00m);
        var corte = ServicioCalculoRankingCorte.Calcular(
            convocatoriaId,
            resultados,
            montos,
            ResultadoConsolidadoMother.Disponibilidad(
                convocatoriaId: convocatoriaId,
                cuposAsignados: 2,
                cuposPrograma: 2,
                presupuestoBruto: 10000.00m));

        return (corte, resultados, r1, r2, r3);
    }
}
