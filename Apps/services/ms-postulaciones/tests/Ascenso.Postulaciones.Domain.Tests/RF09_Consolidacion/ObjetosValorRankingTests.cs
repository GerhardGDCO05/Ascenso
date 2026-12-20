using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Consolidacion.ObjetosValor;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Tests.ObjectMothers;
using FluentAssertions;

namespace Ascenso.Postulaciones.Domain.Tests.RF09_Consolidacion;

// RF-09 (HU 9.2): Value Objects de ranking — DisponibilidadProgramaRanking, ElementoRankingEvaluado y CorteRankingConvocatoria.
public sealed class ObjetosValorRankingTests
{
    private static readonly DateTimeOffset _fechaCaracas =
        new(2026, 11, 26, 10, 0, 0, TimeSpan.FromHours(-4));

    // HU 9.2 (RF-09): DisponibilidadProgramaRanking calcula cupos efectivos, descuenta renovaciones y normaliza moneda.
    [Fact]
    public void CrearDisponibilidad_ConValoresValidos_CalculaEfectivosYNormalizaMoneda()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var programaBecaId = UuidV7.Nuevo();

        // Act
        var disponibilidad = new DisponibilidadProgramaRanking(
            convocatoriaId,
            programaBecaId,
            cuposAsignadosConvocatoria: 5,
            cuposDisponiblesPrograma: 3,
            presupuestoDisponibleBruto: 10000.50m,
            presupuestoComprometidoRenovaciones: 2500.25m,
            moneda: "  usd  ");

        var equivalente = new DisponibilidadProgramaRanking(
            convocatoriaId,
            programaBecaId,
            5,
            3,
            10000.50m,
            2500.25m,
            "USD");

