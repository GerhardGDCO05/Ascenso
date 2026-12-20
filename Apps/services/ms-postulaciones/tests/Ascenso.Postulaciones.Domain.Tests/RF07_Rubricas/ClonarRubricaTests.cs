using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Rubricas.Agregados;
using Ascenso.Postulaciones.Domain.Tests.ObjectMothers;
using FluentAssertions;

namespace Ascenso.Postulaciones.Domain.Tests.RF07_Rubricas;

// RF-07 (HU 7.3): Clonación de rúbricas publicadas o bloqueadas con trazabilidad, preservación de orden e independencia estructural.
public sealed class ClonarRubricaTests
{
    private static readonly DateTimeOffset _fechaClonacion = new(2026, 11, 29, 15, 0, 0, TimeSpan.Zero);

    // HU 7.3 (RF-07 / RN-POS-05): Clonar una rúbrica publicada sin personalizaciones hereda programa, nombre y copia criterios independientes.
    [Fact]
    public void Clonar_DesdeRubricaPublicadaSinPersonalizacion_CreaBorradorHeredandoProgramaYNombre()
    {
        // Arrange
        var origen = RubricaEvaluacionMother.Publicada(nombre: "Rúbrica Excelencia 2026-I");
        var convocatoriaDestinoId = UuidV7.Nuevo();
        var usuarioId = UuidV7.Nuevo();

        // Act
        var clon = origen.Clonar(
            convocatoriaDestinoId,
            programaBecaDestinoId: null,
            nombrePersonalizado: null,
            _fechaClonacion,
            usuarioId);

        // Assert
        clon.Id.Should().NotBe(Guid.Empty);
        clon.Id.Should().NotBe(origen.Id);
        clon.Estado.Should().Be(EstadoRubrica.Borrador);
        clon.RubricaOrigenClonadaId.Should().Be(origen.Id);
        clon.ProgramaBecaId.Should().Be(origen.ProgramaBecaId);
        clon.ConvocatoriaId.Should().Be(convocatoriaDestinoId);
        clon.Nombre.Should().Be("Rúbrica Excelencia 2026-I");
        clon.FechaPublicacion.Should().BeNull();
        clon.MotivoBloqueo.Should().BeNull();
        clon.FechaBloqueo.Should().BeNull();
        clon.FechaCreacion.Should().Be(_fechaClonacion);
        clon.UsuarioCreacionId.Should().Be(usuarioId);
        clon.Version.Should().Be(1);
        clon.SumaPesos.Should().Be(100.00m);
        clon.Criterios.Should().HaveCount(origen.Criterios.Count);
        clon.Criterios.Select(c => c.Id).Should().NotIntersectWith(origen.Criterios.Select(c => c.Id));
        clon.Criterios.Should().OnlyContain(c => c.RubricaEvaluacionId == clon.Id);
        clon.Criterios.OrderBy(c => c.Orden)
            .Select(c => (c.Nombre, c.Descripcion, c.PesoPorcentual, c.PuntajeMinimo, c.PuntajeMaximo, c.Orden))
            .Should().Equal(origen.Criterios.OrderBy(c => c.Orden)
                .Select(c => (c.Nombre, c.Descripcion, c.PesoPorcentual, c.PuntajeMinimo, c.PuntajeMaximo, c.Orden)));
    }

    // HU 7.3 (RF-07 / RN-POS-05): Clonar una rúbrica bloqueada limpia los metadatos de bloqueo y aplica programa y nombre personalizados.
    [Fact]
    public void Clonar_DesdeRubricaBloqueadaConDestinoYNombrePersonalizado_LimpiaBloqueoYAplicaPersonalizacion()
    {
        // Arrange
        var origen = RubricaEvaluacionMother.Bloqueada(
            motivo: MotivoBloqueoRubrica.PrimeraCalificacion,
            nombre: "Rúbrica Original 2026-I");
        var programaDestinoId = UuidV7.Nuevo();
        var convocatoriaDestinoId = UuidV7.Nuevo();
        var usuarioId = UuidV7.Nuevo();

        // Act
        var clon = origen.Clonar(
            convocatoriaDestinoId,
            programaDestinoId,
            "  Rúbrica Beca Posgrado 2027-I  ",
            _fechaClonacion,
            usuarioId);

        // Assert
        clon.Id.Should().NotBe(origen.Id);
        clon.Estado.Should().Be(EstadoRubrica.Borrador);
        clon.RubricaOrigenClonadaId.Should().Be(origen.Id);
        clon.ProgramaBecaId.Should().Be(programaDestinoId);
        clon.ConvocatoriaId.Should().Be(convocatoriaDestinoId);
        clon.Nombre.Should().Be("Rúbrica Beca Posgrado 2027-I");
        clon.FechaPublicacion.Should().BeNull();
        clon.MotivoBloqueo.Should().BeNull();
        clon.FechaBloqueo.Should().BeNull();
        origen.Estado.Should().Be(EstadoRubrica.Bloqueada);
        origen.MotivoBloqueo.Should().Be(MotivoBloqueoRubrica.PrimeraCalificacion);
    }

