using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Rubricas.Entidades;
using Ascenso.Postulaciones.Domain.Tests.ObjectMothers;
using FluentAssertions;

namespace Ascenso.Postulaciones.Domain.Tests.RF07_Rubricas;

// RF-07 (HU 7.1): Entidad CriterioEvaluacion — invariantes de rango, decimales, longitudes y CRUD siempre a través de RubricaEvaluacion.
public sealed class CriterioEvaluacionTests
{
    private static readonly DateTimeOffset _fechaOperacion = new(2026, 11, 29, 15, 0, 0, TimeSpan.Zero);

    // HU 7.1 (RF-07 / RN-POS-05): Agregar criterios en borrador asigna orden correlativo, normaliza textos y vincula a la raíz.
    [Fact]
    public void AgregarCriterio_ConDatosValidosYEspaciosLaterales_AsignaOrdenCorrelativoYNormalizaTextos()
    {
        // Arrange
        var rubrica = RubricaEvaluacionMother.EnBorradorSinCriterios();
        var usuarioId = UuidV7.Nuevo();

        // Act
        var primero = rubrica.AgregarCriterio(
            "  Mérito Académico  ",
            "  Promedio ponderado general.  ",
            33.33m,
            0.00m,
            20.00m,
            _fechaOperacion,
            usuarioId);
        var segundo = rubrica.AgregarCriterio(
            "Impacto Social",
            "Servicio comunitario documentado.",
            66.67m,
            0.00m,
            100.00m,
            _fechaOperacion.AddMinutes(1),
            usuarioId);

        // Assert
        primero.Id.Should().NotBe(Guid.Empty);
        primero.RubricaEvaluacionId.Should().Be(rubrica.Id);
        primero.Nombre.Should().Be("Mérito Académico");
        primero.Descripcion.Should().Be("Promedio ponderado general.");
        primero.PesoPorcentual.Should().Be(33.33m);
        primero.PuntajeMinimo.Should().Be(0.00m);
        primero.PuntajeMaximo.Should().Be(20.00m);
        primero.Orden.Should().Be(1);
        segundo.Orden.Should().Be(2);
        rubrica.Criterios.Should().HaveCount(2);
        rubrica.SumaPesos.Should().Be(100.00m);
    }

    // HU 7.1 (RF-07 / RN-POS-05): Los valores límite válidos de peso (0.01 y 100.00) y puntaje (0.00 a 1000.00) son aceptados.
    [Theory]
    [InlineData(0.01, 0.00, 0.01)]
    [InlineData(100.00, 0.00, 1000.00)]
    [InlineData(50.25, 999.99, 1000.00)]
    public void AgregarCriterio_ConValoresLimiteValidos_RegistraCriterioConPrecisionExacta(
        decimal pesoPorcentual,
        decimal puntajeMinimo,
        decimal puntajeMaximo)
    {
        // Arrange
        var rubrica = RubricaEvaluacionMother.EnBorradorSinCriterios();

        // Act
        var criterio = rubrica.AgregarCriterio(
            "Criterio Límite",
            "Descripción válida de criterio límite.",
            pesoPorcentual,
            puntajeMinimo,
            puntajeMaximo,
            _fechaOperacion,
            UuidV7.Nuevo());

        // Assert
        criterio.PesoPorcentual.Should().Be(pesoPorcentual);
        criterio.PuntajeMinimo.Should().Be(puntajeMinimo);
        criterio.PuntajeMaximo.Should().Be(puntajeMaximo);
        rubrica.Criterios.Should().ContainSingle();
    }

    // HU 7.1 (RF-07 / RN-POS-05): El nombre (200) y descripción (1000) aceptan exactamente su longitud máxima tras normalizar espacios.
    [Fact]
    public void AgregarCriterio_ConNombreYDescripcionEnLongitudMaxima_AceptaLimitesExactos()
    {
        // Arrange
        var rubrica = RubricaEvaluacionMother.EnBorradorSinCriterios();
        var nombreLimite = new string('N', CriterioEvaluacion.LongitudMaximaNombre);
        var descripcionLimite = new string('D', CriterioEvaluacion.LongitudMaximaDescripcion);

        // Act
        var criterio = rubrica.AgregarCriterio(
            $"  {nombreLimite}  ",
            $"  {descripcionLimite}  ",
            50.00m,
            0.00m,
            20.00m,
            _fechaOperacion,
            UuidV7.Nuevo());

        // Assert
        criterio.Nombre.Should().Be(nombreLimite);
        criterio.Descripcion.Should().Be(descripcionLimite);
    }

