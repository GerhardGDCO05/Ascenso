using Ascenso.Auditoria.Domain.Reportes.Financiero;

namespace Ascenso.Auditoria.Domain.Tests;

public class CorteFinancieroTests
{
    private static readonly CorteFinanciero _corte = new(Guid.NewGuid(), Guid.NewGuid(), 1,
        DateTimeOffset.UnixEpoch, "2026-2", "USD", "SUSPENSION", null, 20,
        100, 10, 15, 30, 20, 5, 20, 1, 2, 1, 1, 10, 2, 1, 2);

    [Fact]
    public void CalculaReservasYCompromisosUnaVez()
    {
        _corte.Validar();
        Assert.Equal(20, _corte.PresupuestoReservado);
        Assert.Equal(70, _corte.Comprometido);
        Assert.Equal(5, _corte.CuposDisponibles);
    }

    [Fact]
    public void RechazaDescuadreYCierreDeOfertaComoRevocacion()
    {
        Assert.Throws<ArgumentException>(() => (_corte with { PresupuestoDisponible = 21 }).Validar());
        Assert.Throws<ArgumentException>(() => (_corte with { CupoTotal = 3 }).Validar());
        Assert.Throws<ArgumentException>(() => (_corte with { TipoOperacion = "LIBERACION_RESERVA", TipoCierre = "REVOCACION_DEFINITIVA" }).Validar());
    }
}