    // HU 7.3 (RF-07): La clonación acepta un nombre personalizado en el límite exacto de 200 caracteres.
    [Fact]
    public void Clonar_ConNombrePersonalizadoEnLongitudMaxima200_CreaClonEnBorrador()
    {
        // Arrange
        var origen = RubricaEvaluacionMother.Publicada();
        var nombreLimite = new string('C', RubricaEvaluacion.LongitudMaximaNombre);

        // Act
        var clon = origen.Clonar(
            UuidV7.Nuevo(),
            programaBecaDestinoId: null,
            $"  {nombreLimite}  ",
            _fechaClonacion,
            UuidV7.Nuevo());

        // Assert
        clon.Nombre.Should().Be(nombreLimite);
        clon.Estado.Should().Be(EstadoRubrica.Borrador);
    }

    // HU 7.3 (RF-07): La clonación preserva exactamente los números de orden de los criterios aunque existan huecos previos.
    [Fact]
    public void Clonar_DesdeRubricaConHuecosDeOrden_PreservaOrdenExactoDeCriterios()
    {
        // Arrange
        var origen = RubricaEvaluacionMother.PublicadaConHuecoDeOrden();

        // Act
        var clon = origen.Clonar(
            UuidV7.Nuevo(),
            programaBecaDestinoId: null,
            nombrePersonalizado: null,
            _fechaClonacion,
            UuidV7.Nuevo());

        // Assert
        clon.Criterios.OrderBy(c => c.Orden).Select(c => c.Orden).Should().Equal(1, 3);
        clon.Criterios.Select(c => c.Id).Should().NotIntersectWith(origen.Criterios.Select(c => c.Id));
        clon.SumaPesos.Should().Be(100.00m);
    }

    // HU 7.3 (RF-07 / RN-POS-05): Una rúbrica en estado BORRADOR no puede clonarse y lanza RUBRICA_ORIGEN_NO_CLONABLE.
    [Fact]
    public void Clonar_DesdeRubricaEnBorrador_LanzaRubricaOrigenNoClonable()
    {
        // Arrange
        var origen = RubricaEvaluacionMother.EnBorrador();

        // Act
        var accion = () => origen.Clonar(
            UuidV7.Nuevo(),
            programaBecaDestinoId: null,
            nombrePersonalizado: null,
            _fechaClonacion,
            UuidV7.Nuevo());

        // Assert
        var excepcion = accion.Should().Throw<RubricaOrigenNoClonableException>().Which;
        excepcion.Codigo.Should().Be(RubricaOrigenNoClonableException.CodigoError);
        excepcion.EstadoHttp.Should().Be(422);
    }

    // HU 7.3 (RF-07 / Precedencia): El estado BORRADOR del origen prevalece sobre parámetros destino inválidos.
    [Fact]
    public void Clonar_DesdeRubricaEnBorradorConConvocatoriaVacia_PriorizaRubricaOrigenNoClonable()
    {
        // Arrange
        var origen = RubricaEvaluacionMother.EnBorrador();

        // Act
        var accion = () => origen.Clonar(
            Guid.Empty,
            Guid.Empty,
            string.Empty,
            _fechaClonacion,
            UuidV7.Nuevo());

        // Assert
        var excepcion = accion.Should().Throw<RubricaOrigenNoClonableException>().Which;
        excepcion.Codigo.Should().Be(RubricaOrigenNoClonableException.CodigoError);
        excepcion.EstadoHttp.Should().Be(422);
    }

