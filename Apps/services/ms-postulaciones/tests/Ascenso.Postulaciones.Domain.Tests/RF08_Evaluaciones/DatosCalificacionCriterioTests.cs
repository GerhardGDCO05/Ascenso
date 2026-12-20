using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Evaluaciones.ObjetosValor;
using Ascenso.Postulaciones.Domain.Excepciones;
using FluentAssertions;

namespace Ascenso.Postulaciones.Domain.Tests.RF08_Evaluaciones;

// RF-08 (HU 8.1): Objeto de valor DatosCalificacionCriterio — igualdad estructural, normalización y validación de precisión.
public sealed class DatosCalificacionCriterioTests
{
    // HU 8.1 (RF-08 / RN-POS-05): Construir datos válidos recorta espacios del comentario y preserva el puntaje exacto.
    [Fact]
    public void Crear_ConDatosValidosYEspaciosLaterales_NormalizaComentarioYConservaPuntaje()
    {
        // Arrange
        var criterioId = UuidV7.Nuevo();

        // Act
        var datos = new DatosCalificacionCriterio(criterioId, 18.75m, "  Buen sustento técnico.  ");

        // Assert
        datos.Should().BeAssignableTo<ValueObject>();
        datos.CriterioEvaluacionId.Should().Be(criterioId);
        datos.PuntajeAsignado.Should().Be(18.75m);
        datos.Comentario.Should().Be("Buen sustento técnico.");
    }

    // HU 8.1 (RF-08 / RN-POS-05): Un comentario nulo, vacío o solo espacios se normaliza a nulo.
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   \t\r\n  ")]
    public void Crear_ConComentarioVacioOEspacios_NormalizaComentarioANulo(string? comentario)
    {
        // Arrange
        var criterioId = UuidV7.Nuevo();

        // Act
        var datos = new DatosCalificacionCriterio(criterioId, 10.00m, comentario);

        // Assert
        datos.Comentario.Should().BeNull();
    }

    // HU 8.1 (RF-08 / RN-POS-05): Un comentario con exactamente 1000 caracteres útiles (tras Trim) es aceptado.
    [Fact]
    public void Crear_ConComentarioEnLongitudMaximaExacta_AceptaLimiteDe1000Caracteres()
    {
        // Arrange
        var criterioId = UuidV7.Nuevo();
        var comentarioLimite = new string('a', DatosCalificacionCriterio.LongitudMaximaComentario);

        // Act
        var datos = new DatosCalificacionCriterio(criterioId, 5.5m, $"  {comentarioLimite}  ");

        // Assert
        datos.Comentario.Should().Be(comentarioLimite);
    }

    // HU 8.1 (RF-08 / RN-POS-05): Un criterio con identificador vacío es rechazado con EVALUACION_INVALIDA (422).
    [Fact]
    public void Crear_ConCriterioIdVacio_LanzaEvaluacionInvalida()
    {
        // Arrange & Act
        var accion = () => new DatosCalificacionCriterio(Guid.Empty, 10.00m, "Comentario");

        // Assert
        accion.Should().Throw<EvaluacionInvalidaException>()
            .Which.Should().Match<EvaluacionInvalidaException>(ex =>
                ex.Codigo == EvaluacionInvalidaException.CodigoError && ex.EstadoHttp == 422);
    }

    // HU 8.1 (RF-08 / RN-POS-05): Puntajes con más de dos decimales son rechazados con EVALUACION_INVALIDA (422).
    [Theory]
    [InlineData(10.123)]
    [InlineData(0.001)]
    [InlineData(19.9999)]
    public void Crear_ConPuntajeConMasDeDosDecimales_LanzaEvaluacionInvalida(decimal puntaje)
    {
        // Arrange
        var criterioId = UuidV7.Nuevo();

        // Act
        var accion = () => new DatosCalificacionCriterio(criterioId, puntaje, null);

        // Assert
        accion.Should().Throw<EvaluacionInvalidaException>()
            .Which.Should().Match<EvaluacionInvalidaException>(ex =>
                ex.Codigo == EvaluacionInvalidaException.CodigoError && ex.EstadoHttp == 422);
    }

    // HU 8.1 (RF-08 / RN-POS-05): Un comentario que supera 1000 caracteres es rechazado con EVALUACION_INVALIDA (422).
    [Fact]
    public void Crear_ConComentarioQueExcedeLongitudMaxima_LanzaEvaluacionInvalida()
    {
        // Arrange
        var criterioId = UuidV7.Nuevo();
        var comentarioExcedido = new string('x', DatosCalificacionCriterio.LongitudMaximaComentario + 1);

        // Act
        var accion = () => new DatosCalificacionCriterio(criterioId, 10.00m, comentarioExcedido);

        // Assert
        accion.Should().Throw<EvaluacionInvalidaException>()
            .Which.Should().Match<EvaluacionInvalidaException>(ex =>
                ex.Codigo == EvaluacionInvalidaException.CodigoError && ex.EstadoHttp == 422);
    }

    // HU 8.1 (RF-08 / RN-POS-05): Dos instancias con los mismos valores normalizados son iguales por valor.
    [Fact]
    public void IgualdadPorValor_ConMismosDatosNormalizados_SonIguales()
    {
        // Arrange
        var criterioId = UuidV7.Nuevo();
        var primero = new DatosCalificacionCriterio(criterioId, 15.50m, "  Excelente  ");
        var segundo = new DatosCalificacionCriterio(criterioId, 15.50m, "Excelente");

        // Act & Assert
        primero.Should().Be(segundo);
        (primero == segundo).Should().BeTrue();
        primero.GetHashCode().Should().Be(segundo.GetHashCode());
    }
}
