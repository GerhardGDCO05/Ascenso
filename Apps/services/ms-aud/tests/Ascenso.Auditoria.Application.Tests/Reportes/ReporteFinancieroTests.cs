using Ascenso.Auditoria.Application.Reportes.Financiero;
using NSubstitute;

namespace Ascenso.Auditoria.Application.Tests.Reportes;

public class ReporteFinancieroTests
{
    [Fact]
    public async Task SinProyeccionNoGeneraArchivoNiRegistraExportacion()
    {
        var registro = Substitute.For<IRegistroFinanciero>();
        var generador = Substitute.For<IGeneradorFinanciero>();
        var handler = new ReporteFinancieroHandler(registro, generador, TimeProvider.System);
        Assert.Null(await handler.ExportarAsync(Guid.NewGuid(), Guid.NewGuid(), CancellationToken.None));
        generador.DidNotReceiveWithAnyArgs().Generar(default!);
        await registro.DidNotReceiveWithAnyArgs().GuardarExportacionAsync(default!, default);
    }
}