    // HU 7.1 (RF-07 / RN-POS-05): Un criterio con nombre vacío o solo espacios es rechazado sin mutar la rúbrica.
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void AgregarCriterio_ConNombreVacioOEspacios_LanzaCriterioInvalidoYSinMutarRubrica(string nombreInvalido)
    {
        // Arrange
        var rubrica = RubricaEvaluacionMother.EnBorradorSinCriterios();
        var versionInicial = rubrica.Version;

        // Act
        var accion = () => rubrica.AgregarCriterio(
            nombreInvalido,
            "Descripción válida.",
            50.00m,
            0.00m,
            20.00m,
            _fechaOperacion,
            UuidV7.Nuevo());

        // Assert
        var excepcion = accion.Should().Throw<CriterioEvaluacionInvalidoException>().Which;
        excepcion.Codigo.Should().Be(CriterioEvaluacionInvalidoException.CodigoError);
        excepcion.EstadoHttp.Should().Be(400);
        rubrica.Criterios.Should().BeEmpty();
        rubrica.Version.Should().Be(versionInicial);
    }

    // HU 7.1 (RF-07 / RN-POS-05): Un criterio cuyo nombre supera 200 caracteres es rechazado sin mutar la rúbrica.
    [Fact]
    public void AgregarCriterio_ConNombreMayorA200Caracteres_LanzaCriterioInvalidoYSinMutarRubrica()
    {
        // Arrange
        var rubrica = RubricaEvaluacionMother.EnBorradorSinCriterios();
        var nombreExcedido = new string('N', CriterioEvaluacion.LongitudMaximaNombre + 1);

        // Act
        var accion = () => rubrica.AgregarCriterio(
            nombreExcedido,
            "Descripción válida.",
            50.00m,
            0.00m,
            20.00m,
            _fechaOperacion,
            UuidV7.Nuevo());

        // Assert
        var excepcion = accion.Should().Throw<CriterioEvaluacionInvalidoException>().Which;
        excepcion.Codigo.Should().Be(CriterioEvaluacionInvalidoException.CodigoError);
        excepcion.EstadoHttp.Should().Be(400);
        rubrica.Criterios.Should().BeEmpty();
    }

    // HU 7.1 (RF-07 / RN-POS-05): Un criterio con descripción vacía o solo espacios es rechazado sin mutar la rúbrica.
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void AgregarCriterio_ConDescripcionVaciaOEspacios_LanzaCriterioInvalidoYSinMutarRubrica(
        string descripcionInvalida)
    {
        // Arrange
        var rubrica = RubricaEvaluacionMother.EnBorradorSinCriterios();

        // Act
        var accion = () => rubrica.AgregarCriterio(
            "Nombre válido",
            descripcionInvalida,
            50.00m,
            0.00m,
            20.00m,
            _fechaOperacion,
            UuidV7.Nuevo());

        // Assert
        var excepcion = accion.Should().Throw<CriterioEvaluacionInvalidoException>().Which;
        excepcion.Codigo.Should().Be(CriterioEvaluacionInvalidoException.CodigoError);
        excepcion.EstadoHttp.Should().Be(400);
        rubrica.Criterios.Should().BeEmpty();
    }

    // HU 7.1 (RF-07 / RN-POS-05): Un criterio cuya descripción supera 1000 caracteres es rechazado sin mutar la rúbrica.
    [Fact]
    public void AgregarCriterio_ConDescripcionMayorA1000Caracteres_LanzaCriterioInvalidoYSinMutarRubrica()
    {
        // Arrange
        var rubrica = RubricaEvaluacionMother.EnBorradorSinCriterios();
        var descripcionExcedida = new string('D', CriterioEvaluacion.LongitudMaximaDescripcion + 1);

        // Act
        var accion = () => rubrica.AgregarCriterio(
            "Nombre válido",
            descripcionExcedida,
            50.00m,
            0.00m,
            20.00m,
            _fechaOperacion,
            UuidV7.Nuevo());

        // Assert
        var excepcion = accion.Should().Throw<CriterioEvaluacionInvalidoException>().Which;
        excepcion.Codigo.Should().Be(CriterioEvaluacionInvalidoException.CodigoError);
        excepcion.EstadoHttp.Should().Be(400);
        rubrica.Criterios.Should().BeEmpty();
    }

    // HU 7.1 (RF-07 / RN-POS-05): Peso porcentual cero, negativo, mayor a 100.00 o con más de 2 decimales es rechazado.
    [Theory]
    [InlineData(0.00)]
    [InlineData(-0.01)]
    [InlineData(-5.00)]
    [InlineData(100.01)]
    [InlineData(33.333)]
    [InlineData(0.001)]
    public void AgregarCriterio_ConPesoPorcentualInvalido_LanzaCriterioInvalidoYSinMutarRubrica(
        decimal pesoInvalido)
    {
        // Arrange
        var rubrica = RubricaEvaluacionMother.EnBorradorSinCriterios();

        // Act
        var accion = () => rubrica.AgregarCriterio(
            "Nombre válido",
            "Descripción válida.",
            pesoInvalido,
            0.00m,
            20.00m,
            _fechaOperacion,
            UuidV7.Nuevo());

        // Assert
        var excepcion = accion.Should().Throw<CriterioEvaluacionInvalidoException>().Which;
        excepcion.Codigo.Should().Be(CriterioEvaluacionInvalidoException.CodigoError);
        excepcion.EstadoHttp.Should().Be(400);
        rubrica.Criterios.Should().BeEmpty();
    }

