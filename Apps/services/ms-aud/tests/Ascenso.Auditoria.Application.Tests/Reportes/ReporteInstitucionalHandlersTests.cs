using Ascenso.Auditoria.Application.Reportes.Comandos.RegistrarHechoReporte;
using Ascenso.Auditoria.Application.Reportes.Consultas.ObtenerPanelInstitucional;
using Ascenso.Auditoria.Application.Reportes.Puertos;
using Ascenso.Auditoria.Domain.Excepciones;
using Ascenso.Auditoria.Domain.Interfaces;
using Ascenso.Auditoria.Domain.Reportes.Agregados;
using Ascenso.Auditoria.Domain.Reportes.Enums;
using NSubstitute;

namespace Ascenso.Auditoria.Application.Tests.Reportes;

public sealed class ReporteInstitucionalHandlersTests
{
    private static readonly DateTimeOffset _ahora = new(2026, 12, 21, 9, 0, 0, TimeSpan.Zero);

    private readonly IHechoReporteRepository _repositorio = Substitute.For<IHechoReporteRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    public ReporteInstitucionalHandlersTests()
    {
        _unitOfWork.EjecutarEnTransaccionAsync(Arg.Any<Func<CancellationToken, Task>>(), Arg.Any<CancellationToken>())
            .Returns(llamada => llamada.Arg<Func<CancellationToken, Task>>()(CancellationToken.None));
    }

    [Fact]
    public async Task Debe_AgregarElHecho_Cuando_EsNuevo()
    {
        var handler = new RegistrarHechoReporteCommandHandler(_repositorio, _unitOfWork, new RelojFijo(_ahora));

        Assert.True(await handler.HandleAsync(Comando()));

        await _repositorio.Received(1).AgregarAsync(
            Arg.Is<HechoReporteInstitucional>(h => h.TipoHecho == TipoHechoReporte.DesembolsoConfirmado && h.FechaCreacion == _ahora),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Debe_NoContarDosVeces_Cuando_ElEventoYaFueProyectado()
    {
        var comando = Comando();
        _repositorio.ExistePorEventoOrigenAsync(comando.EventoOrigenId, Arg.Any<CancellationToken>()).Returns(true);
        var handler = new RegistrarHechoReporteCommandHandler(_repositorio, _unitOfWork, new RelojFijo(_ahora));

        Assert.False(await handler.HandleAsync(comando));

        await _repositorio.DidNotReceive().AgregarAsync(Arg.Any<HechoReporteInstitucional>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Debe_RechazarSinAbrirTransaccion_Cuando_ElMontoEsInvalido()
    {
        var handler = new RegistrarHechoReporteCommandHandler(_repositorio, _unitOfWork, new RelojFijo(_ahora));

        await Assert.ThrowsAsync<HechoReporteInvalidoException>(() => handler.HandleAsync(Comando() with { Monto = 0 }));

        await _unitOfWork.DidNotReceive().EjecutarEnTransaccionAsync(Arg.Any<Func<CancellationToken, Task>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Debe_DelegarLosFiltrosYLaFechaDeCorte_Cuando_DireccionConsultaElPanel()
    {
        var lectura = Substitute.For<IReporteInstitucionalLectura>();
        var periodo = Guid.NewGuid();
        var universidad = Guid.NewGuid();
        var handler = new ObtenerPanelInstitucionalQueryHandler(lectura, new RelojFijo(_ahora));

        await handler.HandleAsync(new ObtenerPanelInstitucionalQuery(periodo, universidad));

        await lectura.Received(1).ObtenerPanelAsync(
            new FiltroPanelInstitucional(periodo, universidad, null, null), _ahora, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(1000, 250, 750, 25)]
    [InlineData(0, 0, 0, 0)]
    [InlineData(300, 100, 200, 33.33)]
    public void Debe_CalcularSaldoYPorcentaje_Cuando_SeArmaElBalance(decimal asignado, decimal desembolsado, decimal saldo, decimal porcentaje)
    {
        var balance = new BalancePresupuestarioDto("USD", asignado, desembolsado);

        Assert.Equal(saldo, balance.SaldoPorEjecutar);
        Assert.Equal(porcentaje, balance.PorcentajeEjecutado);
    }

    private static RegistrarHechoReporteCommand Comando()
        => new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "ms-bec",
            TipoHechoReporte.DesembolsoConfirmado,
            _ahora.AddHours(-1),
            Guid.NewGuid(),
            Guid.NewGuid(),
            null,
            null,
            null,
            Guid.NewGuid(),
            500m,
            "USD");

    private sealed class RelojFijo(DateTimeOffset ahora) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => ahora;
    }
}
