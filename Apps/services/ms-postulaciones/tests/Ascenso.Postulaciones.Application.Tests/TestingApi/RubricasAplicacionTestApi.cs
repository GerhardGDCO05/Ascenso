using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.Rubricas.Comandos.AgregarCriterio;
using Ascenso.Postulaciones.Application.Rubricas.Comandos.BloquearRubrica;
using Ascenso.Postulaciones.Application.Rubricas.Comandos.ClonarRubrica;
using Ascenso.Postulaciones.Application.Rubricas.Comandos.CrearRubrica;
using Ascenso.Postulaciones.Application.Rubricas.Comandos.EditarCriterio;
using Ascenso.Postulaciones.Application.Rubricas.Comandos.EliminarCriterio;
using Ascenso.Postulaciones.Application.Rubricas.Comandos.PublicarRubrica;
using Ascenso.Postulaciones.Application.Rubricas.Consultas.ObtenerRubrica;
using Ascenso.Postulaciones.Application.Rubricas.DTOs;
using Ascenso.Postulaciones.Application.Tests.ObjectMothers;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Rubricas.Agregados;
using FluentAssertions;
using FluentValidation;
using NSubstitute;

namespace Ascenso.Postulaciones.Application.Tests.TestingApi;

/// <summary>
/// Testing API fluida unificada para todos los casos de uso de RF-07 (HU 7.1, 7.2 y 7.3).
/// Usa dominio real en memoria, reloj fijo y dobles únicamente en puertos de frontera
/// (cero verificaciones sobre stubs de lectura; verificaciones asíncronas con await solo en escrituras).
/// </summary>
public sealed class RubricasAplicacionTestApi
{
    private readonly IUsuarioActual _usuarioActual = Substitute.For<IUsuarioActual>();
    private readonly IRubricaRepository _rubricaRepository = Substitute.For<IRubricaRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    private readonly DateTimeOffset _ahora = new(2026, 11, 29, 15, 30, 0, TimeSpan.Zero);
    private readonly Guid _usuarioAutenticadoId = UuidV7.Nuevo();

    private Guid _rubricaId = UuidV7.Nuevo();
    private RubricaEvaluacion? _rubricaExistente;
    private RubricaEvaluacion? _rubricaReleidaTrasConflicto;
    private bool _existeRubricaEnDestino;
    private ExcepcionConflictoConcurrencia? _conflictoAlGuardar;

    private RubricaEvaluacion? _rubricaAgregada;
    private RubricaDto? _respuesta;
    private Exception? _excepcionCapturada;

    public RubricasAplicacionTestApi()
    {
        _usuarioActual.EstaAutenticado.Returns(true);
        _usuarioActual.UsuarioId.Returns(_usuarioAutenticadoId);

        _rubricaRepository
            .AgregarAsync(
                Arg.Do<RubricaEvaluacion>(rubrica => _rubricaAgregada = rubrica),
                Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        _unitOfWork
            .GuardarCambiosAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(1));
    }

    public RubricasAplicacionTestApi DadoUsuarioNoAutenticado()
    {
        _usuarioActual.EstaAutenticado.Returns(false);
        _usuarioActual.UsuarioId.Returns(Guid.Empty);
        return this;
    }

    public RubricasAplicacionTestApi DadaUnaRubricaEnBorrador(
        string nombre = RubricaEvaluacionMother.NombrePorDefecto)
    {
        _rubricaExistente = RubricaEvaluacionMother.EnBorrador(nombre: nombre);
        _rubricaId = _rubricaExistente.Id;
        return this;
    }

    public RubricasAplicacionTestApi DadaUnaRubricaEnBorradorConPesosIncompletos()
    {
        _rubricaExistente = RubricaEvaluacionMother.EnBorradorConPesosIncompletos();
        _rubricaId = _rubricaExistente.Id;
        return this;
    }

    public RubricasAplicacionTestApi DadaUnaRubricaPublicada(
        string nombre = RubricaEvaluacionMother.NombrePorDefecto)
    {
        _rubricaExistente = RubricaEvaluacionMother.Publicada(nombre: nombre);
        _rubricaId = _rubricaExistente.Id;
        return this;
    }

