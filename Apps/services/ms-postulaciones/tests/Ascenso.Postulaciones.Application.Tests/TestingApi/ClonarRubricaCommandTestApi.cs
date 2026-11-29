using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.Rubricas.Comandos.ClonarRubrica;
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
/// Testing API fluida para el caso de uso <see cref="ClonarRubricaCommandHandler"/>.
/// Encapsula dobles únicamente en puertos de frontera y usa el dominio real en memoria.
/// </summary>
public sealed class ClonarRubricaCommandTestApi
{
    private readonly IUsuarioActual _usuarioActual = Substitute.For<IUsuarioActual>();
    private readonly IRubricaRepository _rubricaRepository = Substitute.For<IRubricaRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    private readonly DateTimeOffset _ahora = new(2026, 11, 29, 15, 30, 0, TimeSpan.Zero);
    private readonly Guid _usuarioAutenticadoId = UuidV7.Nuevo();

    private Guid _rubricaOrigenId = UuidV7.Nuevo();
    private RubricaEvaluacion? _rubricaOrigen;
    private bool _existeRubricaEnDestino;

    private RubricaEvaluacion? _rubricaPersistida;
    private RubricaDto? _respuesta;
    private Exception? _excepcionCapturada;

    public ClonarRubricaCommandTestApi()
    {
        _usuarioActual.EstaAutenticado.Returns(true);
        _usuarioActual.UsuarioId.Returns(_usuarioAutenticadoId);

        _rubricaRepository
            .AgregarAsync(
                Arg.Do<RubricaEvaluacion>(rubrica => _rubricaPersistida = rubrica),
                Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        _unitOfWork
            .GuardarCambiosAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(1));
    }

    public Guid ProgramaOrigenId => AsegurarOrigen().ProgramaBecaId;

    public Guid ConvocatoriaOrigenId => AsegurarOrigen().ConvocatoriaId;

    public ClonarRubricaCommandTestApi DadaUnaRubricaPublicada(
        string nombre = RubricaEvaluacionMother.NombrePorDefecto)
    {
        _rubricaOrigen = RubricaEvaluacionMother.Publicada(nombre: nombre);
        _rubricaOrigenId = _rubricaOrigen.Id;
        return this;
    }

    public ClonarRubricaCommandTestApi DadaUnaRubricaBloqueada(
        MotivoBloqueoRubrica motivo = MotivoBloqueoRubrica.PrimeraCalificacion,
        string nombre = RubricaEvaluacionMother.NombrePorDefecto)
    {
        _rubricaOrigen = RubricaEvaluacionMother.Bloqueada(motivo: motivo, nombre: nombre);
        _rubricaOrigenId = _rubricaOrigen.Id;
        return this;
    }

    public ClonarRubricaCommandTestApi DadaUnaRubricaEnBorrador()
    {
        _rubricaOrigen = RubricaEvaluacionMother.EnBorrador();
        _rubricaOrigenId = _rubricaOrigen.Id;
        return this;
    }

    public ClonarRubricaCommandTestApi DadaUnaRubricaInexistente()
    {
        _rubricaOrigen = null;
        _rubricaOrigenId = UuidV7.Nuevo();
        return this;
    }

    public ClonarRubricaCommandTestApi DadoQueYaExisteUnaRubricaEnElDestino()
    {
        _existeRubricaEnDestino = true;
        return this;
    }

    public async Task<ClonarRubricaCommandTestApi> CuandoSeClonaAsync(
        Guid? convocatoriaDestinoId = null,
        Guid? programaBecaDestinoId = null,
        string? nombrePersonalizado = null,
        Guid? rubricaOrigenIdExplicita = null,
        CancellationToken cancellationToken = default)
    {
        var origenId = rubricaOrigenIdExplicita ?? _rubricaOrigenId;
        var convocatoriaDestino = convocatoriaDestinoId ?? UuidV7.Nuevo();

        _rubricaRepository
            .ObtenerPorIdAsync(origenId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(_rubricaOrigen));

        _rubricaRepository
            .ExistePorProgramaYConvocatoriaAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(_existeRubricaEnDestino));

