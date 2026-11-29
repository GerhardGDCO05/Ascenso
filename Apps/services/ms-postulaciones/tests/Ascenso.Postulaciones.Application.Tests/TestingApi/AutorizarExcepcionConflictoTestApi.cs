using Ascenso.Postulaciones.Application.Asignaciones.Comandos.AutorizarExcepcionEvaluadorUnico;
using Ascenso.Postulaciones.Application.Asignaciones.DTOs;
using Ascenso.Postulaciones.Application.Consolidacion.Interfaces;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.Tests.ObjectMothers;
using Ascenso.Postulaciones.Domain.Asignaciones.Agregados;
using Ascenso.Postulaciones.Domain.Asignaciones.Entidades;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Ascenso.Postulaciones.Application.Tests.TestingApi;

/// <summary>
/// Testing API fluida para verificar el bloqueo real de conflicto de interés del decisor
/// en <see cref="AutorizarExcepcionEvaluadorUnicoCommandHandler"/>.
/// </summary>
public sealed class AutorizarExcepcionConflictoTestApi
{
    private const string JustificacionValida =
        "Único evaluador especialista disponible en el comité para esta postulación.";

    private readonly IUsuarioActual _usuarioActual = Substitute.For<IUsuarioActual>();
    private readonly IExcepcionEvaluadorUnicoRepository _excepcionRepository =
        Substitute.For<IExcepcionEvaluadorUnicoRepository>();
    private readonly IAsignacionEvaluacionRepository _asignacionRepository =
        Substitute.For<IAsignacionEvaluacionRepository>();
    private readonly IConsolidadorPostulacionEvaluacion _consolidadorPostulacion =
        Substitute.For<IConsolidadorPostulacionEvaluacion>();
    private readonly IVerificadorConflictoInteresDecisor _verificadorConflicto =
        Substitute.For<IVerificadorConflictoInteresDecisor>();
    private readonly IConsultaContextoConflictoInteresRepository _consultaContextoRepository =
        Substitute.For<IConsultaContextoConflictoInteresRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    private readonly Dictionary<Guid, List<AsignacionEvaluacion>> _vigentesPorPostulacion = [];
    private readonly Dictionary<Guid, Guid> _convocatoriaContextoPorPostulacion = [];
    private readonly HashSet<(Guid ConvocatoriaId, Guid DecisorId, Guid PostulacionId)> _conflictosRegistrados = [];

    private Guid _convocatoriaId = UuidV7.Nuevo();
    private Guid _coordinadorId = UuidV7.Nuevo();
    private DateTimeOffset _ahora = new(2026, 11, 25, 16, 0, 0, TimeSpan.Zero);

    private ExcepcionEvaluadorUnicoDto? _resultado;
    private Exception? _excepcionCapturada;

    public AutorizarExcepcionConflictoTestApi()
    {
        _usuarioActual.EstaAutenticado.Returns(true);
        _usuarioActual.UsuarioId.Returns(_ => _coordinadorId);

        _excepcionRepository
            .ObtenerPorPostulacionAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<AutorizacionExcepcionEvaluadorUnico?>(null));

