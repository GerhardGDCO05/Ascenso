using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Consolidacion.ObjetosValor;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Tests.ObjectMothers;
using FluentAssertions;

namespace Ascenso.Postulaciones.Domain.Tests.RF10_CasosLimiteYListaEspera;

// RF-10 (HU 10.1): Value Objects de casos límite — CasoLimiteRankingDetectado, ElementoRankingEvaluado y CorteRankingConvocatoria.
public sealed class CasoLimiteRankingDetectadoTests
{
    private static readonly DateTimeOffset _fechaCaracas = new(2026, 11, 26, 12, 0, 0, TimeSpan.FromHours(-4));
    private static readonly DateTimeOffset _fechaUtc = new(2026, 11, 26, 16, 0, 0, TimeSpan.Zero);

    // HU 10.1 (RF-10): CasoLimiteRankingDetectado aplica igualdad estructural por valor y GetHashCode consistente.
    [Fact]
    public void CrearCasoLimiteDetectado_ConDatosDeEmpateValidos_AplicaIgualdadPorValorYHashConsistente()
    {
        // Arrange
        var postulacion1 = UuidV7.Nuevo();
        var postulacion2 = UuidV7.Nuevo();

        // Act
        var casoA = new CasoLimiteRankingDetectado(
            TipoCasoLimite.EmpatePorCupo,
            puntajeAfectado: 88.50m,
            cuposDisponibles: 1,
            presupuestoDisponible: 2500.00m,
            postulacionesAfectadas: [postulacion1, postulacion2]);

        var casoB = new CasoLimiteRankingDetectado(
            TipoCasoLimite.EmpatePorCupo,
            puntajeAfectado: 88.50m,
            cuposDisponibles: 1,
            presupuestoDisponible: 2500.00m,
            postulacionesAfectadas: [postulacion1, postulacion2]);

        var casoDistinto = new CasoLimiteRankingDetectado(
            TipoCasoLimite.EmpatePorPresupuesto,
            puntajeAfectado: 88.50m,
            cuposDisponibles: 2,
            presupuestoDisponible: 2500.00m,
            postulacionesAfectadas: [postulacion1, postulacion2]);

        // Assert
        casoA.Should().BeAssignableTo<ValueObject>();
        casoA.Tipo.Should().Be(TipoCasoLimite.EmpatePorCupo);
        casoA.PuntajeAfectado.Should().Be(88.50m);
        casoA.CuposDisponibles.Should().Be(1);
        casoA.PresupuestoDisponible.Should().Be(2500.00m);
        casoA.PostulacionesAfectadas.Should().Equal(postulacion1, postulacion2);
        casoA.Equals(casoA).Should().BeTrue();
        casoA.Equals(casoB).Should().BeTrue();
        casoA.GetHashCode().Should().Be(casoB.GetHashCode());
        casoA.Equals(casoDistinto).Should().BeFalse();
        casoA.Equals(null).Should().BeFalse();
    }

    // HU 10.1 (RF-10): Un caso límite presupuestario sin empate admite puntaje nulo y una sola postulación elegible.
    [Fact]
    public void CrearCasoLimiteDetectado_CasoLimitePresupuestarioConUnaPostulacion_CreaInstanciaValida()
    {
        // Arrange
        var postulacionId = UuidV7.Nuevo();

        // Act
        var caso = new CasoLimiteRankingDetectado(
            TipoCasoLimite.CasoLimitePresupuestario,
            puntajeAfectado: null,
            cuposDisponibles: 3,
            presupuestoDisponible: 500.00m,
            postulacionesAfectadas: [postulacionId]);

        // Assert
        caso.Tipo.Should().Be(TipoCasoLimite.CasoLimitePresupuestario);
        caso.PuntajeAfectado.Should().BeNull();
        caso.CuposDisponibles.Should().Be(3);
        caso.PresupuestoDisponible.Should().Be(500.00m);
        caso.PostulacionesAfectadas.Should().Equal(postulacionId);
    }

    // HU 10.1 (RF-10): Colección nula de postulaciones afectadas lanza ArgumentNullException.
    [Fact]
    public void CrearCasoLimiteDetectado_ConPostulacionesNulas_LanzaArgumentNullException()
    {
        // Arrange & Act
        var accion = () => new CasoLimiteRankingDetectado(
            TipoCasoLimite.EmpatePorCupo,
            puntajeAfectado: 88.00m,
            cuposDisponibles: 1,
            presupuestoDisponible: 1000.00m,
            postulacionesAfectadas: null!);

        // Assert
        accion.Should().Throw<ArgumentNullException>();
    }

