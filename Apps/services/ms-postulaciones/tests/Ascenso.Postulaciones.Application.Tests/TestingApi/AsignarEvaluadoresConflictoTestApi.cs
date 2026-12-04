using Ascenso.Postulaciones.Application.Asignaciones.Comandos.AsignarEvaluadoresPostulacion;
using Ascenso.Postulaciones.Application.Asignaciones.DTOs;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.Tests.ObjectMothers;
using Ascenso.Postulaciones.Domain.Asignaciones.Agregados;
using Ascenso.Postulaciones.Domain.Asignaciones.Entidades;
using Ascenso.Postulaciones.Domain.Comites.Agregados;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.ConflictosInteres.Agregados;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Ascenso.Postulaciones.Application.Tests.TestingApi;

/// <summary>
/// Testing API fluida para verificar exclusión por conflicto y cierre de reemplazos pendientes en RF-06.
/// </summary>
public sealed class AsignarEvaluadoresConflictoTestApi
{
    private readonly IUsuarioActual _usuarioActual = Substitute.For<IUsuarioActual>();
    private readonly IComiteEvaluadorRepository _comiteRepository = Substitute.For<IComiteEvaluadorRepository>();
    private readonly IAsignacionEvaluacionRepository _asignacionRepository =
        Substitute.For<IAsignacionEvaluacionRepository>();
    private readonly IExcepcionEvaluadorUnicoRepository _excepcionRepository =
        Substitute.For<IExcepcionEvaluadorUnicoRepository>();
    private readonly IConflictoInteresRepository _conflictoRepository = Substitute.For<IConflictoInteresRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    private readonly List<AsignacionEvaluacion> _vigentes = [];
    private readonly List<Guid> _usuariosConConflicto = [];
    private readonly List<ConflictoInteres> _conflictosPendientes = [];
    private readonly DateTimeOffset _ahora = new(2026, 11, 25, 12, 0, 0, TimeSpan.Zero);
    private readonly DateTimeOffset _fechaLimite = new(2026, 12, 10, 23, 59, 59, TimeSpan.Zero);

    private Guid _postulacionId = UuidV7.Nuevo();
    private Guid _coordinadorId = UuidV7.Nuevo();
    private ComiteEvaluador? _comite;

    private AsignacionesPostulacionDto? _respuesta;
    private Exception? _excepcionCapturada;

    public AsignarEvaluadoresConflictoTestApi()
    {
        _usuarioActual.EstaAutenticado.Returns(true);
        _usuarioActual.UsuarioId.Returns(_ => _coordinadorId);

        _excepcionRepository
            .ObtenerPorPostulacionAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<AutorizacionExcepcionEvaluadorUnico?>(null));

        _asignacionRepository
            .AgregarRangoAsync(Arg.Any<IReadOnlyCollection<AsignacionEvaluacion>>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        _asignacionRepository
            .ObtenerCargaPorMiembroAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyDictionary<Guid, int>>(new Dictionary<Guid, int>()));

