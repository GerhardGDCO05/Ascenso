using Ascenso.Auditoria.Application.Reportes.Financiero;
using Ascenso.Auditoria.Domain.Reportes.Financiero;
using Ascenso.Auditoria.Infrastructure.Adapters.Mensajeria;
using Ascenso.Contratos.Auditoria;
using MassTransit;
using NSubstitute;

namespace Ascenso.Auditoria.IntegrationTests.Mensajeria;

public class MovimientoFinancieroConsumidorTests
{
    [Theory]
    [InlineData("ms-bec", 1, true)]
    [InlineData("ms-prg", 2, true)]
    [InlineData("ms-prg", 1, false)]
    [InlineData("ms-prg", 1, true)]
    public async Task SoloRegistraElContratoDeProgramas(string productor, int version, bool coincide)
    {
        var registro = Substitute.For<IRegistroFinanciero>();
        var handler = new ReporteFinancieroHandler(registro, Substitute.For<IGeneradorFinanciero>(), TimeProvider.System);
        var consumidor = new MovimientoFinancieroConsumidor(handler);
        var contexto = Substitute.For<ConsumeContext<EventoIntegracion<MovimientoFinancieroPrograma>>>();
        var programa = Guid.NewGuid();
        var evento = new EventoIntegracion<MovimientoFinancieroPrograma>
        {
            EventId = Guid.NewGuid(),
            OccurredAt = DateTimeOffset.UnixEpoch.AddTicks(7),
            Producer = productor,
            Version = version,
            AggregateId = coincide ? programa : Guid.NewGuid(),
            AggregateVersion = 7,
            CorrelationId = Guid.NewGuid(),
            Payload = new MovimientoFinancieroPrograma(programa, "2026-I", null, null, Guid.NewGuid(),
                "ASIGNACION_PRESUPUESTO", null, 100, "USD", 100, 0, 0, 0, 0, 0, 100, 0, 0, 0, 0, 4, 0, 0, 0)
        };
        contexto.Message.Returns(evento);
        if (productor == "ms-prg" && version == 1 && coincide)
        {
            await consumidor.Consume(contexto);
            await registro.Received(1).RegistrarAsync(Arg.Is<CorteFinanciero>(x =>
                x.EventoId == evento.EventId && x.ProgramaBecaId == programa && x.Version == 7
                && x.FechaCorte == DateTimeOffset.UnixEpoch && x.PresupuestoDisponible == 100), Arg.Any<CancellationToken>());
        }
        else
        {
            await Assert.ThrowsAsync<ArgumentException>(() => consumidor.Consume(contexto));
            await registro.DidNotReceiveWithAnyArgs().RegistrarAsync(default!, default);
        }
    }
}