    // HU 10.1 (RF-10): Rechaza tipo fuera de catálogo, puntaje inválido/inconsistente, cupos o presupuesto inválidos.
    [Theory]
    [InlineData((TipoCasoLimite)99, 88.00, 1, 1000.00)]
    [InlineData(TipoCasoLimite.EmpatePorCupo, null, 1, 1000.00)]
    [InlineData(TipoCasoLimite.EmpatePorPresupuesto, 100.01, 2, 1000.00)]
    [InlineData(TipoCasoLimite.EmpatePorCupo, -0.01, 1, 1000.00)]
    [InlineData(TipoCasoLimite.EmpatePorCupo, 88.123, 1, 1000.00)]
    [InlineData(TipoCasoLimite.CasoLimitePresupuestario, 80.00, 1, 500.00)]
    [InlineData(TipoCasoLimite.EmpatePorCupo, 88.00, 0, 1000.00)]
    [InlineData(TipoCasoLimite.EmpatePorCupo, 88.00, 1, 0.00)]
    [InlineData(TipoCasoLimite.EmpatePorCupo, 88.00, 1, 1000.123)]
    public void CrearCasoLimiteDetectado_ConParametrosInvalidos_LanzaCasoLimiteInvalido(
        TipoCasoLimite tipo,
        double? puntajeDouble,
        int cupos,
        double presupuestoDouble)
    {
        // Arrange
        decimal? puntaje = puntajeDouble.HasValue ? (decimal)puntajeDouble.Value : null;
        var presupuesto = (decimal)presupuestoDouble;

        // Act
        var accion = () => new CasoLimiteRankingDetectado(
            tipo,
            puntaje,
            cupos,
            presupuesto,
            [UuidV7.Nuevo(), UuidV7.Nuevo()]);

        // Assert
        accion.Should().Throw<CasoLimiteInvalidoException>();
    }

    // HU 10.1 (RF-10): Rechaza cantidad insuficiente de postulaciones afectadas según el tipo de caso límite.
    [Fact]
    public void CrearCasoLimiteDetectado_ConMenosDeDosPostulacionesEnEmpate_LanzaCasoLimiteInvalido()
    {
        // Arrange & Act
        var accion = () => new CasoLimiteRankingDetectado(
            TipoCasoLimite.EmpatePorCupo,
            puntajeAfectado: 88.00m,
            cuposDisponibles: 1,
            presupuestoDisponible: 1000.00m,
            postulacionesAfectadas: [UuidV7.Nuevo()]);

        // Assert
        accion.Should().Throw<CasoLimiteInvalidoException>();
    }

    // HU 10.1 (RF-10): Rechaza caso límite presupuestario sin postulaciones elegibles.
    [Fact]
    public void CrearCasoLimiteDetectado_PresupuestarioSinPostulaciones_LanzaCasoLimiteInvalido()
    {
        // Arrange & Act
        var accion = () => new CasoLimiteRankingDetectado(
            TipoCasoLimite.CasoLimitePresupuestario,
            puntajeAfectado: null,
            cuposDisponibles: 1,
            presupuestoDisponible: 500.00m,
            postulacionesAfectadas: []);

        // Assert
        accion.Should().Throw<CasoLimiteInvalidoException>();
    }

    // HU 10.1 (RF-10): Rechaza postulaciones con Guid.Empty o duplicadas en el grupo afectado.
    [Fact]
    public void CrearCasoLimiteDetectado_ConPostulacionVacia_LanzaCasoLimiteInvalido()
    {
        // Arrange & Act
        var accion = () => new CasoLimiteRankingDetectado(
            TipoCasoLimite.EmpatePorCupo,
            puntajeAfectado: 88.00m,
            cuposDisponibles: 1,
            presupuestoDisponible: 1000.00m,
            postulacionesAfectadas: [UuidV7.Nuevo(), Guid.Empty]);

        // Assert
        accion.Should().Throw<CasoLimiteInvalidoException>();
    }

    // HU 10.1 (RF-10): Rechaza postulaciones duplicadas en el grupo afectado.
    [Fact]
    public void CrearCasoLimiteDetectado_ConPostulacionesDuplicadas_LanzaCasoLimiteInvalido()
    {
        // Arrange
        var duplicada = UuidV7.Nuevo();

        // Act
        var accion = () => new CasoLimiteRankingDetectado(
            TipoCasoLimite.EmpatePorCupo,
            puntajeAfectado: 88.00m,
            cuposDisponibles: 1,
            presupuestoDisponible: 1000.00m,
            postulacionesAfectadas: [duplicada, duplicada]);

        // Assert
        accion.Should().Throw<CasoLimiteInvalidoException>();
    }