    // HU 7.1 (RF-07 / RN-POS-05): Rango de puntaje fuera de [0.00, 1000.00], con >2 decimales o mínimo >= máximo es rechazado.
    [Theory]
    [InlineData(-0.01, 20.00)]
    [InlineData(1000.01, 1000.02)]
    [InlineData(0.123, 20.00)]
    [InlineData(0.00, -0.01)]
    [InlineData(0.00, 1000.01)]
    [InlineData(0.00, 20.123)]
    [InlineData(10.00, 10.00)]
    [InlineData(15.00, 10.00)]
    public void AgregarCriterio_ConRangoPuntajeInvalido_LanzaCriterioInvalidoYSinMutarRubrica(
        decimal puntajeMinimo,
        decimal puntajeMaximo)
    {
        // Arrange
        var rubrica = RubricaEvaluacionMother.EnBorradorSinCriterios();

        // Act
        var accion = () => rubrica.AgregarCriterio(
            "Nombre válido",
            "Descripción válida.",
            50.00m,
            puntajeMinimo,
            puntajeMaximo,
            _fechaOperacion,
            UuidV7.Nuevo());

        // Assert
        var excepcion = accion.Should().Throw<CriterioEvaluacionInvalidoException>().Which;
        excepcion.Codigo.Should().Be(CriterioEvaluacionInvalidoException.CodigoError);
        excepcion.EstadoHttp.Should().Be(400);
        rubrica.Criterios.Should().BeEmpty();
    }

    // HU 7.1 (RF-07 / RN-POS-05): Editar un criterio en borrador actualiza atributos, conserva orden y recalcula pesos.
    [Fact]
    public void EditarCriterio_EnBorradorConDatosValidos_ActualizaAtributosConservandoOrdenYRecalculaPesos()
    {
        // Arrange
        var rubrica = RubricaEvaluacionMother.EnBorrador();
        var primerCriterioId = rubrica.Criterios.OrderBy(c => c.Orden).First().Id;
        var usuarioId = UuidV7.Nuevo();

        // Act
        var editado = rubrica.EditarCriterio(
            primerCriterioId,
            "  Mérito Académico Actualizado  ",
            "  Promedio ponderado general verificado.  ",
            50.50m,
            1.00m,
            25.00m,
            _fechaOperacion,
            usuarioId);

        // Assert
        editado.Id.Should().Be(primerCriterioId);
        editado.Nombre.Should().Be("Mérito Académico Actualizado");
        editado.Descripcion.Should().Be("Promedio ponderado general verificado.");
        editado.PesoPorcentual.Should().Be(50.50m);
        editado.PuntajeMinimo.Should().Be(1.00m);
        editado.PuntajeMaximo.Should().Be(25.00m);
        editado.Orden.Should().Be(1);
        rubrica.SumaPesos.Should().Be(90.50m);
        rubrica.DiferenciaPara100.Should().Be(9.50m);
        rubrica.FechaUltimaModificacion.Should().Be(_fechaOperacion);
        rubrica.UsuarioModificacionId.Should().Be(usuarioId);
    }

    // HU 7.1 (RF-07 / RN-POS-05): Editar un criterio con valores inválidos lanza CRITERIO_INVALIDO sin alterar el criterio original.
    [Theory]
    [InlineData("", "Descripción válida", 50.00, 0.00, 20.00)]
    [InlineData("Nombre válido", "   ", 50.00, 0.00, 20.00)]
    [InlineData("Nombre válido", "Descripción válida", 0.00, 0.00, 20.00)]
    [InlineData("Nombre válido", "Descripción válida", 100.01, 0.00, 20.00)]
    [InlineData("Nombre válido", "Descripción válida", 50.00, 20.00, 20.00)]
    public void EditarCriterio_ConDatosInvalidos_LanzaCriterioInvalidoYConservaDatosAnteriores(
        string nombre,
        string descripcion,
        decimal pesoPorcentual,
        decimal puntajeMinimo,
        decimal puntajeMaximo)
    {
        // Arrange
        var rubrica = RubricaEvaluacionMother.EnBorrador();
        var criterioOriginal = rubrica.Criterios.OrderBy(c => c.Orden).First();
        var pesoOriginal = criterioOriginal.PesoPorcentual;
        var versionInicial = rubrica.Version;

        // Act
        var accion = () => rubrica.EditarCriterio(
            criterioOriginal.Id,
            nombre,
            descripcion,
            pesoPorcentual,
            puntajeMinimo,
            puntajeMaximo,
            _fechaOperacion,
            UuidV7.Nuevo());

        // Assert
        var excepcion = accion.Should().Throw<CriterioEvaluacionInvalidoException>().Which;
        excepcion.Codigo.Should().Be(CriterioEvaluacionInvalidoException.CodigoError);
        excepcion.EstadoHttp.Should().Be(400);
        criterioOriginal.PesoPorcentual.Should().Be(pesoOriginal);
        rubrica.Version.Should().Be(versionInicial);
    }

