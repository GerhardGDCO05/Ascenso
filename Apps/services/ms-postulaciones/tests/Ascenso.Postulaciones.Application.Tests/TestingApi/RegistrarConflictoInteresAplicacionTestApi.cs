using Ascenso.Postulaciones.Application.Auditoria.Eventos;
using Ascenso.Postulaciones.Application.Auditoria.Interfaces;
using Ascenso.Postulaciones.Application.ConflictosInteres.Comandos.RegistrarConflictoInteres;
using Ascenso.Postulaciones.Application.ConflictosInteres.DTOs;
using Ascenso.Postulaciones.Application.Consolidacion.Comandos.ConsolidarPostulacion;
using Ascenso.Postulaciones.Application.Consolidacion.Interfaces;
using Ascenso.Postulaciones.Application.Consolidacion.Servicios;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.Tests.ObjectMothers;
using Ascenso.Postulaciones.Domain.Asignaciones.Agregados;
using Ascenso.Postulaciones.Domain.Asignaciones.Entidades;
using Ascenso.Postulaciones.Domain.Comites.Agregados;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.ConflictosInteres.Agregados;
using Ascenso.Postulaciones.Domain.Consolidacion.Agregados;
using Ascenso.Postulaciones.Domain.Consolidacion.ObjetosValor;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Evaluaciones.Agregados;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using FluentAssertions;
using FluentValidation;
using NSubstitute;

namespace Ascenso.Postulaciones.Application.Tests.TestingApi;

/// <summary>
/// Testing API fluida para el caso de uso <see cref="RegistrarConflictoInteresCommandHandler"/>.
/// Encapsula dobles únicamente en puertos de frontera y usa el dominio real en memoria.
/// </summary>
public sealed class RegistrarConflictoInteresAplicacionTestApi
{
    public const string MotivoValidoPorDefecto =
        "Vínculo familiar directo con la persona postulante en esta convocatoria.";

    public const string IpOrigenPorDefecto = "203.0.113.7";

    private readonly IUsuarioActual _usuarioActual = Substitute.For<IUsuarioActual>();
    private readonly IRolesUsuarioActual _rolesUsuarioActual = Substitute.For<IRolesUsuarioActual>();
    private readonly IConflictoInteresRepository _conflictoRepository = Substitute.For<IConflictoInteresRepository>();
    private readonly IConsultaContextoConflictoInteresRepository _consultaContextoRepository =
        Substitute.For<IConsultaContextoConflictoInteresRepository>();
    private readonly IAsignacionEvaluacionRepository _asignacionRepository =
        Substitute.For<IAsignacionEvaluacionRepository>();
    private readonly IConsultaAsignacionParaEvaluacionRepository _consultaAsignacionRepository =
        Substitute.For<IConsultaAsignacionParaEvaluacionRepository>();
    private readonly IEvaluacionRepository _evaluacionRepository = Substitute.For<IEvaluacionRepository>();
    private readonly IComiteEvaluadorRepository _comiteRepository = Substitute.For<IComiteEvaluadorRepository>();
    private readonly IResultadoConsolidadoRepository _resultadoConsolidadoRepository =
        Substitute.For<IResultadoConsolidadoRepository>();
    private readonly IConsolidadorPostulacionEvaluacion _consolidadorPostulacionMock =
        Substitute.For<IConsolidadorPostulacionEvaluacion>();
    private readonly IPublicadorAuditoria _publicadorAuditoria = Substitute.For<IPublicadorAuditoria>();
    private readonly IRegistradorFalloAuditoria _registradorFalloAuditoria =
        Substitute.For<IRegistradorFalloAuditoria>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    private readonly List<AsignacionEvaluacion> _asignacionesVigentes = [];
    private readonly List<Evaluacion> _evaluaciones = [];
    private readonly Dictionary<Guid, int> _cargaPorMiembro = [];
    private readonly List<Guid> _usuariosConConflicto = [];
    private readonly List<AsignacionEvaluacion> _asignacionesAgregadas = [];
    private readonly List<string> _ordenEventos = [];

