using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Consolidacion.ObjetosValor;
using Ascenso.Postulaciones.Domain.Consolidacion.Servicios;
using Ascenso.Postulaciones.Domain.Evaluaciones.Agregados;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Tests.ObjectMothers;
using FluentAssertions;

namespace Ascenso.Postulaciones.Domain.Tests.RF09_Consolidacion;

// RF-09 (HU 9.1): Servicio de dominio ServicioCalculoConsolidacion — promedio, redondeo AwayFromZero, discrepancias y excepción de evaluador único.
public sealed class ServicioCalculoConsolidacionTests
{
    // HU 9.1 (RF-09): Dos evaluadores con diferencia menor al umbral producen promedio exacto sin alerta.
    [Fact]
    public void Calcular_ConDosEvaluadoresBajoUmbral_CalculaPromedioSinAlerta()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var evaluaciones = new[]
        {
            ResultadoConsolidadoMother.EvaluacionDefinitiva(convocatoriaId, postulacionId, UuidV7.Nuevo(), 80.00m),
            ResultadoConsolidadoMother.EvaluacionDefinitiva(convocatoriaId, postulacionId, UuidV7.Nuevo(), 90.00m)
        };

        // Act
        var resultado = ServicioCalculoConsolidacion.Calcular(
            postulacionId,
            evaluaciones,
            excepcionEvaluadorUnico: null,
            ParametrosConsolidacion.PorDefecto);