    public RubricasAplicacionTestApi DadaUnaRubricaBloqueada(
        MotivoBloqueoRubrica motivo = MotivoBloqueoRubrica.InicioEvaluacion,
        string nombre = RubricaEvaluacionMother.NombrePorDefecto,
        DateTimeOffset? fechaBloqueo = null)
    {
        _rubricaExistente = RubricaEvaluacionMother.Bloqueada(
            motivo: motivo,
            nombre: nombre,
            fechaBloqueo: fechaBloqueo);
        _rubricaId = _rubricaExistente.Id;
        return this;
    }

    public RubricasAplicacionTestApi DadaUnaRubricaElegibleParaClonacion(string variante)
        => variante switch
        {
            "PublicadaHeredando" => DadaUnaRubricaPublicada("Rúbrica Excelencia 2026-I"),
            "BloqueadaPersonalizada" => DadaUnaRubricaBloqueada(
                MotivoBloqueoRubrica.PrimeraCalificacion,
                "Rúbrica Base 2026-I"),
            _ => throw new ArgumentOutOfRangeException(nameof(variante), variante, "Variante desconocida.")
        };

    public RubricasAplicacionTestApi DadaUnaRubricaInexistente()
    {
        _rubricaExistente = null;
        _rubricaId = UuidV7.Nuevo();
        return this;
    }

    public RubricasAplicacionTestApi DadoQueYaExisteRubricaEnProgramaYConvocatoria()
    {
        _existeRubricaEnDestino = true;
        return this;
    }

    public RubricasAplicacionTestApi DadoConflictoConcurrenciaConBloqueoGanador(
        MotivoBloqueoRubrica motivoGanador,
        DateTimeOffset fechaBloqueoGanadora)
    {
        _conflictoAlGuardar = new ExcepcionConflictoConcurrencia("Versión obsoleta durante bloqueo concurrente.");
        _rubricaReleidaTrasConflicto = RubricaEvaluacionMother.Bloqueada(
            motivo: motivoGanador,
            fechaBloqueo: fechaBloqueoGanadora);
        return this;
    }

    public RubricasAplicacionTestApi DadoConflictoConcurrenciaSinBloqueoConfirmado(string estadoRelectura)
    {
        _conflictoAlGuardar = new ExcepcionConflictoConcurrencia("Conflicto concurrente ajeno al bloqueo.");
        _rubricaReleidaTrasConflicto = estadoRelectura switch
        {
            "SiguePublicada" => RubricaEvaluacionMother.Publicada(),
            "NoEncontrada" => null,
            _ => throw new ArgumentOutOfRangeException(nameof(estadoRelectura), estadoRelectura, "Estado inválido.")
        };
        return this;
    }

    public async Task<RubricasAplicacionTestApi> CuandoSeCreaRubricaAsync(
        Guid? programaBecaId = null,
        Guid? convocatoriaId = null,
        string nombre = "  Rúbrica Beca 2026-II  ")
    {
        ConfigurarStubsLectura();

        var handler = new CrearRubricaCommandHandler(
            _usuarioActual,
            _rubricaRepository,
            _unitOfWork,
            new CrearRubricaCommandValidator(),
            new RelojFijo(_ahora));

        var command = new CrearRubricaCommand(
            programaBecaId ?? UuidV7.Nuevo(),
            convocatoriaId ?? UuidV7.Nuevo(),
            nombre);

        await EjecutarAsync(() => handler.HandleAsync(command, CancellationToken.None));
        return this;
    }

    public async Task<RubricasAplicacionTestApi> CuandoSeConsultaRubricaAsync(Guid? rubricaIdExplicita = null)
    {
        ConfigurarStubsLectura();

        var handler = new ObtenerRubricaQueryHandler(_usuarioActual, _rubricaRepository);
        var query = new ObtenerRubricaQuery(rubricaIdExplicita ?? _rubricaId);

        await EjecutarAsync(() => handler.HandleAsync(query, CancellationToken.None));
        return this;
    }

