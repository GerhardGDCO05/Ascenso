using Ascenso.Plataforma.Application;
using Ascenso.Plataforma.Application.Identidad.Comandos.ProcesarBecaActivada;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Infrastructure;
using Ascenso.Plataforma.Infrastructure.Adapters.Mensajeria.Consumidores;
using Ascenso.Plataforma.Infrastructure.Adapters.Mensajeria.Contratos.Becas;
using Ascenso.Plataforma.IntegrationTests.Compartido;
using Ascenso.Plataforma.IntegrationTests.Persistencia;
using FluentAssertions;
using MassTransit;
using MassTransit.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;

namespace Ascenso.Plataforma.IntegrationTests.RF_EventosAcademicosBecas;

[Collection(ColeccionPostgreSql.Nombre)]
public sealed class BecaActivadaConsumidorMassTransitPostgreSqlTests(PostgreSqlFixture fixture)
{
    private static readonly DateTimeOffset _fechaFija = new(2026, 12, 26, 19, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ContratoBecaActivada_AlResolverMessageUrn_CoincideExactamenteConMsBec()
    {
        var urn = MessageUrn.ForTypeString<BecaActivadaMensaje>();

        urn.Should().Be($"urn:message:{RutasMensajeriaEventosBecasIdentidad.UrnBecaActivada}");
    }

    [Fact]
    public async Task BecaActivada_AsignaRolYPersisteDeduplicacionEIdempotencia()
    {
        var eventId = Guid.CreateVersion7();
        var becaId = Guid.CreateVersion7();
        var postulanteId = Guid.CreateVersion7();
        var keycloak = Substitute.For<ISincronizadorUsuariosKeycloak>();
        keycloak.AsignarRolRealmPorPostulanteIdAsync(postulanteId, "BECARIO", Arg.Any<CancellationToken>())
            .Returns(ResultadoAsignacionRolExterno.Asignado);

        await using var proveedor = CrearProveedorHarness(keycloak);
        var harness = proveedor.GetRequiredService<ITestHarness>();
        await harness.Start();

        try
        {
            var mensaje = CrearMensaje(eventId, becaId, postulanteId);
            await harness.Bus.Publish(mensaje);
            (await harness.Consumed.Any<BecaActivadaMensaje>()).Should().BeTrue();

            await harness.Bus.Publish(mensaje with { OccurredAt = _fechaFija.AddMinutes(1) });
            await Task.Delay(300);

            await keycloak.Received(1).AsignarRolRealmPorPostulanteIdAsync(
                postulanteId,
                "BECARIO",
                Arg.Any<CancellationToken>());

            await using var verificacion = fixture.CrearContexto();
            var registro = await verificacion.EventosIntegracionProcesados
                .AsNoTracking()
                .SingleOrDefaultAsync(e => e.Id == eventId);
            registro.Should().NotBeNull();
            registro!.TipoEvento.Should().Be(ProcesarBecaActivadaCommandHandler.NombreTipoEvento);
            registro.BecaId.Should().Be(becaId);
        }
        finally
        {
            await harness.Stop();
        }
    }

    [Fact]
    public async Task BecaActivada_SinPostulanteId_RegistraDeduplicacionSinLlamarKeycloak()
    {
        var eventId = Guid.CreateVersion7();
        var becaId = Guid.CreateVersion7();
        var keycloak = Substitute.For<ISincronizadorUsuariosKeycloak>();

        await using var proveedor = CrearProveedorHarness(keycloak);
        var harness = proveedor.GetRequiredService<ITestHarness>();
        await harness.Start();

        try
        {
            await harness.Bus.Publish(CrearMensaje(eventId, becaId, postulanteId: null));
            (await harness.Consumed.Any<BecaActivadaMensaje>()).Should().BeTrue();

            await keycloak.DidNotReceive().AsignarRolRealmPorPostulanteIdAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>());

            await using var verificacion = fixture.CrearContexto();
            (await verificacion.EventosIntegracionProcesados.AnyAsync(e => e.Id == eventId))
                .Should().BeTrue();
        }
        finally
        {
            await harness.Stop();
        }
    }

    [Fact]
    public async Task BecaActivada_FalloTransitorioKeycloak_NoPersisteDeduplicacionYPermiteReintento()
    {
        var eventId = Guid.CreateVersion7();
        var becaId = Guid.CreateVersion7();
        var postulanteId = Guid.CreateVersion7();
        var keycloak = Substitute.For<ISincronizadorUsuariosKeycloak>();
        keycloak.AsignarRolRealmPorPostulanteIdAsync(postulanteId, "BECARIO", Arg.Any<CancellationToken>())
            .Returns(Task.FromException<ResultadoAsignacionRolExterno>(
                new DependenciaNoDisponibleException("Keycloak 503")));

        await using var proveedor = CrearProveedorHarness(keycloak);
        var harness = proveedor.GetRequiredService<ITestHarness>();
        await harness.Start();

        try
        {
            var mensaje = CrearMensaje(eventId, becaId, postulanteId);
            await harness.Bus.Publish(mensaje);
            (await harness.Consumed.Any<BecaActivadaMensaje>(x => x.Exception is DependenciaNoDisponibleException))
                .Should().BeTrue();

            await using (var verificacion = fixture.CrearContexto())
            {
                (await verificacion.EventosIntegracionProcesados.AnyAsync(e => e.Id == eventId))
                    .Should().BeFalse();
            }

            keycloak.AsignarRolRealmPorPostulanteIdAsync(postulanteId, "BECARIO", Arg.Any<CancellationToken>())
                .Returns(ResultadoAsignacionRolExterno.Asignado);

            await harness.Bus.Publish(mensaje);
            (await harness.Consumed.Any<BecaActivadaMensaje>(x => x.Exception == null))
                .Should().BeTrue();

            await using var verificacionFinal = fixture.CrearContexto();
            (await verificacionFinal.EventosIntegracionProcesados.AnyAsync(e => e.Id == eventId))
                .Should().BeTrue();
        }
        finally
        {
            await harness.Stop();
        }
    }

    private ServiceProvider CrearProveedorHarness(ISincronizadorUsuariosKeycloak keycloak)
    {
        var servicios = new ServiceCollection()
            .AddLogging()
            .AgregarAplicacionPlataforma()
            .AgregarInfraestructuraPlataforma(fixture.CadenaConexion)
            .Replace(ServiceDescriptor.Singleton<TimeProvider>(new FakeTimeProvider(_fechaFija)))
            .Replace(ServiceDescriptor.Scoped(_ => keycloak));

        servicios.Configure<TestHarnessOptions>(o => o.TestInactivityTimeout = TimeSpan.FromSeconds(5));
        servicios.AddMassTransitTestHarness(cfg =>
        {
            cfg.AddConsumer<BecaActivadaConsumidor>();
        });

        return servicios.BuildServiceProvider(true);
    }

    private static BecaActivadaMensaje CrearMensaje(Guid eventId, Guid becaId, Guid? postulanteId)
        => new()
        {
            EventId = eventId,
            OccurredAt = _fechaFija,
            CorrelationId = Guid.CreateVersion7(),
            Producer = "ms-bec",
            AggregateId = becaId,
            AggregateVersion = 2,
            Payload = new BecaActivadaPayload(
                becaId,
                Guid.CreateVersion7(),
                Guid.CreateVersion7(),
                Guid.CreateVersion7(),
                Guid.CreateVersion7(),
                "ACTIVA",
                postulanteId)
        };
}