    // HU 7.3 (RF-07): Clonar con convocatoria destino vacía lanza RUBRICA_INVALIDA.
    [Fact]
    public void Clonar_ConConvocatoriaDestinoVacia_LanzaRubricaEvaluacionInvalida()
    {
        // Arrange
        var origen = RubricaEvaluacionMother.Publicada();

        // Act
        var accion = () => origen.Clonar(
            Guid.Empty,
            programaBecaDestinoId: null,
            nombrePersonalizado: null,
            _fechaClonacion,
            UuidV7.Nuevo());

        // Assert
        var excepcion = accion.Should().Throw<RubricaEvaluacionInvalidaException>().Which;
        excepcion.Codigo.Should().Be(RubricaEvaluacionInvalidaException.CodigoError);
        excepcion.EstadoHttp.Should().Be(400);
    }

    // HU 7.3 (RF-07): Clonar con programa destino explícito vacío lanza RUBRICA_INVALIDA.
    [Fact]
    public void Clonar_ConProgramaBecaDestinoVacio_LanzaRubricaEvaluacionInvalida()
    {
        // Arrange
        var origen = RubricaEvaluacionMother.Publicada();

        // Act
        var accion = () => origen.Clonar(
            UuidV7.Nuevo(),
            programaBecaDestinoId: Guid.Empty,
            nombrePersonalizado: null,
            _fechaClonacion,
            UuidV7.Nuevo());

        // Assert
        var excepcion = accion.Should().Throw<RubricaEvaluacionInvalidaException>().Which;
        excepcion.Codigo.Should().Be(RubricaEvaluacionInvalidaException.CodigoError);
        excepcion.EstadoHttp.Should().Be(400);
    }

    // HU 7.3 (RF-07): Clonar con nombre personalizado vacío o solo espacios lanza RUBRICA_INVALIDA.
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Clonar_ConNombrePersonalizadoVacioOEspacios_LanzaRubricaEvaluacionInvalida(string nombreInvalido)
    {
        // Arrange
        var origen = RubricaEvaluacionMother.Publicada();

        // Act
        var accion = () => origen.Clonar(
            UuidV7.Nuevo(),
            programaBecaDestinoId: null,
            nombreInvalido,
            _fechaClonacion,
            UuidV7.Nuevo());

        // Assert
        var excepcion = accion.Should().Throw<RubricaEvaluacionInvalidaException>().Which;
        excepcion.Codigo.Should().Be(RubricaEvaluacionInvalidaException.CodigoError);
        excepcion.EstadoHttp.Should().Be(400);
    }

    // HU 7.3 (RF-07): Clonar con nombre personalizado mayor a 200 caracteres lanza RUBRICA_INVALIDA.
    [Fact]
    public void Clonar_ConNombrePersonalizadoMayorA200Caracteres_LanzaRubricaEvaluacionInvalida()
    {
        // Arrange
        var origen = RubricaEvaluacionMother.Publicada();
        var nombreExcedido = new string('A', RubricaEvaluacion.LongitudMaximaNombre + 1);

        // Act
        var accion = () => origen.Clonar(
            UuidV7.Nuevo(),
            programaBecaDestinoId: null,
            nombreExcedido,
            _fechaClonacion,
            UuidV7.Nuevo());

        // Assert
        var excepcion = accion.Should().Throw<RubricaEvaluacionInvalidaException>().Which;
        excepcion.Codigo.Should().Be(RubricaEvaluacionInvalidaException.CodigoError);
        excepcion.EstadoHttp.Should().Be(400);
    }

