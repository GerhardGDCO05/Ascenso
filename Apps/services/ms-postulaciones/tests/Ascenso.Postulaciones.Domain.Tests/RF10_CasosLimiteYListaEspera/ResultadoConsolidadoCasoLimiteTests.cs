using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Consolidacion.Agregados;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Tests.ObjectMothers;
using FluentAssertions;

namespace Ascenso.Postulaciones.Domain.Tests.RF10_CasosLimiteYListaEspera;

// RF-10 (HU 10.1): Invariantes e inalterabilidad de decisiones de casos límite en ResultadoConsolidadoRanking.
public sealed class ResultadoConsolidadoCasoLimiteTests
{
    private static readonly DateTimeOffset _fechaConsolidacion = new(2026, 11, 26, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _fechaDecisionCaracas = new(2026, 11, 26, 14, 30, 0, TimeSpan.FromHours(-4));
    private static readonly DateTimeOffset _fechaDecisionUtc = new(2026, 11, 26, 18, 30, 0, TimeSpan.Zero);

    // HU 10.1 (RF-10 / RN-POS-07): Registrar una decisión en PROVISIONAL normaliza justificación, convierte fecha a UTC e incrementa versión.
    [Fact]
    public void RegistrarDecisionCasoLimite_EnProvisionalConDatosValidos_RegistraNormalizadoYActualizaAuditoria()
    {
        // Arrange
        var resultado = ResultadoConsolidadoMother.Provisional(puntaje: 88.00m, fechaConsolidacion: _fechaConsolidacion);
        var decisorId = UuidV7.Nuevo();
        var versionInicial = resultado.Version;

        // Act
        resultado.RegistrarDecisionCasoLimite(
            TipoCasoLimite.EmpatePorCupo,
            seleccionado: true,
            justificacion: "   Priorización por mayor vulnerabilidad socioeconómica acreditada.   ",
            fechaDecision: _fechaDecisionCaracas,
            usuarioDecisorId: decisorId);

        // Assert
        resultado.TieneDecisionCasoLimite.Should().BeTrue();
        resultado.TipoCasoLimite.Should().Be(TipoCasoLimite.EmpatePorCupo);
        resultado.SeleccionadoEnCasoLimite.Should().BeTrue();
        resultado.JustificacionDesempateCasoLimite.Should()
            .Be("Priorización por mayor vulnerabilidad socioeconómica acreditada.");
        resultado.DecididoPorUsuarioId.Should().Be(decisorId);
        resultado.FechaDecisionCasoLimite.Should().Be(_fechaDecisionUtc);
        resultado.FechaDecisionCasoLimite!.Value.Offset.Should().Be(TimeSpan.Zero);
        resultado.Version.Should().Be(versionInicial + 1);
        resultado.UsuarioModificacionId.Should().Be(decisorId);
        resultado.FechaUltimaModificacion.Should().Be(_fechaDecisionUtc);
        resultado.EstadoConfirmacionRanking.Should().Be(EstadoRanking.Provisional);
    }

    // HU 10.1 (RF-10): Justificación vacía, solo espacios o menor a 10 caracteres tras Trim se rechaza con 422.
    [Theory]
    [InlineData("")]
    [InlineData("         ")]
    [InlineData("123456789")]
    [InlineData("   123456789   ")]
    public void RegistrarDecisionCasoLimite_ConJustificacionVaciaOMenorAlMinimo_LanzaJustificacionInvalida(
        string justificacionInvalida)
    {
        // Arrange
        var resultado = ResultadoConsolidadoMother.Provisional(puntaje: 88.00m, fechaConsolidacion: _fechaConsolidacion);

        // Act
        var accion = () => resultado.RegistrarDecisionCasoLimite(
            TipoCasoLimite.EmpatePorCupo,
            seleccionado: true,
            justificacion: justificacionInvalida,
            fechaDecision: _fechaDecisionUtc,
            usuarioDecisorId: UuidV7.Nuevo());

        // Assert
        var ex = accion.Should().Throw<JustificacionCasoLimiteInvalidaException>().Which;
        ex.EstadoHttp.Should().Be(422);
        ex.Codigo.Should().Be(JustificacionCasoLimiteInvalidaException.CodigoError);
        resultado.TieneDecisionCasoLimite.Should().BeFalse();
    }

    // HU 10.1 (RF-10): Justificación que supera 1000 caracteres se rechaza con 422 sin mutar el agregado.
    [Fact]
    public void RegistrarDecisionCasoLimite_ConJustificacionMayorAlMaximo_LanzaJustificacionInvalida()
    {
        // Arrange
        var resultado = ResultadoConsolidadoMother.Provisional(puntaje: 88.00m, fechaConsolidacion: _fechaConsolidacion);
        var justificacionExcesiva = new string('a', ResultadoConsolidadoRanking.LongitudMaximaJustificacionCasoLimite + 1);

        // Act
        var accion = () => resultado.RegistrarDecisionCasoLimite(
            TipoCasoLimite.CasoLimitePresupuestario,
            seleccionado: true,
            justificacion: justificacionExcesiva,
            fechaDecision: _fechaDecisionUtc,
            usuarioDecisorId: UuidV7.Nuevo());

        // Assert
        var ex = accion.Should().Throw<JustificacionCasoLimiteInvalidaException>().Which;
        ex.EstadoHttp.Should().Be(422);
        ex.Codigo.Should().Be(JustificacionCasoLimiteInvalidaException.CodigoError);
        resultado.TieneDecisionCasoLimite.Should().BeFalse();
    }

    // HU 10.1 (RF-10): Acepta longitudes exactas de borde en 10 y 1000 caracteres.
    [Theory]
    [InlineData(10, TipoCasoLimite.EmpatePorCupo, true)]
    [InlineData(1000, TipoCasoLimite.EmpatePorPresupuesto, false)]
    public void RegistrarDecisionCasoLimite_ConJustificacionEnLimitesExactos_RegistraDecision(
        int longitud,
        TipoCasoLimite tipo,
        bool seleccionado)
    {
        // Arrange
        var resultado = ResultadoConsolidadoMother.Provisional(puntaje: 88.00m, fechaConsolidacion: _fechaConsolidacion);
        var justificacion = new string('x', longitud);

        // Act
        resultado.RegistrarDecisionCasoLimite(
            tipo,
            seleccionado,
            justificacion,
            _fechaDecisionUtc,
            UuidV7.Nuevo());

        // Assert
        resultado.TieneDecisionCasoLimite.Should().BeTrue();
        resultado.JustificacionDesempateCasoLimite.Should().HaveLength(longitud);
    }

    // HU 10.1 (RF-10): Tipo de caso límite fuera de catálogo se rechaza con CasoLimiteInvalidoException.
    [Fact]
    public void RegistrarDecisionCasoLimite_ConTipoFueraDeCatalogo_LanzaCasoLimiteInvalido()
    {
        // Arrange
        var resultado = ResultadoConsolidadoMother.Provisional(puntaje: 88.00m, fechaConsolidacion: _fechaConsolidacion);

        // Act
        var accion = () => resultado.RegistrarDecisionCasoLimite(
            (TipoCasoLimite)99,
            seleccionado: true,
            justificacion: "Justificación suficientemente extensa para la decisión.",
            fechaDecision: _fechaDecisionUtc,
            usuarioDecisorId: UuidV7.Nuevo());

        // Assert
        var ex = accion.Should().Throw<CasoLimiteInvalidoException>().Which;
        ex.EstadoHttp.Should().Be(422);
        ex.Codigo.Should().Be(CasoLimiteInvalidoException.CodigoError);
    }

    // HU 10.1 (RF-10): Fecha default o usuario decisor vacío lanzan ArgumentException.
    [Fact]
    public void RegistrarDecisionCasoLimite_ConFechaDefault_LanzaArgumentException()
    {
        // Arrange
        var resultado = ResultadoConsolidadoMother.Provisional(puntaje: 88.00m, fechaConsolidacion: _fechaConsolidacion);

        // Act
        var accion = () => resultado.RegistrarDecisionCasoLimite(
            TipoCasoLimite.EmpatePorCupo,
            seleccionado: true,
            justificacion: "Justificación suficientemente extensa para la decisión.",
            fechaDecision: default,
            usuarioDecisorId: UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<ArgumentException>();
    }

    // HU 10.1 (RF-10): Usuario decisor vacío lanza ArgumentException.
    [Fact]
    public void RegistrarDecisionCasoLimite_ConUsuarioDecisorVacio_LanzaArgumentException()
    {
        // Arrange
        var resultado = ResultadoConsolidadoMother.Provisional(puntaje: 88.00m, fechaConsolidacion: _fechaConsolidacion);

        // Act
        var accion = () => resultado.RegistrarDecisionCasoLimite(
            TipoCasoLimite.EmpatePorCupo,
            seleccionado: true,
            justificacion: "Justificación suficientemente extensa para la decisión.",
            fechaDecision: _fechaDecisionUtc,
            usuarioDecisorId: Guid.Empty);

        // Assert
        accion.Should().Throw<ArgumentException>();
    }

    // HU 10.1 (RF-10 / RN-AUD-01): Una decisión registrada es inalterable; sobrescribirla lanza 409 sin mutar el estado original.
    [Fact]
    public void RegistrarDecisionCasoLimite_CuandoYaFueRegistrada_LanzaCasoLimiteYaResueltoYPreservaOriginal()
    {
        // Arrange
        var resultado = ResultadoConsolidadoMother.Provisional(puntaje: 88.00m, fechaConsolidacion: _fechaConsolidacion);
        var decisorOriginalId = UuidV7.Nuevo();
        const string justificacionOriginal = "Decisión inicial auditada por el coordinador.";
        resultado.RegistrarDecisionCasoLimite(
            TipoCasoLimite.EmpatePorCupo,
            seleccionado: true,
            justificacion: justificacionOriginal,
            fechaDecision: _fechaDecisionUtc,
            usuarioDecisorId: decisorOriginalId);
        var versionTrasDecision = resultado.Version;

        // Act
        var accion = () => resultado.RegistrarDecisionCasoLimite(
            TipoCasoLimite.EmpatePorCupo,
            seleccionado: false,
            justificacion: "Intento indebido de modificar la decisión ya persistida.",
            fechaDecision: _fechaDecisionUtc.AddHours(1),
            usuarioDecisorId: UuidV7.Nuevo());

        // Assert
        var ex = accion.Should().Throw<CasoLimiteYaResueltoException>().Which;
        ex.EstadoHttp.Should().Be(409);
        ex.Codigo.Should().Be(CasoLimiteYaResueltoException.CodigoError);
        resultado.SeleccionadoEnCasoLimite.Should().BeTrue();
        resultado.JustificacionDesempateCasoLimite.Should().Be(justificacionOriginal);
        resultado.DecididoPorUsuarioId.Should().Be(decisorOriginalId);
        resultado.FechaDecisionCasoLimite.Should().Be(_fechaDecisionUtc);
        resultado.Version.Should().Be(versionTrasDecision);
    }

    // HU 10.1 (RF-10): Registrar decisión sobre un resultado ya CONFIRMADO lanza 409 RANKING_YA_CONFIRMADO.
    [Fact]
    public void RegistrarDecisionCasoLimite_EnResultadoConfirmado_LanzaRankingYaConfirmado()
    {
        // Arrange
        var resultadoConfirmado = ResultadoConsolidadoMother.Confirmado(
            puntaje: 95.00m,
            posicionRanking: 1,
            montoEstimadoBeca: 1500.00m,
            clasificacion: ClasificacionRanking.DentroDeCupo,
            fechaConsolidacion: _fechaConsolidacion);

        // Act
        var accion = () => resultadoConfirmado.RegistrarDecisionCasoLimite(
            TipoCasoLimite.EmpatePorCupo,
            seleccionado: true,
            justificacion: "Intento tardío sobre ranking ya confirmado.",
            fechaDecision: _fechaDecisionUtc,
            usuarioDecisorId: UuidV7.Nuevo());

        // Assert
        var ex = accion.Should().Throw<RankingYaConfirmadoException>().Which;
        ex.EstadoHttp.Should().Be(409);
        ex.Codigo.Should().Be(RankingYaConfirmadoException.CodigoError);
    }

    // HU 10.1 (RF-10 / RN-AUD-01): Recalcular con el mismo cálculo cuando ya existe decisión es idempotente.
    [Fact]
    public void Recalcular_ConCalculoIdenticoYDecisionRegistrada_EsIdempotenteYNoIncrementaVersion()
    {
        // Arrange
        var calculoInicial = ResultadoConsolidadoMother.CalculoMultiEvaluador(puntaje: 88.00m);
        var resultado = ResultadoConsolidadoRanking.Crear(calculoInicial, _fechaConsolidacion, UsuarioSistema.Id);
        resultado.RegistrarDecisionCasoLimite(
            TipoCasoLimite.EmpatePorPresupuesto,
            seleccionado: true,
            justificacion: "Criterio de desempate presupuestario aprobado en comité.",
            fechaDecision: _fechaDecisionUtc,
            usuarioDecisorId: UuidV7.Nuevo());
        var versionAntes = resultado.Version;

        // Act
        var modificado = resultado.Recalcular(calculoInicial, _fechaDecisionUtc.AddHours(1), UuidV7.Nuevo());

        // Assert
        modificado.Should().BeFalse();
        resultado.Version.Should().Be(versionAntes);
    }

    // HU 10.1 (RF-10 / RN-AUD-01): Recalcular alterando el puntaje cuando ya existe decisión lanza 409 CASO_LIMITE_YA_RESUELTO.
    [Fact]
    public void Recalcular_ConCalculoDistintoYDecisionRegistrada_LanzaCasoLimiteYaResuelto()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var calculoInicial = ResultadoConsolidadoMother.CalculoMultiEvaluador(
            convocatoriaId: convocatoriaId,
            postulacionId: postulacionId,
            puntaje: 88.00m);
        var resultado = ResultadoConsolidadoRanking.Crear(calculoInicial, _fechaConsolidacion, UsuarioSistema.Id);
        resultado.RegistrarDecisionCasoLimite(
            TipoCasoLimite.EmpatePorPresupuesto,
            seleccionado: true,
            justificacion: "Criterio de desempate presupuestario aprobado en comité.",
            fechaDecision: _fechaDecisionUtc,
            usuarioDecisorId: UuidV7.Nuevo());
        var versionAntes = resultado.Version;
        var calculoDistinto = ResultadoConsolidadoMother.CalculoMultiEvaluador(
            convocatoriaId: convocatoriaId,
            postulacionId: postulacionId,
            puntaje: 91.00m);

        // Act
        var accion = () => resultado.Recalcular(calculoDistinto, _fechaDecisionUtc.AddHours(1), UuidV7.Nuevo());

        // Assert
        var ex = accion.Should().Throw<CasoLimiteYaResueltoException>().Which;
        ex.EstadoHttp.Should().Be(409);
        ex.Codigo.Should().Be(CasoLimiteYaResueltoException.CodigoError);
        resultado.PuntajeConsolidado.Should().Be(88.00m);
        resultado.Version.Should().Be(versionAntes);
    }

    // HU 10.1 (RF-10): Revisar discrepancia y confirmar ranking preservan intactos los metadatos de la decisión de caso límite.
    [Fact]
    public void ConfirmarRanking_ConDecisionCasoLimiteYDiscrepanciaRevisada_PreservaMetadatosDeDecision()
    {
        // Arrange
        var resultado = ResultadoConsolidadoMother.ProvisionalConDiscrepancia(
            puntaje: 88.00m,
            fechaConsolidacion: _fechaConsolidacion);
        var decisorId = UuidV7.Nuevo();
        const string justificacion = "Decisión documentada para desempate de frontera.";
        resultado.RegistrarDecisionCasoLimite(
            TipoCasoLimite.EmpatePorCupo,
            seleccionado: true,
            justificacion: justificacion,
            fechaDecision: _fechaDecisionUtc,
            usuarioDecisorId: decisorId);
        resultado.MarcarDiscrepanciaRevisada(
            "Revisión formal de la discrepancia entre evaluadores.",
            _fechaDecisionUtc.AddHours(1),
            decisorId);

        // Act
        resultado.ConfirmarRanking(
            posicionRanking: 2,
            montoEstimadoBeca: 1500.00m,
            clasificacion: ClasificacionRanking.DentroDeCupo,
            fechaConfirmacion: _fechaDecisionUtc.AddHours(2),
            usuarioConfirmadorId: decisorId);

        // Assert
        resultado.EstadoConfirmacionRanking.Should().Be(EstadoRanking.Confirmado);
        resultado.DiscrepanciaRevisada.Should().BeTrue();
        resultado.TieneDecisionCasoLimite.Should().BeTrue();
        resultado.TipoCasoLimite.Should().Be(TipoCasoLimite.EmpatePorCupo);
        resultado.SeleccionadoEnCasoLimite.Should().BeTrue();
        resultado.JustificacionDesempateCasoLimite.Should().Be(justificacion);
        resultado.DecididoPorUsuarioId.Should().Be(decisorId);
        resultado.FechaDecisionCasoLimite.Should().Be(_fechaDecisionUtc);
    }
}
