using Ascenso.Postulaciones.Domain.Asignaciones.Entidades;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Consolidacion.ObjetosValor;
using Ascenso.Postulaciones.Domain.Excepciones;
using FluentAssertions;

namespace Ascenso.Postulaciones.Domain.Tests.RF09_Consolidacion;

// RF-09 (HU 9.1): Value Objects ParametrosConsolidacion y ResultadoCalculoConsolidacion — invariantes, límites e igualdad por valor.
public sealed class ParametrosYCalculoConsolidacionTests
{
    // HU 9.1 (RF-09): ParametrosConsolidacion.PorDefecto expone 2 evaluadores mínimos y 20.00 puntos de umbral.
    [Fact]
    public void ParametrosConsolidacion_PorDefecto_ExponeValoresNormativos()
    {
        // Arrange & Act
        var parametros = ParametrosConsolidacion.PorDefecto;

        // Assert
        parametros.Should().BeAssignableTo<ValueObject>();
        parametros.EvaluadoresMinimosRequeridos.Should().Be(2);
        parametros.UmbralDiscrepanciaPuntos.Should().Be(20.00m);
    }

    // HU 9.1 (RF-09): ParametrosConsolidacion acepta valores válidos en rango e implementa igualdad por valor.
    [Theory]
    [InlineData(2, 0.01)]
    [InlineData(2, 20.00)]
    [InlineData(3, 15.75)]
    [InlineData(5, 100.00)]
    public void CrearParametrosConsolidacion_EnRangoValido_CreaYComparaPorValor(
        int evaluadoresMinimos,
        decimal umbralDiscrepancia)
    {
        // Arrange & Act
        var parametros = new ParametrosConsolidacion(evaluadoresMinimos, umbralDiscrepancia);
        var equivalente = new ParametrosConsolidacion(evaluadoresMinimos, umbralDiscrepancia);

        // Assert
        parametros.EvaluadoresMinimosRequeridos.Should().Be(evaluadoresMinimos);
        parametros.UmbralDiscrepanciaPuntos.Should().Be(umbralDiscrepancia);
        parametros.Should().Be(equivalente);
        parametros.GetHashCode().Should().Be(equivalente.GetHashCode());
    }

    // HU 9.1 (RF-09): ParametrosConsolidacion rechaza evaluadores mínimos menores a 2.
    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    public void CrearParametrosConsolidacion_ConEvaluadoresMenoresADos_LanzaConsolidacionInvalida(
        int evaluadoresInvalidos)
    {
        // Arrange & Act
        var accion = () => new ParametrosConsolidacion(evaluadoresInvalidos, 20.00m);

        // Assert
        accion.Should().Throw<ConsolidacionInvalidaException>()
            .Which.Should().Match<ConsolidacionInvalidaException>(ex =>
                ex.Codigo == ConsolidacionInvalidaException.CodigoError && ex.EstadoHttp == 422);
    }

    // HU 9.1 (RF-09): ParametrosConsolidacion rechaza umbral <= 0, > 100 o con más de 2 decimales.
    [Theory]
    [InlineData(-5.00)]
    [InlineData(0.00)]
    [InlineData(100.01)]
    [InlineData(15.125)]
    [InlineData(20.001)]
    public void CrearParametrosConsolidacion_ConUmbralInvalido_LanzaConsolidacionInvalida(
        decimal umbralInvalido)
    {
        // Arrange & Act
        var accion = () => new ParametrosConsolidacion(2, umbralInvalido);

        // Assert
        accion.Should().Throw<ConsolidacionInvalidaException>()
            .Which.Should().Match<ConsolidacionInvalidaException>(ex =>
                ex.Codigo == ConsolidacionInvalidaException.CodigoError && ex.EstadoHttp == 422);
    }

    // HU 9.1 (RF-09): ResultadoCalculoConsolidacion multi-evaluador válido cumple invariantes e igualdad por valor.
    [Fact]
    public void CrearResultadoCalculo_MultiEvaluadorValido_CreaYComparaPorValor()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();

        // Act
        var resultado = new ResultadoCalculoConsolidacion(
            convocatoriaId,
            postulacionId,
            excepcionEvaluadorUnico: false,
            justificacionEvaluadorUnico: null,
            autorizadorExcepcionId: null,
            cantidadEvaluacionesValidas: 2,
            puntajeConsolidado: 85.00m,
            diferenciaEntreEvaluadores: 25.00m,
            umbralDiscrepanciaAplicado: 20.00m,
            alertaDiscrepancia: true);