    // HU 7.3 (RF-07): Modificar, eliminar y agregar criterios en el clon deja completamente intacta la rúbrica origen.
    [Fact]
    public void Clonar_AlModificarEliminarYAgregarCriteriosEnElClon_MantieneIntactaLaRubricaOrigen()
    {
        // Arrange
        var (origen, clon) = RubricaEvaluacionMother.ClonDesdePublicada();
        var usuarioId = UuidV7.Nuevo();
        var criteriosClon = clon.Criterios.OrderBy(c => c.Orden).ToList();
        var criteriosOrigenOriginales = origen.Criterios.OrderBy(c => c.Orden)
            .Select(c => (c.Id, c.Nombre, c.PesoPorcentual, c.Orden))
            .ToArray();

        // Act
        clon.EditarCriterio(
            criteriosClon[0].Id,
            "Mérito Académico Renovado",
            "Descripción ajustada únicamente en el clon.",
            50.00m,
            0.00m,
            20.00m,
            _fechaClonacion.AddMinutes(5),
            usuarioId);
        clon.EliminarCriterio(criteriosClon[1].Id, _fechaClonacion.AddMinutes(10), usuarioId);
        clon.AgregarCriterio(
            "Ensayo de Motivación",
            "Nuevo criterio exclusivo de la convocatoria clonada.",
            50.00m,
            0.00m,
            100.00m,
            _fechaClonacion.AddMinutes(15),
            usuarioId);

        // Assert
        clon.Estado.Should().Be(EstadoRubrica.Borrador);
        clon.Criterios.Should().HaveCount(2);
        clon.SumaPesos.Should().Be(100.00m);
        origen.Estado.Should().Be(EstadoRubrica.Publicada);
        origen.Criterios.OrderBy(c => c.Orden)
            .Select(c => (c.Id, c.Nombre, c.PesoPorcentual, c.Orden))
            .Should().Equal(criteriosOrigenOriginales);
    }

    // HU 7.3 (RF-07 / RN-POS-05): Publicar un clon cuyos pesos modificados no suman 100.00 falla con PESOS_INVALIDOS.
    [Fact]
    public void Publicar_ClonConPesosIncompletos_LanzaPesosInvalidosYMantieneOrigenIntacto()
    {
        // Arrange
        var (origen, clon) = RubricaEvaluacionMother.ClonDesdePublicada();
        var usuarioId = UuidV7.Nuevo();
        var primerCriterio = clon.Criterios.OrderBy(c => c.Orden).First();
        clon.EditarCriterio(
            primerCriterio.Id,
            primerCriterio.Nombre,
            primerCriterio.Descripcion,
            50.00m,
            primerCriterio.PuntajeMinimo,
            primerCriterio.PuntajeMaximo,
            _fechaClonacion.AddMinutes(5),
            usuarioId);

        // Act
        var accion = () => clon.Publicar(_fechaClonacion.AddMinutes(10), usuarioId);

        // Assert
        var excepcion = accion.Should().Throw<PesosInvalidosException>().Which;
        excepcion.Codigo.Should().Be(PesosInvalidosException.CodigoError);
        excepcion.EstadoHttp.Should().Be(422);
        excepcion.SumaPesos.Should().Be(90.00m);
        excepcion.DiferenciaPara100.Should().Be(10.00m);
        clon.Estado.Should().Be(EstadoRubrica.Borrador);
        clon.FechaPublicacion.Should().BeNull();
        origen.Estado.Should().Be(EstadoRubrica.Publicada);
    }

    // HU 7.3 (RF-07 / RN-POS-05): Publicar un clon ajustado cuyos pesos suman 100.00 lo publica sin alterar el origen.
    [Fact]
    public void Publicar_ClonConCriteriosAjustadosA100_PublicaClonSinAfectarRubricaOrigen()
    {
        // Arrange
        var (origen, clon) = RubricaEvaluacionMother.ClonDesdePublicada();
        var usuarioId = UuidV7.Nuevo();
        var primerCriterio = clon.Criterios.OrderBy(c => c.Orden).First();
        clon.EditarCriterio(
            primerCriterio.Id,
            primerCriterio.Nombre,
            primerCriterio.Descripcion,
            50.00m,
            primerCriterio.PuntajeMinimo,
            primerCriterio.PuntajeMaximo,
            _fechaClonacion.AddMinutes(5),
            usuarioId);
        clon.AgregarCriterio(
            "Entrevista Personal",
            "Valoración cualitativa de motivación y proyecto de vida.",
            10.00m,
            0.00m,
            20.00m,
            _fechaClonacion.AddMinutes(10),
            usuarioId);
        var fechaPublicacionClon = _fechaClonacion.AddMinutes(20);

        // Act
        clon.Publicar(fechaPublicacionClon, usuarioId);

        // Assert
        clon.Estado.Should().Be(EstadoRubrica.Publicada);
        clon.FechaPublicacion.Should().Be(fechaPublicacionClon);
        clon.RubricaOrigenClonadaId.Should().Be(origen.Id);
        origen.Estado.Should().Be(EstadoRubrica.Publicada);
        origen.Criterios.Should().HaveCount(2);
    }
}