        var handler = new ClonarRubricaCommandHandler(
            _usuarioActual,
            _rubricaRepository,
            _unitOfWork,
            new ClonarRubricaCommandValidator(),
            new RelojFijo(_ahora));

        var command = new ClonarRubricaCommand(
            origenId,
            convocatoriaDestino,
            programaBecaDestinoId,
            nombrePersonalizado);

        _respuesta = null;
        _excepcionCapturada = null;

        try
        {
            _respuesta = await handler.HandleAsync(command, cancellationToken);
        }
        catch (Exception ex)
        {
            _excepcionCapturada = ex;
        }

        return this;
    }

    public async Task<ClonarRubricaCommandTestApi> CuandoSeClonaSobreLaMismaConvocatoriaDeOrigenAsync(
        CancellationToken cancellationToken = default)
    {
        var origen = AsegurarOrigen();
        return await CuandoSeClonaAsync(
            convocatoriaDestinoId: origen.ConvocatoriaId,
            programaBecaDestinoId: origen.ProgramaBecaId,
            cancellationToken: cancellationToken);
    }

    public async Task<ClonarRubricaCommandTestApi> EntoncesPersisteClonEnBorradorHeredandoProgramaYNombreAsync(
        Guid convocatoriaDestinoEsperada)
    {
        var origen = AsegurarOrigen();
        await VerificarPersistenciaExitosaAsync();

        _respuesta!.Id.Should().Be(_rubricaPersistida!.Id);
        _respuesta.Id.Should().NotBe(origen.Id);
        _respuesta.ProgramaBecaId.Should().Be(origen.ProgramaBecaId);
        _respuesta.ConvocatoriaId.Should().Be(convocatoriaDestinoEsperada);
        _respuesta.Nombre.Should().Be(origen.Nombre);
        _respuesta.Estado.Should().Be("BORRADOR");
        _respuesta.SoloLectura.Should().BeFalse();
        _respuesta.FechaPublicacion.Should().BeNull();
        _respuesta.MotivoBloqueo.Should().BeNull();
        _respuesta.FechaBloqueo.Should().BeNull();
        _respuesta.RubricaOrigenClonadaId.Should().Be(origen.Id);
        _respuesta.SumaPesos.Should().Be(100.00m);
        _respuesta.DiferenciaPara100.Should().Be(0.00m);

        VerificarCriteriosCopiadosIndependientes(origen, _respuesta);

        return this;
    }

    public async Task<ClonarRubricaCommandTestApi> EntoncesPersisteClonEnBorradorConDestinoYNombrePersonalizadoAsync(
        Guid programaBecaDestinoEsperado,
        Guid convocatoriaDestinoEsperada,
        string nombreNormalizadoEsperado)
    {
        var origen = AsegurarOrigen();
        await VerificarPersistenciaExitosaAsync();

        _respuesta!.Id.Should().Be(_rubricaPersistida!.Id);
        _respuesta.Id.Should().NotBe(origen.Id);
        _respuesta.ProgramaBecaId.Should().Be(programaBecaDestinoEsperado);
        _respuesta.ConvocatoriaId.Should().Be(convocatoriaDestinoEsperada);
        _respuesta.Nombre.Should().Be(nombreNormalizadoEsperado);
        _respuesta.Estado.Should().Be("BORRADOR");
        _respuesta.SoloLectura.Should().BeFalse();
        _respuesta.FechaPublicacion.Should().BeNull();
        _respuesta.MotivoBloqueo.Should().BeNull();
        _respuesta.FechaBloqueo.Should().BeNull();
        _respuesta.RubricaOrigenClonadaId.Should().Be(origen.Id);

        VerificarCriteriosCopiadosIndependientes(origen, _respuesta);

        return this;
    }

    public async Task<ClonarRubricaCommandTestApi> EntoncesFallaConRubricaNoEncontradaYSinPersistirAsync()
        => await EntoncesFallaConExcepcionDominioYSinPersistirAsync<RubricaNoEncontradaException>(
            RubricaNoEncontradaException.CodigoError,
            404);

    public async Task<ClonarRubricaCommandTestApi> EntoncesFallaConRubricaOrigenNoClonableYSinPersistirAsync()
        => await EntoncesFallaConExcepcionDominioYSinPersistirAsync<RubricaOrigenNoClonableException>(
            RubricaOrigenNoClonableException.CodigoError,
            422);

    public async Task<ClonarRubricaCommandTestApi> EntoncesFallaConRubricaDuplicadaYSinPersistirAsync()
        => await EntoncesFallaConExcepcionDominioYSinPersistirAsync<RubricaDuplicadaException>(
            RubricaDuplicadaException.CodigoError,
            409);

    public async Task<ClonarRubricaCommandTestApi> EntoncesFallaValidacionConCodigoYSinPersistirAsync(
        string codigoErrorEsperado = ClonarRubricaCommandValidator.CodigoErrorValidacion)
    {
        _excepcionCapturada.Should().BeOfType<ValidationException>();
        var excepcion = (ValidationException)_excepcionCapturada!;
        excepcion.Errors.Should().NotBeEmpty();
        excepcion.Errors.Should().OnlyContain(error => error.ErrorCode == codigoErrorEsperado);

        await VerificarNoPersistenciaAsync();
        return this;
    }

    private async Task VerificarPersistenciaExitosaAsync()
    {
        _excepcionCapturada.Should().BeNull();
        _respuesta.Should().NotBeNull();
        _rubricaPersistida.Should().NotBeNull();

        await _rubricaRepository.Received(1)
            .AgregarAsync(_rubricaPersistida!, Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1)
            .GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    private async Task<ClonarRubricaCommandTestApi> EntoncesFallaConExcepcionDominioYSinPersistirAsync<TExcepcion>(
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
        await _rubricaRepository.DidNotReceiveWithAnyArgs()
            .AgregarAsync(default!, default);
        await _unitOfWork.DidNotReceiveWithAnyArgs()
            .GuardarCambiosAsync(default);
    }

    private static void VerificarCriteriosCopiadosIndependientes(
        RubricaEvaluacion origen,
        RubricaDto dto)
    {
        var criteriosOrigen = origen.Criterios.OrderBy(c => c.Orden).ToList();
        dto.Criterios.Should().HaveCount(criteriosOrigen.Count);

        for (var i = 0; i < criteriosOrigen.Count; i++)
        {
            var original = criteriosOrigen[i];
            var copiado = dto.Criterios[i];

            copiado.Id.Should().NotBe(Guid.Empty);
            copiado.Id.Should().NotBe(original.Id);
            copiado.Nombre.Should().Be(original.Nombre);
            copiado.Descripcion.Should().Be(original.Descripcion);
            copiado.PesoPorcentual.Should().Be(original.PesoPorcentual);
            copiado.PuntajeMinimo.Should().Be(original.PuntajeMinimo);
            copiado.PuntajeMaximo.Should().Be(original.PuntajeMaximo);
            copiado.Orden.Should().Be(original.Orden);
        }
    }

    private RubricaEvaluacion AsegurarOrigen()
        => _rubricaOrigen ?? throw new InvalidOperationException("Debe configurar una rúbrica origen.");

    private sealed class RelojFijo : TimeProvider
    {
        private readonly DateTimeOffset _utcNow;

        public RelojFijo(DateTimeOffset utcNow)
        {
            _utcNow = utcNow;
        }

        public override DateTimeOffset GetUtcNow() => _utcNow;
    }
}