    // HU 10.1 (RF-10): ElementoRankingEvaluado acepta decisión completa normalizando justificación y fecha a UTC.
    [Fact]
    public void CrearElementoRankingEvaluado_ConDecisionCompleta_NormalizaJustificacionYFechaUtc()
    {
        // Arrange
        var decisorId = UuidV7.Nuevo();

        // Act
        var elemento = new ElementoRankingEvaluado(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            posicionRanking: 1,
            puntajeConsolidado: 90.00m,
            montoEstimadoBeca: 1000.00m,
            ClasificacionRanking.DentroDeCupo,
            empatadoEnLineaDeCorte: false,
            alertaDiscrepancia: false,
            discrepanciaRevisada: false,
            afectaAdvertenciaDiscrepanciaEnCorte: false,
            excepcionEvaluadorUnico: false,
            fechaConsolidacion: _fechaCaracas,
            tipoCasoLimite: TipoCasoLimite.EmpatePorCupo,
            seleccionadoEnCasoLimite: true,
            justificacionDesempateCasoLimite: "  Mayor vulnerabilidad socioeconómica acreditada.  ",
            decididoPorUsuarioId: decisorId,
            fechaDecisionCasoLimite: _fechaCaracas.AddHours(1),
            casoLimiteResuelto: true);

        // Assert
        elemento.TipoCasoLimite.Should().Be(TipoCasoLimite.EmpatePorCupo);
        elemento.SeleccionadoEnCasoLimite.Should().BeTrue();
        elemento.JustificacionDesempateCasoLimite.Should().Be("Mayor vulnerabilidad socioeconómica acreditada.");
        elemento.DecididoPorUsuarioId.Should().Be(decisorId);
        elemento.FechaDecisionCasoLimite.Should().Be(_fechaUtc.AddHours(1));
        elemento.FechaDecisionCasoLimite!.Value.Offset.Should().Be(TimeSpan.Zero);
        elemento.CasoLimiteResuelto.Should().BeTrue();
    }

    // HU 10.1 (RF-10): ElementoRankingEvaluado rechaza metadatos de decisión parciales, tipo inválido, decisor vacío o justificación corta.
    [Fact]
    public void CrearElementoRankingEvaluado_ConCamposDeDecisionParciales_LanzaRankingInvalido()
    {
        // Arrange & Act
        var accion = () => new ElementoRankingEvaluado(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            1,
            90.00m,
            1000.00m,
            ClasificacionRanking.DentroDeCupo,
            false,
            false,
            false,
            false,
            false,
            _fechaUtc,
            tipoCasoLimite: TipoCasoLimite.EmpatePorCupo);

        // Assert
        accion.Should().Throw<RankingInvalidoException>();
    }

    // HU 10.1 (RF-10): ElementoRankingEvaluado rechaza casoLimiteResuelto = true sin decisión registrada.
    [Fact]
    public void CrearElementoRankingEvaluado_ConCasoLimiteResueltoSinDecision_LanzaRankingInvalido()
    {
        // Arrange & Act
        var accion = () => new ElementoRankingEvaluado(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            1,
            90.00m,
            1000.00m,
            ClasificacionRanking.DentroDeCupo,
            false,
            false,
            false,
            false,
            false,
            _fechaUtc,
            casoLimiteResuelto: true);

        // Assert
        accion.Should().Throw<RankingInvalidoException>();
    }

    // HU 10.1 (RF-10): ElementoRankingEvaluado rechaza tipo fuera de catálogo, decisor vacío o justificación corta.
    [Theory]
    [InlineData((TipoCasoLimite)99, true, "Justificación válida suficientemente extensa.")]
    [InlineData(TipoCasoLimite.EmpatePorCupo, false, "Justificación válida suficientemente extensa.")]
    [InlineData(TipoCasoLimite.EmpatePorCupo, true, "   corta  ")]
    public void CrearElementoRankingEvaluado_ConDecisionInvalida_LanzaRankingInvalido(
        TipoCasoLimite tipo,
        bool usarDecisorValido,
        string justificacion)
    {
        // Arrange
        var decisorId = usarDecisorValido ? UuidV7.Nuevo() : Guid.Empty;

        // Act
        var accion = () => new ElementoRankingEvaluado(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            1,
            90.00m,
            1000.00m,
            ClasificacionRanking.DentroDeCupo,
            false,
            false,
            false,
            false,
            false,
            _fechaUtc,
            tipoCasoLimite: tipo,
            seleccionadoEnCasoLimite: true,
            justificacionDesempateCasoLimite: justificacion,
            decididoPorUsuarioId: decisorId,
            fechaDecisionCasoLimite: _fechaUtc);

        // Assert
        accion.Should().Throw<RankingInvalidoException>();
    }

