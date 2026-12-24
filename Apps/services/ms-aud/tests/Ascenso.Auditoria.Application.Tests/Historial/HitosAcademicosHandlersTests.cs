using Ascenso.Auditoria.Application.Historial.Comandos.RegistrarHechoHistorial;
using Ascenso.Auditoria.Application.Historial.Comandos.RegistrarHitoAcademico;
using Ascenso.Auditoria.Application.Historial.Puertos;
using Ascenso.Auditoria.Domain.Excepciones;
using Ascenso.Auditoria.Domain.Historial.Agregados;
using Ascenso.Auditoria.Domain.Historial.ObjetosValor;
using Ascenso.Auditoria.Domain.Interfaces;
using NSubstitute;

namespace Ascenso.Auditoria.Application.Tests.Historial;

public sealed class HitosAcademicosHandlersTests
{
    private static readonly DateTimeOffset _ahora = new(2026, 12, 24, 18, 0, 0, TimeSpan.Zero);

    private readonly IEventoHistorialBecarioRepository _repositorio = Substitute.For<IEventoHistorialBecarioRepository>();
    private readonly IContextoBecaHistorial _contexto = Substitute.For<IContextoBecaHistorial>();
    private readonly IUnitOfWork _unidadDeTrabajo = Substitute.For<IUnitOfWork>();

    public HitosAcademicosHandlersTests()
    {
        _unidadDeTrabajo
            .EjecutarEnTransaccionAsync(Arg.Any<Func<CancellationToken, Task>>(), Arg.Any<CancellationToken>())
            .Returns(llamada => llamada.Arg<Func<CancellationToken, Task>>()(CancellationToken.None));
    }

    [Fact]
    public async Task Debe_UsarElPeriodoDelReporte_Cuando_ElEventoLoInforma()
    {
        var beca = new ContextoBecaHistorial(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var periodoReporte = Guid.NewGuid();
        var comando = Comando() with { PeriodoAcademicoId = periodoReporte };
        _contexto.ObtenerAsync(comando.BecaId, Arg.Any<CancellationToken>()).Returns(beca);

        Assert.True(await Handler().HandleAsync(comando));

        await _repositorio.Received(1).AgregarAsync(
            Arg.Is<EventoHistorialBecario>(e =>
                e.PostulanteEstudianteId == beca.PostulanteEstudianteId
                && e.CadenaBecaId == beca.CadenaBecaId
                && e.PeriodoAcademicoId == periodoReporte
                && e.TipoEntidad == HitosSeguimientoAcademico.TipoEntidadReporte
                && e.EntidadReferenciaId == comando.EntidadReferenciaId
                && e.EstadoNuevo == HitosSeguimientoAcademico.EstadoEntregado
                && e.MotivoJustificado == HitosSeguimientoAcademico.MotivoEntregaTardia
                && e.UsuarioAutorId == HitosPausaBeca.AutorSistemaMsBec),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Debe_UsarElPeriodoDeLaBeca_Cuando_ElEventoNoLoInforma()
    {
        var beca = new ContextoBecaHistorial(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var comando = Comando();
        _contexto.ObtenerAsync(comando.BecaId, Arg.Any<CancellationToken>()).Returns(beca);

        await Handler().HandleAsync(comando);

        await _repositorio.Received(1).AgregarAsync(
            Arg.Is<EventoHistorialBecario>(e => e.PeriodoAcademicoId == beca.PeriodoAcademicoId),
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
    public async Task Debe_RechazarSinConsultar_Cuando_FaltaLaBecaOLaEntidad()
    {
        await Assert.ThrowsAsync<HechoHistorialInvalidoException>(
            () => Handler().HandleAsync(Comando() with { BecaId = Guid.Empty }));
        await Assert.ThrowsAsync<HechoHistorialInvalidoException>(
            () => Handler().HandleAsync(Comando() with { EntidadReferenciaId = Guid.Empty }));

        await _contexto.DidNotReceive().ObtenerAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(null, "SIN_CONSECUENCIA")]
    [InlineData(" ", "SIN_CONSECUENCIA")]
    [InlineData("llamado_atencion", "CONSECUENCIA_RECOMENDADA_LLAMADO_ATENCION")]
    public void Debe_TraducirLaRecomendacion_Cuando_SeRegistraLaEvaluacion(string? recomendada, string esperado)
        => Assert.Equal(esperado, HitosSeguimientoAcademico.MotivoEvaluacion(recomendada));

    [Fact]
    public void Debe_DistinguirElResultadoYLaEntrega_Cuando_SeTraducenLosCodigos()
    {
        Assert.Equal("CUMPLE_CONDICIONES", HitosSeguimientoAcademico.EstadoEvaluacion(true));
        Assert.Equal("NO_CUMPLE_CONDICIONES", HitosSeguimientoAcademico.EstadoEvaluacion(false));
        Assert.Equal("ENTREGA_EN_PLAZO", HitosSeguimientoAcademico.MotivoEntrega(false));
        Assert.Equal("CONSECUENCIA_SUSPENSION", HitosSeguimientoAcademico.MotivoConsecuencia(" suspension "));
    }

    private RegistrarHitoAcademicoCommandHandler Handler()
        => new(_contexto, new RegistrarHechoHistorialCommandHandler(_repositorio, _unidadDeTrabajo, new RelojFijo(_ahora)));

    private static RegistrarHitoAcademicoCommand Comando()
        => new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            _ahora.AddMinutes(-5),
            Guid.NewGuid(),
            HitosSeguimientoAcademico.TipoEntidadReporte,
            Guid.NewGuid(),
            null,
            HitosSeguimientoAcademico.EstadoEntregado,
            HitosSeguimientoAcademico.MotivoEntregaTardia);

    private sealed class RelojFijo(DateTimeOffset ahora) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => ahora;
    }
}
