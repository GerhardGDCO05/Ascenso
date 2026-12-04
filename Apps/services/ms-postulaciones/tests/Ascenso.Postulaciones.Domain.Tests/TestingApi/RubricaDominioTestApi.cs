using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Rubricas.Agregados;
using Ascenso.Postulaciones.Domain.Rubricas.Entidades;
using Ascenso.Postulaciones.Domain.Tests.ObjectMothers;
using FluentAssertions;

namespace Ascenso.Postulaciones.Domain.Tests.TestingApi;

/// <summary>
/// Testing API fluida para verificar el comportamiento de <see cref="RubricaEvaluacion"/>
/// en la capa de Dominio (HU 7.1, 7.2 y 7.3 — escuela clásica pura, cero mocks).
/// </summary>
public sealed class RubricaDominioTestApi
{
    private sealed record InstantaneaCriterio(
        Guid Id,
        string Nombre,
        string Descripcion,
        decimal PesoPorcentual,
        decimal PuntajeMinimo,
        decimal PuntajeMaximo,
        int Orden);

    private sealed record InstantaneaRubrica(
        Guid Id,
        Guid ProgramaBecaId,
        Guid ConvocatoriaId,
        string Nombre,
        EstadoRubrica Estado,
        DateTimeOffset? FechaPublicacion,
        MotivoBloqueoRubrica? MotivoBloqueo,
        DateTimeOffset? FechaBloqueo,
        decimal SumaPesos,
        int Version,
        IReadOnlyList<InstantaneaCriterio> Criterios);

    private readonly DateTimeOffset _fechaOperacion = new(2026, 11, 29, 15, 0, 0, TimeSpan.Zero);
    private readonly Guid _usuarioOperadorId = UuidV7.Nuevo();

    private RubricaEvaluacion? _rubrica;
    private InstantaneaRubrica? _instantaneaInicial;
    private RubricaEvaluacion? _rubricaClonada;
    private CriterioEvaluacion? _ultimoCriterio;
    private bool? _resultadoBloqueo;
    private Exception? _excepcionCapturada;

    public RubricaDominioTestApi DadaUnaRubricaEnBorradorSinCriterios(
        string nombre = RubricaEvaluacionMother.NombrePorDefecto)
    {
        _rubrica = RubricaEvaluacionMother.EnBorradorSinCriterios(nombre: nombre);
        CapturarInstantaneaInicial();
        return this;
    }

    public RubricaDominioTestApi DadaUnaRubricaEnBorrador(
        string nombre = RubricaEvaluacionMother.NombrePorDefecto)
    {
        _rubrica = RubricaEvaluacionMother.EnBorrador(nombre: nombre);
        CapturarInstantaneaInicial();
        return this;
    }

    public RubricaDominioTestApi DadaUnaRubricaEnBorradorConPesos(params decimal[] pesos)
    {
        _rubrica = RubricaEvaluacionMother.EnBorradorConPesos(pesos);
        CapturarInstantaneaInicial();
        return this;
    }

    public RubricaDominioTestApi DadaUnaRubricaPublicada(
        string nombre = RubricaEvaluacionMother.NombrePorDefecto)
    {
        _rubrica = RubricaEvaluacionMother.Publicada(nombre: nombre);
        CapturarInstantaneaInicial();
        return this;
    }

    public RubricaDominioTestApi DadaUnaRubricaPublicadaConHuecoDeOrden()
    {
        _rubrica = RubricaEvaluacionMother.PublicadaConHuecoDeOrden();
        CapturarInstantaneaInicial();
        return this;
    }

    public RubricaDominioTestApi DadaUnaRubricaBloqueada(
        MotivoBloqueoRubrica motivo = MotivoBloqueoRubrica.InicioEvaluacion,
        string nombre = RubricaEvaluacionMother.NombrePorDefecto,
        DateTimeOffset? fechaBloqueo = null)
    {
        _rubrica = RubricaEvaluacionMother.Bloqueada(
            motivo: motivo,
            nombre: nombre,
            fechaBloqueo: fechaBloqueo);
        CapturarInstantaneaInicial();
        return this;
    }

    public RubricaDominioTestApi DadaUnaRubricaEnEstadoInmutable(EstadoRubrica estado)
    {
        _rubrica = RubricaEvaluacionMother.EnEstadoInmutable(estado);
        CapturarInstantaneaInicial();
        return this;
    }

