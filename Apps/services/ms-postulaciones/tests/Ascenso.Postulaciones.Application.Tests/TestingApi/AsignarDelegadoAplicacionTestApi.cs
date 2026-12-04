using Ascenso.Postulaciones.Application.Auditoria.Eventos;
using Ascenso.Postulaciones.Application.Auditoria.Interfaces;
using Ascenso.Postulaciones.Application.ConflictosInteres.Comandos.AsignarDelegadoConflictoInteres;
using Ascenso.Postulaciones.Application.ConflictosInteres.DTOs;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.Tests.ObjectMothers;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.ConflictosInteres.Agregados;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Ascenso.Postulaciones.Application.Tests.TestingApi;

/// <summary>
/// Testing API fluida para <see cref="AsignarDelegadoConflictoInteresCommandHandler"/>.
/// </summary>
public sealed class AsignarDelegadoAplicacionTestApi
{
    private readonly IUsuarioActual _usuarioActual = Substitute.For<IUsuarioActual>();
    private readonly IConflictoInteresRepository _conflictoRepository = Substitute.For<IConflictoInteresRepository>();
    private readonly IVerificadorConflictoInteresDecisor _verificadorConflicto =
        Substitute.For<IVerificadorConflictoInteresDecisor>();
    private readonly IPublicadorAuditoria _publicadorAuditoria = Substitute.For<IPublicadorAuditoria>();
    private readonly IRegistradorFalloAuditoria _registradorFalloAuditoria =
        Substitute.For<IRegistradorFalloAuditoria>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    private readonly HashSet<Guid> _usuariosConConflictoEnPostulacion = [];
    private readonly List<string> _ordenEventos = [];

    private ConflictoInteres? _conflictoExistente;
    private Guid _postulacionSolicitudId;
    private Guid _conflictoSolicitudId;
    private Guid _usuarioActorId = UuidV7.Nuevo();
    private string? _ipOrigenActor = "198.51.100.44";
    private DateTimeOffset _ahora = new(2026, 11, 25, 18, 0, 0, TimeSpan.Zero);

    private EventoDelegadoConflictoAsignado? _eventoPublicado;
    private Exception? _excepcionPublicador;
    private ConflictoInteresDto? _respuesta;
    private Exception? _excepcionCapturada;

