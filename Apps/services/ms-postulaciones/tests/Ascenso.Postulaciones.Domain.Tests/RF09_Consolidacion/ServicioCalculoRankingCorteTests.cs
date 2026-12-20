using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Consolidacion.Servicios;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Tests.ObjectMothers;
using FluentAssertions;

namespace Ascenso.Postulaciones.Domain.Tests.RF09_Consolidacion;

// RF-09 (HU 9.2): Servicio de dominio ServicioCalculoRankingCorte — ordenamiento determinista, corte por cupo/presupuesto, empates y advertencias de discrepancia.
public sealed class ServicioCalculoRankingCorteTests
{
    private static readonly DateTimeOffset _fechaBase =
        new(2026, 11, 26, 10, 0, 0, TimeSpan.Zero);

    // HU 9.2 (RF-09): Ordena descendentemente por puntaje y corta por el mínimo efectivo entre cupos de convocatoria y programa.
    [Fact]
    public void Calcular_ConCupoEfectivoRestrictivo_OrdenaDescendenteYCortaPorCupo()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var r1 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntaje: 82.00m, fechaConsolidacion: _fechaBase.AddMinutes(10));
        var r2 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntaje: 95.00m, fechaConsolidacion: _fechaBase.AddMinutes(30));
        var r3 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntaje: 75.00m, fechaConsolidacion: _fechaBase.AddMinutes(5));
        var r4 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntaje: 88.50m, fechaConsolidacion: _fechaBase.AddMinutes(20));

        var disponibilidad = ResultadoConsolidadoMother.Disponibilidad(
            convocatoriaId: convocatoriaId,
            cuposAsignados: 3,
            cuposPrograma: 2,
            presupuestoBruto: 10000.00m,
            comprometidoRenovaciones: 2000.00m);

        var montos = new Dictionary<Guid, decimal>
        {
            [r1.PostulacionId] = 1000.00m,
            [r2.PostulacionId] = 1000.00m,
            [r3.PostulacionId] = 1000.00m,
            [r4.PostulacionId] = 1000.00m
        };

        // Act
        var corte = ServicioCalculoRankingCorte.Calcular(convocatoriaId, [r1, r2, r3, r4], montos, disponibilidad);

        // Assert
        corte.TotalPostulantes.Should().Be(4);
        corte.TotalDentroDeCupo.Should().Be(2);
        corte.TotalListaDeEspera.Should().Be(2);
        corte.MontoTotalDentroDeCupo.Should().Be(2000.00m);
        corte.TieneEmpateEnLineaDeCorte.Should().BeFalse();
        corte.PuntajeEmpateEnLineaDeCorte.Should().BeNull();
        corte.PostulacionesEmpatadasEnCorte.Should().BeEmpty();

        corte.Elementos.Select(e => (e.PosicionRanking, e.PostulacionId, e.Clasificacion)).Should().Equal(
            (1, r2.PostulacionId, ClasificacionRanking.DentroDeCupo),
            (2, r4.PostulacionId, ClasificacionRanking.DentroDeCupo),
            (3, r1.PostulacionId, ClasificacionRanking.ListaDeEspera),
            (4, r3.PostulacionId, ClasificacionRanking.ListaDeEspera));
    }

    // HU 9.2 (RF-09): Con puntajes iguales dentro de cupo desempata técnicamente por FechaConsolidacion ascendente y luego por Id.
    [Fact]
    public void Calcular_ConPuntajesIgualesDentroDeCupo_DesempataPorFechaConsolidacionYId()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var rTardio = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntaje: 92.00m, fechaConsolidacion: _fechaBase.AddMinutes(20));
        var rTempranoA = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntaje: 92.00m, fechaConsolidacion: _fechaBase.AddMinutes(10));
        var rTempranoB = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntaje: 92.00m, fechaConsolidacion: _fechaBase.AddMinutes(10));

        var disponibilidad = ResultadoConsolidadoMother.Disponibilidad(
            convocatoriaId: convocatoriaId,
            cuposAsignados: 5,
            cuposPrograma: 5,
            presupuestoBruto: 10000.00m);

        var montos = new Dictionary<Guid, decimal>
        {
            [rTardio.PostulacionId] = 1000.00m,
            [rTempranoA.PostulacionId] = 1000.00m,
            [rTempranoB.PostulacionId] = 1000.00m
        };

        var ordenMismaFecha = new[] { rTempranoA, rTempranoB }
            .OrderBy(r => r.Id)
            .Select(r => r.PostulacionId)
            .ToArray();

        // Act
        var corte = ServicioCalculoRankingCorte.Calcular(
            convocatoriaId,
            [rTardio, rTempranoB, rTempranoA],
            montos,
            disponibilidad);

        // Assert
        corte.TieneEmpateEnLineaDeCorte.Should().BeFalse();
        corte.TotalDentroDeCupo.Should().Be(3);
        corte.Elementos.Select(e => e.PostulacionId).Should().Equal(
            ordenMismaFecha[0],
            ordenMismaFecha[1],
            rTardio.PostulacionId);
    }

    // HU 9.2 (RF-09 / RN-POS-06): Corta estrictamente por presupuesto efectivo (descontando renovaciones) sin saltar orden de mérito.
    [Fact]
    public void Calcular_ConMontosHeterogeneosYRenovaciones_CortaSinSaltarOrdenDeMerito()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var r1 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntaje: 94.00m, fechaConsolidacion: _fechaBase);
        var r2 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntaje: 89.00m, fechaConsolidacion: _fechaBase.AddMinutes(1));
        var r3 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntaje: 80.00m, fechaConsolidacion: _fechaBase.AddMinutes(2));

        // Bruto 5500 - Renovaciones 3000 = 2500 efectivo. r1 ($2000) cabe -> quedan $500. r2 ($2000) no cabe -> r3 ($400) tampoco salta.
        var disponibilidad = ResultadoConsolidadoMother.Disponibilidad(
            convocatoriaId: convocatoriaId,
            cuposAsignados: 5,
            cuposPrograma: 5,
            presupuestoBruto: 5500.00m,
            comprometidoRenovaciones: 3000.00m);

        var montos = new Dictionary<Guid, decimal>
        {
            [r1.PostulacionId] = 2000.00m,
            [r2.PostulacionId] = 2000.00m,
            [r3.PostulacionId] = 400.00m
        };

        // Act
        var corte = ServicioCalculoRankingCorte.Calcular(convocatoriaId, [r1, r2, r3], montos, disponibilidad);

        // Assert
        corte.TotalDentroDeCupo.Should().Be(1);
        corte.TotalListaDeEspera.Should().Be(2);
        corte.MontoTotalDentroDeCupo.Should().Be(2000.00m);
        corte.TieneEmpateEnLineaDeCorte.Should().BeFalse();
        corte.Elementos.Select(e => e.Clasificacion).Should().Equal(
            ClasificacionRanking.DentroDeCupo,
            ClasificacionRanking.ListaDeEspera,
            ClasificacionRanking.ListaDeEspera);
    }

    // HU 9.2 (RF-09): Con disponibilidad efectiva cero, todos quedan en LISTA_DE_ESPERA sin activar empate en corte.
    [Theory]
    [InlineData(0, 5, 10000.00, 0.00)]
    [InlineData(5, 0, 10000.00, 0.00)]
    [InlineData(5, 5, 0.00, 0.00)]
    [InlineData(5, 5, 1000.00, 1500.00)]
    public void Calcular_ConDisponibilidadEfectivaCero_ClasificaTodosEnListaDeEsperaSinEmpate(
        int cuposAsignados,
        int cuposPrograma,
        decimal presupuestoBruto,
        decimal comprometidoRenovaciones)
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var r1 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntaje: 95.00m, fechaConsolidacion: _fechaBase);
        var r2 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntaje: 95.00m, fechaConsolidacion: _fechaBase.AddMinutes(1));
        var disponibilidad = ResultadoConsolidadoMother.Disponibilidad(
            convocatoriaId: convocatoriaId,
            cuposAsignados: cuposAsignados,
            cuposPrograma: cuposPrograma,
            presupuestoBruto: presupuestoBruto,
            comprometidoRenovaciones: comprometidoRenovaciones);
        var montos = new Dictionary<Guid, decimal>
        {
            [r1.PostulacionId] = 1000.00m,
            [r2.PostulacionId] = 1000.00m
        };

        // Act
        var corte = ServicioCalculoRankingCorte.Calcular(convocatoriaId, [r1, r2], montos, disponibilidad);

        // Assert
        corte.TotalDentroDeCupo.Should().Be(0);
        corte.TotalListaDeEspera.Should().Be(2);
        corte.MontoTotalDentroDeCupo.Should().Be(0.00m);
        corte.TieneEmpateEnLineaDeCorte.Should().BeFalse();
        corte.Elementos.Should().OnlyContain(e => e.Clasificacion == ClasificacionRanking.ListaDeEspera);
    }

    // HU 9.2 (RF-09 / RN-POS-07): Empate en la frontera por cupos marca a todos los empatados y fija PuntajeEmpateEnLineaDeCorte.
    [Fact]
    public void Calcular_ConEmpatePorCupoEnFrontera_DetectaEmpateYMarcaTodosLosEmpatados()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var r1 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntaje: 95.00m, fechaConsolidacion: _fechaBase);
        var r2 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntaje: 88.00m, fechaConsolidacion: _fechaBase.AddMinutes(1));
        var r3 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntaje: 88.00m, fechaConsolidacion: _fechaBase.AddMinutes(2));
        var r4 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntaje: 80.00m, fechaConsolidacion: _fechaBase.AddMinutes(3));

        var disponibilidad = ResultadoConsolidadoMother.Disponibilidad(
            convocatoriaId: convocatoriaId,
            cuposAsignados: 2,
            cuposPrograma: 2,
            presupuestoBruto: 10000.00m);
        var montos = new Dictionary<Guid, decimal>
        {
            [r1.PostulacionId] = 1000.00m,
            [r2.PostulacionId] = 1000.00m,
            [r3.PostulacionId] = 1000.00m,
            [r4.PostulacionId] = 1000.00m
        };

        // Act
        var corte = ServicioCalculoRankingCorte.Calcular(convocatoriaId, [r1, r2, r3, r4], montos, disponibilidad);

        // Assert
        corte.TieneEmpateEnLineaDeCorte.Should().BeTrue();
        corte.PuntajeEmpateEnLineaDeCorte.Should().Be(88.00m);
        corte.PostulacionesEmpatadasEnCorte.Should().Equal(r2.PostulacionId, r3.PostulacionId);
        corte.Elementos.Select(e => (e.EmpatadoEnLineaDeCorte, e.Clasificacion)).Should().Equal(
            (false, ClasificacionRanking.DentroDeCupo),
            (true, ClasificacionRanking.DentroDeCupo),
            (true, ClasificacionRanking.ListaDeEspera),
            (false, ClasificacionRanking.ListaDeEspera));
    }

    // HU 9.2 (RF-09 / RN-POS-07): Empate en la frontera por presupuesto cuando caben algunos pero no todos los empatados.
    [Fact]
    public void Calcular_ConEmpatePorPresupuestoEnFrontera_DetectaEmpateYMarcaTodosLosEmpatados()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var r1 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntaje: 90.00m, fechaConsolidacion: _fechaBase);
        var r2 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntaje: 90.00m, fechaConsolidacion: _fechaBase.AddMinutes(1));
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

        // Act
        var corte = ServicioCalculoRankingCorte.Calcular(convocatoriaId, [r1, r2], montos, disponibilidad);

        // Assert
        corte.TieneEmpateEnLineaDeCorte.Should().BeTrue();
        corte.PuntajeEmpateEnLineaDeCorte.Should().Be(90.00m);
        corte.PostulacionesEmpatadasEnCorte.Should().Equal(r1.PostulacionId, r2.PostulacionId);
        corte.Elementos.Should().OnlyContain(e => e.EmpatadoEnLineaDeCorte);
        corte.Elementos.Select(e => e.Clasificacion).Should().Equal(
            ClasificacionRanking.DentroDeCupo,
            ClasificacionRanking.ListaDeEspera);
    }

    // HU 9.2 (RF-09): Grupo empatado cuyos montos individuales exceden el presupuesto restante queda fuera sin bloqueo de empate.
    [Fact]
    public void Calcular_CuandoGrupoEmpatadoQuedaCompletamenteFueraPorPresupuesto_NoMarcaEmpate()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var r1 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntaje: 96.00m, fechaConsolidacion: _fechaBase);
        var r2 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntaje: 85.00m, fechaConsolidacion: _fechaBase.AddMinutes(1));
        var r3 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntaje: 85.00m, fechaConsolidacion: _fechaBase.AddMinutes(2));

        var disponibilidad = ResultadoConsolidadoMother.Disponibilidad(
            convocatoriaId: convocatoriaId,
            cuposAsignados: 5,
            cuposPrograma: 5,
            presupuestoBruto: 2500.00m);
        var montos = new Dictionary<Guid, decimal>
        {
            [r1.PostulacionId] = 2000.00m,
            [r2.PostulacionId] = 1500.00m,
            [r3.PostulacionId] = 1500.00m
        };

        // Act
        var corte = ServicioCalculoRankingCorte.Calcular(convocatoriaId, [r1, r2, r3], montos, disponibilidad);

        // Assert
        corte.TieneEmpateEnLineaDeCorte.Should().BeFalse();
        corte.PuntajeEmpateEnLineaDeCorte.Should().BeNull();
        corte.PostulacionesEmpatadasEnCorte.Should().BeEmpty();
        corte.TotalDentroDeCupo.Should().Be(1);
        corte.TotalListaDeEspera.Should().Be(2);
    }

    // HU 9.2 (RF-09): Advertencia de discrepancias señala no revisadas dentro de cupo y en el primer grupo adyacente, excluyendo revisadas y lejanas.
    [Fact]
    public void Calcular_ConDiscrepanciasEnCorteYLejanas_AdvierteSoloNoRevisadasEnCupoYPrimerGrupoAdyacente()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var r1SinAlerta = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntaje: 95.00m, fechaConsolidacion: _fechaBase);
        var r2DentroSinRevisar = ResultadoConsolidadoMother.ProvisionalConDiscrepancia(convocatoriaId, puntaje: 90.00m, fechaConsolidacion: _fechaBase.AddMinutes(1));
        var r3DentroRevisada = ResultadoConsolidadoMother.ProvisionalConDiscrepanciaRevisada(convocatoriaId, puntaje: 89.00m, fechaConsolidacion: _fechaBase.AddMinutes(2));
        var r4Adyacente1 = ResultadoConsolidadoMother.ProvisionalConDiscrepancia(convocatoriaId, puntaje: 85.00m, fechaConsolidacion: _fechaBase.AddMinutes(3));
        var r5Adyacente2 = ResultadoConsolidadoMother.ProvisionalConDiscrepancia(convocatoriaId, puntaje: 85.00m, fechaConsolidacion: _fechaBase.AddMinutes(4));
        var r6Lejana = ResultadoConsolidadoMother.ProvisionalConDiscrepancia(convocatoriaId, puntaje: 70.00m, fechaConsolidacion: _fechaBase.AddMinutes(5));

        var disponibilidad = ResultadoConsolidadoMother.Disponibilidad(
            convocatoriaId: convocatoriaId,
            cuposAsignados: 3,
            cuposPrograma: 3,
            presupuestoBruto: 10000.00m);

        var todos = new[] { r1SinAlerta, r2DentroSinRevisar, r3DentroRevisada, r4Adyacente1, r5Adyacente2, r6Lejana };
        var montos = todos.ToDictionary(r => r.PostulacionId, _ => 1000.00m);

        // Act
        var corte = ServicioCalculoRankingCorte.Calcular(convocatoriaId, todos, montos, disponibilidad);

        // Assert
        corte.TieneAdvertenciaDiscrepanciasEnCorte.Should().BeTrue();
        corte.CantidadDiscrepanciasSinRevisarEnCorte.Should().Be(3);
        corte.PostulacionesConDiscrepanciaSinRevisarEnCorte.Should().Equal(
            r2DentroSinRevisar.PostulacionId,
            r4Adyacente1.PostulacionId,
            r5Adyacente2.PostulacionId);
        corte.Elementos[2].AfectaAdvertenciaDiscrepanciaEnCorte.Should().BeFalse();
        corte.Elementos[5].AfectaAdvertenciaDiscrepanciaEnCorte.Should().BeFalse();
    }

    // HU 9.2 (RF-09): Empatado en la línea de corte con discrepancia sin revisar activa la advertencia en corte.
    [Fact]
    public void Calcular_ConEmpatadoEnFronteraConDiscrepanciaSinRevisar_IncluyeEnAdvertencia()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var r1 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntaje: 95.00m, fechaConsolidacion: _fechaBase);
        var r2 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntaje: 88.00m, fechaConsolidacion: _fechaBase.AddMinutes(1));
        var r3 = ResultadoConsolidadoMother.ProvisionalConDiscrepancia(convocatoriaId, puntaje: 88.00m, fechaConsolidacion: _fechaBase.AddMinutes(2));

        var disponibilidad = ResultadoConsolidadoMother.Disponibilidad(
            convocatoriaId: convocatoriaId,
            cuposAsignados: 2,
            cuposPrograma: 2,
            presupuestoBruto: 10000.00m);
        var montos = new Dictionary<Guid, decimal>
        {
            [r1.PostulacionId] = 1000.00m,
            [r2.PostulacionId] = 1000.00m,
            [r3.PostulacionId] = 1000.00m
        };

        // Act
        var corte = ServicioCalculoRankingCorte.Calcular(convocatoriaId, [r1, r2, r3], montos, disponibilidad);

        // Assert
        corte.TieneEmpateEnLineaDeCorte.Should().BeTrue();
        corte.TieneAdvertenciaDiscrepanciasEnCorte.Should().BeTrue();
        corte.PostulacionesConDiscrepanciaSinRevisarEnCorte.Should().Equal(r3.PostulacionId);
    }

    // HU 9.2 (RF-09): Sin resultados consolidados retorna un corte vacío sin empates ni advertencias.
    [Fact]
    public void Calcular_SinResultadosConsolidados_RetornaCorteVacio()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var disponibilidad = ResultadoConsolidadoMother.Disponibilidad(convocatoriaId: convocatoriaId);

        // Act
        var corte = ServicioCalculoRankingCorte.Calcular(
            convocatoriaId,
            [],
            new Dictionary<Guid, decimal>(),
            disponibilidad);

        // Assert
        corte.TotalPostulantes.Should().Be(0);
        corte.TotalDentroDeCupo.Should().Be(0);
        corte.TotalListaDeEspera.Should().Be(0);
        corte.MontoTotalDentroDeCupo.Should().Be(0.00m);
        corte.TieneEmpateEnLineaDeCorte.Should().BeFalse();
        corte.TieneAdvertenciaDiscrepanciasEnCorte.Should().BeFalse();
        corte.Elementos.Should().BeEmpty();
    }

    // HU 9.2 (RF-09): Argumentos nulos (resultados, montos o disponibilidad) lanzan ArgumentNullException.
    [Fact]
    public void Calcular_ConArgumentosNulos_LanzaArgumentNullException()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var r1 = ResultadoConsolidadoMother.Provisional(convocatoriaId: convocatoriaId);
        var disponibilidad = ResultadoConsolidadoMother.Disponibilidad(convocatoriaId: convocatoriaId);
        var montos = new Dictionary<Guid, decimal> { [r1.PostulacionId] = 1000.00m };

        // Act & Assert
        var a1 = () => ServicioCalculoRankingCorte.Calcular(convocatoriaId, null!, montos, disponibilidad);
        var a2 = () => ServicioCalculoRankingCorte.Calcular(convocatoriaId, [r1], null!, disponibilidad);
        var a3 = () => ServicioCalculoRankingCorte.Calcular(convocatoriaId, [r1], montos, null!);

        a1.Should().Throw<ArgumentNullException>();
        a2.Should().Throw<ArgumentNullException>();
        a3.Should().Throw<ArgumentNullException>();
    }

    // HU 9.2 (RF-09): Convocatoria vacía, disponibilidad discordante, elemento nulo, convocatoria ajena o duplicado lanzan RankingInvalidoException.
    [Fact]
    public void Calcular_ConConvocatoriaODisponibilidadInvalida_LanzaRankingInvalido()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var r1 = ResultadoConsolidadoMother.Provisional(convocatoriaId: convocatoriaId);
        var disponibilidad = ResultadoConsolidadoMother.Disponibilidad(convocatoriaId: convocatoriaId);
        var disponibilidadOtra = ResultadoConsolidadoMother.Disponibilidad(convocatoriaId: UuidV7.Nuevo());
        var montos = new Dictionary<Guid, decimal> { [r1.PostulacionId] = 1000.00m };

        // Act & Assert
        var a1 = () => ServicioCalculoRankingCorte.Calcular(Guid.Empty, [r1], montos, disponibilidad);
        var a2 = () => ServicioCalculoRankingCorte.Calcular(convocatoriaId, [r1], montos, disponibilidadOtra);
        var a3 = () => ServicioCalculoRankingCorte.Calcular(convocatoriaId, [null!], montos, disponibilidad);

        a1.Should().Throw<RankingInvalidoException>();
        a2.Should().Throw<RankingInvalidoException>();
        a3.Should().Throw<RankingInvalidoException>();
    }

    // HU 9.2 (RF-09): Resultado de otra convocatoria o postulación duplicada lanzan RankingInvalidoException.
    [Fact]
    public void Calcular_ConResultadoDeOtraConvocatoriaODuplicado_LanzaRankingInvalido()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var r1 = ResultadoConsolidadoMother.Provisional(convocatoriaId: convocatoriaId);
        var rDuplicada = ResultadoConsolidadoMother.Provisional(convocatoriaId: convocatoriaId, postulacionId: r1.PostulacionId);
        var rOtraConv = ResultadoConsolidadoMother.Provisional(convocatoriaId: UuidV7.Nuevo());
        var disponibilidad = ResultadoConsolidadoMother.Disponibilidad(convocatoriaId: convocatoriaId);
        var montos = new Dictionary<Guid, decimal>
        {
            [r1.PostulacionId] = 1000.00m,
            [rOtraConv.PostulacionId] = 1000.00m
        };

        // Act & Assert
        var a1 = () => ServicioCalculoRankingCorte.Calcular(convocatoriaId, [rOtraConv], montos, disponibilidad);
        var a2 = () => ServicioCalculoRankingCorte.Calcular(convocatoriaId, [r1, rDuplicada], montos, disponibilidad);

        a1.Should().Throw<RankingInvalidoException>();
        a2.Should().Throw<RankingInvalidoException>();
    }

    // HU 9.2 (RF-09): Monto estimado faltante, no positivo o con más de 2 decimales lanza RankingInvalidoException.
    [Theory]
    [InlineData(false, 0.00)]
    [InlineData(true, 0.00)]
    [InlineData(true, -50.00)]
    [InlineData(true, 1000.123)]
    public void Calcular_ConMontoEstimadoFaltanteOInvalido_LanzaRankingInvalido(bool incluirMonto, decimal monto)
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var r1 = ResultadoConsolidadoMother.Provisional(convocatoriaId: convocatoriaId);
        var disponibilidad = ResultadoConsolidadoMother.Disponibilidad(convocatoriaId: convocatoriaId);
        var montos = incluirMonto
            ? new Dictionary<Guid, decimal> { [r1.PostulacionId] = monto }
            : new Dictionary<Guid, decimal>();

        // Act
        var accion = () => ServicioCalculoRankingCorte.Calcular(convocatoriaId, [r1], montos, disponibilidad);

        // Assert
        accion.Should().Throw<RankingInvalidoException>();
    }
}
