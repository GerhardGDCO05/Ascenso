using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Consolidacion.Agregados;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Tests.ObjectMothers;
using FluentAssertions;

namespace Ascenso.Postulaciones.Domain.Tests.RF09_Consolidacion;

// RF-09 (HU 9.1 / HU 9.2): Agregado raíz ResultadoConsolidadoRanking — creación, recálculo idempotente, revisión de discrepancias y confirmación de ranking.
public sealed class ResultadoConsolidadoRankingTests
{
    private static readonly DateTimeOffset _fechaCaracas =
        new(2026, 11, 26, 10, 0, 0, TimeSpan.FromHours(-4));

    // HU 9.1 (RF-09): Crear resultado consolidado válido nace en estado PROVISIONAL con fecha UTC y campos de confirmación nulos.
    [Fact]
    public void Crear_ConCalculoValidoYOffsetRegional_CreaProvisionalUtcYNoAdjudicable()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var calculo = ResultadoConsolidadoMother.CalculoMultiEvaluador(
            convocatoriaId,
            postulacionId,
            puntaje: 85.00m,
            diferencia: 10.00m,
            alerta: false);

        // Act
        var resultado = ResultadoConsolidadoRanking.Crear(calculo, _fechaCaracas, UsuarioSistema.Id);

        // Assert
        resultado.Should().BeAssignableTo<AggregateRoot>();
        resultado.Id.Should().NotBe(Guid.Empty);
        resultado.ConvocatoriaId.Should().Be(convocatoriaId);
        resultado.PostulacionId.Should().Be(postulacionId);
        resultado.ExcepcionEvaluadorUnico.Should().BeFalse();
        resultado.JustificacionEvaluadorUnico.Should().BeNull();
        resultado.AutorizadorExcepcionId.Should().BeNull();
        resultado.CantidadEvaluacionesValidas.Should().Be(2);
        resultado.PuntajeConsolidado.Should().Be(85.00m);
        resultado.DiferenciaEntreEvaluadores.Should().Be(10.00m);
        resultado.UmbralDiscrepanciaAplicado.Should().Be(20.00m);
        resultado.AlertaDiscrepancia.Should().BeFalse();
        resultado.DiscrepanciaRevisada.Should().BeFalse();
        resultado.ComentarioRevisionDiscrepancia.Should().BeNull();
        resultado.RevisadoPorUsuarioId.Should().BeNull();
        resultado.FechaRevisionDiscrepancia.Should().BeNull();
        resultado.EstadoConfirmacionRanking.Should().Be(EstadoRanking.Provisional);
        resultado.PosicionRanking.Should().BeNull();
        resultado.MontoEstimadoBeca.Should().BeNull();
        resultado.Clasificacion.Should().BeNull();
        resultado.FechaConfirmacionRanking.Should().BeNull();
        resultado.ConfirmadoPorUsuarioId.Should().BeNull();
        resultado.EsAdjudicable.Should().BeFalse();
        resultado.FechaConsolidacion.Should().Be(new DateTimeOffset(2026, 11, 26, 14, 0, 0, TimeSpan.Zero));
        resultado.FechaConsolidacion.Offset.Should().Be(TimeSpan.Zero);
        resultado.Version.Should().Be(1);
        resultado.CoincideConCalculo(calculo).Should().BeTrue();
    }

    // HU 9.1 (RF-09): Crear con cálculo nulo lanza ArgumentNullException.
    [Fact]
    public void Crear_ConCalculoNulo_LanzaArgumentNullException()
    {
        // Arrange & Act
        var accion = () => ResultadoConsolidadoRanking.Crear(null!, _fechaCaracas, UsuarioSistema.Id);

        // Assert
        accion.Should().Throw<ArgumentNullException>();
    }

    // HU 9.1 (RF-09): Crear con fecha por defecto o actor vacío lanza ArgumentException.
    [Fact]
    public void Crear_ConFechaPorDefecto_LanzaArgumentException()
    {
        // Arrange
        var calculo = ResultadoConsolidadoMother.CalculoMultiEvaluador();

        // Act
        var accion = () => ResultadoConsolidadoRanking.Crear(calculo, default, UsuarioSistema.Id);

        // Assert
        accion.Should().Throw<ArgumentException>();
    }

    // HU 9.1 (RF-09): Crear con usuario actor vacío lanza ArgumentException.
    [Fact]
    public void Crear_ConUsuarioActorVacio_LanzaArgumentException()
    {
        // Arrange
        var calculo = ResultadoConsolidadoMother.CalculoMultiEvaluador();

        // Act
        var accion = () => ResultadoConsolidadoRanking.Crear(calculo, _fechaCaracas, Guid.Empty);

        // Assert
        accion.Should().Throw<ArgumentException>();
    }

    // HU 9.1 (RF-09): CoincideConCalculo con argumento nulo lanza ArgumentNullException.
    [Fact]
    public void CoincideConCalculo_ConCalculoNulo_LanzaArgumentNullException()
    {
        // Arrange
        var resultado = ResultadoConsolidadoMother.Provisional();

        // Act
        var accion = () => resultado.CoincideConCalculo(null!);

        // Assert
        accion.Should().Throw<ArgumentNullException>();
    }

    // HU 9.1 (RF-09 / C5): Recalcular con snapshot idéntico es idempotente y preserva versión y revisión de discrepancia.
    [Fact]
    public void Recalcular_ConSnapshotIdentico_RetornaFalseYPreservaVersionYRevision()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var calculoInicial = ResultadoConsolidadoMother.CalculoMultiEvaluador(
            convocatoriaId,
            postulacionId,
            puntaje: 82.50m,
            diferencia: 25.00m,
            alerta: true);
        var resultado = ResultadoConsolidadoRanking.Crear(calculoInicial, _fechaCaracas, UsuarioSistema.Id);
        var fechaRevision = _fechaCaracas.AddHours(1);
        resultado.MarcarDiscrepanciaRevisada(
            "Revisión confirmada tras contrastar rúbricas.",
            fechaRevision,
            coordinadorId);

        var versionAntes = resultado.Version;
        var fechaConsolidacionAntes = resultado.FechaConsolidacion;

        // Act
        var cambio = resultado.Recalcular(calculoInicial, _fechaCaracas.AddHours(2), UuidV7.Nuevo());

        // Assert
        cambio.Should().BeFalse();
        resultado.Version.Should().Be(versionAntes);
        resultado.FechaConsolidacion.Should().Be(fechaConsolidacionAntes);
        resultado.DiscrepanciaRevisada.Should().BeTrue();
        resultado.ComentarioRevisionDiscrepancia.Should().Be("Revisión confirmada tras contrastar rúbricas.");
        resultado.RevisadoPorUsuarioId.Should().Be(coordinadorId);
        resultado.FechaRevisionDiscrepancia.Should().Be(new DateTimeOffset(2026, 11, 26, 15, 0, 0, TimeSpan.Zero));
    }

    // HU 9.1 (RF-09): Recalcular con snapshot distinto actualiza métricas, incrementa versión y reinicia revisión previa.
    [Fact]
    public void Recalcular_ConSnapshotDistinto_ActualizaMetricasYReiniciaRevision()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var otroCoordinadorId = UuidV7.Nuevo();
        var resultado = ResultadoConsolidadoMother.ProvisionalConDiscrepanciaRevisada(
            convocatoriaId,
            postulacionId,
            puntaje: 82.50m,
            diferencia: 25.00m,
            fechaConsolidacion: _fechaCaracas);
        var versionAntes = resultado.Version;
        var fechaRecalculo = _fechaCaracas.AddHours(3);
        var nuevoCalculo = ResultadoConsolidadoMother.CalculoMultiEvaluador(
            convocatoriaId,
            postulacionId,
            puntaje: 83.33m,
            diferencia: 25.00m,
            alerta: true,
            cantidadEvaluaciones: 3);

        // Act
        var cambio = resultado.Recalcular(nuevoCalculo, fechaRecalculo, otroCoordinadorId);

        // Assert
        cambio.Should().BeTrue();
        resultado.Version.Should().Be(versionAntes + 1);
        resultado.CantidadEvaluacionesValidas.Should().Be(3);
        resultado.PuntajeConsolidado.Should().Be(83.33m);
        resultado.DiferenciaEntreEvaluadores.Should().Be(25.00m);
        resultado.AlertaDiscrepancia.Should().BeTrue();
        resultado.DiscrepanciaRevisada.Should().BeFalse();
        resultado.ComentarioRevisionDiscrepancia.Should().BeNull();
        resultado.RevisadoPorUsuarioId.Should().BeNull();
        resultado.FechaRevisionDiscrepancia.Should().BeNull();
        resultado.FechaConsolidacion.Should().Be(new DateTimeOffset(2026, 11, 26, 17, 0, 0, TimeSpan.Zero));
        resultado.UsuarioModificacionId.Should().Be(otroCoordinadorId);
    }

    // HU 9.1 (RF-09): Recalcular que reduce diferencia por debajo del umbral desactiva alerta y limpia revisión.
    [Fact]
    public void Recalcular_CuandoDiferenciaBajaDelUmbral_DesactivaAlertaYLimpiarRevision()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var resultado = ResultadoConsolidadoMother.ProvisionalConDiscrepanciaRevisada(
            convocatoriaId,
            postulacionId,
            puntaje: 82.50m,
            diferencia: 25.00m,
            fechaConsolidacion: _fechaCaracas);
        var nuevoCalculo = ResultadoConsolidadoMother.CalculoMultiEvaluador(
            convocatoriaId,
            postulacionId,
            puntaje: 86.00m,
            diferencia: 12.00m,
            alerta: false);

        // Act
        var cambio = resultado.Recalcular(nuevoCalculo, _fechaCaracas.AddHours(2), UsuarioSistema.Id);

        // Assert
        cambio.Should().BeTrue();
        resultado.AlertaDiscrepancia.Should().BeFalse();
        resultado.DiscrepanciaRevisada.Should().BeFalse();
        resultado.ComentarioRevisionDiscrepancia.Should().BeNull();
        resultado.RevisadoPorUsuarioId.Should().BeNull();
        resultado.FechaRevisionDiscrepancia.Should().BeNull();
    }

    // HU 9.1 (RF-09): Recalcular con postulación discordante rechaza con ConsolidacionInvalidaException.
    [Fact]
    public void Recalcular_ConPostulacionDiscordante_LanzaConsolidacionInvalida()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var resultado = ResultadoConsolidadoMother.Provisional(convocatoriaId: convocatoriaId);
        var calculoOtraPostulacion = ResultadoConsolidadoMother.CalculoMultiEvaluador(
            convocatoriaId: convocatoriaId,
            postulacionId: UuidV7.Nuevo());

        // Act
        var accion = () => resultado.Recalcular(calculoOtraPostulacion, _fechaCaracas.AddHours(1), UsuarioSistema.Id);

        // Assert
        accion.Should().Throw<ConsolidacionInvalidaException>()
            .Which.Should().Match<ConsolidacionInvalidaException>(ex =>
                ex.Codigo == ConsolidacionInvalidaException.CodigoError && ex.EstadoHttp == 422);
    }

    // HU 9.1 (RF-09): Recalcular con convocatoria discordante rechaza con ConsolidacionInvalidaException.
    [Fact]
    public void Recalcular_ConConvocatoriaDiscordante_LanzaConsolidacionInvalida()
    {
        // Arrange
        var postulacionId = UuidV7.Nuevo();
        var resultado = ResultadoConsolidadoMother.Provisional(postulacionId: postulacionId);
        var calculoOtraConvocatoria = ResultadoConsolidadoMother.CalculoMultiEvaluador(
            convocatoriaId: UuidV7.Nuevo(),
            postulacionId: postulacionId);

        // Act
        var accion = () => resultado.Recalcular(calculoOtraConvocatoria, _fechaCaracas.AddHours(1), UsuarioSistema.Id);

        // Assert
        accion.Should().Throw<ConsolidacionInvalidaException>()
            .Which.Should().Match<ConsolidacionInvalidaException>(ex =>
                ex.Codigo == ConsolidacionInvalidaException.CodigoError && ex.EstadoHttp == 422);
    }

    // HU 9.1 (RF-09): Recalcular con cálculo nulo, fecha default o actor vacío lanza excepción de argumento.
    [Fact]
    public void Recalcular_ConCalculoNulo_LanzaArgumentNullException()
    {
        // Arrange
        var resultado = ResultadoConsolidadoMother.Provisional();

        // Act
        var accion = () => resultado.Recalcular(null!, _fechaCaracas, UsuarioSistema.Id);

        // Assert
        accion.Should().Throw<ArgumentNullException>();
    }

    // HU 9.1 (RF-09): Recalcular con fecha default lanza ArgumentException.
    [Fact]
    public void Recalcular_ConFechaPorDefecto_LanzaArgumentException()
    {
        // Arrange
        var resultado = ResultadoConsolidadoMother.Provisional();
        var calculo = ResultadoConsolidadoMother.CalculoMultiEvaluador(resultado.ConvocatoriaId, resultado.PostulacionId);

        // Act
        var accion = () => resultado.Recalcular(calculo, default, UsuarioSistema.Id);

        // Assert
        accion.Should().Throw<ArgumentException>();
    }

    // HU 9.1 (RF-09): Recalcular con usuario actor vacío lanza ArgumentException.
    [Fact]
    public void Recalcular_ConUsuarioActorVacio_LanzaArgumentException()
    {
        // Arrange
        var resultado = ResultadoConsolidadoMother.Provisional();
        var calculo = ResultadoConsolidadoMother.CalculoMultiEvaluador(resultado.ConvocatoriaId, resultado.PostulacionId);

        // Act
        var accion = () => resultado.Recalcular(calculo, _fechaCaracas, Guid.Empty);

        // Assert
        accion.Should().Throw<ArgumentException>();
    }

    // HU 9.1 (RF-09): Marcar discrepancia revisada con longitud en los bordes exactos (10 y 1000) normaliza comentario y fecha UTC.
    [Theory]
    [InlineData(10)]
    [InlineData(1000)]
    public void MarcarDiscrepanciaRevisada_ConComentarioEnLimites_NormalizaComentarioYFechaUtc(int longitudExacta)
    {
        // Arrange
        var coordinadorId = UuidV7.Nuevo();
        var resultado = ResultadoConsolidadoMother.ProvisionalConDiscrepancia(fechaConsolidacion: _fechaCaracas);
        var comentarioEsperado = new string('R', longitudExacta);
        var fechaRevision = new DateTimeOffset(2026, 11, 26, 15, 30, 0, TimeSpan.FromHours(-4));

        // Act
        resultado.MarcarDiscrepanciaRevisada($"  {comentarioEsperado}  ", fechaRevision, coordinadorId);

        // Assert
        resultado.DiscrepanciaRevisada.Should().BeTrue();
        resultado.ComentarioRevisionDiscrepancia.Should().Be(comentarioEsperado);
        resultado.RevisadoPorUsuarioId.Should().Be(coordinadorId);
        resultado.FechaRevisionDiscrepancia.Should().Be(new DateTimeOffset(2026, 11, 26, 19, 30, 0, TimeSpan.Zero));
        resultado.FechaRevisionDiscrepancia!.Value.Offset.Should().Be(TimeSpan.Zero);
        resultado.Version.Should().Be(2);
        resultado.UsuarioModificacionId.Should().Be(coordinadorId);
    }

    // HU 9.1 (RF-09): Marcar discrepancia revisada sin alerta activa rechaza con DiscrepanciaNoDetectadaException (422).
    [Fact]
    public void MarcarDiscrepanciaRevisada_SinAlertaActiva_LanzaDiscrepanciaNoDetectada()
    {
        // Arrange
        var resultado = ResultadoConsolidadoMother.Provisional(alerta: false, fechaConsolidacion: _fechaCaracas);

        // Act
        var accion = () => resultado.MarcarDiscrepanciaRevisada(
            "Intento de revisar sin alerta activa.",
            _fechaCaracas.AddHours(1),
            UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<DiscrepanciaNoDetectadaException>()
            .Which.Should().Match<DiscrepanciaNoDetectadaException>(ex =>
                ex.Codigo == DiscrepanciaNoDetectadaException.CodigoError && ex.EstadoHttp == 422);
        resultado.DiscrepanciaRevisada.Should().BeFalse();
        resultado.Version.Should().Be(1);
    }

    // HU 9.1 (RF-09): Marcar discrepancia cuando ya fue revisada rechaza con DiscrepanciaYaRevisadaException (409).
    [Fact]
    public void MarcarDiscrepanciaRevisada_CuandoYaFueRevisada_LanzaDiscrepanciaYaRevisada()
    {
        // Arrange
        var coordinadorId = UuidV7.Nuevo();
        var resultado = ResultadoConsolidadoMother.ProvisionalConDiscrepanciaRevisada(
            comentario: "Comentario original verificado.",
            fechaConsolidacion: _fechaCaracas,
            revisorId: coordinadorId);

        // Act
        var accion = () => resultado.MarcarDiscrepanciaRevisada(
            "Intento de sobrescribir la revisión original.",
            _fechaCaracas.AddHours(2),
            UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<DiscrepanciaYaRevisadaException>()
            .Which.Should().Match<DiscrepanciaYaRevisadaException>(ex =>
                ex.Codigo == DiscrepanciaYaRevisadaException.CodigoError && ex.EstadoHttp == 409);
        resultado.ComentarioRevisionDiscrepancia.Should().Be("Comentario original verificado.");
        resultado.RevisadoPorUsuarioId.Should().Be(coordinadorId);
        resultado.Version.Should().Be(2);
    }

    // HU 9.1 (RF-09): Comentario nulo, vacío, espacios o menor al mínimo (9) lanza ComentarioRevisionDiscrepanciaInvalidoException.
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("         ")]
    [InlineData("123456789")]
    [InlineData("   123456789   ")]
    public void MarcarDiscrepanciaRevisada_ConComentarioInvalidoOCorto_LanzaComentarioInvalido(string? comentarioInvalido)
    {
        // Arrange
        var resultado = ResultadoConsolidadoMother.ProvisionalConDiscrepancia(fechaConsolidacion: _fechaCaracas);

        // Act
        var accion = () => resultado.MarcarDiscrepanciaRevisada(
            comentarioInvalido!,
            _fechaCaracas.AddHours(1),
            UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<ComentarioRevisionDiscrepanciaInvalidoException>()
            .Which.Should().Match<ComentarioRevisionDiscrepanciaInvalidoException>(ex =>
                ex.Codigo == ComentarioRevisionDiscrepanciaInvalidoException.CodigoError && ex.EstadoHttp == 422);
        resultado.DiscrepanciaRevisada.Should().BeFalse();
    }

    // HU 9.1 (RF-09): Comentario superior a 1000 caracteres lanza ComentarioRevisionDiscrepanciaInvalidoException (422).
    [Fact]
    public void MarcarDiscrepanciaRevisada_ConComentarioSuperiorAMilCaracteres_LanzaComentarioInvalido()
    {
        // Arrange
        var resultado = ResultadoConsolidadoMother.ProvisionalConDiscrepancia(fechaConsolidacion: _fechaCaracas);
        var comentarioExcesivo = new string('X', ResultadoConsolidadoRanking.LongitudMaximaComentarioRevision + 1);

        // Act
        var accion = () => resultado.MarcarDiscrepanciaRevisada(
            comentarioExcesivo,
            _fechaCaracas.AddHours(1),
            UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<ComentarioRevisionDiscrepanciaInvalidoException>()
            .Which.Should().Match<ComentarioRevisionDiscrepanciaInvalidoException>(ex =>
                ex.Codigo == ComentarioRevisionDiscrepanciaInvalidoException.CodigoError && ex.EstadoHttp == 422);
    }

    // HU 9.1 (RF-09): Marcar discrepancia con fecha default o usuario vacío lanza ArgumentException.
    [Fact]
    public void MarcarDiscrepanciaRevisada_ConFechaPorDefecto_LanzaArgumentException()
    {
        // Arrange
        var resultado = ResultadoConsolidadoMother.ProvisionalConDiscrepancia();

        // Act
        var accion = () => resultado.MarcarDiscrepanciaRevisada("Comentario válido suficiente", default, UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<ArgumentException>();
    }

    // HU 9.1 (RF-09): Marcar discrepancia con revisor vacío lanza ArgumentException.
    [Fact]
    public void MarcarDiscrepanciaRevisada_ConUsuarioRevisorVacio_LanzaArgumentException()
    {
        // Arrange
        var resultado = ResultadoConsolidadoMother.ProvisionalConDiscrepancia();

        // Act
        var accion = () => resultado.MarcarDiscrepanciaRevisada("Comentario válido suficiente", _fechaCaracas, Guid.Empty);

        // Assert
        accion.Should().Throw<ArgumentException>();
    }

    // HU 9.2 (RF-09 / RN-POS-06): Confirmar ranking dentro de cupo transiciona a CONFIRMADO, normaliza fecha UTC y habilita adjudicabilidad.
    [Fact]
    public void ConfirmarRanking_DentroDeCupo_TransicionaAConfirmadoYEsAdjudicable()
    {
        // Arrange
        var coordinadorId = UuidV7.Nuevo();
        var resultado = ResultadoConsolidadoMother.Provisional(puntaje: 94.00m, fechaConsolidacion: _fechaCaracas);
        var fechaConfirmacion = new DateTimeOffset(2026, 11, 26, 18, 30, 0, TimeSpan.FromHours(-4));

        // Act
        resultado.ConfirmarRanking(
            posicionRanking: 1,
            montoEstimadoBeca: 1500.00m,
            clasificacion: ClasificacionRanking.DentroDeCupo,
            fechaConfirmacion: fechaConfirmacion,
            usuarioConfirmadorId: coordinadorId);

        // Assert
        resultado.EstadoConfirmacionRanking.Should().Be(EstadoRanking.Confirmado);
        resultado.PosicionRanking.Should().Be(1);
        resultado.MontoEstimadoBeca.Should().Be(1500.00m);
        resultado.Clasificacion.Should().Be(ClasificacionRanking.DentroDeCupo);
        resultado.FechaConfirmacionRanking.Should().Be(new DateTimeOffset(2026, 11, 26, 22, 30, 0, TimeSpan.Zero));
        resultado.FechaConfirmacionRanking!.Value.Offset.Should().Be(TimeSpan.Zero);
        resultado.ConfirmadoPorUsuarioId.Should().Be(coordinadorId);
        resultado.EsAdjudicable.Should().BeTrue();
        resultado.Version.Should().Be(2);
        resultado.UsuarioModificacionId.Should().Be(coordinadorId);
    }

    // HU 9.2 (RF-09): Confirmar ranking en lista de espera transiciona a CONFIRMADO pero mantiene EsAdjudicable en false.
    [Fact]
    public void ConfirmarRanking_EnListaDeEspera_TransicionaAConfirmadoYNoEsAdjudicable()
    {
        // Arrange
        var coordinadorId = UuidV7.Nuevo();
        var resultado = ResultadoConsolidadoMother.Provisional(puntaje: 78.00m, fechaConsolidacion: _fechaCaracas);
        var fechaConfirmacion = _fechaCaracas.AddHours(3);

        // Act
        resultado.ConfirmarRanking(
            posicionRanking: 4,
            montoEstimadoBeca: 1200.50m,
            clasificacion: ClasificacionRanking.ListaDeEspera,
            fechaConfirmacion: fechaConfirmacion,
            usuarioConfirmadorId: coordinadorId);

        // Assert
        resultado.EstadoConfirmacionRanking.Should().Be(EstadoRanking.Confirmado);
        resultado.PosicionRanking.Should().Be(4);
        resultado.MontoEstimadoBeca.Should().Be(1200.50m);
        resultado.Clasificacion.Should().Be(ClasificacionRanking.ListaDeEspera);
        resultado.FechaConfirmacionRanking.Should().Be(new DateTimeOffset(2026, 11, 26, 17, 0, 0, TimeSpan.Zero));
        resultado.ConfirmadoPorUsuarioId.Should().Be(coordinadorId);
        resultado.EsAdjudicable.Should().BeFalse();
        resultado.Version.Should().Be(2);
    }

    // HU 9.2 (RF-09): Precedencia — en estado CONFIRMADO se bloquea reconfirmación antes de validar parámetros.
    [Fact]
    public void ConfirmarRanking_CuandoYaEstaConfirmado_LanzaRankingYaConfirmadoYNoAlteraEstado()
    {
        // Arrange
        var coordinadorOriginal = UuidV7.Nuevo();
        var resultado = ResultadoConsolidadoMother.Confirmado(
            posicionRanking: 2,
            montoEstimadoBeca: 1000.00m,
            confirmadorId: coordinadorOriginal);

        // Act
        var accion = () => resultado.ConfirmarRanking(
            posicionRanking: 0,
            montoEstimadoBeca: -10.00m,
            clasificacion: (ClasificacionRanking)999,
            fechaConfirmacion: _fechaCaracas.AddHours(5),
            usuarioConfirmadorId: UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<RankingYaConfirmadoException>()
            .Which.Should().Match<RankingYaConfirmadoException>(ex =>
                ex.Codigo == RankingYaConfirmadoException.CodigoError && ex.EstadoHttp == 409);
        resultado.PosicionRanking.Should().Be(2);
        resultado.ConfirmadoPorUsuarioId.Should().Be(coordinadorOriginal);
        resultado.Version.Should().Be(2);
    }

    // HU 9.2 (RF-09): En estado CONFIRMADO se bloquea el recálculo de consolidación con RankingYaConfirmadoException (409).
    [Fact]
    public void Recalcular_CuandoRankingEstaConfirmado_LanzaRankingYaConfirmado()
    {
        // Arrange
        var resultado = ResultadoConsolidadoMother.Confirmado(conDiscrepancia: true);
        var nuevoCalculo = ResultadoConsolidadoMother.CalculoMultiEvaluador(
            resultado.ConvocatoriaId,
            resultado.PostulacionId,
            puntaje: 95.00m);

        // Act
        var accion = () => resultado.Recalcular(nuevoCalculo, _fechaCaracas.AddHours(5), UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<RankingYaConfirmadoException>()
            .Which.Should().Match<RankingYaConfirmadoException>(ex =>
                ex.Codigo == RankingYaConfirmadoException.CodigoError && ex.EstadoHttp == 409);
    }

    // HU 9.2 (RF-09): Precedencia — en estado CONFIRMADO se bloquea revisión de discrepancia incluso si no hubiera alerta o comentario fuera inválido.
    [Fact]
    public void MarcarDiscrepanciaRevisada_CuandoRankingEstaConfirmado_LanzaRankingYaConfirmado()
    {
        // Arrange
        var resultado = ResultadoConsolidadoMother.Confirmado(conDiscrepancia: false);

        // Act
        var accion = () => resultado.MarcarDiscrepanciaRevisada(
            "corto",
            _fechaCaracas.AddHours(5),
            UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<RankingYaConfirmadoException>()
            .Which.Should().Match<RankingYaConfirmadoException>(ex =>
                ex.Codigo == RankingYaConfirmadoException.CodigoError && ex.EstadoHttp == 409);
    }

    // HU 9.2 (RF-09): Confirmar ranking con posición, monto o clasificación inválidos lanza RankingInvalidoException (422) sin mutar estado.
    [Theory]
    [InlineData(0, 1000.00, ClasificacionRanking.DentroDeCupo)]
    [InlineData(-1, 1000.00, ClasificacionRanking.DentroDeCupo)]
    [InlineData(1, 0.00, ClasificacionRanking.DentroDeCupo)]
    [InlineData(1, -50.00, ClasificacionRanking.DentroDeCupo)]
    [InlineData(1, 1000.123, ClasificacionRanking.DentroDeCupo)]
    [InlineData(1, 1000.00, (ClasificacionRanking)999)]
    public void ConfirmarRanking_ConParametrosDeNegocioInvalidos_LanzaRankingInvalidoYPreservaProvisional(
        int posicion,
        decimal monto,
        ClasificacionRanking clasificacion)
    {
        // Arrange
        var resultado = ResultadoConsolidadoMother.Provisional(fechaConsolidacion: _fechaCaracas);

        // Act
        var accion = () => resultado.ConfirmarRanking(
            posicion,
            monto,
            clasificacion,
            _fechaCaracas.AddHours(1),
            UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<RankingInvalidoException>()
            .Which.Should().Match<RankingInvalidoException>(ex =>
                ex.Codigo == RankingInvalidoException.CodigoError && ex.EstadoHttp == 422);
        resultado.EstadoConfirmacionRanking.Should().Be(EstadoRanking.Provisional);
        resultado.PosicionRanking.Should().BeNull();
        resultado.MontoEstimadoBeca.Should().BeNull();
        resultado.Clasificacion.Should().BeNull();
        resultado.FechaConfirmacionRanking.Should().BeNull();
        resultado.ConfirmadoPorUsuarioId.Should().BeNull();
        resultado.Version.Should().Be(1);
    }

    // HU 9.2 (RF-09): Confirmar ranking con fecha default lanza ArgumentException.
    [Fact]
    public void ConfirmarRanking_ConFechaPorDefecto_LanzaArgumentException()
    {
        // Arrange
        var resultado = ResultadoConsolidadoMother.Provisional();

        // Act
        var accion = () => resultado.ConfirmarRanking(
            1,
            1000.00m,
            ClasificacionRanking.DentroDeCupo,
            default,
            UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<ArgumentException>();
    }

    // HU 9.2 (RF-09): Confirmar ranking con usuario confirmador vacío lanza ArgumentException.
    [Fact]
    public void ConfirmarRanking_ConUsuarioConfirmadorVacio_LanzaArgumentException()
    {
        // Arrange
        var resultado = ResultadoConsolidadoMother.Provisional();

        // Act
        var accion = () => resultado.ConfirmarRanking(
            1,
            1000.00m,
            ClasificacionRanking.DentroDeCupo,
            _fechaCaracas.AddHours(1),
            Guid.Empty);

        // Assert
        accion.Should().Throw<ArgumentException>();
    }
}