    public RubricaDominioTestApi DadoUnClonDesdeRubricaPublicada()
    {
        DadaUnaRubricaPublicada();
        _rubricaClonada = _rubrica!.Clonar(
            UuidV7.Nuevo(),
            programaBecaDestinoId: null,
            nombrePersonalizado: null,
            _fechaOperacion,
            _usuarioOperadorId);
        return this;
    }

    public RubricaDominioTestApi DadoUnClonConPesosIncompletos()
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
            _fechaOperacion.AddMinutes(5),
            _usuarioOperadorId);
        return this;
    }

    public RubricaDominioTestApi DadoUnClonConCriteriosAjustadosA100()
    {
        DadoUnClonConPesosIncompletos();
        _rubricaClonada!.AgregarCriterio(
            "Entrevista Personal",
            "Valoración cualitativa de motivación y proyecto de vida.",
            10.00m,
            0.00m,
            20.00m,
            _fechaOperacion.AddMinutes(10),
            _usuarioOperadorId);
        return this;
    }

    public RubricaDominioTestApi CuandoSeCreaRubrica(
        Guid? programaBecaId = null,
        Guid? convocatoriaId = null,
        string nombre = RubricaEvaluacionMother.NombrePorDefecto)
    {
        _rubrica = null;
        _excepcionCapturada = null;

        try
        {
            _rubrica = RubricaEvaluacion.Crear(
                programaBecaId ?? UuidV7.Nuevo(),
                convocatoriaId ?? UuidV7.Nuevo(),
                nombre,
                _fechaOperacion,
                _usuarioOperadorId);
        }
        catch (Exception ex)
        {
            _excepcionCapturada = ex;
        }

        return this;
    }

    public RubricaDominioTestApi CuandoSeAgreganTresCriteriosConPesosDecimalesQueSuman100()
    {
        var rubrica = AsegurarRubrica();
        _excepcionCapturada = null;

        try
        {
            rubrica.AgregarCriterio(
                "  Mérito Académico  ",
                "  Promedio ponderado general.  ",
                33.33m,
                0.00m,
                20.00m,
                _fechaOperacion.AddMinutes(1),
                _usuarioOperadorId);
            rubrica.AgregarCriterio(
                "Situación Socioeconómica",
                "Evaluación del ingreso familiar.",
                33.33m,
                0.00m,
                10.00m,
                _fechaOperacion.AddMinutes(2),
                _usuarioOperadorId);
            rubrica.AgregarCriterio(
                "Impacto Comunitario",
                "Actividades de servicio social.",
                33.34m,
                0.00m,
                100.00m,
                _fechaOperacion.AddMinutes(3),
                _usuarioOperadorId);
        }
        catch (Exception ex)
        {
            _excepcionCapturada = ex;
        }

        return this;
    }

    public RubricaDominioTestApi CuandoSeAgregaCriterio(
        string nombre,
        string descripcion,
        decimal pesoPorcentual,
        decimal puntajeMinimo,
        decimal puntajeMaximo)
    {
        var rubrica = AsegurarRubrica();
        _ultimoCriterio = null;
        _excepcionCapturada = null;

        try
        {
            _ultimoCriterio = rubrica.AgregarCriterio(
                nombre,
                descripcion,
                pesoPorcentual,
                puntajeMinimo,
                puntajeMaximo,
                _fechaOperacion,
                _usuarioOperadorId);
        }
        catch (Exception ex)
        {
            _excepcionCapturada = ex;
        }

        return this;
    }

    public RubricaDominioTestApi CuandoSeEditaElPrimerCriterio(
        string nombre,
        string descripcion,
        decimal pesoPorcentual,
        decimal puntajeMinimo,
        decimal puntajeMaximo)
    {
        var rubrica = AsegurarRubrica();
        var primerCriterioId = rubrica.Criterios.OrderBy(c => c.Orden).First().Id;
        _ultimoCriterio = null;
        _excepcionCapturada = null;

        try
        {
            _ultimoCriterio = rubrica.EditarCriterio(
                primerCriterioId,
                nombre,
                descripcion,
                pesoPorcentual,
                puntajeMinimo,
                puntajeMaximo,
                _fechaOperacion,
                _usuarioOperadorId);
        }
        catch (Exception ex)
        {
            _excepcionCapturada = ex;
        }

        return this;
    }

    public RubricaDominioTestApi CuandoSeEliminaElPrimerCriterioYSeAgregaUnoNuevo()
    {
        var rubrica = AsegurarRubrica();
        var primerCriterioId = rubrica.Criterios.OrderBy(c => c.Orden).First().Id;
        _ultimoCriterio = null;
        _excepcionCapturada = null;

        try
        {
            rubrica.EliminarCriterio(primerCriterioId, _fechaOperacion, _usuarioOperadorId);
            _ultimoCriterio = rubrica.AgregarCriterio(
                "Entrevista Técnica",
                "Evaluación oral ante el comité.",
                60.00m,
                0.00m,
                20.00m,
                _fechaOperacion.AddMinutes(5),
                _usuarioOperadorId);
        }
        catch (Exception ex)
        {
            _excepcionCapturada = ex;
        }

        return this;
    }

    public RubricaDominioTestApi CuandoSeOperaSobreCriterioInexistente(string operacion)
    {
        var rubrica = AsegurarRubrica();
        _excepcionCapturada = null;

        try
        {
            if (string.Equals(operacion, "Editar", StringComparison.Ordinal))
            {
                rubrica.EditarCriterio(
                    UuidV7.Nuevo(),
                    "Criterio",
                    "Descripción",
                    50.00m,
                    0.00m,
                    10.00m,
                    _fechaOperacion,
                    _usuarioOperadorId);
            }
            else
            {
                rubrica.EliminarCriterio(UuidV7.Nuevo(), _fechaOperacion, _usuarioOperadorId);
            }
        }
        catch (Exception ex)
        {
            _excepcionCapturada = ex;
        }

        return this;
    }

    public RubricaDominioTestApi CuandoSePublica()
    {
        var rubrica = AsegurarRubrica();
        _excepcionCapturada = null;

        try
        {
            rubrica.Publicar(_fechaOperacion, _usuarioOperadorId);
        }
        catch (Exception ex)
        {
            _excepcionCapturada = ex;
        }

        return this;
    }

    public RubricaDominioTestApi CuandoSeBloquea(
        MotivoBloqueoRubrica motivo = MotivoBloqueoRubrica.InicioEvaluacion,
        DateTimeOffset? fechaBloqueo = null,
        Guid? usuarioBloqueoId = null)
    {
        var rubrica = AsegurarRubrica();
        _resultadoBloqueo = null;
        _excepcionCapturada = null;

        try
        {
            _resultadoBloqueo = rubrica.Bloquear(
                motivo,
                fechaBloqueo ?? _fechaOperacion,
                usuarioBloqueoId ?? UsuarioSistema.Id);
        }
        catch (Exception ex)
        {
            _excepcionCapturada = ex;
        }

        return this;
    }

    public RubricaDominioTestApi CuandoSeBloqueaConParametroInvalido(string casoInvalido)
        => casoInvalido switch
        {
            "MotivoInvalido" => CuandoSeBloquea((MotivoBloqueoRubrica)999),
            "FechaPorDefecto" => CuandoSeBloqueaConFechaPorDefecto(),
            "UsuarioVacio" => CuandoSeBloquea(usuarioBloqueoId: Guid.Empty),
            _ => throw new ArgumentOutOfRangeException(nameof(casoInvalido), casoInvalido, "Caso inválido desconocido.")
        };

    private RubricaDominioTestApi CuandoSeBloqueaConFechaPorDefecto()
    {
        var rubrica = AsegurarRubrica();
        _resultadoBloqueo = null;
        _excepcionCapturada = null;

        try
        {
            _resultadoBloqueo = rubrica.Bloquear(
                MotivoBloqueoRubrica.InicioEvaluacion,
                default,
                UsuarioSistema.Id);
        }
        catch (Exception ex)
        {
            _excepcionCapturada = ex;
        }

        return this;
    }

    public RubricaDominioTestApi CuandoSeIntentaMutarRubrica(string operacion)
    {
        var rubrica = AsegurarRubrica();
        var criterioId = rubrica.Criterios.First().Id;
        _excepcionCapturada = null;

        try
        {
            switch (operacion)
            {
                case "Agregar":
                    rubrica.AgregarCriterio(
                        "Criterio Nuevo",
                        "Descripción",
                        10.00m,
                        0.00m,
                        10.00m,
                        _fechaOperacion,
                        _usuarioOperadorId);
                    break;
                case "Editar":
                    rubrica.EditarCriterio(
                        criterioId,
                        "Criterio Editado",
                        "Descripción editada",
                        60.00m,
                        0.00m,
                        20.00m,
                        _fechaOperacion,
                        _usuarioOperadorId);
                    break;
                case "Eliminar":
                    rubrica.EliminarCriterio(criterioId, _fechaOperacion, _usuarioOperadorId);
                    break;
                case "Publicar":
                    rubrica.Publicar(_fechaOperacion, _usuarioOperadorId);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(operacion), operacion, "Operación desconocida.");
            }
        }
        catch (Exception ex)
        {
            _excepcionCapturada = ex;
        }

        return this;
    }

    public RubricaDominioTestApi CuandoSeClona(
        Guid? convocatoriaDestinoId = null,
        Guid? programaBecaDestinoId = null,
        string? nombrePersonalizado = null)
    {
        var origen = AsegurarRubrica();
        _rubricaClonada = null;
        _excepcionCapturada = null;

        try
        {
            _rubricaClonada = origen.Clonar(
                convocatoriaDestinoId ?? UuidV7.Nuevo(),
                programaBecaDestinoId,
                nombrePersonalizado,
                _fechaOperacion,
                _usuarioOperadorId);
        }
        catch (Exception ex)
        {
            _excepcionCapturada = ex;
        }

        return this;
    }

    public RubricaDominioTestApi CuandoSeEditanAgreganYEliminanCriteriosDelClon()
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
                _fechaOperacion.AddMinutes(5),
                _usuarioOperadorId);

            clon.EliminarCriterio(
                criteriosOrdenados[1].Id,
                _fechaOperacion.AddMinutes(10),
                _usuarioOperadorId);

            clon.AgregarCriterio(
                "Ensayo de Motivación",
                "Nuevo criterio exclusivo de la convocatoria clonada.",
                50.00m,
                0.00m,
                100.00m,
                _fechaOperacion.AddMinutes(15),
                _usuarioOperadorId);
        }
        catch (Exception ex)
        {
            _excepcionCapturada = ex;
        }

        return this;
    }

    public RubricaDominioTestApi CuandoSePublicaElClon()
    {
        var clon = AsegurarClon();
        _excepcionCapturada = null;

        try
        {
            clon.Publicar(_fechaOperacion.AddMinutes(20), _usuarioOperadorId);
        }
        catch (Exception ex)
        {
            _excepcionCapturada = ex;
        }

        return this;
    }

    public RubricaDominioTestApi EntoncesNaceEnBorradorConNombreNormalizado(
        Guid programaEsperado,
        Guid convocatoriaEsperada,
        string nombreNormalizadoEsperado)
    {
        _excepcionCapturada.Should().BeNull();
        var rubrica = AsegurarRubrica();

        rubrica.Id.Should().NotBe(Guid.Empty);
        UuidV7.EsVersion7(rubrica.Id).Should().BeTrue();
        rubrica.ProgramaBecaId.Should().Be(programaEsperado);
        rubrica.ConvocatoriaId.Should().Be(convocatoriaEsperada);
        rubrica.Nombre.Should().Be(nombreNormalizadoEsperado);
        rubrica.Estado.Should().Be(EstadoRubrica.Borrador);
        rubrica.Criterios.Should().BeEmpty();
        rubrica.SumaPesos.Should().Be(0.00m);
        rubrica.DiferenciaPara100.Should().Be(100.00m);
        rubrica.FechaPublicacion.Should().BeNull();
        rubrica.MotivoBloqueo.Should().BeNull();
        rubrica.FechaBloqueo.Should().BeNull();
        rubrica.FechaCreacion.Should().Be(_fechaOperacion);
        rubrica.UsuarioCreacionId.Should().Be(_usuarioOperadorId);
        rubrica.Version.Should().Be(1);

        return this;
    }

    public RubricaDominioTestApi EntoncesTieneCriteriosConOrdenesYSumaExacta(
        decimal sumaEsperada,
        decimal diferenciaEsperada,
        params int[] ordenesEsperados)
    {
        _excepcionCapturada.Should().BeNull();
        var rubrica = AsegurarRubrica();

        rubrica.Criterios.OrderBy(c => c.Orden).Select(c => c.Orden).Should().Equal(ordenesEsperados);
        rubrica.Criterios.Should().OnlyContain(c => c.RubricaEvaluacionId == rubrica.Id);
        rubrica.SumaPesos.Should().Be(sumaEsperada);
        rubrica.DiferenciaPara100.Should().Be(diferenciaEsperada);
        rubrica.Criterios.OrderBy(c => c.Orden).First().Nombre.Should().Be("Mérito Académico");
        rubrica.Criterios.OrderBy(c => c.Orden).First().Descripcion.Should().Be("Promedio ponderado general.");

        return this;
    }

    public RubricaDominioTestApi EntoncesElCriterioEditadoConservaOrdenYActualizaPesos(
        string nombreNormalizadoEsperado,
        string descripcionNormalizadaEsperada,
        decimal pesoEsperado,
        decimal puntajeMinimoEsperado,
        decimal puntajeMaximoEsperado,
        decimal sumaTotalEsperada,
        decimal diferenciaEsperada)
    {
        _excepcionCapturada.Should().BeNull();
        var rubrica = AsegurarRubrica();
        var criterio = _ultimoCriterio ?? throw new InvalidOperationException("No hay criterio editado.");

        criterio.Nombre.Should().Be(nombreNormalizadoEsperado);
        criterio.Descripcion.Should().Be(descripcionNormalizadaEsperada);
        criterio.PesoPorcentual.Should().Be(pesoEsperado);
        criterio.PuntajeMinimo.Should().Be(puntajeMinimoEsperado);
        criterio.PuntajeMaximo.Should().Be(puntajeMaximoEsperado);
        criterio.Orden.Should().Be(1);
        rubrica.SumaPesos.Should().Be(sumaTotalEsperada);
        rubrica.DiferenciaPara100.Should().Be(diferenciaEsperada);
        rubrica.FechaUltimaModificacion.Should().Be(_fechaOperacion);
        rubrica.UsuarioModificacionId.Should().Be(_usuarioOperadorId);

        return this;
    }

    public RubricaDominioTestApi EntoncesLosOrdenesDeCriteriosSon(params int[] ordenesEsperados)
    {
        _excepcionCapturada.Should().BeNull();
        var rubrica = AsegurarRubrica();
        rubrica.Criterios.OrderBy(c => c.Orden).Select(c => c.Orden).Should().Equal(ordenesEsperados);
        return this;
    }

    public RubricaDominioTestApi EntoncesQuedaPublicadaConAuditoria()
    {
        _excepcionCapturada.Should().BeNull();
        var rubrica = AsegurarRubrica();

        rubrica.Estado.Should().Be(EstadoRubrica.Publicada);
        rubrica.FechaPublicacion.Should().Be(_fechaOperacion);
        rubrica.MotivoBloqueo.Should().BeNull();
        rubrica.FechaBloqueo.Should().BeNull();
        rubrica.FechaUltimaModificacion.Should().Be(_fechaOperacion);
        rubrica.UsuarioModificacionId.Should().Be(_usuarioOperadorId);
        rubrica.Version.Should().Be(_instantaneaInicial!.Version + 1);

        return this;
    }

    public RubricaDominioTestApi EntoncesQuedaBloqueadaConMotivoYFechaUtc(
        MotivoBloqueoRubrica motivoEsperado,
        DateTimeOffset fechaBloqueoOriginal)
    {
        _excepcionCapturada.Should().BeNull();
        _resultadoBloqueo.Should().BeTrue();
        var rubrica = AsegurarRubrica();
        var fechaUtc = fechaBloqueoOriginal.ToUniversalTime();

        rubrica.Estado.Should().Be(EstadoRubrica.Bloqueada);
        rubrica.MotivoBloqueo.Should().Be(motivoEsperado);
        rubrica.FechaBloqueo.Should().Be(fechaUtc);
        rubrica.FechaBloqueo!.Value.Offset.Should().Be(TimeSpan.Zero);
        rubrica.FechaUltimaModificacion.Should().Be(fechaUtc);
        rubrica.UsuarioModificacionId.Should().Be(UsuarioSistema.Id);
        rubrica.Version.Should().Be(_instantaneaInicial!.Version + 1);

        return this;
    }

    public RubricaDominioTestApi EntoncesElBloqueoEsIdempotenteYConservaDatosOriginales()
    {
        _excepcionCapturada.Should().BeNull();
        _resultadoBloqueo.Should().BeFalse();
        return EntoncesLaRubricaPermaneceIntacta();
    }

    public RubricaDominioTestApi EntoncesNaceClonEnBorradorHeredandoProgramaYNombre(
        Guid convocatoriaDestinoEsperada)
    {
        var origen = AsegurarRubrica();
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
        clon.FechaCreacion.Should().Be(_fechaOperacion.ToUniversalTime());
        clon.UsuarioCreacionId.Should().Be(_usuarioOperadorId);
        clon.Version.Should().Be(1);

        return this;
    }

    public RubricaDominioTestApi EntoncesNaceClonEnBorradorConDestinoYNombrePersonalizado(
        Guid programaBecaDestinoEsperado,
        Guid convocatoriaDestinoEsperada,
        string nombreNormalizadoEsperado)
    {
        var origen = AsegurarRubrica();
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

    public RubricaDominioTestApi EntoncesElClonTieneCriteriosIndependientesConMismoOrden()
    {
        var origen = AsegurarRubrica();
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

    public RubricaDominioTestApi EntoncesLosOrdenesDeCriteriosDelClonSon(params int[] ordenesEsperados)
    {
        var clon = AsegurarClonExitoso();
        clon.Criterios.OrderBy(c => c.Orden).Select(c => c.Orden).Should().Equal(ordenesEsperados);
        return this;
    }

    public RubricaDominioTestApi EntoncesElClonReflejaSusCambiosEnBorrador(
        decimal sumaPesosEsperada,
        int cantidadCriteriosEsperada)
    {
        var clon = AsegurarClonExitoso();
        clon.Estado.Should().Be(EstadoRubrica.Borrador);
        clon.Criterios.Should().HaveCount(cantidadCriteriosEsperada);
        clon.SumaPesos.Should().Be(sumaPesosEsperada);
        return this;
    }

    public RubricaDominioTestApi EntoncesElClonQuedaPublicado()
    {
        var clon = AsegurarClonExitoso();
        clon.Estado.Should().Be(EstadoRubrica.Publicada);
        clon.FechaPublicacion.Should().Be(_fechaOperacion.AddMinutes(20).ToUniversalTime());
        return this;
    }

    public RubricaDominioTestApi EntoncesElClonPermaneceEnBorrador()
    {
        var clon = AsegurarClon();
        clon.Estado.Should().Be(EstadoRubrica.Borrador);
        clon.FechaPublicacion.Should().BeNull();
        return this;
    }

    public RubricaDominioTestApi EntoncesLaRubricaPermaneceIntacta()
    {
        var rubrica = AsegurarRubrica();
        var instantanea = _instantaneaInicial
            ?? throw new InvalidOperationException("No se capturó instantánea inicial de la rúbrica.");

        rubrica.Id.Should().Be(instantanea.Id);
        rubrica.ProgramaBecaId.Should().Be(instantanea.ProgramaBecaId);
        rubrica.ConvocatoriaId.Should().Be(instantanea.ConvocatoriaId);
        rubrica.Nombre.Should().Be(instantanea.Nombre);
        rubrica.Estado.Should().Be(instantanea.Estado);
        rubrica.FechaPublicacion.Should().Be(instantanea.FechaPublicacion);
        rubrica.MotivoBloqueo.Should().Be(instantanea.MotivoBloqueo);
        rubrica.FechaBloqueo.Should().Be(instantanea.FechaBloqueo);
        rubrica.SumaPesos.Should().Be(instantanea.SumaPesos);
        rubrica.Version.Should().Be(instantanea.Version);

        var criteriosActuales = rubrica.Criterios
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

    public RubricaDominioTestApi EntoncesFallaConRubricaInvalida()
        => EntoncesFallaConReglaNegocio<RubricaEvaluacionInvalidaException>(
            RubricaEvaluacionInvalidaException.CodigoError,
            400);

    public RubricaDominioTestApi EntoncesFallaConCriterioInvalido()
        => EntoncesFallaConReglaNegocio<CriterioEvaluacionInvalidoException>(
            CriterioEvaluacionInvalidoException.CodigoError,
            400);

    public RubricaDominioTestApi EntoncesFallaConCriterioNoEncontrado()
        => EntoncesFallaConDominio<CriterioNoEncontradoException>(
            CriterioNoEncontradoException.CodigoError,
            404);

    public RubricaDominioTestApi EntoncesFallaConPesosInvalidos(
        decimal diferenciaEsperada,
        string fragmentoMensajeEsperado)
    {
        _excepcionCapturada.Should().BeOfType<PesosInvalidosException>();
        var excepcion = (PesosInvalidosException)_excepcionCapturada!;
        excepcion.Codigo.Should().Be(PesosInvalidosException.CodigoError);
        excepcion.EstadoHttp.Should().Be(422);
        excepcion.DiferenciaPara100.Should().Be(diferenciaEsperada);
        excepcion.Message.Should().Contain(fragmentoMensajeEsperado);
        return this;
    }

    public RubricaDominioTestApi EntoncesFallaConPesosInvalidos()
        => EntoncesFallaConReglaNegocio<PesosInvalidosException>(
            PesosInvalidosException.CodigoError,
            422);

    public RubricaDominioTestApi EntoncesFallaConRubricaNoPublicada()
        => EntoncesFallaConReglaNegocio<RubricaNoPublicadaException>(
            RubricaNoPublicadaException.CodigoError,
            409);

    public RubricaDominioTestApi EntoncesFallaConRubricaBloqueadaParaEstado(EstadoRubrica estadoInmutable)
    {
        _excepcionCapturada.Should().BeOfType<RubricaBloqueadaException>();
        var excepcion = (RubricaBloqueadaException)_excepcionCapturada!;
        excepcion.Codigo.Should().Be(RubricaBloqueadaException.CodigoError);
        excepcion.EstadoHttp.Should().Be(409);

        var mensajeEsperado = estadoInmutable == EstadoRubrica.Publicada
            ? "La rúbrica está publicada y no admite modificaciones; los cambios requieren una rúbrica nueva."
            : "La rúbrica está bloqueada desde 2026-11-22 14:30:00 UTC por inicio de la etapa de evaluación; los cambios requieren una rúbrica nueva.";
        excepcion.Message.Should().Be(mensajeEsperado);

        return this;
    }

    public RubricaDominioTestApi EntoncesFallaConRubricaOrigenNoClonable()
        => EntoncesFallaConReglaNegocio<RubricaOrigenNoClonableException>(
            RubricaOrigenNoClonableException.CodigoError,
            422);

    public RubricaDominioTestApi EntoncesFallaConArgumentoInvalido()
    {
        _excepcionCapturada.Should().BeAssignableTo<ArgumentException>();
        return this;
    }

    private RubricaDominioTestApi EntoncesFallaConReglaNegocio<TExcepcion>(
        string codigoEsperado,
        int estadoHttpEsperado)
        where TExcepcion : ExcepcionReglaNegocio
        => EntoncesFallaConDominio<TExcepcion>(codigoEsperado, estadoHttpEsperado);

    private RubricaDominioTestApi EntoncesFallaConDominio<TExcepcion>(
        string codigoEsperado,
        int estadoHttpEsperado)
        where TExcepcion : DomainException
    {
        _excepcionCapturada.Should().BeOfType<TExcepcion>();
        var excepcion = (TExcepcion)_excepcionCapturada!;
        excepcion.Codigo.Should().Be(codigoEsperado);
        excepcion.EstadoHttp.Should().Be(estadoHttpEsperado);
        return this;
    }

    private void CapturarInstantaneaInicial()
    {
        var rubrica = AsegurarRubrica();
        _instantaneaInicial = new InstantaneaRubrica(
            rubrica.Id,
            rubrica.ProgramaBecaId,
            rubrica.ConvocatoriaId,
            rubrica.Nombre,
            rubrica.Estado,
            rubrica.FechaPublicacion,
            rubrica.MotivoBloqueo,
            rubrica.FechaBloqueo,
            rubrica.SumaPesos,
            rubrica.Version,
            rubrica.Criterios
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

    private RubricaEvaluacion AsegurarRubrica()
        => _rubrica ?? throw new InvalidOperationException("Debe configurar o crear una rúbrica antes de ejecutar esta acción.");

    private RubricaEvaluacion AsegurarClon()
        => _rubricaClonada ?? throw new InvalidOperationException("No existe una rúbrica clonada en el escenario.");

    private RubricaEvaluacion AsegurarClonExitoso()
    {
        _excepcionCapturada.Should().BeNull();
        return AsegurarClon();
    }
}