    public async Task<RubricasAplicacionTestApi> CuandoSeGestionaCriterioEnBorradorAsync(string operacion)
    {
        ConfigurarStubsLectura();
        var primerCriterioId = _rubricaExistente?.Criterios.OrderBy(c => c.Orden).First().Id ?? UuidV7.Nuevo();

        switch (operacion)
        {
            case "Agregar":
                await EjecutarAsync(() => new AgregarCriterioCommandHandler(
                    _usuarioActual,
                    _rubricaRepository,
                    _unitOfWork,
                    new AgregarCriterioCommandValidator(),
                    new RelojFijo(_ahora)).HandleAsync(
                        new AgregarCriterioCommand(
                            _rubricaId,
                            "Entrevista Personal",
                            "Valoración integral del candidato.",
                            15.00m,
                            0.00m,
                            20.00m),
                        CancellationToken.None));
                break;

            case "Editar":
                await EjecutarAsync(() => new EditarCriterioCommandHandler(
                    _usuarioActual,
                    _rubricaRepository,
                    _unitOfWork,
                    new EditarCriterioCommandValidator(),
                    new RelojFijo(_ahora)).HandleAsync(
                        new EditarCriterioCommand(
                            _rubricaId,
                            primerCriterioId,
                            "Mérito Académico Ajustado",
                            "Promedio ponderado actualizado.",
                            55.00m,
                            0.00m,
                            100.00m),
                        CancellationToken.None));
                break;

            case "Eliminar":
                await EjecutarAsync(() => new EliminarCriterioCommandHandler(
                    _usuarioActual,
                    _rubricaRepository,
                    _unitOfWork,
                    new RelojFijo(_ahora)).HandleAsync(
                        new EliminarCriterioCommand(_rubricaId, primerCriterioId),
                        CancellationToken.None));
                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(operacion), operacion, "Operación desconocida.");
        }

