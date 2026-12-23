using Ascenso.Auditoria.Application.Historial.Comandos.RegistrarHechoHistorial;
using Ascenso.Auditoria.Application.Historial.Comandos.RegistrarHitoPausa;
using Ascenso.Auditoria.Application.Historial.Puertos;
using Ascenso.Auditoria.Domain.Excepciones;
using Ascenso.Auditoria.Domain.Historial.Agregados;
using Ascenso.Auditoria.Domain.Historial.ObjetosValor;
using Ascenso.Auditoria.Domain.Interfaces;
using NSubstitute;

namespace Ascenso.Auditoria.Application.Tests.Historial;

public sealed class HitosPausaHandlersTests
{
    private static readonly DateTimeOffset _ahora = new(2026, 12, 22, 18, 0, 0, TimeSpan.Zero);

    private readonly IEventoHistorialBecarioRepository _repositorio = Substitute.For<IEventoHistorialBecarioRepository>();
    private readonly IContextoBecaHistorial _contexto = Substitute.For<IContextoBecaHistorial>();
    private readonly IUnitOfWork _unidadDeTrabajo = Substitute.For<IUnitOfWork>();

    public HitosPausaHandlersTests()
    {
        _unidadDeTrabajo
            .EjecutarEnTransaccionAsync(Arg.Any<Func<CancellationToken, Task>>(), Arg.Any<CancellationToken>())
            .Returns(llamada => llamada.Arg<Func<CancellationToken, Task>>()(CancellationToken.None));
    }

    [Fact]
    public async Task Debe_AgregarElHitoConLasClavesDeLaBeca_Cuando_LaBecaYaTieneHechos()
    {
        var beca = new ContextoBecaHistorial(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var comando = Comando();
        _contexto.ObtenerAsync(comando.BecaId, Arg.Any<CancellationToken>()).Returns(beca);

        var registrado = await Handler().HandleAsync(comando);

        Assert.True(registrado);
        await _repositorio.Received(1).AgregarAsync(
            Arg.Is<EventoHistorialBecario>(e =>
                e.EventoOrigenId == comando.EventoOrigenId
                && e.PostulanteEstudianteId == beca.PostulanteEstudianteId
                && e.CadenaBecaId == beca.CadenaBecaId
                && e.ProgramaBecaId == beca.ProgramaBecaId
                && e.PeriodoAcademicoId == beca.PeriodoAcademicoId
                && e.BecaId == comando.BecaId
                && e.TipoEntidad == HitosPausaBeca.TipoEntidad
                && e.EntidadReferenciaId == comando.PausaId
                && e.EstadoNuevo == HitosPausaBeca.EstadoSolicitada
                && e.MotivoJustificado == "SOLICITUD_PAUSA"
                && e.UsuarioAutorId == HitosPausaBeca.AutorSistemaMsBec),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Debe_LanzarExcepcionReintentable_Cuando_LaBecaAunNoTieneHechos()
    {
        var comando = Comando();

        var excepcion = await Assert.ThrowsAsync<ContextoBecaNoDisponibleException>(() => Handler().HandleAsync(comando));

        Assert.Equal(comando.BecaId, excepcion.BecaId);
        await _repositorio.DidNotReceive().AgregarAsync(Arg.Any<EventoHistorialBecario>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Debe_RechazarSinConsultar_Cuando_ElHitoNoTraeBeca()
    {
        await Assert.ThrowsAsync<HechoHistorialInvalidoException>(
            () => Handler().HandleAsync(Comando() with { BecaId = Guid.Empty }));

        await _contexto.DidNotReceive().ObtenerAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Debe_ConfirmarSinAgregar_Cuando_ElHitoSeReentrega()
    {
        var comando = Comando();
        _contexto.ObtenerAsync(comando.BecaId, Arg.Any<CancellationToken>())
            .Returns(new ContextoBecaHistorial(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()));
        _repositorio.ExistePorEventoOrigenAsync(comando.EventoOrigenId, Arg.Any<CancellationToken>()).Returns(true);

        Assert.False(await Handler().HandleAsync(comando));
        await _repositorio.DidNotReceive().AgregarAsync(Arg.Any<EventoHistorialBecario>(), Arg.Any<CancellationToken>());
    }

    private RegistrarHitoPausaCommandHandler Handler()
        => new(_contexto, new RegistrarHechoHistorialCommandHandler(_repositorio, _unidadDeTrabajo, new RelojFijo(_ahora)));

    private static RegistrarHitoPausaCommand Comando()
        => new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            _ahora.AddMinutes(-5),
            Guid.NewGuid(),
            Guid.NewGuid(),
            null,
            HitosPausaBeca.EstadoSolicitada,
            HitosPausaBeca.MotivoSolicitud("pausa"));

    private sealed class RelojFijo(DateTimeOffset ahora) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => ahora;
    }
}
