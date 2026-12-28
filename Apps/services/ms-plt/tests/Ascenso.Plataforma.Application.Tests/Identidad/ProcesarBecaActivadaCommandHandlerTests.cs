using Ascenso.Plataforma.Application.Identidad.Comandos.ProcesarBecaActivada;
using Ascenso.Plataforma.Application.Tests.RF_EventosAcademicosBecas.ObjectMothers;
using Ascenso.Plataforma.Domain.Comunicaciones.Entidades;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;
using FluentAssertions;

namespace Ascenso.Plataforma.Application.Tests.Identidad;

public sealed class ProcesarBecaActivadaCommandHandlerTests
{
    private static readonly DateTimeOffset _ahoraFijo = new(2026, 12, 26, 18, 0, 0, TimeSpan.Zero);
    private static readonly Guid _eventId = Guid.CreateVersion7();
    private static readonly Guid _correlationId = Guid.CreateVersion7();
    private static readonly Guid _becaId = Guid.CreateVersion7();
    private static readonly Guid _ofertaId = Guid.CreateVersion7();
    private static readonly Guid _postulacionId = Guid.CreateVersion7();
    private static readonly Guid _programaId = Guid.CreateVersion7();
    private static readonly Guid _periodoId = Guid.CreateVersion7();
    private static readonly Guid _postulanteId = Guid.CreateVersion7();

    [Fact]
    public async Task EjecutarAsync_AsignaRolBecarioYRegistraEventoProcesado()
    {
        var eventos = new FakeEventoProcesadoRepository();
        var keycloak = new SpySincronizadorKeycloak(ResultadoAsignacionRolExterno.Asignado);
        var uow = new FakeUnitOfWork();
        var handler = new ProcesarBecaActivadaCommandHandler(eventos, keycloak, uow, new FakeTimeProviderEventosAcademicos(_ahoraFijo));

        var resultado = await handler.EjecutarAsync(CrearCommand(_postulanteId));

        resultado.Procesado.Should().BeTrue();
        resultado.OmitidoPorDuplicado.Should().BeFalse();
        resultado.RolAsignado.Should().BeTrue();
        resultado.CodigoAdvertencia.Should().BeNull();
        keycloak.Llamadas.Should().ContainSingle().Which.Should().Be((_postulanteId, "BECARIO"));
        eventos.Guardados.Should().ContainSingle(e => e.EventId == _eventId && e.TipoEvento == "BecaActivada" && e.BecaId == _becaId);
        uow.Guardados.Should().Be(1);
    }

    [Fact]
    public async Task EjecutarAsync_CuandoUsuarioYaTieneRol_RegistraEventoConRolAsignadoFalse()
    {
        var eventos = new FakeEventoProcesadoRepository();
        var keycloak = new SpySincronizadorKeycloak(ResultadoAsignacionRolExterno.YaTeniaRol);
        var uow = new FakeUnitOfWork();
        var handler = new ProcesarBecaActivadaCommandHandler(eventos, keycloak, uow, new FakeTimeProviderEventosAcademicos(_ahoraFijo));

        var resultado = await handler.EjecutarAsync(CrearCommand(_postulanteId));

        resultado.Procesado.Should().BeTrue();
        resultado.OmitidoPorDuplicado.Should().BeFalse();
        resultado.RolAsignado.Should().BeFalse();
        resultado.CodigoAdvertencia.Should().BeNull();
        eventos.Guardados.Should().ContainSingle();
    }

    [Fact]
    public async Task EjecutarAsync_CuandoEventoYaExiste_OmiteSinLlamarKeycloak()
    {
        var eventos = new FakeEventoProcesadoRepository();
        eventos.PreRegistrar(_eventId);
        var keycloak = new SpySincronizadorKeycloak(ResultadoAsignacionRolExterno.Asignado);
        var uow = new FakeUnitOfWork();
        var handler = new ProcesarBecaActivadaCommandHandler(eventos, keycloak, uow, new FakeTimeProviderEventosAcademicos(_ahoraFijo));

        var resultado = await handler.EjecutarAsync(CrearCommand(_postulanteId));

        resultado.Procesado.Should().BeFalse();
        resultado.OmitidoPorDuplicado.Should().BeTrue();
        resultado.RolAsignado.Should().BeFalse();
        keycloak.Llamadas.Should().BeEmpty();
        uow.Guardados.Should().Be(0);
    }

    [Fact]
    public async Task EjecutarAsync_CuandoPostulanteIdAusente_RegistraAdvertenciaSinLlamarKeycloak()
    {
        var eventos = new FakeEventoProcesadoRepository();
        var keycloak = new SpySincronizadorKeycloak(ResultadoAsignacionRolExterno.Asignado);
        var uow = new FakeUnitOfWork();
        var handler = new ProcesarBecaActivadaCommandHandler(eventos, keycloak, uow, new FakeTimeProviderEventosAcademicos(_ahoraFijo));

        var resultado = await handler.EjecutarAsync(CrearCommand(null));

        resultado.Procesado.Should().BeTrue();
        resultado.RolAsignado.Should().BeFalse();
        resultado.CodigoAdvertencia.Should().Be(ProcesarBecaActivadaResultado.AdvertenciaPostulanteAusente);
        keycloak.Llamadas.Should().BeEmpty();
        eventos.Guardados.Should().ContainSingle();
    }