        // Assert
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
    }

    // HU 9.1 (RF-09): Tres evaluadores calculan promedio redondeado con AwayFromZero y diferencia entre extremos.
    [Fact]
    public void Calcular_ConTresEvaluadores_CalculaPromedioRedondeadoYExtremos()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var evaluaciones = new[]
        {
            ResultadoConsolidadoMother.EvaluacionDefinitiva(convocatoriaId, postulacionId, UuidV7.Nuevo(), 80.00m),
            ResultadoConsolidadoMother.EvaluacionDefinitiva(convocatoriaId, postulacionId, UuidV7.Nuevo(), 80.01m),
            ResultadoConsolidadoMother.EvaluacionDefinitiva(convocatoriaId, postulacionId, UuidV7.Nuevo(), 80.01m)
        };

        // Act
        var resultado = ServicioCalculoConsolidacion.Calcular(
            postulacionId,
            evaluaciones,
            excepcionEvaluadorUnico: null,
            ParametrosConsolidacion.PorDefecto);

        // Assert
        resultado.CantidadEvaluacionesValidas.Should().Be(3);
        resultado.PuntajeConsolidado.Should().Be(80.01m);
        resultado.DiferenciaEntreEvaluadores.Should().Be(0.01m);
        resultado.AlertaDiscrepancia.Should().BeFalse();
    }

    // HU 9.1 (RF-09): Punto medio exacto (80.005) redondea con MidpointRounding.AwayFromZero hacia 80.01.
    [Fact]
    public void Calcular_ConPromedioEnPuntoMedioExacto_RedondeaAwayFromZero()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var evaluaciones = new[]
        {
            ResultadoConsolidadoMother.EvaluacionDefinitiva(convocatoriaId, postulacionId, UuidV7.Nuevo(), 80.00m),
            ResultadoConsolidadoMother.EvaluacionDefinitiva(convocatoriaId, postulacionId, UuidV7.Nuevo(), 80.01m)
        };

        // Act
        var resultado = ServicioCalculoConsolidacion.Calcular(
            postulacionId,
            evaluaciones,
            excepcionEvaluadorUnico: null,
            ParametrosConsolidacion.PorDefecto);

        // Assert
        resultado.PuntajeConsolidado.Should().Be(80.01m);
    }

    // HU 9.1 (RF-09): Diferencia estrictamente superior al umbral (20.01 > 20.00) activa la alerta de discrepancia.
    [Fact]
    public void Calcular_CuandoDiferenciaSuperaUmbral_ActivaAlertaDiscrepancia()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var evaluaciones = new[]
        {
            ResultadoConsolidadoMother.EvaluacionDefinitiva(convocatoriaId, postulacionId, UuidV7.Nuevo(), 60.00m),
            ResultadoConsolidadoMother.EvaluacionDefinitiva(convocatoriaId, postulacionId, UuidV7.Nuevo(), 80.01m)
        };

        // Act
        var resultado = ServicioCalculoConsolidacion.Calcular(
            postulacionId,
            evaluaciones,
            excepcionEvaluadorUnico: null,
            ParametrosConsolidacion.PorDefecto);

        // Assert
        resultado.PuntajeConsolidado.Should().Be(70.01m);
        resultado.DiferenciaEntreEvaluadores.Should().Be(20.01m);
        resultado.UmbralDiscrepanciaAplicado.Should().Be(20.00m);
        resultado.AlertaDiscrepancia.Should().BeTrue();
    }

    // HU 9.1 (RF-09): Con tres evaluadores, la discrepancia se mide por la diferencia entre mínimo y máximo.
    [Fact]
    public void Calcular_ConTresEvaluadoresConDiscrepanciaEnExtremos_ActivaAlerta()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var evaluaciones = new[]
        {
            ResultadoConsolidadoMother.EvaluacionDefinitiva(convocatoriaId, postulacionId, UuidV7.Nuevo(), 72.00m),
            ResultadoConsolidadoMother.EvaluacionDefinitiva(convocatoriaId, postulacionId, UuidV7.Nuevo(), 55.00m),
            ResultadoConsolidadoMother.EvaluacionDefinitiva(convocatoriaId, postulacionId, UuidV7.Nuevo(), 81.00m)
        };

        // Act
        var resultado = ServicioCalculoConsolidacion.Calcular(
            postulacionId,
            evaluaciones,
            excepcionEvaluadorUnico: null,
            ParametrosConsolidacion.PorDefecto);

        // Assert
        resultado.PuntajeConsolidado.Should().Be(69.33m);
        resultado.DiferenciaEntreEvaluadores.Should().Be(26.00m);
        resultado.AlertaDiscrepancia.Should().BeTrue();
    }

    // HU 9.1 (RF-09): Límite exacto — diferencia igual al umbral (20.00 == 20.00) NO activa alerta de discrepancia.
    [Fact]
    public void Calcular_CuandoDiferenciaEsIgualAlUmbral_NoActivaAlerta()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var evaluaciones = new[]
        {
            ResultadoConsolidadoMother.EvaluacionDefinitiva(convocatoriaId, postulacionId, UuidV7.Nuevo(), 65.00m),
            ResultadoConsolidadoMother.EvaluacionDefinitiva(convocatoriaId, postulacionId, UuidV7.Nuevo(), 85.00m)
        };

        // Act
        var resultado = ServicioCalculoConsolidacion.Calcular(
            postulacionId,
            evaluaciones,
            excepcionEvaluadorUnico: null,
            ParametrosConsolidacion.PorDefecto);

        // Assert
        resultado.PuntajeConsolidado.Should().Be(75.00m);
        resultado.DiferenciaEntreEvaluadores.Should().Be(20.00m);
        resultado.AlertaDiscrepancia.Should().BeFalse();
    }

    // HU 9.1 (RF-09 / RN-POS-04): Una evaluación definitiva con excepción de evaluador único autorizada consolida sin alerta.
    [Fact]
    public void Calcular_ConUnaEvaluacionYExcepcionAutorizada_ConsolidaConExcepcion()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var autorizadorId = UuidV7.Nuevo();
        var evaluaciones = new[]
        {
            ResultadoConsolidadoMother.EvaluacionDefinitiva(convocatoriaId, postulacionId, UuidV7.Nuevo(), 88.50m)
        };
        var excepcion = ResultadoConsolidadoMother.ExcepcionEvaluadorUnico(postulacionId, autorizadorId: autorizadorId);

        // Act
        var resultado = ServicioCalculoConsolidacion.Calcular(
            postulacionId,
            evaluaciones,
            excepcion,
            ParametrosConsolidacion.PorDefecto);

        // Assert
        resultado.ExcepcionEvaluadorUnico.Should().BeTrue();
        resultado.JustificacionEvaluadorUnico.Should().Be(excepcion.Justificacion);
        resultado.AutorizadorExcepcionId.Should().Be(autorizadorId);
        resultado.CantidadEvaluacionesValidas.Should().Be(1);
        resultado.PuntajeConsolidado.Should().Be(88.50m);
        resultado.DiferenciaEntreEvaluadores.Should().Be(0.00m);
        resultado.UmbralDiscrepanciaAplicado.Should().Be(20.00m);
        resultado.AlertaDiscrepancia.Should().BeFalse();
    }

    // HU 9.1 (RF-09 / RN-POS-04): Cuando existen dos o más evaluaciones definitivas prevalece modo multi-evaluador aun con excepción previa.
    [Fact]
    public void Calcular_ConDosEvaluacionesYExcepcionPrevia_PrevaleceModoMultiEvaluador()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var evaluaciones = new[]
        {
            ResultadoConsolidadoMother.EvaluacionDefinitiva(convocatoriaId, postulacionId, UuidV7.Nuevo(), 70.00m),
            ResultadoConsolidadoMother.EvaluacionDefinitiva(convocatoriaId, postulacionId, UuidV7.Nuevo(), 95.00m)
        };
        var excepcion = ResultadoConsolidadoMother.ExcepcionEvaluadorUnico(postulacionId);

        // Act
        var resultado = ServicioCalculoConsolidacion.Calcular(
            postulacionId,
            evaluaciones,
            excepcion,
            ParametrosConsolidacion.PorDefecto);

        // Assert
        resultado.ExcepcionEvaluadorUnico.Should().BeFalse();
        resultado.JustificacionEvaluadorUnico.Should().BeNull();
        resultado.AutorizadorExcepcionId.Should().BeNull();
        resultado.CantidadEvaluacionesValidas.Should().Be(2);
        resultado.PuntajeConsolidado.Should().Be(82.50m);
        resultado.DiferenciaEntreEvaluadores.Should().Be(25.00m);
        resultado.AlertaDiscrepancia.Should().BeTrue();
    }

    // HU 9.1 (RF-09 / RN-POS-04): Una sola evaluación sin excepción autorizada lanza EvaluadoresInsuficientesException (422).
    [Fact]
    public void Calcular_ConUnaEvaluacionSinExcepcion_LanzaEvaluadoresInsuficientes()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var evaluaciones = new[]
        {
            ResultadoConsolidadoMother.EvaluacionDefinitiva(convocatoriaId, postulacionId, UuidV7.Nuevo(), 85.00m)
        };

        // Act
        var accion = () => ServicioCalculoConsolidacion.Calcular(
            postulacionId,
            evaluaciones,
            excepcionEvaluadorUnico: null,
            ParametrosConsolidacion.PorDefecto);

        // Assert
        accion.Should().Throw<EvaluadoresInsuficientesException>()
            .Which.Should().Match<EvaluadoresInsuficientesException>(ex =>
                ex.Codigo == EvaluadoresInsuficientesException.CodigoError && ex.EstadoHttp == 422);
    }

    // HU 9.1 (RF-09): Sin evaluaciones definitivas lanza EvaluadoresInsuficientesException incluso si existe excepción autorizada.
    [Fact]
    public void Calcular_SinEvaluacionesAunConExcepcion_LanzaEvaluadoresInsuficientes()
    {
        // Arrange
        var postulacionId = UuidV7.Nuevo();
        var excepcion = ResultadoConsolidadoMother.ExcepcionEvaluadorUnico(postulacionId);

        // Act
        var accion = () => ServicioCalculoConsolidacion.Calcular(
            postulacionId,
            Array.Empty<Evaluacion>(),
            excepcion,
            ParametrosConsolidacion.PorDefecto);

        // Assert
        accion.Should().Throw<EvaluadoresInsuficientesException>()
            .Which.Should().Match<EvaluadoresInsuficientesException>(ex =>
                ex.Codigo == EvaluadoresInsuficientesException.CodigoError && ex.EstadoHttp == 422);
    }

    // HU 9.1 (RF-09): Argumentos nulos (colección de evaluaciones o parámetros) lanzan ArgumentNullException.
    [Fact]
    public void Calcular_ConColeccionDeEvaluacionesNula_LanzaArgumentNullException()
    {
        // Arrange & Act
        var accion = () => ServicioCalculoConsolidacion.Calcular(
            UuidV7.Nuevo(),
            null!,
            null,
            ParametrosConsolidacion.PorDefecto);

        // Assert
        accion.Should().Throw<ArgumentNullException>();
    }

    // HU 9.1 (RF-09): Parámetros nulos lanzan ArgumentNullException.
    [Fact]
    public void Calcular_ConParametrosNulos_LanzaArgumentNullException()
    {
        // Arrange
        var postulacionId = UuidV7.Nuevo();
        var evaluacion = ResultadoConsolidadoMother.EvaluacionDefinitiva(UuidV7.Nuevo(), postulacionId, UuidV7.Nuevo(), 80.00m);

        // Act
        var accion = () => ServicioCalculoConsolidacion.Calcular(postulacionId, [evaluacion], null, null!);

        // Assert
        accion.Should().Throw<ArgumentNullException>();
    }

    // HU 9.1 (RF-09): Postulación vacía o excepción de otra postulación lanzan ConsolidacionInvalidaException.
    [Fact]
    public void Calcular_ConPostulacionVacia_LanzaConsolidacionInvalida()
    {
        // Arrange
        var evaluacion = ResultadoConsolidadoMother.EvaluacionDefinitiva(UuidV7.Nuevo(), UuidV7.Nuevo(), UuidV7.Nuevo(), 80.00m);

        // Act
        var accion = () => ServicioCalculoConsolidacion.Calcular(
            Guid.Empty,
            [evaluacion],
            null,
            ParametrosConsolidacion.PorDefecto);

        // Assert
        accion.Should().Throw<ConsolidacionInvalidaException>();
    }

    // HU 9.1 (RF-09): Excepción de evaluador único de otra postulación lanza ConsolidacionInvalidaException.
    [Fact]
    public void Calcular_ConExcepcionDeOtraPostulacion_LanzaConsolidacionInvalida()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var evaluacion = ResultadoConsolidadoMother.EvaluacionDefinitiva(convocatoriaId, postulacionId, UuidV7.Nuevo(), 80.00m);
        var excepcionAjena = ResultadoConsolidadoMother.ExcepcionEvaluadorUnico(UuidV7.Nuevo());

        // Act
        var accion = () => ServicioCalculoConsolidacion.Calcular(
            postulacionId,
            [evaluacion],
            excepcionAjena,
            ParametrosConsolidacion.PorDefecto);

        // Assert
        accion.Should().Throw<ConsolidacionInvalidaException>();
    }

    // HU 9.1 (RF-09): Evaluación en estado BORRADOR rechaza consolidación con ConsolidacionInvalidaException.
    [Fact]
    public void Calcular_ConEvaluacionEnBorrador_LanzaConsolidacionInvalida()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var definitiva = ResultadoConsolidadoMother.EvaluacionDefinitiva(convocatoriaId, postulacionId, UuidV7.Nuevo(), 80.00m);
        var borrador = ResultadoConsolidadoMother.EvaluacionBorrador(convocatoriaId, postulacionId, UuidV7.Nuevo(), 85.00m);

        // Act
        var accion = () => ServicioCalculoConsolidacion.Calcular(
            postulacionId,
            [definitiva, borrador],
            null,
            ParametrosConsolidacion.PorDefecto);

        // Assert
        accion.Should().Throw<ConsolidacionInvalidaException>();
    }

    // HU 9.1 (RF-09 / RF-39): Evaluación en estado INVALIDADA_POR_CONFLICTO rechaza consolidación con ConsolidacionInvalidaException.
    [Fact]
    public void Calcular_ConEvaluacionInvalidadaPorConflicto_LanzaConsolidacionInvalida()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var definitiva = ResultadoConsolidadoMother.EvaluacionDefinitiva(convocatoriaId, postulacionId, UuidV7.Nuevo(), 80.00m);
        var invalidada = ResultadoConsolidadoMother.EvaluacionInvalidada(convocatoriaId, postulacionId, UuidV7.Nuevo(), 85.00m);

        // Act
        var accion = () => ServicioCalculoConsolidacion.Calcular(
            postulacionId,
            [definitiva, invalidada],
            null,
            ParametrosConsolidacion.PorDefecto);

        // Assert
        accion.Should().Throw<ConsolidacionInvalidaException>();
    }

    // HU 9.1 (RF-09): Evaluador duplicado en la misma postulación rechaza consolidación con ConsolidacionInvalidaException.
    [Fact]
    public void Calcular_ConEvaluadorDuplicado_LanzaConsolidacionInvalida()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var evaluadorId = UuidV7.Nuevo();
        var eval1 = ResultadoConsolidadoMother.EvaluacionDefinitiva(convocatoriaId, postulacionId, evaluadorId, 80.00m);
        var eval2 = ResultadoConsolidadoMother.EvaluacionDefinitiva(convocatoriaId, postulacionId, evaluadorId, 90.00m);

        // Act
        var accion = () => ServicioCalculoConsolidacion.Calcular(
            postulacionId,
            [eval1, eval2],
            null,
            ParametrosConsolidacion.PorDefecto);

        // Assert
        accion.Should().Throw<ConsolidacionInvalidaException>();
    }

    // HU 9.1 (RF-09): Evaluaciones de convocatorias o postulaciones distintas, o elemento nulo, lanzan ConsolidacionInvalidaException.
    [Fact]
    public void Calcular_ConConvocatoriaDiscordante_LanzaConsolidacionInvalida()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var eval1 = ResultadoConsolidadoMother.EvaluacionDefinitiva(convocatoriaId, postulacionId, UuidV7.Nuevo(), 80.00m);
        var evalOtraConv = ResultadoConsolidadoMother.EvaluacionDefinitiva(UuidV7.Nuevo(), postulacionId, UuidV7.Nuevo(), 85.00m);

        // Act
        var accion = () => ServicioCalculoConsolidacion.Calcular(
            postulacionId,
            [eval1, evalOtraConv],
            null,
            ParametrosConsolidacion.PorDefecto);

        // Assert
        accion.Should().Throw<ConsolidacionInvalidaException>();
    }

    // HU 9.1 (RF-09): Evaluación de otra postulación lanza ConsolidacionInvalidaException.
    [Fact]
    public void Calcular_ConPostulacionDiscordante_LanzaConsolidacionInvalida()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var eval1 = ResultadoConsolidadoMother.EvaluacionDefinitiva(convocatoriaId, postulacionId, UuidV7.Nuevo(), 80.00m);
        var evalOtraPost = ResultadoConsolidadoMother.EvaluacionDefinitiva(convocatoriaId, UuidV7.Nuevo(), UuidV7.Nuevo(), 85.00m);

        // Act
        var accion = () => ServicioCalculoConsolidacion.Calcular(
            postulacionId,
            [eval1, evalOtraPost],
            null,
            ParametrosConsolidacion.PorDefecto);

        // Assert
        accion.Should().Throw<ConsolidacionInvalidaException>();
    }

    // HU 9.1 (RF-09): Elemento nulo en la colección de evaluaciones lanza ConsolidacionInvalidaException.
    [Fact]
    public void Calcular_ConElementoNuloEnEvaluaciones_LanzaConsolidacionInvalida()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var eval1 = ResultadoConsolidadoMother.EvaluacionDefinitiva(convocatoriaId, postulacionId, UuidV7.Nuevo(), 80.00m);

        // Act
        var accion = () => ServicioCalculoConsolidacion.Calcular(
            postulacionId,
            [eval1, null!],
            null,
            ParametrosConsolidacion.PorDefecto);

        // Assert
        accion.Should().Throw<ConsolidacionInvalidaException>();
    }
}
