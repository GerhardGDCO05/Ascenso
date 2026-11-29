using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Rubricas.Agregados;
using Ascenso.Postulaciones.Domain.Tests.ObjectMothers;
using FluentAssertions;

namespace Ascenso.Postulaciones.Domain.Tests.TestingApi;

/// <summary>
/// Testing API fluida para verificar el comportamiento de clonación de <see cref="RubricaEvaluacion"/>
/// en la capa de Dominio (escuela clásica, cero mocks).
/// </summary>
public sealed class ClonacionRubricaTestApi
{
    private sealed record InstantaneaCriterio(
        Guid Id,
        string Nombre,
        string Descripcion,
        decimal PesoPorcentual,
        decimal PuntajeMinimo,
        decimal PuntajeMaximo,
        int Orden);

    private sealed record InstantaneaOrigen(
        Guid Id,
        Guid ProgramaBecaId,
        Guid ConvocatoriaId,
        string Nombre,
        EstadoRubrica Estado,
        DateTimeOffset? FechaPublicacion,
        MotivoBloqueoRubrica? MotivoBloqueo,
        DateTimeOffset? FechaBloqueo,
        decimal SumaPesos,
        IReadOnlyList<InstantaneaCriterio> Criterios);

    private readonly DateTimeOffset _fechaClonacion = new(2026, 11, 29, 15, 0, 0, TimeSpan.Zero);
    private readonly Guid _usuarioClonacionId = UuidV7.Nuevo();

    private RubricaEvaluacion? _rubricaOrigen;
    private InstantaneaOrigen? _instantaneaOrigen;
    private RubricaEvaluacion? _rubricaClonada;
    private Exception? _excepcionCapturada;

    public Guid ProgramaOrigenId => AsegurarOrigen().ProgramaBecaId;

    public ClonacionRubricaTestApi DadaUnaRubricaPublicada(string nombre = RubricaEvaluacionMother.NombrePorDefecto)
    {
        _rubricaOrigen = RubricaEvaluacionMother.Publicada(nombre: nombre);
        CapturarInstantaneaOrigen();
        return this;
    }

    public ClonacionRubricaTestApi DadaUnaRubricaPublicadaConHuecoDeOrden()
    {
        _rubricaOrigen = RubricaEvaluacionMother.PublicadaConHuecoDeOrden();
        CapturarInstantaneaOrigen();
        return this;
    }

    public ClonacionRubricaTestApi DadaUnaRubricaBloqueada(
        MotivoBloqueoRubrica motivo = MotivoBloqueoRubrica.PrimeraCalificacion,
        string nombre = RubricaEvaluacionMother.NombrePorDefecto)
    {
        _rubricaOrigen = RubricaEvaluacionMother.Bloqueada(motivo: motivo, nombre: nombre);
        CapturarInstantaneaOrigen();
        return this;
    }

    public ClonacionRubricaTestApi DadaUnaRubricaEnBorrador()
    {
        _rubricaOrigen = RubricaEvaluacionMother.EnBorrador();
        CapturarInstantaneaOrigen();
        return this;
    }

    public ClonacionRubricaTestApi DadoUnClonDesdeRubricaPublicada()
    {
        DadaUnaRubricaPublicada();
        _rubricaClonada = _rubricaOrigen!.Clonar(
            UuidV7.Nuevo(),
            programaBecaDestinoId: null,
            nombrePersonalizado: null,
            _fechaClonacion,
            _usuarioClonacionId);
        return this;
    }

    public ClonacionRubricaTestApi DadoUnClonConPesosIncompletos()
    {
        DadoUnClonDesdeRubricaPublicada();
        var primerCriterio = _rubricaClonada!.Criterios.OrderBy(c => c.Orden).First();
        _rubricaClonada.EditarCriterio(
            primerCriterio.Id,
            primerCriterio.Nombre,
            primerCriterio.Descripcion,
            50.00m,
            primerCriterio.PuntajeMinimo,
            primerCriterio.PuntajeMaximo,
            _fechaClonacion.AddMinutes(5),
            _usuarioClonacionId);
        return this;
    }