    [Fact]
    public async Task EjecutarAsync_CuandoUsuarioNoExisteEnKeycloak_RegistraAdvertenciaYMarcaProcesado()
    {
        var eventos = new FakeEventoProcesadoRepository();
        var keycloak = new SpySincronizadorKeycloak(ResultadoAsignacionRolExterno.UsuarioNoEncontrado);
        var uow = new FakeUnitOfWork();
        var handler = new ProcesarBecaActivadaCommandHandler(eventos, keycloak, uow, new FakeTimeProviderEventosAcademicos(_ahoraFijo));

        var resultado = await handler.EjecutarAsync(CrearCommand(_postulanteId));

        resultado.Procesado.Should().BeTrue();
        resultado.RolAsignado.Should().BeFalse();
        resultado.CodigoAdvertencia.Should().Be(ProcesarBecaActivadaResultado.AdvertenciaUsuarioNoEncontrado);
        eventos.Guardados.Should().ContainSingle();
    }

    [Fact]
    public async Task EjecutarAsync_CuandoKeycloakFallaTransitoriamente_PropagaSinMarcarEvento()
    {
        var eventos = new FakeEventoProcesadoRepository();
        var keycloak = new SpySincronizadorKeycloak(
            ResultadoAsignacionRolExterno.Asignado,
            new DependenciaNoDisponibleException("Keycloak no disponible"));
        var uow = new FakeUnitOfWork();
        var handler = new ProcesarBecaActivadaCommandHandler(eventos, keycloak, uow, new FakeTimeProviderEventosAcademicos(_ahoraFijo));

        var accion = () => handler.EjecutarAsync(CrearCommand(_postulanteId));

        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
        eventos.Guardados.Should().BeEmpty();
        uow.Guardados.Should().Be(0);
    }

    private static ProcesarBecaActivadaCommand CrearCommand(Guid? postulanteId)
        => new(_eventId, _correlationId, _becaId, _ofertaId, _postulacionId, _programaId, _periodoId, postulanteId);

    private sealed class FakeEventoProcesadoRepository : IEventoIntegracionProcesadoRepository
    {
        private readonly HashSet<Guid> _ids = [];
        public List<EventoIntegracionProcesado> Guardados { get; } = [];

        public void PreRegistrar(Guid eventId) => _ids.Add(eventId);

        public Task<bool> ExistePorEventIdAsync(Guid eventId, CancellationToken ct = default)
            => Task.FromResult(_ids.Contains(eventId) || Guardados.Any(e => e.EventId == eventId));

        public Task<bool> ExistePorClaveAsync(string clave, CancellationToken ct = default)
            => Task.FromResult(Guardados.Any(e => e.ClaveDeduplicacionCorrelacion == clave));

        public Task<bool> ExistePorCorrelacionCicloVidaBecaAsync(
            Guid correlationId,
            Guid becaId,
            string claveDeduplicacionCorrelacion,
            CancellationToken ct = default)
            => Task.FromResult(false);

        public Task AgregarAsync(EventoIntegracionProcesado evento, CancellationToken ct = default)
        {
            Guardados.Add(evento);
            _ids.Add(evento.EventId);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public int Guardados { get; private set; }

        public Task<int> GuardarCambiosAsync(CancellationToken ct = default)
        {
            Guardados++;
            return Task.FromResult(1);
        }

        public async Task<T> EjecutarEnTransaccionAsync<T>(
            Func<CancellationToken, Task<T>> operacion,
            CancellationToken ct = default)
            => await operacion(ct);

        public async Task EjecutarEnTransaccionAsync(
            Func<CancellationToken, Task> operacion,
            CancellationToken ct = default)
            => await operacion(ct);
    }

    private sealed class SpySincronizadorKeycloak : ISincronizadorUsuariosKeycloak
    {
        private readonly ResultadoAsignacionRolExterno _resultado;
        private readonly Exception? _excepcion;
        public List<(Guid PostulanteId, string Rol)> Llamadas { get; } = [];

        public SpySincronizadorKeycloak(ResultadoAsignacionRolExterno resultado, Exception? excepcion = null)
        {
            _resultado = resultado;
            _excepcion = excepcion;
        }

        public Task<ResultadoUsuarioKeycloak> CrearUsuarioAsync(SolicitudCreacionUsuarioKeycloak solicitud, CancellationToken ct = default)
            => throw new NotSupportedException();

        public Task ActualizarUsuarioAsync(SolicitudActualizacionUsuarioKeycloak solicitud, CancellationToken ct = default)
            => throw new NotSupportedException();

        public Task DesactivarUsuarioAsync(string? keycloakSubjectId, string email, CancellationToken ct = default)
            => throw new NotSupportedException();

        public Task ActivarUsuarioAsync(string? keycloakSubjectId, string email, CancellationToken ct = default)
            => throw new NotSupportedException();

        public Task<ResultadoAsignacionRolExterno> AsignarRolRealmPorPostulanteIdAsync(
            Guid postulanteId,
            string codigoRol,
            CancellationToken ct = default)
        {
            Llamadas.Add((postulanteId, codigoRol));
            if (_excepcion is not null)
            {
                throw _excepcion;
            }

            return Task.FromResult(_resultado);
        }
    }
}
