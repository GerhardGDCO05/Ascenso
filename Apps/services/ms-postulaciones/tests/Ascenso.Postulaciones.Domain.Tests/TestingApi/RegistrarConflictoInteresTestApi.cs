using Ascenso.Postulaciones.Domain.Asignaciones.Agregados;
using Ascenso.Postulaciones.Domain.Comites.Agregados;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.ConflictosInteres.ObjetosValor;
using Ascenso.Postulaciones.Domain.ConflictosInteres.Servicios;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Evaluaciones.Agregados;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Tests.ObjectMothers;
using FluentAssertions;

namespace Ascenso.Postulaciones.Domain.Tests.TestingApi;

/// <summary>
/// Testing API fluida para probar el registro de conflictos de interés en la capa de Dominio (escuela clásica, cero mocks).
/// </summary>
public sealed class RegistrarConflictoInteresTestApi
{
    private readonly List<AsignacionEvaluacion> _asignacionesVigentes = [];
    private readonly Dictionary<Guid, int> _cargaPorMiembro = [];
    private readonly List<Guid> _usuariosConConflicto = [];

    private Guid _convocatoriaId = UuidV7.Nuevo();
    private Guid _postulacionId = UuidV7.Nuevo();
    private Guid _evaluadorDeclaranteId = UuidV7.Nuevo();
    private ComiteEvaluador? _comite;
    private Evaluacion? _evaluacionDeclarante;
    private DateTimeOffset _ahora = new(2026, 11, 25, 15, 0, 0, TimeSpan.Zero);
    private DateTimeOffset _fechaLimite = new(2026, 12, 10, 23, 59, 59, TimeSpan.Zero);
    private string _motivo = ConflictoInteresMother.MotivoValidoPorDefecto;
    private string? _ipOrigen = ConflictoInteresMother.IpOrigenPorDefecto;

    private ResultadoRegistroConflicto? _resultado;
    private RolConflicto? _rolResuelto;
    private Exception? _excepcionCapturada;

    public Guid PostulacionId => _postulacionId;

    public Guid ConvocatoriaId => _convocatoriaId;

    public Guid EvaluadorDeclaranteId => _evaluadorDeclaranteId;

    public RegistrarConflictoInteresTestApi DadoUnComiteActivoConMiembros(
        Guid evaluadorDeclaranteId,
        params Guid[] otrosEvaluadoresIds)
    {
        _evaluadorDeclaranteId = evaluadorDeclaranteId;
        _comite = ComiteEvaluadorMother.ActivoConMiembros(
            convocatoriaId: _convocatoriaId,
            jefaturaUsuarioId: evaluadorDeclaranteId,
            evaluadoresAdicionalesIds: otrosEvaluadoresIds);
        return this;
    }

    public RegistrarConflictoInteresTestApi DadoUnComiteInactivoConMiembros(
        Guid evaluadorDeclaranteId,
        params Guid[] otrosEvaluadoresIds)
    {
        _evaluadorDeclaranteId = evaluadorDeclaranteId;
        _comite = ComiteEvaluadorMother.Inactivo(
            convocatoriaId: _convocatoriaId,
            jefaturaUsuarioId: evaluadorDeclaranteId,
            evaluadoresAdicionalesIds: otrosEvaluadoresIds);
        return this;
    }

    public RegistrarConflictoInteresTestApi DadoSinComiteActivo()
    {
        _comite = null;
        return this;
    }

    public RegistrarConflictoInteresTestApi DadoFechaLimiteEvaluacion(DateTimeOffset fechaLimite)
    {
        _fechaLimite = fechaLimite;
        return this;
    }

    public RegistrarConflictoInteresTestApi DadoInstanteActual(DateTimeOffset ahora)
    {
        _ahora = ahora;
        return this;
    }