        var equivalente = new ResultadoCalculoConsolidacion(
            convocatoriaId,
            postulacionId,
            excepcionEvaluadorUnico: false,
            justificacionEvaluadorUnico: null,
            autorizadorExcepcionId: null,
            cantidadEvaluacionesValidas: 2,
            puntajeConsolidado: 85.00m,
            diferenciaEntreEvaluadores: 25.00m,
            umbralDiscrepanciaAplicado: 20.00m,
            alertaDiscrepancia: true);

        // Assert
        resultado.Should().BeAssignableTo<ValueObject>();
        resultado.ConvocatoriaId.Should().Be(convocatoriaId);
        resultado.PostulacionId.Should().Be(postulacionId);
        resultado.ExcepcionEvaluadorUnico.Should().BeFalse();
        resultado.JustificacionEvaluadorUnico.Should().BeNull();
        resultado.AutorizadorExcepcionId.Should().BeNull();
        resultado.CantidadEvaluacionesValidas.Should().Be(2);
        resultado.PuntajeConsolidado.Should().Be(85.00m);
        resultado.DiferenciaEntreEvaluadores.Should().Be(25.00m);
        resultado.UmbralDiscrepanciaAplicado.Should().Be(20.00m);
        resultado.AlertaDiscrepancia.Should().BeTrue();
        resultado.Should().Be(equivalente);
    }

    // HU 9.1 (RF-09 / RN-POS-04): ResultadoCalculoConsolidacion con excepción de evaluador único normaliza justificación.
    [Fact]
    public void CrearResultadoCalculo_ConExcepcionEvaluadorUnico_NormalizaJustificacion()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var autorizadorId = UuidV7.Nuevo();

        // Act
        var resultado = new ResultadoCalculoConsolidacion(
            convocatoriaId,
            postulacionId,
            excepcionEvaluadorUnico: true,
            justificacionEvaluadorUnico: "  Un único especialista disponible para el área.  ",
            autorizadorExcepcionId: autorizadorId,
            cantidadEvaluacionesValidas: 1,
            puntajeConsolidado: 88.50m,
            diferenciaEntreEvaluadores: 0.00m,
            umbralDiscrepanciaAplicado: 20.00m,
            alertaDiscrepancia: false);

        // Assert
        resultado.ExcepcionEvaluadorUnico.Should().BeTrue();
        resultado.JustificacionEvaluadorUnico.Should().Be("Un único especialista disponible para el área.");
        resultado.AutorizadorExcepcionId.Should().Be(autorizadorId);
        resultado.CantidadEvaluacionesValidas.Should().Be(1);
        resultado.PuntajeConsolidado.Should().Be(88.50m);
        resultado.DiferenciaEntreEvaluadores.Should().Be(0.00m);
        resultado.AlertaDiscrepancia.Should().BeFalse();
    }

    // HU 9.1 (RF-09): ResultadoCalculoConsolidacion rechaza convocatoriaId o postulacionId vacíos.
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void CrearResultadoCalculo_ConIdentificadoresVacios_LanzaConsolidacionInvalida(
        bool convocatoriaVacia,
        bool postulacionVacia)
    {
        // Arrange
        var convocatoriaId = convocatoriaVacia ? Guid.Empty : UuidV7.Nuevo();
        var postulacionId = postulacionVacia ? Guid.Empty : UuidV7.Nuevo();

        // Act
        var accion = () => new ResultadoCalculoConsolidacion(
            convocatoriaId, postulacionId, false, null, null, 2, 80.00m, 10.00m, 20.00m, false);

        // Assert
        accion.Should().Throw<ConsolidacionInvalidaException>();
    }

    // HU 9.1 (RF-09): ResultadoCalculoConsolidacion rechaza puntajes, diferencias o umbrales fuera de escala o con >2 decimales.
    [Theory]
    [InlineData(-0.01, 10.00, 20.00, false)]
    [InlineData(100.01, 10.00, 20.00, false)]
    [InlineData(80.125, 10.00, 20.00, false)]
    [InlineData(80.00, -1.00, 20.00, false)]
    [InlineData(80.00, 100.01, 20.00, true)]
    [InlineData(80.00, 10.125, 20.00, false)]
    [InlineData(80.00, 10.00, 0.00, true)]
    [InlineData(80.00, 10.00, 100.01, false)]
    [InlineData(80.00, 10.00, 20.005, false)]
    public void CrearResultadoCalculo_ConEscalasODecimalesInvalidos_LanzaConsolidacionInvalida(
        decimal puntaje,
        decimal diferencia,
        decimal umbral,
        bool alerta)
    {
        // Arrange & Act
        var accion = () => new ResultadoCalculoConsolidacion(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            excepcionEvaluadorUnico: false,
            justificacionEvaluadorUnico: null,
            autorizadorExcepcionId: null,
            cantidadEvaluacionesValidas: 2,
            puntajeConsolidado: puntaje,
            diferenciaEntreEvaluadores: diferencia,
            umbralDiscrepanciaAplicado: umbral,
            alertaDiscrepancia: alerta);

        // Assert
        accion.Should().Throw<ConsolidacionInvalidaException>();
    }

    // HU 9.1 (RF-09): Modo multi-evaluador rechaza cantidad < 2, justificación presente, autorizador presente o alerta incoherente.
    [Theory]
    [InlineData(1, null, false, 0.00, false)]
    [InlineData(2, "No debería existir", false, 10.00, false)]
    [InlineData(2, null, true, 10.00, false)]
    [InlineData(2, null, false, 25.00, false)]
    [InlineData(2, null, false, 20.00, true)]
    public void CrearResultadoCalculo_MultiEvaluadorIncoherente_LanzaConsolidacionInvalida(
        int cantidad,
        string? justificacion,
        bool incluirAutorizador,
        decimal diferencia,
        bool alerta)
    {
        // Arrange
        Guid? autorizadorId = incluirAutorizador ? UuidV7.Nuevo() : null;

        // Act
        var accion = () => new ResultadoCalculoConsolidacion(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            excepcionEvaluadorUnico: false,
            justificacionEvaluadorUnico: justificacion,
            autorizadorExcepcionId: autorizadorId,
            cantidadEvaluacionesValidas: cantidad,
            puntajeConsolidado: 80.00m,
            diferenciaEntreEvaluadores: diferencia,
            umbralDiscrepanciaAplicado: 20.00m,
            alertaDiscrepancia: alerta);

        // Assert
        accion.Should().Throw<ConsolidacionInvalidaException>();
    }

    // HU 9.1 (RF-09 / RN-POS-04): Modo excepción evaluador único rechaza cantidad != 1, justificación inválida, autorizador ausente, diferencia != 0 o alerta activa.
    [Theory]
    [InlineData(2, "Justificación válida", "valido", 0.00, false)]
    [InlineData(1, "   ", "valido", 0.00, false)]
    [InlineData(1, "Justificación válida", "nulo", 0.00, false)]
    [InlineData(1, "Justificación válida", "vacio", 0.00, false)]
    [InlineData(1, "Justificación válida", "valido", 5.00, false)]
    [InlineData(1, "Justificación válida", "valido", 0.00, true)]
    public void CrearResultadoCalculo_ExcepcionEvaluadorUnicoIncoherente_LanzaConsolidacionInvalida(
        int cantidad,
        string? justificacion,
        string modoAutorizador,
        decimal diferencia,
        bool alerta)
    {
        // Arrange
        Guid? autorizadorId = modoAutorizador switch
        {
            "nulo" => null,
            "vacio" => Guid.Empty,
            _ => UuidV7.Nuevo()
        };

        // Act
        var accion = () => new ResultadoCalculoConsolidacion(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            excepcionEvaluadorUnico: true,
            justificacionEvaluadorUnico: justificacion,
            autorizadorExcepcionId: autorizadorId,
            cantidadEvaluacionesValidas: cantidad,
            puntajeConsolidado: 80.00m,
            diferenciaEntreEvaluadores: diferencia,
            umbralDiscrepanciaAplicado: 20.00m,
            alertaDiscrepancia: alerta);

        // Assert
        accion.Should().Throw<ConsolidacionInvalidaException>();
    }

    // HU 9.1 (RF-09): Modo excepción evaluador único rechaza justificación superior a la longitud máxima permitida.
    [Fact]
    public void CrearResultadoCalculo_ConJustificacionExcepcionExcedida_LanzaConsolidacionInvalida()
    {
        // Arrange
        var justificacionLarga = new string('J', AutorizacionExcepcionEvaluadorUnico.LongitudMaximaJustificacion + 1);

        // Act
        var accion = () => new ResultadoCalculoConsolidacion(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            excepcionEvaluadorUnico: true,
            justificacionEvaluadorUnico: justificacionLarga,
            autorizadorExcepcionId: UuidV7.Nuevo(),
            cantidadEvaluacionesValidas: 1,
            puntajeConsolidado: 80.00m,
            diferenciaEntreEvaluadores: 0.00m,
            umbralDiscrepanciaAplicado: 20.00m,
            alertaDiscrepancia: false);

        // Assert
        accion.Should().Throw<ConsolidacionInvalidaException>();
    }
}
