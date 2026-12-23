using Ascenso.Auditoria.Application.Comun;
using Ascenso.Auditoria.Application.Historial.Comandos.RegistrarHechoHistorial;
using Ascenso.Auditoria.Application.Historial.Consultas;
using Ascenso.Auditoria.Application.Historial.Consultas.ObtenerMiHistorial;
using Ascenso.Auditoria.Application.Historial.Puertos;
using Ascenso.Auditoria.Domain.Excepciones;
using Ascenso.Auditoria.Domain.Historial.Agregados;
using Ascenso.Auditoria.Domain.Interfaces;
using NSubstitute;

namespace Ascenso.Auditoria.Application.Tests.Historial;

public sealed class HistorialBecarioHandlersTests
{
    private static readonly DateTimeOffset _ahora = new(2026, 12, 20, 18, 0, 0, TimeSpan.Zero);

    private readonly IEventoHistorialBecarioRepository _repositorio = Substitute.For<IEventoHistorialBecarioRepository>();
    private readonly IHistorialBecarioLectura _lectura = Substitute.For<IHistorialBecarioLectura>();
    private readonly UnidadDeTrabajoEnMemoria _unidadDeTrabajo = new();

    [Fact]
    public async Task Debe_AgregarElHecho_Cuando_ElEventoEsNuevo()
    {
        var handler = new RegistrarHechoHistorialCommandHandler(_repositorio, _unidadDeTrabajo, new RelojFijo(_ahora));
        var comando = CrearComando();

        var registrado = await handler.HandleAsync(comando);

        Assert.True(registrado);
        Assert.Equal(1, _unidadDeTrabajo.Transacciones);
        await _repositorio.Received(1).AgregarAsync(
            Arg.Is<EventoHistorialBecario>(e =>
                e.EventoOrigenId == comando.EventoOrigenId
                && e.PostulanteEstudianteId == comando.PostulanteEstudianteId
                && e.FechaCreacion == _ahora),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Debe_ConfirmarSinAgregar_Cuando_ElEventoYaFueProyectado()
    {
        var handler = new RegistrarHechoHistorialCommandHandler(_repositorio, _unidadDeTrabajo, new RelojFijo(_ahora));
        var comando = CrearComando();
        _repositorio.ExistePorEventoOrigenAsync(comando.EventoOrigenId, Arg.Any<CancellationToken>()).Returns(true);

        var registrado = await handler.HandleAsync(comando);

        Assert.False(registrado);
        await _repositorio.DidNotReceive().AgregarAsync(Arg.Any<EventoHistorialBecario>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Debe_RechazarSinAbrirTransaccion_Cuando_ElHechoEsInvalido()
    {
        var handler = new RegistrarHechoHistorialCommandHandler(_repositorio, _unidadDeTrabajo, new RelojFijo(_ahora));

        await Assert.ThrowsAsync<HechoHistorialInvalidoException>(
            () => handler.HandleAsync(CrearComando() with { EstadoNuevo = " " }));

        Assert.Equal(0, _unidadDeTrabajo.Transacciones);
    }

    [Fact]
    public async Task Debe_ConsultarSoloElPostulanteDelToken_Cuando_ElBecarioPideSuHistorial()
    {
        var handler = new ObtenerMiHistorialQueryHandler(_lectura);
        var postulanteId = Guid.NewGuid();
        var esperado = new PaginaResultado<HechoHistorialDto>([], 2, 10, 0);
        _lectura.ObtenerPorPostulanteAsync(postulanteId, null, 2, 10, Arg.Any<CancellationToken>()).Returns(esperado);

        var pagina = await handler.HandleAsync(new ObtenerMiHistorialQuery(postulanteId, 2, 10));

        Assert.Same(esperado, pagina);
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    public async Task Debe_Rechazar_Cuando_LaPaginacionEsInvalida(int numeroPagina, int tamanoPagina)
    {
        var handler = new ObtenerMiHistorialQueryHandler(_lectura);

        await Assert.ThrowsAsync<ConsultaInvalidaException>(
            () => handler.HandleAsync(new ObtenerMiHistorialQuery(Guid.NewGuid(), numeroPagina, tamanoPagina)));
    }

    [Fact]
    public async Task Debe_Rechazar_Cuando_ElUsuarioNoTienePostulanteAsociado()
    {
        var handler = new ObtenerMiHistorialQueryHandler(_lectura);

        await Assert.ThrowsAsync<ConsultaInvalidaException>(
            () => handler.HandleAsync(new ObtenerMiHistorialQuery(Guid.Empty)));
    }

    private static RegistrarHechoHistorialCommand CrearComando()
        => new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            _ahora.AddMinutes(-3),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            "BECA",
            Guid.NewGuid(),
            "OTORGADA",
            "ACTIVA",
            Guid.NewGuid(),
            "ACTIVACION_POR_INICIO_DE_PERIODO",
            false,
            null,
            false);

    private sealed class UnidadDeTrabajoEnMemoria : IUnitOfWork
    {
        public int Transacciones { get; private set; }

        public async Task EjecutarEnTransaccionAsync(
            Func<CancellationToken, Task> operacion,
            CancellationToken cancellationToken = default)
        {
            Transacciones++;
            await operacion(cancellationToken);
        }
    }

    private sealed class RelojFijo(DateTimeOffset ahora) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => ahora;
    }
}