    private Guid _convocatoriaId = UuidV7.Nuevo();
    private Guid _postulacionId = UuidV7.Nuevo();
    private Guid _usuarioAutenticadoId = UuidV7.Nuevo();
    private bool _tieneContextoEvaluacion = true;
    private bool _conflictoPrevioDelDeclarante;
    private bool _usarConsolidadorReal;
    private ComiteEvaluador? _comite;
    private Evaluacion? _evaluacionDeclarante;
    private ResultadoConsolidadoRanking? _resultadoConsolidadoActual;
    private ResultadoConsolidadoRanking? _resultadoConsolidadoInicial;
    private DateTimeOffset _ahora = new(2026, 11, 25, 15, 0, 0, TimeSpan.Zero);
    private DateTimeOffset _fechaLimite = new(2026, 12, 10, 23, 59, 59, TimeSpan.Zero);
    private string _motivo = MotivoValidoPorDefecto;
    private RolConflicto? _rolSolicitado;
    private string? _ipOrigen = IpOrigenPorDefecto;

    private ConflictoInteres? _conflictoPersistido;
    private EventoConflictoInteresRegistrado? _eventoAuditoriaPublicado;
    private Exception? _excepcionPublicadorAuditoria;
    private ConflictoInteresDto? _respuesta;
    private Exception? _excepcionCapturada;