        return this;
    }

    public async Task<RubricasAplicacionTestApi> CuandoSePublicaRubricaAsync(Guid? rubricaIdExplicita = null)
    {
        ConfigurarStubsLectura();

        var handler = new PublicarRubricaCommandHandler(
            _usuarioActual,
            _rubricaRepository,
            _unitOfWork,
            new RelojFijo(_ahora));

        await EjecutarAsync(() => handler.HandleAsync(
            new PublicarRubricaCommand(rubricaIdExplicita ?? _rubricaId),
            CancellationToken.None));

        return this;
    }

    public async Task<RubricasAplicacionTestApi> CuandoSeBloqueaRubricaAsync(
        MotivoBloqueoRubrica motivo = MotivoBloqueoRubrica.InicioEvaluacion)
    {
        ConfigurarStubsLectura();

        var handler = new BloquearRubricaCommandHandler(
            _rubricaRepository,
            _unitOfWork,
            new RelojFijo(_ahora));

        await EjecutarAsync(() => handler.HandleAsync(
            new BloquearRubricaCommand(_rubricaId, motivo),
            CancellationToken.None));

        return this;
    }

    public async Task<RubricasAplicacionTestApi> CuandoSeClonaRubricaAsync(
        Guid? convocatoriaDestinoId = null,
        Guid? programaBecaDestinoId = null,
        string? nombrePersonalizado = null,
        Guid? rubricaOrigenIdExplicita = null)
    {
        ConfigurarStubsLectura();

        var handler = new ClonarRubricaCommandHandler(
            _usuarioActual,
            _rubricaRepository,
            _unitOfWork,
            new ClonarRubricaCommandValidator(),
            new RelojFijo(_ahora));

        var command = new ClonarRubricaCommand(
            rubricaOrigenIdExplicita ?? _rubricaId,
            convocatoriaDestinoId ?? UuidV7.Nuevo(),
            programaBecaDestinoId,
            nombrePersonalizado);

        await EjecutarAsync(() => handler.HandleAsync(command, CancellationToken.None));
        return this;
    }

    public async Task<RubricasAplicacionTestApi> CuandoSeEjecutaCasoDeUsoAsync(string casoDeUso)
    {
        return casoDeUso switch
        {
            "Crear" => await CuandoSeCreaRubricaAsync(),
            "Obtener" => await CuandoSeConsultaRubricaAsync(),
            "AgregarCriterio" => await CuandoSeGestionaCriterioEnBorradorAsync("Agregar"),
            "EditarCriterio" => await CuandoSeGestionaCriterioEnBorradorAsync("Editar"),
            "EliminarCriterio" => await CuandoSeGestionaCriterioEnBorradorAsync("Eliminar"),
            "Publicar" => await CuandoSePublicaRubricaAsync(),
            "Bloquear" => await CuandoSeBloqueaRubricaAsync(),
            "Clonar" => await CuandoSeClonaRubricaAsync(),
            _ => throw new ArgumentOutOfRangeException(nameof(casoDeUso), casoDeUso, "Caso de uso desconocido.")
        };
    }

    public async Task<RubricasAplicacionTestApi> CuandoSeEnviaEntradaInvalidaAsync(string escenarioInvalido)
    {
        ConfigurarStubsLectura();

        switch (escenarioInvalido)
        {
            case "CrearNombreVacio":
                return await CuandoSeCreaRubricaAsync(nombre: "   ");

            case "AgregarCriterioInvalido":
                await EjecutarAsync(() => new AgregarCriterioCommandHandler(
                    _usuarioActual,
                    _rubricaRepository,
                    _unitOfWork,
                    new AgregarCriterioCommandValidator(),
                    new RelojFijo(_ahora)).HandleAsync(
                        new AgregarCriterioCommand(_rubricaId, string.Empty, "Desc", 0m, 10m, 5m),
                        CancellationToken.None));
                return this;

            case "EditarCriterioInvalido":
                await EjecutarAsync(() => new EditarCriterioCommandHandler(
                    _usuarioActual,
                    _rubricaRepository,
                    _unitOfWork,
                    new EditarCriterioCommandValidator(),
                    new RelojFijo(_ahora)).HandleAsync(
                        new EditarCriterioCommand(_rubricaId, Guid.Empty, "Nombre", string.Empty, 120m, 0m, 10m),
                        CancellationToken.None));
                return this;

            case "ClonarOrigenVacio":
                return await CuandoSeClonaRubricaAsync(rubricaOrigenIdExplicita: Guid.Empty);

            case "ClonarNombreVacio":
                return await CuandoSeClonaRubricaAsync(nombrePersonalizado: "   ");

            case "ObtenerRubricaIdVacio":
                return await CuandoSeConsultaRubricaAsync(rubricaIdExplicita: Guid.Empty);

            case "EliminarRubricaIdVacio":
                await EjecutarAsync(() => new EliminarCriterioCommandHandler(
                    _usuarioActual,
                    _rubricaRepository,
                    _unitOfWork,
                    new RelojFijo(_ahora)).HandleAsync(
                        new EliminarCriterioCommand(Guid.Empty, UuidV7.Nuevo()),
                        CancellationToken.None));
                return this;

            case "EliminarCriterioIdVacio":
                await EjecutarAsync(() => new EliminarCriterioCommandHandler(
                    _usuarioActual,
                    _rubricaRepository,
                    _unitOfWork,
                    new RelojFijo(_ahora)).HandleAsync(
                        new EliminarCriterioCommand(_rubricaId, Guid.Empty),
                        CancellationToken.None));
                return this;

            case "PublicarRubricaIdVacio":
                return await CuandoSePublicaRubricaAsync(rubricaIdExplicita: Guid.Empty);

            default:
                throw new ArgumentOutOfRangeException(nameof(escenarioInvalido), escenarioInvalido, "Escenario inválido.");
        }
    }

    public async Task<RubricasAplicacionTestApi> CuandoSeClonaConEscenarioValidoAsync(string variante)
    {
        return variante switch
        {
            "PublicadaHeredando" => await CuandoSeClonaRubricaAsync(
                convocatoriaDestinoId: UuidV7.Nuevo()),
            "BloqueadaPersonalizada" => await CuandoSeClonaRubricaAsync(
                convocatoriaDestinoId: UuidV7.Nuevo(),
                programaBecaDestinoId: UuidV7.Nuevo(),
                nombrePersonalizado: "  Rúbrica Posgrado 2027-I  "),
            _ => throw new ArgumentOutOfRangeException(nameof(variante), variante, "Variante desconocida.")
        };
    }

    public async Task<RubricasAplicacionTestApi> CuandoSeClonaSobreMismaConvocatoriaDeOrigenAsync()
    {
        var origen = AsegurarRubricaExistente();
        return await CuandoSeClonaRubricaAsync(
            convocatoriaDestinoId: origen.ConvocatoriaId,
            programaBecaDestinoId: origen.ProgramaBecaId);
    }

    public async Task<RubricasAplicacionTestApi> EntoncesPersisteRubricaNuevaEnBorradorAsync(
        Guid programaEsperado,
        Guid convocatoriaEsperada,
        string nombreNormalizadoEsperado)
    {
        _excepcionCapturada.Should().BeNull();
        _respuesta.Should().NotBeNull();
        _rubricaAgregada.Should().NotBeNull();

        await _rubricaRepository.Received(1).AgregarAsync(_rubricaAgregada!, Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());

        _respuesta!.Id.Should().Be(_rubricaAgregada!.Id);
        _respuesta.ProgramaBecaId.Should().Be(programaEsperado);
        _respuesta.ConvocatoriaId.Should().Be(convocatoriaEsperada);
        _respuesta.Nombre.Should().Be(nombreNormalizadoEsperado);
        _respuesta.Estado.Should().Be("BORRADOR");
        _respuesta.SoloLectura.Should().BeFalse();
        _respuesta.SumaPesos.Should().Be(0.00m);
        _respuesta.DiferenciaPara100.Should().Be(100.00m);

        return this;
    }

    public RubricasAplicacionTestApi EntoncesRetornaRubricaConCriteriosOrdenados()
    {
        _excepcionCapturada.Should().BeNull();
        var origen = AsegurarRubricaExistente();
        _respuesta.Should().NotBeNull();

        _respuesta!.Id.Should().Be(origen.Id);
        _respuesta.Estado.Should().Be("PUBLICADA");
        _respuesta.SoloLectura.Should().BeTrue();
        _respuesta.SumaPesos.Should().Be(100.00m);
        _respuesta.DiferenciaPara100.Should().Be(0.00m);
        _respuesta.Criterios.Select(c => c.Orden).Should().Equal(1, 2);

        return this;
    }

    public async Task<RubricasAplicacionTestApi> EntoncesPersisteMutacionDeCriterioAsync(
        int cantidadCriteriosEsperada,
        decimal sumaPesosEsperada)
    {
        _excepcionCapturada.Should().BeNull();
        _respuesta.Should().NotBeNull();

        await _unitOfWork.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());

        _respuesta!.Estado.Should().Be("BORRADOR");
        _respuesta.Criterios.Should().HaveCount(cantidadCriteriosEsperada);
        _respuesta.SumaPesos.Should().Be(sumaPesosEsperada);

        return this;
    }

    public async Task<RubricasAplicacionTestApi> EntoncesPersisteRubricaPublicadaConRelojFijoAsync()
    {
        _excepcionCapturada.Should().BeNull();
        _respuesta.Should().NotBeNull();

        await _unitOfWork.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());

        _respuesta!.Estado.Should().Be("PUBLICADA");
        _respuesta.SoloLectura.Should().BeTrue();
        _respuesta.FechaPublicacion.Should().Be(_ahora);

        return this;
    }

    public async Task<RubricasAplicacionTestApi> EntoncesPersisteRubricaBloqueadaAsync(string codigoMotivoEsperado)
    {
        _excepcionCapturada.Should().BeNull();
        _respuesta.Should().NotBeNull();

        await _unitOfWork.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());

        _respuesta!.Estado.Should().Be("BLOQUEADA");
        _respuesta.MotivoBloqueo.Should().Be(codigoMotivoEsperado);
        _respuesta.FechaBloqueo.Should().Be(_ahora);
        _respuesta.SoloLectura.Should().BeTrue();

        return this;
    }

    public async Task<RubricasAplicacionTestApi> EntoncesRespondeBloqueoIdempotenteSinGuardarAsync(
        string codigoMotivoOriginal,
        DateTimeOffset fechaBloqueoOriginal)
    {
        _excepcionCapturada.Should().BeNull();
        _respuesta.Should().NotBeNull();

        await _unitOfWork.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);

        _respuesta!.Estado.Should().Be("BLOQUEADA");
        _respuesta.MotivoBloqueo.Should().Be(codigoMotivoOriginal);
        _respuesta.FechaBloqueo.Should().Be(fechaBloqueoOriginal);
        _respuesta.SoloLectura.Should().BeTrue();

        return this;
    }

    public async Task<RubricasAplicacionTestApi> EntoncesResuelveBloqueoConcurrenteYDescartaCambiosPendientesAsync(
        string codigoMotivoGanador,
        DateTimeOffset fechaBloqueoGanadora)
    {
        _excepcionCapturada.Should().BeNull();
        _respuesta.Should().NotBeNull();
        var obsoleta = AsegurarRubricaExistente();

        await _unitOfWork.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
        _rubricaRepository.Received(1).DescartarCambiosPendientes(obsoleta);

        _respuesta!.Estado.Should().Be("BLOQUEADA");
        _respuesta.MotivoBloqueo.Should().Be(codigoMotivoGanador);
        _respuesta.FechaBloqueo.Should().Be(fechaBloqueoGanadora);
        _respuesta.SoloLectura.Should().BeTrue();

        return this;
    }

    public async Task<RubricasAplicacionTestApi> EntoncesPropagaConflictoConcurrenciaYDescartaCambiosPendientesAsync()
    {
        var obsoleta = AsegurarRubricaExistente();
        _excepcionCapturada.Should().BeSameAs(_conflictoAlGuardar);

        await _unitOfWork.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
        _rubricaRepository.Received(1).DescartarCambiosPendientes(obsoleta);

        return this;
    }

    public async Task<RubricasAplicacionTestApi> EntoncesPersisteClonEnBorradorAsync(
        string nombreEsperado,
        bool heredaProgramaDeOrigen)
    {
        _excepcionCapturada.Should().BeNull();
        _respuesta.Should().NotBeNull();
        _rubricaAgregada.Should().NotBeNull();
        var origen = AsegurarRubricaExistente();

        await _rubricaRepository.Received(1).AgregarAsync(_rubricaAgregada!, Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());

        _respuesta!.Id.Should().Be(_rubricaAgregada!.Id);
        _respuesta.Id.Should().NotBe(origen.Id);
        _respuesta.RubricaOrigenClonadaId.Should().Be(origen.Id);
        _respuesta.Nombre.Should().Be(nombreEsperado);
        _respuesta.Estado.Should().Be("BORRADOR");
        _respuesta.SoloLectura.Should().BeFalse();
        _respuesta.FechaPublicacion.Should().BeNull();
        _respuesta.MotivoBloqueo.Should().BeNull();
        _respuesta.FechaBloqueo.Should().BeNull();
        _respuesta.Criterios.Should().HaveCount(origen.Criterios.Count);
        _respuesta.Criterios.Select(c => c.Id).Should().NotIntersectWith(origen.Criterios.Select(c => c.Id));

        if (heredaProgramaDeOrigen)
        {
            _respuesta.ProgramaBecaId.Should().Be(origen.ProgramaBecaId);
        }
        else
        {
            _respuesta.ProgramaBecaId.Should().NotBe(origen.ProgramaBecaId);
        }

        return this;
    }

    public async Task<RubricasAplicacionTestApi> EntoncesFallaConRubricaDuplicadaYSinPersistirAsync()
        => await EntoncesFallaConDominioYSinPersistirAsync<RubricaDuplicadaException>(
            RubricaDuplicadaException.CodigoError,
            409);

    public async Task<RubricasAplicacionTestApi> EntoncesFallaConRubricaNoEncontradaYSinPersistirAsync()
        => await EntoncesFallaConDominioYSinPersistirAsync<RubricaNoEncontradaException>(
            RubricaNoEncontradaException.CodigoError,
            404);

    public async Task<RubricasAplicacionTestApi> EntoncesFallaConNoAutenticadoYSinPersistirAsync()
        => await EntoncesFallaConDominioYSinPersistirAsync<NoAutenticadoException>(
            NoAutenticadoException.CodigoError,
            401);

    public async Task<RubricasAplicacionTestApi> EntoncesFallaConPesosInvalidosYSinPersistirAsync()
        => await EntoncesFallaConDominioYSinPersistirAsync<PesosInvalidosException>(
            PesosInvalidosException.CodigoError,
            422);

    public async Task<RubricasAplicacionTestApi> EntoncesFallaConRubricaNoPublicadaYSinPersistirAsync()
        => await EntoncesFallaConDominioYSinPersistirAsync<RubricaNoPublicadaException>(
            RubricaNoPublicadaException.CodigoError,
            409);

    public async Task<RubricasAplicacionTestApi> EntoncesFallaConRubricaOrigenNoClonableYSinPersistirAsync()
        => await EntoncesFallaConDominioYSinPersistirAsync<RubricaOrigenNoClonableException>(
            RubricaOrigenNoClonableException.CodigoError,
            422);

    public async Task<RubricasAplicacionTestApi> EntoncesFallaValidacionFallidaYSinPersistirAsync()
    {
        _excepcionCapturada.Should().BeOfType<ValidationException>();
        var excepcion = (ValidationException)_excepcionCapturada!;
        excepcion.Errors.Should().NotBeEmpty();
        excepcion.Errors.Should().OnlyContain(
            error => error.ErrorCode == "VALIDACION_FALLIDA");

        await VerificarNoPersistenciaAsync();
        return this;
    }

    private void ConfigurarStubsLectura()
    {
        _rubricaRepository
            .ObtenerParaActualizarPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(_rubricaExistente));

        _rubricaRepository
            .ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(_conflictoAlGuardar is not null ? _rubricaReleidaTrasConflicto : _rubricaExistente));

        _rubricaRepository
            .ExistePorProgramaYConvocatoriaAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(_existeRubricaEnDestino));

        if (_conflictoAlGuardar is not null)
        {
            _unitOfWork
                .GuardarCambiosAsync(Arg.Any<CancellationToken>())
                .Returns<Task<int>>(_ => throw _conflictoAlGuardar);
        }
    }

    private async Task EjecutarAsync(Func<Task<RubricaDto>> accion)
    {
        _respuesta = null;
        _excepcionCapturada = null;

        try
        {
            _respuesta = await accion();
        }
        catch (Exception ex)
        {
            _excepcionCapturada = ex;
        }
    }

    private async Task<RubricasAplicacionTestApi> EntoncesFallaConDominioYSinPersistirAsync<TExcepcion>(
        string codigoEsperado,
        int estadoHttpEsperado)
        where TExcepcion : DomainException
    {
        _excepcionCapturada.Should().BeOfType<TExcepcion>();
        var excepcion = (TExcepcion)_excepcionCapturada!;
        excepcion.Codigo.Should().Be(codigoEsperado);
        excepcion.EstadoHttp.Should().Be(estadoHttpEsperado);

        await VerificarNoPersistenciaAsync();
        return this;
    }

    private async Task VerificarNoPersistenciaAsync()
    {
        await _rubricaRepository.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
        await _unitOfWork.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    private RubricaEvaluacion AsegurarRubricaExistente()
        => _rubricaExistente ?? throw new InvalidOperationException("Debe configurar una rúbrica existente en el escenario.");

    private sealed class RelojFijo(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