    public AsignarDelegadoAplicacionTestApi()
    {
        _usuarioActual.EstaAutenticado.Returns(true);
        _usuarioActual.UsuarioId.Returns(_ => _usuarioActorId);
        _unitOfWork.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(_ =>
        {
            _ordenEventos.Add("GuardarCambios");
            return Task.FromResult(1);
        });
        _publicadorAuditoria
            .PublicarDelegadoConflictoAsignadoAsync(
                Arg.Do<EventoDelegadoConflictoAsignado>(evento => _eventoPublicado = evento),
                Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                _ordenEventos.Add("PublicarAuditoria");
                if (_excepcionPublicador is not null)
                {
                    return Task.FromException(_excepcionPublicador);
                }

                return Task.CompletedTask;
            });
    }

    public Guid DeclaranteId => _conflictoExistente?.UsuarioDeclaranteId ?? Guid.Empty;

    public AsignarDelegadoAplicacionTestApi DadoConflictoDeCoordinadorPendiente()
    {
        _conflictoExistente = ConflictoInteresMother.DeCoordinador();
        _postulacionSolicitudId = _conflictoExistente.PostulacionId;
        _conflictoSolicitudId = _conflictoExistente.Id;
        return this;
    }

    public AsignarDelegadoAplicacionTestApi DadoConflictoDeCoordinadorYaDelegado(Guid delegadoOriginalId)
    {
        _conflictoExistente = ConflictoInteresMother.Delegado(usuarioDelegadoId: delegadoOriginalId);
        _postulacionSolicitudId = _conflictoExistente.PostulacionId;
        _conflictoSolicitudId = _conflictoExistente.Id;
        return this;
    }

    public AsignarDelegadoAplicacionTestApi DadoConflictoDeEvaluador()
    {
        _conflictoExistente = ConflictoInteresMother.DeEvaluador();
        _postulacionSolicitudId = _conflictoExistente.PostulacionId;
        _conflictoSolicitudId = _conflictoExistente.Id;
        return this;
    }

    public AsignarDelegadoAplicacionTestApi DadoConflictoInexistente()
    {
        _conflictoExistente = null;
        _postulacionSolicitudId = UuidV7.Nuevo();
        _conflictoSolicitudId = UuidV7.Nuevo();
        return this;
    }

    public AsignarDelegadoAplicacionTestApi DadoSolicitudConOtraPostulacion()
    {
        _postulacionSolicitudId = UuidV7.Nuevo();
        return this;
    }

    public AsignarDelegadoAplicacionTestApi DadoInvocador(Guid usuarioActorId)
    {
        _usuarioActorId = usuarioActorId;
        return this;
    }

    public AsignarDelegadoAplicacionTestApi DadoIpOrigenActor(string? ipOrigenActor)
    {
        _ipOrigenActor = ipOrigenActor;
        return this;
    }

    public AsignarDelegadoAplicacionTestApi DadoUsuarioConConflictoEnLaPostulacion(Guid usuarioId)
    {
        _usuariosConConflictoEnPostulacion.Add(usuarioId);
        return this;
    }

    public AsignarDelegadoAplicacionTestApi DadoFalloEnPublicadorDeAuditoria(Exception excepcion)
    {
        _excepcionPublicador = excepcion;
        return this;
    }

    public async Task<AsignarDelegadoAplicacionTestApi> CuandoSeAsignaDelegadoAsync(
        Guid usuarioDelegadoId,
        TipoDelegado tipoDelegado,
        CancellationToken cancellationToken = default)
    {
        _conflictoRepository
            .ObtenerParaActualizarPorIdAsync(_conflictoSolicitudId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(_conflictoExistente));

        _conflictoRepository
            .ExisteAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                var usuario = callInfo.ArgAt<Guid>(0);
                return Task.FromResult(_usuariosConConflictoEnPostulacion.Contains(usuario));
            });

        _verificadorConflicto
            .TieneConflictoEnPostulacionesAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                var decisor = callInfo.ArgAt<Guid>(1);
                return Task.FromResult(_usuariosConConflictoEnPostulacion.Contains(decisor));
            });

        var handler = new AsignarDelegadoConflictoInteresCommandHandler(
            _usuarioActual,
            _conflictoRepository,
            _verificadorConflicto,
            _publicadorAuditoria,
            _registradorFalloAuditoria,
            _unitOfWork,
            new AsignarDelegadoConflictoInteresCommandValidator(),
            new RelojFijo(_ahora));

        _respuesta = null;
        _excepcionCapturada = null;

        try
        {
            _respuesta = await handler.HandleAsync(
                new AsignarDelegadoConflictoInteresCommand(
                    _postulacionSolicitudId,
                    _conflictoSolicitudId,
                    usuarioDelegadoId,
                    tipoDelegado,
                    _ipOrigenActor),
                cancellationToken);
        }
        catch (Exception ex)
        {
            _excepcionCapturada = ex;
        }

        return this;
    }

    public async Task<AsignarDelegadoAplicacionTestApi> EntoncesPersisteUnaSolaVezYRespondeDelegadoAsync(
        Guid delegadoEsperadoId,
        string tipoDelegadoEsperado)
    {
        _excepcionCapturada.Should().BeNull();
        _respuesta.Should().NotBeNull();
        _respuesta!.EstadoSeguimiento.Should().Be("DELEGADO");
        _respuesta.UsuarioReemplazoDelegadoId.Should().Be(delegadoEsperadoId);
        _respuesta.TipoDelegado.Should().Be(tipoDelegadoEsperado);
        _respuesta.FechaDelegacion.Should().Be(_ahora.ToUniversalTime());

        await _unitOfWork.Received(1)
            .GuardarCambiosAsync(Arg.Any<CancellationToken>());

        return this;
    }

    public async Task<AsignarDelegadoAplicacionTestApi> EntoncesPublicaEventoDeDelegacionTrasCommitAsync(
        Guid usuarioActorEsperadoId,
        Guid delegadoEsperadoId,
        string tipoDelegadoEsperado,
        string? ipOrigenActorEsperada = null)
    {
        await _publicadorAuditoria.Received(1)
            .PublicarDelegadoConflictoAsignadoAsync(
                Arg.Any<EventoDelegadoConflictoAsignado>(),
                Arg.Any<CancellationToken>());

        _ordenEventos.Should().ContainInOrder("GuardarCambios", "PublicarAuditoria");

        _eventoPublicado.Should().NotBeNull();
        _eventoPublicado!.Accion.Should().Be(EventoDelegadoConflictoAsignado.NombreAccion);
        _eventoPublicado.UsuarioActorId.Should().Be(usuarioActorEsperadoId);
        _eventoPublicado.UsuarioDelegadoId.Should().Be(delegadoEsperadoId);
        _eventoPublicado.TipoDelegado.Should().Be(tipoDelegadoEsperado);
        _eventoPublicado.MotivoJustificado.Should().NotBeNullOrWhiteSpace();
        _eventoPublicado.IpOrigen.Should().Be(ipOrigenActorEsperada ?? _ipOrigenActor);

        return this;
    }

    public AsignarDelegadoAplicacionTestApi EntoncesRegistraFalloDeAuditoriaSinRevertir()
    {
        _excepcionCapturada.Should().BeNull();
        _respuesta.Should().NotBeNull();
        _registradorFalloAuditoria.Received(1).RegistrarErrorPublicacion(
            EventoDelegadoConflictoAsignado.NombreAccion,
            _conflictoExistente!.Id,
            _excepcionPublicador!);
        return this;
    }

    public async Task<AsignarDelegadoAplicacionTestApi> EntoncesFallaConNegocioYSinPersistirAsync<TExcepcion>(
        string codigoEsperado,
        int estadoHttpEsperado)
        where TExcepcion : ExcepcionReglaNegocio
    {
        _excepcionCapturada.Should().BeOfType<TExcepcion>();
        var excepcion = (TExcepcion)_excepcionCapturada!;
        excepcion.Codigo.Should().Be(codigoEsperado);
        excepcion.EstadoHttp.Should().Be(estadoHttpEsperado);

        await _unitOfWork.DidNotReceiveWithAnyArgs()
            .GuardarCambiosAsync(default);
        await _publicadorAuditoria.DidNotReceiveWithAnyArgs()
            .PublicarDelegadoConflictoAsignadoAsync(default!, default);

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