    public ClonacionRubricaTestApi DadoUnClonConCriteriosAjustadosA100()
    {
        DadoUnClonConPesosIncompletos();
        _rubricaClonada!.AgregarCriterio(
            "Entrevista Personal",
            "Valoración cualitativa de motivación y proyecto de vida.",
            10.00m,
            0.00m,
            20.00m,
            _fechaClonacion.AddMinutes(10),
            _usuarioClonacionId);
        return this;
    }

    public ClonacionRubricaTestApi CuandoSeClona(
        Guid? convocatoriaDestinoId = null,
        Guid? programaBecaDestinoId = null,
        string? nombrePersonalizado = null)
    {
        var origen = AsegurarOrigen();
        _rubricaClonada = null;
        _excepcionCapturada = null;

        try
        {
            _rubricaClonada = origen.Clonar(
                convocatoriaDestinoId ?? UuidV7.Nuevo(),
                programaBecaDestinoId,
                nombrePersonalizado,
                _fechaClonacion,
                _usuarioClonacionId);
        }
        catch (Exception ex)
        {
            _excepcionCapturada = ex;
        }

        return this;
    }

    public ClonacionRubricaTestApi CuandoSeClonaConConvocatoriaVacia()
        => CuandoSeClona(convocatoriaDestinoId: Guid.Empty);

    public ClonacionRubricaTestApi CuandoSeClonaConProgramaDestinoVacio()
        => CuandoSeClona(programaBecaDestinoId: Guid.Empty);

    public ClonacionRubricaTestApi CuandoSeEditanAgreganYEliminanCriteriosDelClon()
    {
        var clon = AsegurarClon();
        _excepcionCapturada = null;

        try
        {
            var criteriosOrdenados = clon.Criterios.OrderBy(c => c.Orden).ToList();
            clon.EditarCriterio(
                criteriosOrdenados[0].Id,
                "Mérito Académico Renovado",
                "Descripción ajustada únicamente en el clon.",
                50.00m,
                0.00m,
                20.00m,
                _fechaClonacion.AddMinutes(5),
                _usuarioClonacionId);

            clon.EliminarCriterio(
                criteriosOrdenados[1].Id,
                _fechaClonacion.AddMinutes(10),
                _usuarioClonacionId);

            clon.AgregarCriterio(
                "Ensayo de Motivación",
                "Nuevo criterio exclusivo de la convocatoria clonada.",
                50.00m,
                0.00m,
                100.00m,
                _fechaClonacion.AddMinutes(15),
                _usuarioClonacionId);
        }
        catch (Exception ex)
        {
            _excepcionCapturada = ex;
        }

        return this;
    }

    public ClonacionRubricaTestApi CuandoSePublicaElClon()
    {
        var clon = AsegurarClon();
        _excepcionCapturada = null;

        try
        {
            clon.Publicar(_fechaClonacion.AddMinutes(20), _usuarioClonacionId);
        }
        catch (Exception ex)
        {
            _excepcionCapturada = ex;
        }

        return this;
    }

    public ClonacionRubricaTestApi EntoncesNaceEnBorradorConTrazabilidadHeredandoProgramaYNombre(
        Guid convocatoriaDestinoEsperada)
    {
        var origen = AsegurarOrigen();
        var clon = AsegurarClonExitoso();

        clon.Id.Should().NotBe(Guid.Empty);
        clon.Id.Should().NotBe(origen.Id);
        clon.Estado.Should().Be(EstadoRubrica.Borrador);
        clon.RubricaOrigenClonadaId.Should().Be(origen.Id);
        clon.ProgramaBecaId.Should().Be(origen.ProgramaBecaId);
        clon.ConvocatoriaId.Should().Be(convocatoriaDestinoEsperada);
        clon.Nombre.Should().Be(origen.Nombre);
        clon.FechaPublicacion.Should().BeNull();
        clon.MotivoBloqueo.Should().BeNull();
        clon.FechaBloqueo.Should().BeNull();
        clon.FechaCreacion.Should().Be(_fechaClonacion.ToUniversalTime());
        clon.UsuarioCreacionId.Should().Be(_usuarioClonacionId);
        clon.Version.Should().Be(1);

        return this;
    }