    public RegistrarConflictoInteresTestApi DadoAsignacionPendientePara(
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

    public RegistrarConflictoInteresTestApi DadoAsignacionEnProgresoConBorradorPara(
        Guid usuarioEvaluadorId,
        decimal puntajeBorrador = 75.00m)
    {
        var comite = AsegurarComite();
        var asignacion = AsignacionEvaluacionMother.EnProgreso(
            comite,
            usuarioEvaluadorId,
            _postulacionId,
            fechaLimite: _fechaLimite);
        _asignacionesVigentes.Add(asignacion);

        var borrador = EvaluacionMother.Borrador(asignacion, puntajeBorrador);
        if (usuarioEvaluadorId == _evaluadorDeclaranteId)
        {
            _evaluacionDeclarante = borrador;
        }

        return this;
    }

    public RegistrarConflictoInteresTestApi DadoAsignacionCompletadaConEvaluacionDefinitivaPara(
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

        if (usuarioEvaluadorId == _evaluadorDeclaranteId)
        {
            _evaluacionDeclarante = evaluacion;
        }

        return this;
    }

    public RegistrarConflictoInteresTestApi DadoCargaAbiertaParaUsuario(Guid usuarioEvaluadorId, int cargaAbierta)
    {
        var comite = AsegurarComite();
        var miembro = comite.Miembros.First(m => m.UsuarioEvaluadorId == usuarioEvaluadorId);
        _cargaPorMiembro[miembro.Id] = cargaAbierta;
        return this;
    }

    public RegistrarConflictoInteresTestApi DadoUsuarioConConflictoPrevio(Guid usuarioId)
    {
        _usuariosConConflicto.Add(usuarioId);
        return this;
    }

    public RegistrarConflictoInteresTestApi DadoMotivo(string motivo)
    {
        _motivo = motivo;
        return this;
    }

    public RegistrarConflictoInteresTestApi CuandoElEvaluadorDeclaraConflicto()
    {
        _resultado = null;
        _excepcionCapturada = null;

        try
        {
            _resultado = ServicioRegistroConflictoInteres.RegistrarDeEvaluador(
                _postulacionId,
                _convocatoriaId,
                _evaluadorDeclaranteId,
                _motivo,
                _ipOrigen,
                _comite,
                _asignacionesVigentes,
                _evaluacionDeclarante,
                _cargaPorMiembro,
                _usuariosConConflicto,
                _ahora);
        }
        catch (Exception ex)
        {
            _excepcionCapturada = ex;
        }

        return this;
    }

    public RegistrarConflictoInteresTestApi CuandoSeIntentaReasignarNuevamenteLaAsignacionYaReasignada()
    {
        var asignacion = _resultado?.AsignacionReasignada
            ?? throw new InvalidOperationException("No existe asignación reasignada en el escenario.");

        _excepcionCapturada = Capturar(() =>
            asignacion.ReasignarPorConflicto(_ahora.AddMinutes(5), asignacion.UsuarioEvaluadorId));
        return this;
    }

    public RegistrarConflictoInteresTestApi CuandoSeIntentaIniciarLaAsignacionYaReasignada()
    {
        var asignacion = _resultado?.AsignacionReasignada
            ?? throw new InvalidOperationException("No existe asignación reasignada en el escenario.");

        _excepcionCapturada = Capturar(() =>
            asignacion.IniciarEvaluacion(_ahora.AddMinutes(5), asignacion.UsuarioEvaluadorId));
        return this;
    }

    public RegistrarConflictoInteresTestApi CuandoSeIntentaCompletarLaAsignacionYaReasignada()
    {
        var asignacion = _resultado?.AsignacionReasignada
            ?? throw new InvalidOperationException("No existe asignación reasignada en el escenario.");

        _excepcionCapturada = Capturar(() =>
            asignacion.CompletarEvaluacion(_ahora.AddMinutes(5), asignacion.UsuarioEvaluadorId));
        return this;
    }

    public RegistrarConflictoInteresTestApi CuandoSeIntentaInvalidarNuevamenteLaEvaluacionYaInvalidada()
    {
        var evaluacion = _resultado?.EvaluacionInvalidada
            ?? throw new InvalidOperationException("No existe evaluación invalidada en el escenario.");

        _excepcionCapturada = Capturar(() =>
            evaluacion.InvalidarPorConflicto(
                ConflictoInteresMother.MotivoValidoPorDefecto,
                _ahora.AddMinutes(5),
                evaluacion.EvaluadorId));
        return this;
    }

    public RegistrarConflictoInteresTestApi CuandoSeResuelveElRolDeclarante(
        bool esMiembroComite,
        bool esCoordinador,
        RolConflicto? rolSolicitado)
    {
        _rolResuelto = null;
        _excepcionCapturada = null;

        try
        {
            _rolResuelto = ServicioRegistroConflictoInteres.ResolverRolDeclarante(
                esMiembroComite,
                esCoordinador,
                rolSolicitado);
        }
        catch (Exception ex)
        {
            _excepcionCapturada = ex;
        }

        return this;
    }

    public RegistrarConflictoInteresTestApi EntoncesElRolResueltoEs(RolConflicto rolEsperado)
    {
        _excepcionCapturada.Should().BeNull();
        _rolResuelto.Should().Be(rolEsperado);
        return this;
    }

    public RegistrarConflictoInteresTestApi CuandoElCoordinadorDeclaraConflicto(Guid coordinadorId)
    {
        _evaluadorDeclaranteId = coordinadorId;
        _resultado = null;
        _excepcionCapturada = null;

        try
        {
            _resultado = ServicioRegistroConflictoInteres.RegistrarDeCoordinador(
                _postulacionId,
                _convocatoriaId,
                coordinadorId,
                _motivo,
                _ipOrigen,
                _ahora);
        }
        catch (Exception ex)
        {
            _excepcionCapturada = ex;
        }

        return this;
    }

    public RegistrarConflictoInteresTestApi EntoncesElConflictoDeCoordinadorQuedaPendienteDeDelegacion()
    {
        _excepcionCapturada.Should().BeNull();
        _resultado.Should().NotBeNull();
        _resultado!.Conflicto.PostulacionId.Should().Be(_postulacionId);
        _resultado.Conflicto.ConvocatoriaId.Should().Be(_convocatoriaId);
        _resultado.Conflicto.UsuarioDeclaranteId.Should().Be(_evaluadorDeclaranteId);
        _resultado.Conflicto.RolDeclarante.Should().Be(RolConflicto.Coordinador);
        _resultado.Conflicto.Irreversible.Should().BeTrue();
        _resultado.Conflicto.EstadoSeguimiento.Should().Be(EstadoSeguimientoConflictoInteres.DelegacionPendiente);
        _resultado.Conflicto.AsignacionReasignadaId.Should().BeNull();
        _resultado.Conflicto.AsignacionReemplazoId.Should().BeNull();
        _resultado.Conflicto.UsuarioReemplazoDelegadoId.Should().BeNull();
        _resultado.Conflicto.TipoDelegado.Should().BeNull();
        _resultado.Conflicto.FechaDelegacion.Should().BeNull();
        _resultado.AsignacionReasignada.Should().BeNull();
        _resultado.EvaluacionInvalidada.Should().BeNull();
        _resultado.AsignacionReemplazo.Should().BeNull();
        return this;
    }

    public RegistrarConflictoInteresTestApi EntoncesElConflictoSeRegistraConEstado(
        EstadoSeguimientoConflictoInteres estadoEsperado)
    {
        _excepcionCapturada.Should().BeNull();
        _resultado.Should().NotBeNull();
        _resultado!.Conflicto.PostulacionId.Should().Be(_postulacionId);
        _resultado.Conflicto.ConvocatoriaId.Should().Be(_convocatoriaId);
        _resultado.Conflicto.UsuarioDeclaranteId.Should().Be(_evaluadorDeclaranteId);
        _resultado.Conflicto.RolDeclarante.Should().Be(RolConflicto.Evaluador);
        _resultado.Conflicto.Irreversible.Should().BeTrue();
        _resultado.Conflicto.EstadoSeguimiento.Should().Be(estadoEsperado);
        _resultado.Conflicto.FechaDeclaracion.Should().Be(_ahora.ToUniversalTime());
        _resultado.Conflicto.UsuarioReemplazoDelegadoId.Should().BeNull();
        _resultado.Conflicto.TipoDelegado.Should().BeNull();
        return this;
    }

    public RegistrarConflictoInteresTestApi EntoncesLaAsignacionDelDeclaranteQuedaReasignadaPorConflicto()
    {
        _resultado.Should().NotBeNull();
        _resultado!.AsignacionReasignada.Should().NotBeNull();
        _resultado.AsignacionReasignada!.Estado.Should().Be(EstadoAsignacionEvaluacion.ReasignadaPorConflicto);
        _resultado.Conflicto.AsignacionReasignadaId.Should().Be(_resultado.AsignacionReasignada.Id);
        return this;
    }

    public RegistrarConflictoInteresTestApi EntoncesNoSeCreaNingunaEvaluacion()
    {
        _resultado.Should().NotBeNull();
        _resultado!.EvaluacionInvalidada.Should().BeNull();
        return this;
    }

    public RegistrarConflictoInteresTestApi EntoncesLaEvaluacionQuedaInvalidadaConservandoPuntaje(
        decimal? puntajeEsperado)
    {
        _resultado.Should().NotBeNull();
        _resultado!.EvaluacionInvalidada.Should().NotBeNull();
        _resultado.EvaluacionInvalidada!.Estado.Should().Be(EstadoEvaluacion.InvalidadaPorConflicto);
        _resultado.EvaluacionInvalidada.MotivoInvalidacion.Should().NotBeNullOrWhiteSpace();
        _resultado.EvaluacionInvalidada.PuntajeTotalPonderado.Should().Be(puntajeEsperado);
        return this;
    }

    public RegistrarConflictoInteresTestApi EntoncesLaEvaluacionInvalidadaConservaFechaEnvioYIncrementaVersion(
        DateTimeOffset fechaEnvioEsperada,
        int versionEsperada)
    {
        _resultado.Should().NotBeNull();
        _resultado!.EvaluacionInvalidada.Should().NotBeNull();
        _resultado.EvaluacionInvalidada!.FechaEnvio.Should().Be(fechaEnvioEsperada.ToUniversalTime());
        _resultado.EvaluacionInvalidada.Version.Should().Be(versionEsperada);
        return this;
    }

    public RegistrarConflictoInteresTestApi EntoncesSeCreaAsignacionDeReemplazoPara(Guid usuarioReemplazoEsperadoId)
    {
        _resultado.Should().NotBeNull();
        _resultado!.AsignacionReemplazo.Should().NotBeNull();
        _resultado.AsignacionReemplazo!.UsuarioEvaluadorId.Should().Be(usuarioReemplazoEsperadoId);
        _resultado.AsignacionReemplazo.Estado.Should().Be(EstadoAsignacionEvaluacion.Pendiente);
        _resultado.AsignacionReemplazo.PostulacionId.Should().Be(_postulacionId);
        _resultado.AsignacionReemplazo.FechaLimiteEvaluacion.Should().Be(_fechaLimite.ToUniversalTime());
        _resultado.Conflicto.AsignacionReemplazoId.Should().Be(_resultado.AsignacionReemplazo.Id);
        return this;
    }

    public RegistrarConflictoInteresTestApi EntoncesNoSeCreaAsignacionDeReemplazo()
    {
        _resultado.Should().NotBeNull();
        _resultado!.AsignacionReemplazo.Should().BeNull();
        _resultado.Conflicto.AsignacionReemplazoId.Should().BeNull();
        return this;
    }

    public RegistrarConflictoInteresTestApi EntoncesFallaCon<TExcepcion>(string codigoEsperado, int estadoHttpEsperado)
        where TExcepcion : ExcepcionReglaNegocio
    {
        _excepcionCapturada.Should().BeOfType<TExcepcion>();
        var excepcion = (TExcepcion)_excepcionCapturada!;
        excepcion.Codigo.Should().Be(codigoEsperado);
        excepcion.EstadoHttp.Should().Be(estadoHttpEsperado);
        return this;
    }

    private ComiteEvaluador AsegurarComite()
        => _comite ?? throw new InvalidOperationException("Debe configurar un comité antes de agregar asignaciones.");

    private static Exception? Capturar(Action accion)
    {
        try
        {
            accion();
            return null;
        }
        catch (Exception ex)
        {
            return ex;
        }
    }
}