        // Assert
        disponibilidad.Should().BeAssignableTo<ValueObject>();
        disponibilidad.ConvocatoriaId.Should().Be(convocatoriaId);
        disponibilidad.ProgramaBecaId.Should().Be(programaBecaId);
        disponibilidad.CuposAsignadosConvocatoria.Should().Be(5);
        disponibilidad.CuposDisponiblesPrograma.Should().Be(3);
        disponibilidad.CuposDisponiblesEfectivos.Should().Be(3);
        disponibilidad.PresupuestoDisponibleBruto.Should().Be(10000.50m);
        disponibilidad.PresupuestoComprometidoRenovaciones.Should().Be(2500.25m);
        disponibilidad.PresupuestoDisponibleEfectivo.Should().Be(7500.25m);
        disponibilidad.Moneda.Should().Be("USD");
        disponibilidad.Should().Be(equivalente);
    }

    // HU 9.2 (RF-09): Cuando renovaciones superan el presupuesto bruto, el presupuesto efectivo aplica piso 0.00.
    [Fact]
    public void CrearDisponibilidad_CuandoRenovacionesSuperanBruto_AplicaPisoCero()
    {
        // Arrange & Act
        var disponibilidad = ResultadoConsolidadoMother.Disponibilidad(
            cuposAsignados: 2,
            cuposPrograma: 10,
            presupuestoBruto: 1500.00m,
            comprometidoRenovaciones: 2200.00m,
            moneda: "bob");

        // Assert
        disponibilidad.CuposDisponiblesEfectivos.Should().Be(2);
        disponibilidad.PresupuestoDisponibleEfectivo.Should().Be(0.00m);
        disponibilidad.Moneda.Should().Be("BOB");
    }

    // HU 9.2 (RF-09): Se permite disponibilidad cero en cupos y presupuesto.
    [Fact]
    public void CrearDisponibilidad_ConCeroCuposYPresupuesto_AceptaDisponibilidadCero()
    {
        // Arrange & Act
        var disponibilidad = ResultadoConsolidadoMother.Disponibilidad(
            cuposAsignados: 0,
            cuposPrograma: 0,
            presupuestoBruto: 0.00m,
            comprometidoRenovaciones: 0.00m);

        // Assert
        disponibilidad.CuposDisponiblesEfectivos.Should().Be(0);
        disponibilidad.PresupuestoDisponibleEfectivo.Should().Be(0.00m);
    }

    // HU 9.2 (RF-09): DisponibilidadProgramaRanking rechaza valores negativos, más de 2 decimales o moneda inválida.
    [Theory]
    [InlineData(-1, 2, 1000, 0, "USD")]
    [InlineData(2, -1, 1000, 0, "USD")]
    [InlineData(2, 2, -0.01, 0, "USD")]
    [InlineData(2, 2, 1000, -0.01, "USD")]
    [InlineData(2, 2, 1000.123, 0, "USD")]
    [InlineData(2, 2, 1000, 10.999, "USD")]
    [InlineData(2, 2, 1000, 0, "")]
    [InlineData(2, 2, 1000, 0, "   ")]
    [InlineData(2, 2, 1000, 0, "MONEDALARGA")]
    public void CrearDisponibilidad_ConValoresInvalidos_LanzaRankingInvalido(
        int cuposAsignados,
        int cuposPrograma,
        decimal presupuestoBruto,
        decimal comprometidoRenovaciones,
        string moneda)
    {
        // Arrange & Act
        var accion = () => new DisponibilidadProgramaRanking(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            cuposAsignados,
            cuposPrograma,
            presupuestoBruto,
            comprometidoRenovaciones,
            moneda);

        // Assert
        accion.Should().Throw<RankingInvalidoException>()
            .Which.Should().Match<RankingInvalidoException>(ex =>
                ex.Codigo == RankingInvalidoException.CodigoError && ex.EstadoHttp == 422);
    }

    // HU 9.2 (RF-09): DisponibilidadProgramaRanking rechaza convocatoriaId o programaBecaId vacíos.
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void CrearDisponibilidad_ConIdentificadoresVacios_LanzaRankingInvalido(
        bool convocatoriaVacia,
        bool programaVacio)
    {
        // Arrange
        var convocatoriaId = convocatoriaVacia ? Guid.Empty : UuidV7.Nuevo();
        var programaId = programaVacio ? Guid.Empty : UuidV7.Nuevo();

        // Act
        var accion = () => new DisponibilidadProgramaRanking(
            convocatoriaId, programaId, 2, 2, 1000.00m, 0.00m, "USD");

        // Assert
        accion.Should().Throw<RankingInvalidoException>();
    }

    // HU 9.2 (RF-09): ElementoRankingEvaluado normaliza FechaConsolidacion a UTC e implementa igualdad por valor.
    [Fact]
    public void CrearElementoRanking_ConDatosValidosYOffsetRegional_NormalizaFechaUtc()
    {
        // Arrange
        var resultadoId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();

        // Act
        var elemento = new ElementoRankingEvaluado(
            resultadoId,
            postulacionId,
            posicionRanking: 1,
            puntajeConsolidado: 92.50m,
            montoEstimadoBeca: 1500.00m,
            clasificacion: ClasificacionRanking.DentroDeCupo,
            empatadoEnLineaDeCorte: false,
            alertaDiscrepancia: true,
            discrepanciaRevisada: false,
            afectaAdvertenciaDiscrepanciaEnCorte: true,
            excepcionEvaluadorUnico: false,
            fechaConsolidacion: _fechaCaracas);

        // Assert
        elemento.Should().BeAssignableTo<ValueObject>();
        elemento.ResultadoConsolidadoId.Should().Be(resultadoId);
        elemento.PostulacionId.Should().Be(postulacionId);
        elemento.PosicionRanking.Should().Be(1);
        elemento.PuntajeConsolidado.Should().Be(92.50m);
        elemento.MontoEstimadoBeca.Should().Be(1500.00m);
        elemento.Clasificacion.Should().Be(ClasificacionRanking.DentroDeCupo);
        elemento.EmpatadoEnLineaDeCorte.Should().BeFalse();
        elemento.AlertaDiscrepancia.Should().BeTrue();
        elemento.DiscrepanciaRevisada.Should().BeFalse();
        elemento.AfectaAdvertenciaDiscrepanciaEnCorte.Should().BeTrue();
        elemento.ExcepcionEvaluadorUnico.Should().BeFalse();
        elemento.FechaConsolidacion.Should().Be(new DateTimeOffset(2026, 11, 26, 14, 0, 0, TimeSpan.Zero));
        elemento.FechaConsolidacion.Offset.Should().Be(TimeSpan.Zero);
    }

    // HU 9.2 (RF-09): ElementoRankingEvaluado rechaza identificadores vacíos o fecha por defecto.
    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    public void CrearElementoRanking_ConIdentificadoresOFechaVacios_LanzaRankingInvalido(
        bool resultadoVacio,
        bool postulacionVacia,
        bool fechaDefault)
    {
        // Arrange & Act
        var accion = () => new ElementoRankingEvaluado(
            resultadoVacio ? Guid.Empty : UuidV7.Nuevo(),
            postulacionVacia ? Guid.Empty : UuidV7.Nuevo(),
            posicionRanking: 1,
            puntajeConsolidado: 90.00m,
            montoEstimadoBeca: 1000.00m,
            clasificacion: ClasificacionRanking.DentroDeCupo,
            empatadoEnLineaDeCorte: false,
            alertaDiscrepancia: false,
            discrepanciaRevisada: false,
            afectaAdvertenciaDiscrepanciaEnCorte: false,
            excepcionEvaluadorUnico: false,
            fechaConsolidacion: fechaDefault ? default : _fechaCaracas);

        // Assert
        accion.Should().Throw<RankingInvalidoException>();
    }

    // HU 9.2 (RF-09): ElementoRankingEvaluado rechaza posición, puntaje, monto, clasificación o banderas de discrepancia incoherentes.
    [Theory]
    [InlineData(0, 90.00, 1000.00, ClasificacionRanking.DentroDeCupo, false, false, false)]
    [InlineData(1, -0.01, 1000.00, ClasificacionRanking.DentroDeCupo, false, false, false)]
    [InlineData(1, 100.01, 1000.00, ClasificacionRanking.DentroDeCupo, false, false, false)]
    [InlineData(1, 90.123, 1000.00, ClasificacionRanking.DentroDeCupo, false, false, false)]
    [InlineData(1, 90.00, 0.00, ClasificacionRanking.DentroDeCupo, false, false, false)]
    [InlineData(1, 90.00, 1000.123, ClasificacionRanking.DentroDeCupo, false, false, false)]
    [InlineData(1, 90.00, 1000.00, (ClasificacionRanking)99, false, false, false)]
    [InlineData(1, 90.00, 1000.00, ClasificacionRanking.DentroDeCupo, false, true, false)]
    [InlineData(1, 90.00, 1000.00, ClasificacionRanking.DentroDeCupo, true, true, true)]
    [InlineData(1, 90.00, 1000.00, ClasificacionRanking.DentroDeCupo, false, false, true)]
    public void CrearElementoRanking_ConInvariantesInvalidas_LanzaRankingInvalido(
        int posicion,
        decimal puntaje,
        decimal monto,
        ClasificacionRanking clasificacion,
        bool alerta,
        bool revisada,
        bool afectaAdvertencia)
    {
        // Arrange & Act
        var accion = () => new ElementoRankingEvaluado(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            posicion,
            puntaje,
            monto,
            clasificacion,
            empatadoEnLineaDeCorte: false,
            alertaDiscrepancia: alerta,
            discrepanciaRevisada: revisada,
            afectaAdvertenciaDiscrepanciaEnCorte: afectaAdvertencia,
            excepcionEvaluadorUnico: false,
            fechaConsolidacion: _fechaCaracas);

        // Assert
        accion.Should().Throw<RankingInvalidoException>();
    }

    // HU 9.2 (RF-09): CorteRankingConvocatoria calcula totales, montos, empatados, advertencias e igualdad por valor.
    [Fact]
    public void CrearCorteRanking_ConElementosValidos_CalculaTotalesEIgualdadPorValor()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var disponibilidad = ResultadoConsolidadoMother.Disponibilidad(
            convocatoriaId: convocatoriaId,
            cuposAsignados: 2,
            cuposPrograma: 2,
            presupuestoBruto: 5000.00m,
            comprometidoRenovaciones: 1000.00m);

        var elem1 = ResultadoConsolidadoMother.ElementoRanking(
            posicionRanking: 1,
            puntajeConsolidado: 90.00m,
            montoEstimadoBeca: 1500.00m,
            clasificacion: ClasificacionRanking.DentroDeCupo,
            empatadoEnLineaDeCorte: true,
            alertaDiscrepancia: true,
            afectaAdvertenciaDiscrepanciaEnCorte: true,
            fechaConsolidacion: _fechaCaracas);

        var elem2 = ResultadoConsolidadoMother.ElementoRanking(
            posicionRanking: 2,
            puntajeConsolidado: 90.00m,
            montoEstimadoBeca: 1200.00m,
            clasificacion: ClasificacionRanking.ListaDeEspera,
            empatadoEnLineaDeCorte: true,
            fechaConsolidacion: _fechaCaracas.AddMinutes(5));

        // Act
        var corte = new CorteRankingConvocatoria(convocatoriaId, disponibilidad, [elem1, elem2]);
        var corteEquivalente = new CorteRankingConvocatoria(convocatoriaId, disponibilidad, [elem1, elem2]);

        // Assert
        corte.Should().BeAssignableTo<ValueObject>();
        corte.ConvocatoriaId.Should().Be(convocatoriaId);
        corte.Disponibilidad.Should().Be(disponibilidad);
        corte.TotalPostulantes.Should().Be(2);
        corte.TotalDentroDeCupo.Should().Be(1);
        corte.TotalListaDeEspera.Should().Be(1);
        corte.MontoTotalDentroDeCupo.Should().Be(1500.00m);
        corte.TieneEmpateEnLineaDeCorte.Should().BeTrue();
        corte.PuntajeEmpateEnLineaDeCorte.Should().Be(90.00m);
        corte.PostulacionesEmpatadasEnCorte.Should().Equal(elem1.PostulacionId, elem2.PostulacionId);
        corte.TieneAdvertenciaDiscrepanciasEnCorte.Should().BeTrue();
        corte.CantidadDiscrepanciasSinRevisarEnCorte.Should().Be(1);
        corte.PostulacionesConDiscrepanciaSinRevisarEnCorte.Should().Equal(elem1.PostulacionId);
        corte.Elementos.Should().Equal(elem1, elem2);
        corte.Equals(corte).Should().BeTrue();
        corte.Equals(null).Should().BeFalse();
        corte.Should().Be(corteEquivalente);
        corte.GetHashCode().Should().Be(corteEquivalente.GetHashCode());
    }

    // HU 9.2 (RF-09): CorteRankingConvocatoria rechaza disponibilidad o elementos nulos con ArgumentNullException.
    [Fact]
    public void CrearCorteRanking_ConDisponibilidadNula_LanzaArgumentNullException()
    {
        // Arrange & Act
        var accion = () => new CorteRankingConvocatoria(UuidV7.Nuevo(), null!, []);

        // Assert
        accion.Should().Throw<ArgumentNullException>();
    }

    // HU 9.2 (RF-09): CorteRankingConvocatoria rechaza colección de elementos nula con ArgumentNullException.
    [Fact]
    public void CrearCorteRanking_ConElementosNulos_LanzaArgumentNullException()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var disponibilidad = ResultadoConsolidadoMother.Disponibilidad(convocatoriaId: convocatoriaId);

        // Act
        var accion = () => new CorteRankingConvocatoria(convocatoriaId, disponibilidad, null!);

        // Assert
        accion.Should().Throw<ArgumentNullException>();
    }

    // HU 9.2 (RF-09): CorteRankingConvocatoria rechaza convocatoria vacía o discordante con la disponibilidad.
    [Fact]
    public void CrearCorteRanking_ConConvocatoriaVaciaODiscordante_LanzaRankingInvalido()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var disponibilidad = ResultadoConsolidadoMother.Disponibilidad(convocatoriaId: convocatoriaId);
        var disponibilidadOtra = ResultadoConsolidadoMother.Disponibilidad(convocatoriaId: UuidV7.Nuevo());

        // Act
        var accionVacia = () => new CorteRankingConvocatoria(Guid.Empty, disponibilidad, []);
        var accionDiscordante = () => new CorteRankingConvocatoria(convocatoriaId, disponibilidadOtra, []);

        // Assert
        accionVacia.Should().Throw<RankingInvalidoException>();
        accionDiscordante.Should().Throw<RankingInvalidoException>();
    }

    // HU 9.2 (RF-09): CorteRankingConvocatoria rechaza elemento nulo, posiciones no secuenciales, postulación duplicada o empatados con puntaje distinto.
    [Fact]
    public void CrearCorteRanking_ConPosicionesNoSecuenciales_LanzaRankingInvalido()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var disponibilidad = ResultadoConsolidadoMother.Disponibilidad(convocatoriaId: convocatoriaId);
        var elemPosicionIncorrecta = ResultadoConsolidadoMother.ElementoRanking(posicionRanking: 2);

        // Act
        var accion = () => new CorteRankingConvocatoria(convocatoriaId, disponibilidad, [elemPosicionIncorrecta]);

        // Assert
        accion.Should().Throw<RankingInvalidoException>();
    }

    // HU 9.2 (RF-09): CorteRankingConvocatoria rechaza elementos nulos dentro de la lista.
    [Fact]
    public void CrearCorteRanking_ConElementoNuloEnLista_LanzaRankingInvalido()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var disponibilidad = ResultadoConsolidadoMother.Disponibilidad(convocatoriaId: convocatoriaId);

        // Act
        var accion = () => new CorteRankingConvocatoria(convocatoriaId, disponibilidad, [null!]);

        // Assert
        accion.Should().Throw<RankingInvalidoException>();
    }

    // HU 9.2 (RF-09): CorteRankingConvocatoria rechaza postulaciones duplicadas en el mismo corte.
    [Fact]
    public void CrearCorteRanking_ConPostulacionDuplicada_LanzaRankingInvalido()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var disponibilidad = ResultadoConsolidadoMother.Disponibilidad(convocatoriaId: convocatoriaId);
        var elem1 = ResultadoConsolidadoMother.ElementoRanking(postulacionId: postulacionId, posicionRanking: 1);
        var elem2 = ResultadoConsolidadoMother.ElementoRanking(postulacionId: postulacionId, posicionRanking: 2);

        // Act
        var accion = () => new CorteRankingConvocatoria(convocatoriaId, disponibilidad, [elem1, elem2]);

        // Assert
        accion.Should().Throw<RankingInvalidoException>();
    }

    // HU 9.2 (RF-09): CorteRankingConvocatoria rechaza elementos empatados en línea de corte con puntajes distintos.
    [Fact]
    public void CrearCorteRanking_ConEmpatadosDePuntajeDistinto_LanzaRankingInvalido()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var disponibilidad = ResultadoConsolidadoMother.Disponibilidad(convocatoriaId: convocatoriaId);
        var elem1 = ResultadoConsolidadoMother.ElementoRanking(
            posicionRanking: 1,
            puntajeConsolidado: 90.00m,
            empatadoEnLineaDeCorte: true);
        var elem2 = ResultadoConsolidadoMother.ElementoRanking(
            posicionRanking: 2,
            puntajeConsolidado: 88.00m,
            empatadoEnLineaDeCorte: true);

        // Act
        var accion = () => new CorteRankingConvocatoria(convocatoriaId, disponibilidad, [elem1, elem2]);

        // Assert
        accion.Should().Throw<RankingInvalidoException>();
    }
}