    public ClonacionRubricaTestApi EntoncesNaceEnBorradorConDestinoYNombrePersonalizado(
        Guid programaBecaDestinoEsperado,
        Guid convocatoriaDestinoEsperada,
        string nombreNormalizadoEsperado)
    {
        var origen = AsegurarOrigen();
        var clon = AsegurarClonExitoso();

        clon.Id.Should().NotBe(Guid.Empty);
        clon.Id.Should().NotBe(origen.Id);
        clon.Estado.Should().Be(EstadoRubrica.Borrador);
        clon.RubricaOrigenClonadaId.Should().Be(origen.Id);
        clon.ProgramaBecaId.Should().Be(programaBecaDestinoEsperado);
        clon.ConvocatoriaId.Should().Be(convocatoriaDestinoEsperada);
        clon.Nombre.Should().Be(nombreNormalizadoEsperado);
        clon.FechaPublicacion.Should().BeNull();
        clon.MotivoBloqueo.Should().BeNull();
        clon.FechaBloqueo.Should().BeNull();

        return this;
    }

    public ClonacionRubricaTestApi EntoncesTieneCriteriosIndependientesConMismoOrden()
    {
        var origen = AsegurarOrigen();
        var clon = AsegurarClonExitoso();

        var criteriosOrigen = origen.Criterios.OrderBy(c => c.Orden).ToList();
        var criteriosClon = clon.Criterios.OrderBy(c => c.Orden).ToList();

        criteriosClon.Should().HaveCount(criteriosOrigen.Count);
        clon.SumaPesos.Should().Be(origen.SumaPesos);

        for (var i = 0; i < criteriosOrigen.Count; i++)
        {
            var original = criteriosOrigen[i];
            var copia = criteriosClon[i];

            copia.Should().NotBeSameAs(original);
            copia.Id.Should().NotBe(Guid.Empty);
            copia.Id.Should().NotBe(original.Id);
            copia.RubricaEvaluacionId.Should().Be(clon.Id);
            copia.Nombre.Should().Be(original.Nombre);
            copia.Descripcion.Should().Be(original.Descripcion);
            copia.PesoPorcentual.Should().Be(original.PesoPorcentual);
            copia.PuntajeMinimo.Should().Be(original.PuntajeMinimo);
            copia.PuntajeMaximo.Should().Be(original.PuntajeMaximo);
            copia.Orden.Should().Be(original.Orden);
        }

        return this;
    }

    public ClonacionRubricaTestApi EntoncesLosOrdenesDeCriteriosDelClonSon(params int[] ordenesEsperados)
    {
        var clon = AsegurarClonExitoso();
        clon.Criterios.OrderBy(c => c.Orden).Select(c => c.Orden).Should().Equal(ordenesEsperados);
        return this;
    }

    public ClonacionRubricaTestApi EntoncesLaRubricaOrigenPermaneceIntacta()
    {
        var origen = AsegurarOrigen();
        var instantanea = _instantaneaOrigen
            ?? throw new InvalidOperationException("No se capturó instantánea de la rúbrica origen.");

        origen.Id.Should().Be(instantanea.Id);
        origen.ProgramaBecaId.Should().Be(instantanea.ProgramaBecaId);
        origen.ConvocatoriaId.Should().Be(instantanea.ConvocatoriaId);
        origen.Nombre.Should().Be(instantanea.Nombre);
        origen.Estado.Should().Be(instantanea.Estado);
        origen.FechaPublicacion.Should().Be(instantanea.FechaPublicacion);
        origen.MotivoBloqueo.Should().Be(instantanea.MotivoBloqueo);
        origen.FechaBloqueo.Should().Be(instantanea.FechaBloqueo);
        origen.SumaPesos.Should().Be(instantanea.SumaPesos);

        var criteriosActuales = origen.Criterios
            .OrderBy(c => c.Orden)
            .Select(c => new InstantaneaCriterio(
                c.Id,
                c.Nombre,
                c.Descripcion,
                c.PesoPorcentual,
                c.PuntajeMinimo,
                c.PuntajeMaximo,
                c.Orden))
            .ToList();

        criteriosActuales.Should().Equal(instantanea.Criterios);

        return this;
    }