    // HU 7.1 (RF-07): Editar un criterio que no pertenece a la rúbrica lanza CRITERIO_NO_ENCONTRADO.
    [Fact]
    public void EditarCriterio_ConIdentificadorInexistente_LanzaCriterioNoEncontrado()
    {
        // Arrange
        var rubrica = RubricaEvaluacionMother.EnBorradorSinCriterios();

        // Act
        var accion = () => rubrica.EditarCriterio(
            UuidV7.Nuevo(),
            "Criterio",
            "Descripción",
            50.00m,
            0.00m,
            10.00m,
            _fechaOperacion,
            UuidV7.Nuevo());

        // Assert
        var excepcion = accion.Should().Throw<CriterioNoEncontradoException>().Which;
        excepcion.Codigo.Should().Be(CriterioNoEncontradoException.CodigoError);
        excepcion.EstadoHttp.Should().Be(404);
    }

    // HU 7.1 (RF-07): Eliminar un criterio en borrador lo remueve y recalcula la suma de pesos.
    [Fact]
    public void EliminarCriterio_EnBorrador_RemueveCriterioYRecalculaSumaPesos()
    {
        // Arrange
        var rubrica = RubricaEvaluacionMother.EnBorrador();
        var primerCriterioId = rubrica.Criterios.OrderBy(c => c.Orden).First().Id;
        var usuarioId = UuidV7.Nuevo();

        // Act
        rubrica.EliminarCriterio(primerCriterioId, _fechaOperacion, usuarioId);

        // Assert
        rubrica.Criterios.Should().ContainSingle();
        rubrica.Criterios.Should().NotContain(c => c.Id == primerCriterioId);
        rubrica.SumaPesos.Should().Be(40.00m);
        rubrica.DiferenciaPara100.Should().Be(60.00m);
        rubrica.FechaUltimaModificacion.Should().Be(_fechaOperacion);
        rubrica.UsuarioModificacionId.Should().Be(usuarioId);
    }

    // HU 7.1 (RF-07): Tras eliminar un criterio, el siguiente criterio agregado continúa sobre el orden máximo sin reutilizar huecos.
    [Fact]
    public void EliminarCriterio_YAgregarUnoNuevo_AsignaSiguienteOrdenSobreElMaximoExistente()
    {
        // Arrange
        var rubrica = RubricaEvaluacionMother.EnBorrador();
        var primerCriterioId = rubrica.Criterios.OrderBy(c => c.Orden).First().Id;
        var usuarioId = UuidV7.Nuevo();
        rubrica.EliminarCriterio(primerCriterioId, _fechaOperacion, usuarioId);

        // Act
        var nuevo = rubrica.AgregarCriterio(
            "Entrevista Técnica",
            "Evaluación oral ante el comité.",
            60.00m,
            0.00m,
            20.00m,
            _fechaOperacion.AddMinutes(5),
            usuarioId);

        // Assert
        nuevo.Orden.Should().Be(3);
        rubrica.Criterios.OrderBy(c => c.Orden).Select(c => c.Orden).Should().Equal(2, 3);
    }

    // HU 7.1 (RF-07): Eliminar un criterio inexistente lanza CRITERIO_NO_ENCONTRADO sin alterar la rúbrica.
    [Fact]
    public void EliminarCriterio_ConIdentificadorInexistente_LanzaCriterioNoEncontrado()
    {
        // Arrange
        var rubrica = RubricaEvaluacionMother.EnBorrador();
        var cantidadInicial = rubrica.Criterios.Count;

        // Act
        var accion = () => rubrica.EliminarCriterio(UuidV7.Nuevo(), _fechaOperacion, UuidV7.Nuevo());

        // Assert
        var excepcion = accion.Should().Throw<CriterioNoEncontradoException>().Which;
        excepcion.Codigo.Should().Be(CriterioNoEncontradoException.CodigoError);
        excepcion.EstadoHttp.Should().Be(404);
        rubrica.Criterios.Should().HaveCount(cantidadInicial);
    }
}