    // HU 10.1 (RF-10): CorteRankingConvocatoria expone propiedades e igualdad estructural considerando casoLimiteActivo e invalidación.
    [Fact]
    public void CrearCorteRankingConvocatoria_ConCasoLimiteActivo_ExponePropiedadesEIgualdadEstructural()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacion1 = UuidV7.Nuevo();
        var postulacion2 = UuidV7.Nuevo();
        var disponibilidad = ResultadoConsolidadoMother.Disponibilidad(
            convocatoriaId: convocatoriaId,
            cuposAsignados: 1,
            cuposPrograma: 1,
            presupuestoBruto: 3000.00m);

        var elem1 = ResultadoConsolidadoMother.ElementoRanking(
            postulacionId: postulacion1,
            posicionRanking: 1,
            puntajeConsolidado: 88.00m,
            montoEstimadoBeca: 1000.00m,
            clasificacion: ClasificacionRanking.DentroDeCupo,
            empatadoEnLineaDeCorte: true,
            fechaConsolidacion: _fechaUtc);

        var elem2 = ResultadoConsolidadoMother.ElementoRanking(
            postulacionId: postulacion2,
            posicionRanking: 2,
            puntajeConsolidado: 88.00m,
            montoEstimadoBeca: 1000.00m,
            clasificacion: ClasificacionRanking.ListaDeEspera,
            empatadoEnLineaDeCorte: true,
            fechaConsolidacion: _fechaUtc.AddMinutes(1));

        var casoActivo = new CasoLimiteRankingDetectado(
            TipoCasoLimite.EmpatePorCupo,
            puntajeAfectado: 88.00m,
            cuposDisponibles: 1,
            presupuestoDisponible: 3000.00m,
            postulacionesAfectadas: [postulacion1, postulacion2]);

        // Act
        var corteA = new CorteRankingConvocatoria(
            convocatoriaId,
            disponibilidad,
            [elem1, elem2],
            casoLimiteActivo: casoActivo,
            tieneDecisionCasoLimiteInvalidaPorDisponibilidad: false);

        var corteB = new CorteRankingConvocatoria(
            convocatoriaId,
            disponibilidad,
            [elem1, elem2],
            casoLimiteActivo: casoActivo,
            tieneDecisionCasoLimiteInvalidaPorDisponibilidad: false);

        var corteInvalido = new CorteRankingConvocatoria(
            convocatoriaId,
            disponibilidad,
            [elem1, elem2],
            casoLimiteActivo: casoActivo,
            tieneDecisionCasoLimiteInvalidaPorDisponibilidad: true);

        // Assert
        corteA.TieneCasoLimiteActivo.Should().BeTrue();
        corteA.CasoLimiteActivo.Should().Be(casoActivo);
        corteA.TieneCasoLimiteResuelto.Should().BeFalse();
        corteA.TieneDecisionCasoLimiteInvalidaPorDisponibilidad.Should().BeFalse();
        corteA.Should().Be(corteB);
        corteA.GetHashCode().Should().Be(corteB.GetHashCode());
        corteA.Should().NotBe(corteInvalido);
    }

    // HU 10.1 (RF-10): CorteRankingConvocatoria refleja TieneCasoLimiteResuelto cuando algún elemento tiene caso resuelto.
    [Fact]
    public void CrearCorteRankingConvocatoria_ConElementoResuelto_ReflejaTieneCasoLimiteResuelto()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var disponibilidad = ResultadoConsolidadoMother.Disponibilidad(
            convocatoriaId: convocatoriaId,
            cuposAsignados: 1,
            cuposPrograma: 1,
            presupuestoBruto: 3000.00m);

        var elemResuelto = new ElementoRankingEvaluado(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            1,
            88.00m,
            1000.00m,
            ClasificacionRanking.DentroDeCupo,
            empatadoEnLineaDeCorte: false,
            alertaDiscrepancia: false,
            discrepanciaRevisada: false,
            afectaAdvertenciaDiscrepanciaEnCorte: false,
            excepcionEvaluadorUnico: false,
            fechaConsolidacion: _fechaUtc,
            tipoCasoLimite: TipoCasoLimite.EmpatePorCupo,
            seleccionadoEnCasoLimite: true,
            justificacionDesempateCasoLimite: "Justificación suficiente para aprobar desempate.",
            decididoPorUsuarioId: UuidV7.Nuevo(),
            fechaDecisionCasoLimite: _fechaUtc.AddHours(1),
            casoLimiteResuelto: true);

        // Act
        var corte = new CorteRankingConvocatoria(convocatoriaId, disponibilidad, [elemResuelto]);

        // Assert
        corte.TieneCasoLimiteActivo.Should().BeFalse();
        corte.CasoLimiteActivo.Should().BeNull();
        corte.TieneCasoLimiteResuelto.Should().BeTrue();
        corte.TieneDecisionCasoLimiteInvalidaPorDisponibilidad.Should().BeFalse();
    }
}