    public ClonacionRubricaTestApi EntoncesElClonReflejaSusCambiosEnBorrador(decimal sumaPesosEsperada, int cantidadCriteriosEsperada)
    {
        var clon = AsegurarClonExitoso();
        clon.Estado.Should().Be(EstadoRubrica.Borrador);
        clon.Criterios.Should().HaveCount(cantidadCriteriosEsperada);
        clon.SumaPesos.Should().Be(sumaPesosEsperada);
        return this;
    }

    public ClonacionRubricaTestApi EntoncesElClonQuedaPublicado()
    {
        var clon = AsegurarClonExitoso();
        clon.Estado.Should().Be(EstadoRubrica.Publicada);
        clon.FechaPublicacion.Should().Be(_fechaClonacion.AddMinutes(20).ToUniversalTime());
        return this;
    }

    public ClonacionRubricaTestApi EntoncesElClonPermaneceEnBorrador()
    {
        var clon = AsegurarClon();
        clon.Estado.Should().Be(EstadoRubrica.Borrador);
        clon.FechaPublicacion.Should().BeNull();
        return this;
    }

    public ClonacionRubricaTestApi EntoncesFallaConRubricaOrigenNoClonable()
        => EntoncesFallaCon<RubricaOrigenNoClonableException>(
            RubricaOrigenNoClonableException.CodigoError,
            422);

    public ClonacionRubricaTestApi EntoncesFallaConRubricaInvalida()
        => EntoncesFallaCon<RubricaEvaluacionInvalidaException>(
            RubricaEvaluacionInvalidaException.CodigoError,
            400);

    public ClonacionRubricaTestApi EntoncesFallaConPesosInvalidos()
        => EntoncesFallaCon<PesosInvalidosException>(
            PesosInvalidosException.CodigoError,
            422);

    private ClonacionRubricaTestApi EntoncesFallaCon<TExcepcion>(string codigoEsperado, int estadoHttpEsperado)
        where TExcepcion : ExcepcionReglaNegocio
    {
        _excepcionCapturada.Should().BeOfType<TExcepcion>();
        var excepcion = (TExcepcion)_excepcionCapturada!;
        excepcion.Codigo.Should().Be(codigoEsperado);
        excepcion.EstadoHttp.Should().Be(estadoHttpEsperado);
        return this;
    }

    private void CapturarInstantaneaOrigen()
    {
        var origen = AsegurarOrigen();
        _instantaneaOrigen = new InstantaneaOrigen(
            origen.Id,
            origen.ProgramaBecaId,
            origen.ConvocatoriaId,
            origen.Nombre,
            origen.Estado,
            origen.FechaPublicacion,
            origen.MotivoBloqueo,
            origen.FechaBloqueo,
            origen.SumaPesos,
            origen.Criterios
                .OrderBy(c => c.Orden)
                .Select(c => new InstantaneaCriterio(
                    c.Id,
                    c.Nombre,
                    c.Descripcion,
                    c.PesoPorcentual,
                    c.PuntajeMinimo,
                    c.PuntajeMaximo,
                    c.Orden))
                .ToList());
    }

    private RubricaEvaluacion AsegurarOrigen()
        => _rubricaOrigen ?? throw new InvalidOperationException("Debe configurar una rúbrica origen antes de ejecutar la acción.");

    private RubricaEvaluacion AsegurarClon()
        => _rubricaClonada ?? throw new InvalidOperationException("No existe una rúbrica clonada en el escenario.");

    private RubricaEvaluacion AsegurarClonExitoso()
    {
        _excepcionCapturada.Should().BeNull();
        return AsegurarClon();
    }
}
