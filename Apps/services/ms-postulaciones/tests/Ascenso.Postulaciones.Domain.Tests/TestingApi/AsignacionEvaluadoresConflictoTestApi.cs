using Ascenso.Postulaciones.Domain.Asignaciones.Agregados;
using Ascenso.Postulaciones.Domain.Asignaciones.Servicios;
using Ascenso.Postulaciones.Domain.Comites.Agregados;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.ConflictosInteres.Agregados;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Tests.ObjectMothers;
using FluentAssertions;

namespace Ascenso.Postulaciones.Domain.Tests.TestingApi;

/// <summary>
/// Testing API fluida para probar la exclusión de evaluadores con conflicto en <see cref="ServicioAsignacionEvaluadores"/> (cero mocks).
/// </summary>
public sealed class AsignacionEvaluadoresConflictoTestApi
{
    private readonly List<Guid> _usuariosExcluidos = [];
    private readonly Dictionary<Guid, int> _cargaPorMiembro = [];
    private readonly DateTimeOffset _ahora = new(2026, 11, 25, 10, 0, 0, TimeSpan.Zero);
    private readonly DateTimeOffset _fechaLimite = new(2026, 12, 10, 23, 59, 59, TimeSpan.Zero);

    private Guid _postulacionId = UuidV7.Nuevo();
    private ComiteEvaluador? _comite;
    private ConflictoInteres? _conflictoPendiente;
    private string _motivoOriginal = string.Empty;
    private DateTimeOffset _fechaOriginal;
    private string? _ipOriginal;
    private IReadOnlyList<AsignacionEvaluacion>? _asignacionesCreadas;
    private Exception? _excepcionCapturada;

    public AsignacionEvaluadoresConflictoTestApi DadoUnComiteActivoConMiembros(
        Guid primerEvaluadorId,
        params Guid[] otrosEvaluadoresIds)
    {
        _comite = ComiteEvaluadorMother.ActivoConMiembros(
            jefaturaUsuarioId: primerEvaluadorId,
            evaluadoresAdicionalesIds: otrosEvaluadoresIds);
        return this;
    }

    public AsignacionEvaluadoresConflictoTestApi DadoEvaluadorConConflictoSobreLaPostulacion(Guid usuarioId)
    {
        _usuariosExcluidos.Add(usuarioId);
        return this;
    }

    public AsignacionEvaluadoresConflictoTestApi DadoConflictoEnReemplazoPendiente()
    {
        _conflictoPendiente = ConflictoInteresMother.ReemplazoPendiente(postulacionId: _postulacionId);
        _motivoOriginal = _conflictoPendiente.MotivoJustificado;
        _fechaOriginal = _conflictoPendiente.FechaDeclaracion;
        _ipOriginal = _conflictoPendiente.IpOrigen;
        return this;
    }

    public AsignacionEvaluadoresConflictoTestApi CuandoSeCierraReemplazoPendienteCon(Guid nuevaAsignacionId)
    {
        _excepcionCapturada = null;
        try
        {
            _conflictoPendiente!.MarcarReemplazado(nuevaAsignacionId, _fechaOriginal.AddHours(2), UuidV7.Nuevo());
        }
        catch (Exception ex)
        {
            _excepcionCapturada = ex;
        }

        return this;
    }

    public AsignacionEvaluadoresConflictoTestApi EntoncesElConflictoQuedaReemplazadoConservandoOrigenInmutable(
        Guid asignacionEsperadaId)
    {
        _excepcionCapturada.Should().BeNull();
        _conflictoPendiente.Should().NotBeNull();
        _conflictoPendiente!.EstadoSeguimiento.Should().Be(EstadoSeguimientoConflictoInteres.Reemplazado);
        _conflictoPendiente.AsignacionReemplazoId.Should().Be(asignacionEsperadaId);
        _conflictoPendiente.MotivoJustificado.Should().Be(_motivoOriginal);
        _conflictoPendiente.RolDeclarante.Should().Be(RolConflicto.Evaluador);
        _conflictoPendiente.FechaDeclaracion.Should().Be(_fechaOriginal);
        _conflictoPendiente.IpOrigen.Should().Be(_ipOriginal);
        return this;
    }

    public AsignacionEvaluadoresConflictoTestApi CuandoSeAsignanManualmente(params Guid[] usuariosSolicitados)
    {
        _asignacionesCreadas = null;
        _excepcionCapturada = null;

        try
        {
            _asignacionesCreadas = ServicioAsignacionEvaluadores.Asignar(
                AsegurarComite(),
                _postulacionId,
                usuariosSolicitados,
                cantidad: null,
                vigentes: [],
                _cargaPorMiembro,
                _ahora,
                _fechaLimite,
                UuidV7.Nuevo(),
                usuariosExcluidos: _usuariosExcluidos);
        }
        catch (Exception ex)
        {
            _excepcionCapturada = ex;
        }

        return this;
    }

    public AsignacionEvaluadoresConflictoTestApi CuandoSeAsignanAutomaticamente(int cantidad)
    {
        _asignacionesCreadas = null;
        _excepcionCapturada = null;

        try
        {
            _asignacionesCreadas = ServicioAsignacionEvaluadores.Asignar(
                AsegurarComite(),
                _postulacionId,
                usuariosSolicitados: null,
                cantidad: cantidad,
                vigentes: [],
                _cargaPorMiembro,
                _ahora,
                _fechaLimite,
                UuidV7.Nuevo(),
                usuariosExcluidos: _usuariosExcluidos);
        }
        catch (Exception ex)
        {
            _excepcionCapturada = ex;
        }

        return this;
    }

    public AsignacionEvaluadoresConflictoTestApi EntoncesSeAsignanExclusivamente(params Guid[] usuariosEsperados)
    {
        _excepcionCapturada.Should().BeNull();
        _asignacionesCreadas.Should().NotBeNull();
        _asignacionesCreadas!.Select(a => a.UsuarioEvaluadorId)
            .Should().BeEquivalentTo(usuariosEsperados);
        return this;
    }

    public AsignacionEvaluadoresConflictoTestApi EntoncesFallaCon<TExcepcion>(
        string codigoEsperado,
        int estadoHttpEsperado)
        where TExcepcion : ExcepcionReglaNegocio
    {
        _excepcionCapturada.Should().BeOfType<TExcepcion>();
        var excepcion = (TExcepcion)_excepcionCapturada!;
        excepcion.Codigo.Should().Be(codigoEsperado);
        excepcion.EstadoHttp.Should().Be(estadoHttpEsperado);
        return this;
    }

    private ComiteEvaluador AsegurarComite()
        => _comite ?? throw new InvalidOperationException("Debe configurar un comité antes de asignar evaluadores.");
}