        _unitOfWork
            .GuardarCambiosAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(1));
    }

    public AsignarEvaluadoresConflictoTestApi DadoComiteActivoConMiembros(
        Guid primerMiembroId,
        params Guid[] otrosMiembrosIds)
    {
        _comite = ComiteEvaluadorMother.ActivoConMiembros(
            jefaturaUsuarioId: primerMiembroId,
            evaluadoresAdicionalesIds: otrosMiembrosIds);
        return this;
    }

    public AsignarEvaluadoresConflictoTestApi DadoAsignacionVigentePara(Guid usuarioId)
    {
        _vigentes.Add(AsignacionEvaluacionMother.Pendiente(AsegurarComite(), usuarioId, _postulacionId));
        return this;
    }

    public AsignarEvaluadoresConflictoTestApi DadoEvaluadorConConflicto(Guid usuarioId)
    {
        _usuariosConConflicto.Add(usuarioId);
        return this;
    }

    public AsignarEvaluadoresConflictoTestApi DadoConflictoEnReemplazoPendiente(
        out ConflictoInteres conflicto,
        DateTimeOffset? fechaDeclaracion = null)
    {
        conflicto = ConflictoInteresMother.ReemplazoPendiente(
            postulacionId: _postulacionId,
            convocatoriaId: AsegurarComite().ConvocatoriaId,
            fechaDeclaracion: fechaDeclaracion ?? _ahora.AddHours(-2));
        _conflictosPendientes.Add(conflicto);
        return this;
    }

    public async Task<AsignarEvaluadoresConflictoTestApi> CuandoSeAsignanManualmenteAsync(
        params Guid[] usuariosSolicitados)
        => await EjecutarAsync(usuariosSolicitados, cantidad: null);

    public async Task<AsignarEvaluadoresConflictoTestApi> CuandoSeAsignanAutomaticamenteAsync(int cantidad)
        => await EjecutarAsync(usuariosSolicitados: null, cantidad: cantidad);

    public async Task<AsignarEvaluadoresConflictoTestApi> EntoncesPersisteEnUnaTransaccionYCierraConflictoConPrimeraAsignacionAsync(
        ConflictoInteres conflictoEsperado)
    {
        _excepcionCapturada.Should().BeNull();
        _respuesta.Should().NotBeNull();
        _respuesta!.Asignaciones.Should().NotBeEmpty();

        conflictoEsperado.EstadoSeguimiento.Should().Be(EstadoSeguimientoConflictoInteres.Reemplazado);
        conflictoEsperado.AsignacionReemplazoId.Should().Be(_respuesta.Asignaciones[0].Id);

        await _unitOfWork.Received(1)
            .GuardarCambiosAsync(Arg.Any<CancellationToken>());

        return this;
    }

    public AsignarEvaluadoresConflictoTestApi EntoncesConflictoPermanecePendiente(ConflictoInteres conflicto)
    {
        conflicto.EstadoSeguimiento.Should().Be(EstadoSeguimientoConflictoInteres.ReemplazoPendiente);
        conflicto.AsignacionReemplazoId.Should().BeNull();
        return this;
    }

    public async Task<AsignarEvaluadoresConflictoTestApi> EntoncesRechazaCon422ConflictoYSinPersistirAsync()
    {
        _excepcionCapturada.Should().BeOfType<EvaluadorConConflictoInteresException>();
        var excepcion = (EvaluadorConConflictoInteresException)_excepcionCapturada!;
        excepcion.Codigo.Should().Be("EVALUADOR_CON_CONFLICTO_INTERES");
        excepcion.EstadoHttp.Should().Be(422);

        await _asignacionRepository.DidNotReceiveWithAnyArgs()
            .AgregarRangoAsync(default!, default);
        await _unitOfWork.DidNotReceiveWithAnyArgs()
            .GuardarCambiosAsync(default);

        return this;
    }

    private async Task<AsignarEvaluadoresConflictoTestApi> EjecutarAsync(
        IReadOnlyCollection<Guid>? usuariosSolicitados,
        int? cantidad)
    {
        var comite = AsegurarComite();

        _comiteRepository
            .ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<ComiteEvaluador?>(comite));

        _asignacionRepository
            .ListarVigentesPorPostulacionAsync(_postulacionId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<AsignacionEvaluacion>>(_vigentes.ToArray()));

        _conflictoRepository
            .ListarUsuariosConConflictoPorPostulacionAsync(_postulacionId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>>(_usuariosConConflicto.ToArray()));

        _conflictoRepository
            .ListarPendientesReemplazoPorPostulacionAsync(_postulacionId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<ConflictoInteres>>(_conflictosPendientes.ToArray()));

        var handler = new AsignarEvaluadoresPostulacionCommandHandler(
            _usuarioActual,
            _comiteRepository,
            _asignacionRepository,
            _excepcionRepository,
            _conflictoRepository,
            _unitOfWork,
            new AsignarEvaluadoresPostulacionCommandValidator(),
            new RelojFijo(_ahora));

        _respuesta = null;
        _excepcionCapturada = null;

        try
        {
            _respuesta = await handler.HandleAsync(
                new AsignarEvaluadoresPostulacionCommand(
                    comite.Id,
                    _postulacionId,
                    _fechaLimite,
                    usuariosSolicitados,
                    cantidad));
        }
        catch (Exception ex)
        {
            _excepcionCapturada = ex;
        }

        return this;
    }

    private ComiteEvaluador AsegurarComite()
        => _comite ?? throw new InvalidOperationException("Debe configurar un comité.");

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