        _excepcionRepository
            .AgregarAsync(Arg.Any<AutorizacionExcepcionEvaluadorUnico>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        _unitOfWork
            .GuardarCambiosAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(1));
    }

    public AutorizarExcepcionConflictoTestApi DadoCoordinadorAutenticado(Guid coordinadorId)
    {
        _coordinadorId = coordinadorId;
        return this;
    }

    public AutorizarExcepcionConflictoTestApi DadoPostulacionConUnicaAsignacionVigente(Guid postulacionId)
    {
        var evaluadorId = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            convocatoriaId: _convocatoriaId,
            jefaturaUsuarioId: evaluadorId);
        var asignacion = AsignacionEvaluacionMother.Pendiente(comite, evaluadorId, postulacionId);

        _vigentesPorPostulacion[postulacionId] = [asignacion];
        return this;
    }

    public AutorizarExcepcionConflictoTestApi DadoPostulacionSinAsignacionesVigentes(Guid postulacionId)
    {
        _vigentesPorPostulacion[postulacionId] = [];
        return this;
    }

    public AutorizarExcepcionConflictoTestApi DadoPostulacionSinAsignacionesVigentesConContexto(Guid postulacionId)
    {
        _vigentesPorPostulacion[postulacionId] = [];
        _convocatoriaContextoPorPostulacion[postulacionId] = _convocatoriaId;
        return this;
    }

    public AutorizarExcepcionConflictoTestApi DadoConflictoDeclaradoPorCoordinadorSobre(Guid postulacionId)
    {
        _conflictosRegistrados.Add((_convocatoriaId, _coordinadorId, postulacionId));
        return this;
    }

    public async Task<AutorizarExcepcionConflictoTestApi> CuandoAutorizaExcepcionSobreAsync(
        Guid postulacionId,
        CancellationToken cancellationToken = default)
    {
        _asignacionRepository
            .ListarVigentesPorPostulacionAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                var id = callInfo.Arg<Guid>();
                var lista = _vigentesPorPostulacion.TryGetValue(id, out var items)
                    ? items.ToArray()
                    : [];
                return Task.FromResult<IReadOnlyList<AsignacionEvaluacion>>(lista);
            });

        _consultaContextoRepository
            .ObtenerConvocatoriaIdPorPostulacionAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                var id = callInfo.Arg<Guid>();
                Guid? convocatoria = _convocatoriaContextoPorPostulacion.TryGetValue(id, out var encontrada)
                    ? encontrada
                    : null;
                return Task.FromResult(convocatoria);
            });

        _verificadorConflicto
            .TieneConflictoEnPostulacionesAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                var convocatoria = callInfo.ArgAt<Guid>(0);
                var decisor = callInfo.ArgAt<Guid>(1);
                var postulaciones = callInfo.ArgAt<IReadOnlyCollection<Guid>>(2);
                var tieneConflicto = postulaciones.Any(
                    p => _conflictosRegistrados.Contains((convocatoria, decisor, p)));
                return Task.FromResult(tieneConflicto);
            });

        var handler = new AutorizarExcepcionEvaluadorUnicoCommandHandler(
            _usuarioActual,
            _excepcionRepository,
            _asignacionRepository,
            _consolidadorPostulacion,
            _verificadorConflicto,
            _consultaContextoRepository,
            _unitOfWork,
            new AutorizarExcepcionEvaluadorUnicoCommandValidator(),
            new RelojFijo(_ahora));

        _resultado = null;
        _excepcionCapturada = null;

        try
        {
            _resultado = await handler.HandleAsync(
                new AutorizarExcepcionEvaluadorUnicoCommand(postulacionId, JustificacionValida),
                cancellationToken);
        }
        catch (Exception ex)
        {
            _excepcionCapturada = ex;
        }

        return this;
    }

    public async Task<AutorizarExcepcionConflictoTestApi> EntoncesBloqueaCon403ConflictoDecisorYSinPersistirAsync()
    {
        _excepcionCapturada.Should().BeOfType<ConflictoInteresDecisorExcepcionEvaluadorUnicoException>();
        var excepcion = (ConflictoInteresDecisorExcepcionEvaluadorUnicoException)_excepcionCapturada!;
        excepcion.Codigo.Should().Be("CONFLICTO_INTERES_DECISOR");
        excepcion.EstadoHttp.Should().Be(403);

        await _excepcionRepository.DidNotReceiveWithAnyArgs()
            .AgregarAsync(default!, default);
        await _unitOfWork.DidNotReceiveWithAnyArgs()
            .GuardarCambiosAsync(default);
        await _consolidadorPostulacion.DidNotReceiveWithAnyArgs()
            .IntentarConsolidarAutomaticamenteAsync(default, default);

        return this;
    }

    public async Task<AutorizarExcepcionConflictoTestApi> EntoncesAutorizaYPersisteNormalmenteAsync(
        Guid postulacionEsperadaId)
    {
        _excepcionCapturada.Should().BeNull();
        _resultado.Should().NotBeNull();
        _resultado!.PostulacionId.Should().Be(postulacionEsperadaId);

        await _excepcionRepository.Received(1)
            .AgregarAsync(Arg.Any<AutorizacionExcepcionEvaluadorUnico>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1)
            .GuardarCambiosAsync(Arg.Any<CancellationToken>());

        return this;
    }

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
