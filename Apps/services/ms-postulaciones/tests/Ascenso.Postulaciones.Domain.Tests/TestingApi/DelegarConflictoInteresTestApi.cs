using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.ConflictosInteres.Agregados;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Tests.ObjectMothers;
using FluentAssertions;

namespace Ascenso.Postulaciones.Domain.Tests.TestingApi;

/// <summary>
/// Testing API fluida para probar la máquina de estados de delegación en <see cref="ConflictoInteres"/> (cero mocks).
/// </summary>
public sealed class DelegarConflictoInteresTestApi
{
    private ConflictoInteres _conflicto = ConflictoInteresMother.DeCoordinador();
    private string _motivoOriginal = string.Empty;
    private RolConflicto _rolOriginal;
    private DateTimeOffset _fechaDeclaracionOriginal;
    private string? _ipOriginal;
    private Guid? _delegadoOriginal;
    private DateTimeOffset _fechaDelegacion = new(2026, 11, 25, 17, 0, 0, TimeSpan.Zero);
    private Exception? _excepcionCapturada;

    public DelegarConflictoInteresTestApi()
    {
        CapturarValoresOriginales();
    }

    public Guid DeclaranteId => _conflicto.UsuarioDeclaranteId;

    public DelegarConflictoInteresTestApi DadoConflictoDeCoordinadorPendienteDeDelegacion()
    {
        _conflicto = ConflictoInteresMother.DeCoordinador();
        CapturarValoresOriginales();
        return this;
    }

    public DelegarConflictoInteresTestApi DadoConflictoDeCoordinadorYaDelegado(Guid delegadoOriginalId)
    {
        _conflicto = ConflictoInteresMother.Delegado(usuarioDelegadoId: delegadoOriginalId);
        CapturarValoresOriginales();
        return this;
    }

    public DelegarConflictoInteresTestApi DadoConflictoDeEvaluador()
    {
        _conflicto = ConflictoInteresMother.DeEvaluador();
        CapturarValoresOriginales();
        return this;
    }

    public DelegarConflictoInteresTestApi CuandoSeAsignaDelegado(
        Guid usuarioDelegadoId,
        TipoDelegado tipoDelegado,
        Guid? usuarioActorId = null,
        bool delegadoTieneConflictoEnPostulacion = false)
    {
        _excepcionCapturada = null;

        try
        {
            _conflicto.AsignarDelegado(
                usuarioDelegadoId,
                tipoDelegado,
                _fechaDelegacion,
                usuarioActorId ?? UuidV7.Nuevo(),
                delegadoTieneConflictoEnPostulacion);
        }
        catch (Exception ex)
        {
            _excepcionCapturada = ex;
        }

        return this;
    }

    public DelegarConflictoInteresTestApi EntoncesQuedaDelegadoConInmutabilidadDeOrigen(
        Guid delegadoEsperadoId,
        TipoDelegado tipoEsperado)
    {
        _excepcionCapturada.Should().BeNull();
        _conflicto.EstadoSeguimiento.Should().Be(EstadoSeguimientoConflictoInteres.Delegado);
        _conflicto.UsuarioReemplazoDelegadoId.Should().Be(delegadoEsperadoId);
        _conflicto.TipoDelegado.Should().Be(tipoEsperado);
        _conflicto.FechaDelegacion.Should().Be(_fechaDelegacion.ToUniversalTime());
        _conflicto.DelegadoPorUsuarioId.Should().NotBeNull();
        _conflicto.Version.Should().Be(2);

        _conflicto.MotivoJustificado.Should().Be(_motivoOriginal);
        _conflicto.RolDeclarante.Should().Be(_rolOriginal);
        _conflicto.FechaDeclaracion.Should().Be(_fechaDeclaracionOriginal);
        _conflicto.IpOrigen.Should().Be(_ipOriginal);
        return this;
    }

    public DelegarConflictoInteresTestApi EntoncesFallaConYConservaEstadoOriginal<TExcepcion>(
        string codigoEsperado,
        int estadoHttpEsperado)
        where TExcepcion : ExcepcionReglaNegocio
    {
        _excepcionCapturada.Should().BeOfType<TExcepcion>();
        var excepcion = (TExcepcion)_excepcionCapturada!;
        excepcion.Codigo.Should().Be(codigoEsperado);
        excepcion.EstadoHttp.Should().Be(estadoHttpEsperado);
        _conflicto.UsuarioReemplazoDelegadoId.Should().Be(_delegadoOriginal);
        return this;
    }

    private void CapturarValoresOriginales()
    {
        _motivoOriginal = _conflicto.MotivoJustificado;
        _rolOriginal = _conflicto.RolDeclarante;
        _fechaDeclaracionOriginal = _conflicto.FechaDeclaracion;
        _ipOriginal = _conflicto.IpOrigen;
        _delegadoOriginal = _conflicto.UsuarioReemplazoDelegadoId;
    }
}
