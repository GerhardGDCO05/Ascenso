using Ascenso.Becas.Application.Desembolsos.GenerarCalendarioInicial;
using Ascenso.Becas.Application.Despacho;
using Ascenso.Becas.Application.Excepciones;
using Ascenso.Becas.Infrastructure.Adapters.Trabajos;
using Ascenso.Becas.IntegrationTests.Persistencia;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Ascenso.Becas.IntegrationTests.Trabajos;

[Collection(ColeccionPostgreSql.Nombre)]
public sealed class ReconciliarCalendariosInicialesJobTests
{
    private readonly PostgreSqlFixture _fixture;

    public ReconciliarCalendariosInicialesJobTests(PostgreSqlFixture fixture)
        => _fixture = fixture;

    [Fact]
    public async Task RecorrePaginasYContinuaCuandoUnaBecaNoTienePlan()
    {
        await using var db = _fixture.CrearContexto();
        var becas = Enumerable.Range(0, 3)
            .Select(_ => DatosPrueba.CrearBecaActiva(
                DatosPrueba.CrearDatosBeca(), DatosPrueba.CrearContextoOperacion()))
            .ToArray();
        db.Becas.AddRange(becas);
        await db.SaveChangesAsync();

        var despachador = Substitute.For<ICommandDispatcher>();
        despachador.EnviarAsync<GenerarCalendarioInicialCommand, bool>(
                Arg.Any<GenerarCalendarioInicialCommand>(), Arg.Any<CancellationToken>())
            .Returns(llamada =>
            {
                var comando = llamada.ArgAt<GenerarCalendarioInicialCommand>(0);
                return comando.BecaId == becas[0].Id
                    ? Task.FromException<bool>(new ConfiguracionProgramaNoDisponibleException(
                        Guid.CreateVersion7(), "Plan no publicado"))
                    : Task.FromResult(true);
            });

        var job = new ReconciliarCalendariosInicialesJob(
            db, despachador,
            Options.Create(new OpcionesTrabajosHangfire
            {
                LimiteCalendariosPorReconciliacion = 2
            }),
            NullLogger<ReconciliarCalendariosInicialesJob>.Instance);

        await job.Ejecutar();

        await despachador.Received(1).EnviarAsync<GenerarCalendarioInicialCommand, bool>(
            Arg.Is<GenerarCalendarioInicialCommand>(item => item.BecaId == becas[0].Id),
            Arg.Any<CancellationToken>());
        await despachador.Received(1).EnviarAsync<GenerarCalendarioInicialCommand, bool>(
            Arg.Is<GenerarCalendarioInicialCommand>(item => item.BecaId == becas[1].Id),
            Arg.Any<CancellationToken>());
        await despachador.Received(1).EnviarAsync<GenerarCalendarioInicialCommand, bool>(
            Arg.Is<GenerarCalendarioInicialCommand>(item => item.BecaId == becas[2].Id),
            Arg.Any<CancellationToken>());
    }
}