    public RegistrarConflictoInteresAplicacionTestApi()
    {
        _usuarioActual.EstaAutenticado.Returns(true);
        _usuarioActual.UsuarioId.Returns(_ => _usuarioAutenticadoId);
        _rolesUsuarioActual.TieneRol(RegistrarConflictoInteresCommandHandler.RolMiembroComite).Returns(true);
        _rolesUsuarioActual.TieneRol(RegistrarConflictoInteresCommandHandler.RolCoordinadorPrograma).Returns(false);

        _conflictoRepository
            .AgregarAsync(
                Arg.Do<ConflictoInteres>(entidad => _conflictoPersistido = entidad),
                Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        _asignacionRepository
            .AgregarRangoAsync(
                Arg.Do<IReadOnlyCollection<AsignacionEvaluacion>>(items => _asignacionesAgregadas.AddRange(items)),
                Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        _resultadoConsolidadoRepository
            .When(r => r.Eliminar(Arg.Any<ResultadoConsolidadoRanking>()))
            .Do(callInfo =>
            {
                _ordenEventos.Add("EliminarResultado");
                var eliminado = callInfo.Arg<ResultadoConsolidadoRanking>();
                if (_resultadoConsolidadoActual?.Id == eliminado.Id)
                {
                    _resultadoConsolidadoActual = null;
                }
            });

        _resultadoConsolidadoRepository
            .AgregarAsync(
                Arg.Do<ResultadoConsolidadoRanking>(nuevo => _resultadoConsolidadoActual = nuevo),
                Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        _unitOfWork
            .GuardarCambiosAsync(Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                _ordenEventos.Add("GuardarCambios");
                return Task.FromResult(1);
            });

        _consolidadorPostulacionMock
            .IntentarConsolidarAutomaticamenteAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                _ordenEventos.Add("IntentarConsolidar");
                return Task.CompletedTask;
            });

        _publicadorAuditoria
            .PublicarConflictoInteresRegistradoAsync(
                Arg.Do<EventoConflictoInteresRegistrado>(evento => _eventoAuditoriaPublicado = evento),
                Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                _ordenEventos.Add("PublicarAuditoria");
                if (_excepcionPublicadorAuditoria is not null)
                {
                    return Task.FromException(_excepcionPublicadorAuditoria);
                }

                return Task.CompletedTask;
            });
    }

    public RegistrarConflictoInteresAplicacionTestApi DadoEvaluadorAutenticado(Guid usuarioId)
    {
        _usuarioAutenticadoId = usuarioId;
        _rolesUsuarioActual.TieneRol(RegistrarConflictoInteresCommandHandler.RolMiembroComite).Returns(true);
        _rolesUsuarioActual.TieneRol(RegistrarConflictoInteresCommandHandler.RolCoordinadorPrograma).Returns(false);
        return this;
    }

    public RegistrarConflictoInteresAplicacionTestApi DadoCoordinadorAutenticado(Guid usuarioId)
    {
        _usuarioAutenticadoId = usuarioId;
        _rolesUsuarioActual.TieneRol(RegistrarConflictoInteresCommandHandler.RolMiembroComite).Returns(false);
        _rolesUsuarioActual.TieneRol(RegistrarConflictoInteresCommandHandler.RolCoordinadorPrograma).Returns(true);
        return this;
    }

    public RegistrarConflictoInteresAplicacionTestApi DadoUsuarioConRoles(
        Guid usuarioId,
        bool esMiembroComite,
        bool esCoordinador)
    {
        _usuarioAutenticadoId = usuarioId;
        _rolesUsuarioActual.TieneRol(RegistrarConflictoInteresCommandHandler.RolMiembroComite).Returns(esMiembroComite);
        _rolesUsuarioActual.TieneRol(RegistrarConflictoInteresCommandHandler.RolCoordinadorPrograma)
            .Returns(esCoordinador);
        return this;
    }

    public RegistrarConflictoInteresAplicacionTestApi DadoPostulacionSinContextoDeEvaluacion()
    {
        _tieneContextoEvaluacion = false;
        return this;
    }

    public RegistrarConflictoInteresAplicacionTestApi DadoConflictoPrevioDelUsuario()
    {
        _conflictoPrevioDelDeclarante = true;
        return this;
    }

    public RegistrarConflictoInteresAplicacionTestApi DadoUnComiteActivoConMiembros(
        Guid evaluadorDeclaranteId,
        params Guid[] otrosEvaluadoresIds)
    {
        _usuarioAutenticadoId = evaluadorDeclaranteId;
        _comite = ComiteEvaluadorMother.ActivoConMiembros(
            convocatoriaId: _convocatoriaId,
            jefaturaUsuarioId: evaluadorDeclaranteId,
            evaluadoresAdicionalesIds: otrosEvaluadoresIds);
        return this;
    }

    public RegistrarConflictoInteresAplicacionTestApi DadoSinComiteActivo()
    {
        _comite = null;
        return this;
    }

    public RegistrarConflictoInteresAplicacionTestApi DadoAsignacionPendientePara(
        Guid usuarioEvaluadorId,
        ComiteEvaluador? comiteEspecifico = null)
    {
        var comite = comiteEspecifico ?? AsegurarComite();
        var asignacion = AsignacionEvaluacionMother.Pendiente(
            comite,
            usuarioEvaluadorId,
            _postulacionId,
            fechaLimite: _fechaLimite);
        _asignacionesVigentes.Add(asignacion);
        return this;
    }

    public RegistrarConflictoInteresAplicacionTestApi DadoAsignacionCompletadaConEvaluacionDefinitivaPara(
        Guid usuarioEvaluadorId,
        decimal puntajeDefinitivo = 80.00m)
    {
        var comite = AsegurarComite();
        var asignacion = AsignacionEvaluacionMother.EnProgreso(
            comite,
            usuarioEvaluadorId,
            _postulacionId,
            fechaLimite: _fechaLimite);

        var evaluacion = EvaluacionMother.EnviadaDefinitiva(asignacion, puntajeDefinitivo);
        asignacion.CompletarEvaluacion(EvaluacionMother.FechaEvaluacionPorDefecto, usuarioEvaluadorId);
        _asignacionesVigentes.Add(asignacion);
        _evaluaciones.Add(evaluacion);

        if (usuarioEvaluadorId == _usuarioAutenticadoId)
        {
            _evaluacionDeclarante = evaluacion;
        }

        return this;
    }

    public RegistrarConflictoInteresAplicacionTestApi DadoResultadoConsolidadoConfirmado()
    {
        _resultadoConsolidadoInicial = ResultadoConsolidadoMother.Confirmado(_convocatoriaId, _postulacionId);
        _resultadoConsolidadoActual = _resultadoConsolidadoInicial;
        return this;
    }

    public RegistrarConflictoInteresAplicacionTestApi DadoResultadoConsolidadoProvisionalConCasoLimite()
    {
        _resultadoConsolidadoInicial = ResultadoConsolidadoMother.ProvisionalConCasoLimite(
            _convocatoriaId,
            _postulacionId);
        _resultadoConsolidadoActual = _resultadoConsolidadoInicial;
        return this;
    }

    public RegistrarConflictoInteresAplicacionTestApi DadoResultadoConsolidadoProvisional(
        decimal puntajePrevio = 85.00m,
        int cantidadEvaluacionesValidas = 2)
    {
        _resultadoConsolidadoInicial = ResultadoConsolidadoMother.Provisional(
            _convocatoriaId,
            _postulacionId,
            puntajePrevio,
            cantidadEvaluacionesValidas);
        _resultadoConsolidadoActual = _resultadoConsolidadoInicial;
        return this;
    }

    public RegistrarConflictoInteresAplicacionTestApi DadoConsolidadorReal()
    {
        _usarConsolidadorReal = true;
        return this;
    }

    public RegistrarConflictoInteresAplicacionTestApi DadoMotivo(string motivo)
    {
        _motivo = motivo;
        return this;
    }

    public RegistrarConflictoInteresAplicacionTestApi DadoRolSolicitado(RolConflicto? rolSolicitado)
    {
        _rolSolicitado = rolSolicitado;
        return this;
    }

    public RegistrarConflictoInteresAplicacionTestApi DadoIpOrigen(string? ipOrigen)
    {
        _ipOrigen = ipOrigen;
        return this;
    }

    public RegistrarConflictoInteresAplicacionTestApi DadoFalloEnPublicadorDeAuditoria(Exception excepcion)
    {
        _excepcionPublicadorAuditoria = excepcion;
        return this;
    }

    public async Task<RegistrarConflictoInteresAplicacionTestApi> CuandoSeRegistraElConflictoAsync(
        CancellationToken cancellationToken = default)
    {
        ConfigurarStubsDeLectura();

        var consolidador = _usarConsolidadorReal
            ? CrearConsolidadorReal()
            : _consolidadorPostulacionMock;

        var handler = new RegistrarConflictoInteresCommandHandler(
            _usuarioActual,
            _rolesUsuarioActual,
            _conflictoRepository,
            _consultaContextoRepository,
            _asignacionRepository,
            _consultaAsignacionRepository,
            _evaluacionRepository,
            _comiteRepository,
            _resultadoConsolidadoRepository,
            consolidador,
            _publicadorAuditoria,
            _registradorFalloAuditoria,
            _unitOfWork,
            new RegistrarConflictoInteresCommandValidator(),
            new RelojFijo(_ahora));

        var comando = new RegistrarConflictoInteresCommand(
            _postulacionId,
            _motivo,
            _rolSolicitado,
            _ipOrigen);

        _respuesta = null;
        _excepcionCapturada = null;

        try
        {
            _respuesta = await handler.HandleAsync(comando, cancellationToken);
        }
        catch (Exception ex)
        {
            _excepcionCapturada = ex;
        }

        return this;
    }

    public async Task<RegistrarConflictoInteresAplicacionTestApi> EntoncesPersisteEnUnaSolaTransaccionYRespondeDtoSinIpOrigenAsync(
        string estadoSeguimientoEsperado)
    {
        _excepcionCapturada.Should().BeNull();
        _respuesta.Should().NotBeNull();
        _conflictoPersistido.Should().NotBeNull();

        _respuesta!.Id.Should().Be(_conflictoPersistido!.Id);
        _respuesta.PostulacionId.Should().Be(_postulacionId);
        _respuesta.ConvocatoriaId.Should().Be(_convocatoriaId);
        _respuesta.UsuarioDeclaranteId.Should().Be(_usuarioAutenticadoId);
        _respuesta.EstadoSeguimiento.Should().Be(estadoSeguimientoEsperado);
        _respuesta.Irreversible.Should().BeTrue();
        typeof(ConflictoInteresDto).GetProperty("IpOrigen").Should().BeNull();

        await _conflictoRepository.Received(1)
            .AgregarAsync(Arg.Any<ConflictoInteres>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1)
            .GuardarCambiosAsync(Arg.Any<CancellationToken>());

        return this;
    }

    public async Task<RegistrarConflictoInteresAplicacionTestApi> EntoncesRespuestaDeCoordinadorSinDelegadoYSinTocarAsignacionesAsync()
    {
        _respuesta.Should().NotBeNull();
        _respuesta!.RolDeclarante.Should().Be("COORDINADOR");
        _respuesta.UsuarioReemplazoDelegadoId.Should().BeNull();
        _respuesta.TipoDelegado.Should().BeNull();
        _respuesta.AsignacionReasignadaId.Should().BeNull();
        _respuesta.AsignacionReemplazoId.Should().BeNull();

        await _asignacionRepository.DidNotReceiveWithAnyArgs()
            .AgregarRangoAsync(default!, default);
        _resultadoConsolidadoRepository.DidNotReceiveWithAnyArgs()
            .Eliminar(default!);
        await _consolidadorPostulacionMock.DidNotReceiveWithAnyArgs()
            .IntentarConsolidarAutomaticamenteAsync(default, default);

        return this;
    }

    public async Task<RegistrarConflictoInteresAplicacionTestApi> EntoncesPersisteAsignacionDeReemplazoParaAsync(
        Guid usuarioReemplazoEsperadoId)
    {
        _asignacionesAgregadas.Should().ContainSingle();
        _asignacionesAgregadas[0].UsuarioEvaluadorId.Should().Be(usuarioReemplazoEsperadoId);
        _asignacionesAgregadas[0].Estado.Should().Be(EstadoAsignacionEvaluacion.Pendiente);
        _respuesta!.AsignacionReemplazoId.Should().Be(_asignacionesAgregadas[0].Id);

        await _asignacionRepository.Received(1)
            .AgregarRangoAsync(Arg.Any<IReadOnlyCollection<AsignacionEvaluacion>>(), Arg.Any<CancellationToken>());

        return this;
    }

    public async Task<RegistrarConflictoInteresAplicacionTestApi> EntoncesNoCreaNuevasAsignacionesAsync()
    {
        _asignacionesAgregadas.Should().BeEmpty();
        _respuesta!.AsignacionReemplazoId.Should().BeNull();

        await _asignacionRepository.DidNotReceiveWithAnyArgs()
            .AgregarRangoAsync(default!, default);

        return this;
    }

    public RegistrarConflictoInteresAplicacionTestApi EntoncesLaAsignacionYEvaluacionDelDeclaranteQuedanInvalidadas(
        decimal? puntajeHistoricoEsperado)
    {
        var asignacionDeclarante = _asignacionesVigentes.Single(a => a.UsuarioEvaluadorId == _usuarioAutenticadoId);
        asignacionDeclarante.Estado.Should().Be(EstadoAsignacionEvaluacion.ReasignadaPorConflicto);

        _evaluacionDeclarante.Should().NotBeNull();
        _evaluacionDeclarante!.Estado.Should().Be(EstadoEvaluacion.InvalidadaPorConflicto);
        _evaluacionDeclarante.MotivoInvalidacion.Should().NotBeNullOrWhiteSpace();
        _evaluacionDeclarante.PuntajeTotalPonderado.Should().Be(puntajeHistoricoEsperado);

        return this;
    }

    public RegistrarConflictoInteresAplicacionTestApi EntoncesLaAsignacionYEvaluacionDelDeclarantePermanecenIntactas()
    {
        var asignacionDeclarante = _asignacionesVigentes.Single(a => a.UsuarioEvaluadorId == _usuarioAutenticadoId);
        asignacionDeclarante.Estado.Should().Be(EstadoAsignacionEvaluacion.Completada);

        _evaluacionDeclarante.Should().NotBeNull();
        _evaluacionDeclarante!.Estado.Should().Be(EstadoEvaluacion.EnviadaDefinitiva);
        return this;
    }

    public async Task<RegistrarConflictoInteresAplicacionTestApi> EntoncesEliminaProvisionalEnTransaccionYSolicitaRecalculoTrasCommitAsync()
    {
        _resultadoConsolidadoInicial.Should().NotBeNull();
        _resultadoConsolidadoRepository.Received(1).Eliminar(_resultadoConsolidadoInicial!);

        await _consolidadorPostulacionMock.Received(1)
            .IntentarConsolidarAutomaticamenteAsync(_postulacionId, Arg.Any<CancellationToken>());

        _ordenEventos.Should().ContainInOrder("EliminarResultado", "GuardarCambios", "IntentarConsolidar");
        return this;
    }

    public RegistrarConflictoInteresAplicacionTestApi EntoncesNoQuedaResultadoConsolidadoProvisionalObsoleto()
    {
        _excepcionCapturada.Should().BeNull();
        _resultadoConsolidadoActual.Should().BeNull();
        return this;
    }

    public RegistrarConflictoInteresAplicacionTestApi EntoncesSeRecreaResultadoConsolidadoProvisionalCon(
        decimal puntajeEsperado,
        int cantidadEvaluacionesValidasEsperada)
    {
        _excepcionCapturada.Should().BeNull();
        _resultadoConsolidadoActual.Should().NotBeNull();
        _resultadoConsolidadoActual!.Id.Should().NotBe(_resultadoConsolidadoInicial!.Id);
        _resultadoConsolidadoActual.EstadoConfirmacionRanking.Should().Be(EstadoRanking.Provisional);
        _resultadoConsolidadoActual.PuntajeConsolidado.Should().Be(puntajeEsperado);
        _resultadoConsolidadoActual.CantidadEvaluacionesValidas.Should().Be(cantidadEvaluacionesValidasEsperada);
        return this;
    }

    public async Task<RegistrarConflictoInteresAplicacionTestApi> EntoncesPublicaEventoDeAuditoriaTrasCommitSinPiiAsync(
        string rolEsperado,
        string estadoSeguimientoEsperado)
    {
        await _publicadorAuditoria.Received(1)
            .PublicarConflictoInteresRegistradoAsync(
                Arg.Any<EventoConflictoInteresRegistrado>(),
                Arg.Any<CancellationToken>());

        _ordenEventos.Should().ContainInOrder("GuardarCambios", "PublicarAuditoria");

        _eventoAuditoriaPublicado.Should().NotBeNull();
        _eventoAuditoriaPublicado!.Accion.Should().Be(EventoConflictoInteresRegistrado.NombreAccion);
        _eventoAuditoriaPublicado.ConflictoInteresId.Should().Be(_conflictoPersistido!.Id);
        _eventoAuditoriaPublicado.PostulacionId.Should().Be(_postulacionId);
        _eventoAuditoriaPublicado.ConvocatoriaId.Should().Be(_convocatoriaId);
        _eventoAuditoriaPublicado.UsuarioActorId.Should().Be(_usuarioAutenticadoId);
        _eventoAuditoriaPublicado.RolDeclarante.Should().Be(rolEsperado);
        _eventoAuditoriaPublicado.MotivoJustificado.Should().Be(_motivo.Trim());
        _eventoAuditoriaPublicado.IpOrigen.Should().Be(_ipOrigen?.Trim());
        _eventoAuditoriaPublicado.EstadoSeguimiento.Should().Be(estadoSeguimientoEsperado);

        var nombresPropiedades = typeof(EventoConflictoInteresRegistrado)
            .GetProperties()
            .Select(p => p.Name)
            .ToArray();
        nombresPropiedades.Should().NotContain(n =>
            n.Contains("Nombre", StringComparison.OrdinalIgnoreCase)
            || n.Contains("Cedula", StringComparison.OrdinalIgnoreCase)
            || n.Contains("Ingreso", StringComparison.OrdinalIgnoreCase)
            || n.Contains("Socioeconomico", StringComparison.OrdinalIgnoreCase));

        return this;
    }

    public RegistrarConflictoInteresAplicacionTestApi EntoncesRegistraFalloDeAuditoriaSinRevertir()
    {
        _excepcionCapturada.Should().BeNull();
        _respuesta.Should().NotBeNull();
        _registradorFalloAuditoria.Received(1).RegistrarErrorPublicacion(
            EventoConflictoInteresRegistrado.NombreAccion,
            _conflictoPersistido!.Id,
            _excepcionPublicadorAuditoria!);
        return this;
    }

    public async Task<RegistrarConflictoInteresAplicacionTestApi> EntoncesFallaConNegocioYSinPersistirAsync<TExcepcion>(
        string codigoEsperado,
        int estadoHttpEsperado)
        where TExcepcion : ExcepcionReglaNegocio
    {
        _excepcionCapturada.Should().BeOfType<TExcepcion>();
        var excepcion = (TExcepcion)_excepcionCapturada!;
        excepcion.Codigo.Should().Be(codigoEsperado);
        excepcion.EstadoHttp.Should().Be(estadoHttpEsperado);

        await VerificarNoPersistenciaAsync();
        return this;
    }

    public async Task<RegistrarConflictoInteresAplicacionTestApi> EntoncesFallaValidacionYSinPersistirAsync()
    {
        _excepcionCapturada.Should().BeOfType<ValidationException>();

        await VerificarNoPersistenciaAsync();
        return this;
    }

    private async Task VerificarNoPersistenciaAsync()
    {
        await _conflictoRepository.DidNotReceiveWithAnyArgs()
            .AgregarAsync(default!, default);
        await _asignacionRepository.DidNotReceiveWithAnyArgs()
            .AgregarRangoAsync(default!, default);
        _resultadoConsolidadoRepository.DidNotReceiveWithAnyArgs()
            .Eliminar(default!);
        await _unitOfWork.DidNotReceiveWithAnyArgs()
            .GuardarCambiosAsync(default);
        await _consolidadorPostulacionMock.DidNotReceiveWithAnyArgs()
            .IntentarConsolidarAutomaticamenteAsync(default, default);
        await _publicadorAuditoria.DidNotReceiveWithAnyArgs()
            .PublicarConflictoInteresRegistradoAsync(default!, default);
    }

    private ConsolidadorPostulacionEvaluacionAdapter CrearConsolidadorReal()
    {
        var consultaDatos = Substitute.For<IConsultaDatosConsolidacionRepository>();
        consultaDatos
            .ListarAsignacionesVigentesPorPostulacionAsync(_postulacionId, Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                var vigentes = _asignacionesVigentes
                    .Concat(_asignacionesAgregadas)
                    .Where(a => a.Estado != EstadoAsignacionEvaluacion.ReasignadaPorConflicto)
                    .ToArray();
                return Task.FromResult<IReadOnlyList<AsignacionEvaluacion>>(vigentes);
            });

        consultaDatos
            .ListarEvaluacionesDefinitivasPorPostulacionAsync(_postulacionId, Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                var definitivas = _evaluaciones
                    .Where(e => e.Estado == EstadoEvaluacion.EnviadaDefinitiva)
                    .ToArray();
                return Task.FromResult<IReadOnlyList<Evaluacion>>(definitivas);
            });

        consultaDatos
            .ObtenerExcepcionEvaluadorUnicoPorPostulacionAsync(_postulacionId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<AutorizacionExcepcionEvaluadorUnico?>(null));

        var proveedorParametros = Substitute.For<IProveedorParametrosConsolidacion>();
        proveedorParametros
            .ObtenerParametrosAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(ParametrosConsolidacion.PorDefecto));

        var uowConsolidador = Substitute.For<IUnitOfWork>();
        uowConsolidador.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult(1));

        var handlerConsolidacion = new ConsolidarPostulacionCommandHandler(
            _usuarioActual,
            _resultadoConsolidadoRepository,
            consultaDatos,
            proveedorParametros,
            uowConsolidador,
            new ConsolidarPostulacionCommandValidator(),
            new RelojFijo(_ahora));

        return new ConsolidadorPostulacionEvaluacionAdapter(handlerConsolidacion);
    }

    private void ConfigurarStubsDeLectura()
    {
        _consultaContextoRepository
            .ObtenerConvocatoriaIdPorPostulacionAsync(_postulacionId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Guid?>(_tieneContextoEvaluacion ? _convocatoriaId : null));

        _conflictoRepository
            .ExisteAsync(_usuarioAutenticadoId, _postulacionId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(_conflictoPrevioDelDeclarante));

        _conflictoRepository
            .ListarUsuariosConConflictoPorPostulacionAsync(_postulacionId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>>(_usuariosConConflicto.ToArray()));

        _resultadoConsolidadoRepository
            .ObtenerParaActualizarPorPostulacionAsync(_postulacionId, Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(_resultadoConsolidadoActual));

        _asignacionRepository
            .ListarVigentesPorPostulacionAsync(_postulacionId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<AsignacionEvaluacion>>(_asignacionesVigentes.ToArray()));

        var asignacionDeclarante = _asignacionesVigentes.FirstOrDefault(
            a => a.UsuarioEvaluadorId == _usuarioAutenticadoId);

        if (asignacionDeclarante is not null)
        {
            _consultaAsignacionRepository
                .ObtenerParaActualizarPorIdAsync(asignacionDeclarante.Id, Arg.Any<CancellationToken>())
                .Returns(Task.FromResult<AsignacionEvaluacion?>(asignacionDeclarante));

            _evaluacionRepository
                .ObtenerParaActualizarPorAsignacionAsync(asignacionDeclarante.Id, Arg.Any<CancellationToken>())
                .Returns(Task.FromResult(_evaluacionDeclarante));

            _comiteRepository
                .ObtenerPorIdAsync(asignacionDeclarante.ComiteEvaluadorId, Arg.Any<CancellationToken>())
                .Returns(Task.FromResult(_comite));

            _asignacionRepository
                .ObtenerCargaPorMiembroAsync(asignacionDeclarante.ComiteEvaluadorId, Arg.Any<CancellationToken>())
                .Returns(Task.FromResult<IReadOnlyDictionary<Guid, int>>(_cargaPorMiembro));
        }
    }

    private ComiteEvaluador AsegurarComite()
        => _comite ?? throw new InvalidOperationException("Debe configurar un comité antes de agregar asignaciones.");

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
