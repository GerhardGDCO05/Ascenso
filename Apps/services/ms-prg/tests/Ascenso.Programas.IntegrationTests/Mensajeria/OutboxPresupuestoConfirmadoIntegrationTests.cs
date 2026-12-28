using System.Globalization;
using System.Text.Json;
using Ascenso.Programas.Application;
using Ascenso.Programas.Application.Convocatorias.Abstracciones;
using Ascenso.Programas.Application.Donantes.Abstracciones;
using Ascenso.Programas.Application.Programas.Comandos.ActivarReservaInterna;
using Ascenso.Programas.Application.Programas.EventosIntegracion;
using Ascenso.Programas.Domain.Enums;
using Ascenso.Programas.Domain.Excepciones;
using Ascenso.Programas.Domain.Programas.Agregados;
using Ascenso.Programas.Domain.Programas.ObjetosValor;
using Ascenso.Programas.Infrastructure;
using Ascenso.Programas.Infrastructure.Persistence;
using FluentAssertions;
using MassTransit.EntityFrameworkCoreIntegration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Testcontainers.PostgreSql;

namespace Ascenso.Programas.IntegrationTests.Mensajeria;

public sealed class OutboxPresupuestoConfirmadoIntegrationTests : IAsyncLifetime
{
    private static readonly Guid _usuarioId = Guid.Parse("01966000-0000-7000-8000-000000000961");
    private static readonly Guid _donanteId = Guid.Parse("01966000-0000-7000-8000-000000000962");
    private static readonly Guid _periodoId = Guid.Parse("01966000-0000-7000-8000-000000000963");
    private static readonly DateTimeOffset _fechaBase = new(2026, 9, 10, 12, 0, 0, TimeSpan.Zero);

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:16-alpine").Build();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        await using var provider = ConstruirServiceProvider(_fechaBase);
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ProgramasDbContext>();
        await db.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
        => await _postgres.DisposeAsync();

    [Fact]
    public async Task Debe_PersistirUnSoloMensajeEnOutboxConContratoV1Completo_YSinDuplicarEnReplayOClaveNueva()
    {
        var programa = CrearProgramaActivo("BECA-OUTBOX-01", 10000.00m, 4);
        var referenciaId = Guid.Parse("01966000-0000-7000-8000-000000000971");
        var correlacion = Guid.Parse("01966000-0000-7000-8000-000000000972");
        var (reserva, _, _) = programa.ReservarPresupuesto(
            referenciaId,
            _periodoId.ToString("D"),
            2000.00m,
            "Reserva para activación Outbox",
            _usuarioId,
            _fechaBase);
        programa.ConfirmarReservaInterna(reserva.Id, _usuarioId, _fechaBase.AddMinutes(1));

        await using var provider = ConstruirServiceProvider(_fechaBase.AddMinutes(2));

        await using (var scopeSeed = provider.CreateAsyncScope())
        {
            var dbSeed = scopeSeed.ServiceProvider.GetRequiredService<ProgramasDbContext>();
            await dbSeed.ProgramasBeca.AddAsync(programa);
            await dbSeed.GuardarCambiosAsync();
        }

        // 1. Activación exitosa -> persiste exactamente 1 fila en programas.outbox_message con el contrato v1 completo
        await using (var scopeActivar = provider.CreateAsyncScope())
        {
            var handler = scopeActivar.ServiceProvider.GetRequiredService<ActivarReservaInternaCommandHandler>();
            var resultado = await handler.HandleAsync(new ActivarReservaInternaCommand(
                programa.Id,
                reserva.Id,
                "activar-outbox-1",
                _usuarioId,
                correlacion));

            resultado.EsReintento.Should().BeFalse();
            resultado.Datos.Estado.Should().Be("ACTIVADA");
        }

        await using (var scopeVerif1 = provider.CreateAsyncScope())
        {
            var dbVerif = scopeVerif1.ServiceProvider.GetRequiredService<ProgramasDbContext>();
            var mensajes = await dbVerif.Set<OutboxMessage>()
                .AsNoTracking()
                .Where(m => m.MessageType != null && m.MessageType.Contains("PresupuestoProgramaConfirmado"))
                .ToListAsync();
            mensajes.Should().ContainSingle();

            using var json = JsonDocument.Parse(mensajes[0].Body);
            var message = json.RootElement.GetProperty("message");
            message.GetProperty("eventId").GetGuid().Should().NotBeEmpty();
            message.GetProperty("programaBecaId").GetGuid().Should().Be(programa.Id);
            message.GetProperty("reservaId").GetGuid().Should().Be(reserva.Id);
            message.GetProperty("referenciaExternaId").GetGuid().Should().Be(referenciaId);
            message.GetProperty("periodoAcademicoId").GetString().Should().Be(_periodoId.ToString("D"));
            LeerDecimal(message.GetProperty("montoConfirmado")).Should().Be(2000.00m);
            LeerDecimal(message.GetProperty("presupuestoEjecutadoResultante")).Should().Be(0.00m);
            LeerDecimal(message.GetProperty("comprometidoBecasActivasResultante")).Should().Be(2000.00m);
            LeerDecimal(message.GetProperty("presupuestoDisponibleResultante")).Should().Be(8000.00m);
            message.GetProperty("estadoReserva").GetString().Should().Be("ACTIVADA");
            message.GetProperty("cuposOcupadosResultantes").GetInt32().Should().Be(1);
            message.GetProperty("version").GetInt32().Should().Be(1);
            message.GetProperty("correlationId").GetGuid().Should().Be(correlacion);
        }

        // 2. Replay idempotente con la misma clave -> 200 sin duplicar mensaje en Outbox
        await using (var scopeReplay = provider.CreateAsyncScope())
        {
            var handler = scopeReplay.ServiceProvider.GetRequiredService<ActivarReservaInternaCommandHandler>();
            var replay = await handler.HandleAsync(new ActivarReservaInternaCommand(
                programa.Id,
                reserva.Id,
                "activar-outbox-1",
                _usuarioId,
                correlacion));

            replay.EsReintento.Should().BeTrue();
            replay.Datos.Estado.Should().Be("ACTIVADA");
        }

        // 3. Intento con clave nueva sobre reserva ya ACTIVADA -> 409 sin duplicar mensaje en Outbox
        await using (var scopeDuplicada = provider.CreateAsyncScope())
        {
            var handler = scopeDuplicada.ServiceProvider.GetRequiredService<ActivarReservaInternaCommandHandler>();
            var fallo = async () => await handler.HandleAsync(new ActivarReservaInternaCommand(
                programa.Id,
                reserva.Id,
                "activar-outbox-clave-nueva",
                _usuarioId,
                correlacion));

            var ex = (await fallo.Should().ThrowAsync<TransicionEstadoReservaInvalidaException>()).Which;
            ex.EstadoHttp.Should().Be(409);
            ex.Codigo.Should().Be("TRANSICION_ESTADO_RESERVA_INVALIDA");
        }

        await using (var scopeVerifFinal = provider.CreateAsyncScope())
        {
            var dbVerif = scopeVerifFinal.ServiceProvider.GetRequiredService<ProgramasDbContext>();
            (await dbVerif.Set<OutboxMessage>()
                .CountAsync(m => m.MessageType != null && m.MessageType.Contains("PresupuestoProgramaConfirmado")))
                .Should().Be(1);
            (await dbVerif.Set<OutboxMessage>().CountAsync()).Should().Be(2);
        }
    }

    [Fact]
    public async Task Debe_DejarCeroFilasEnOutbox_Cuando_SeRevierteTransaccionAntesDelCommit()
    {
        await using var provider = ConstruirServiceProvider(_fechaBase);

        await using (var scopeTx = provider.CreateAsyncScope())
        {
            var db = scopeTx.ServiceProvider.GetRequiredService<ProgramasDbContext>();
            var publisher = scopeTx.ServiceProvider.GetRequiredService<IIntegrationEventPublisher>();

            await using var transaccion = await db.Database.BeginTransactionAsync();
            await publisher.PublicarAsync(new PresupuestoProgramaConfirmado(
                Guid.CreateVersion7(),
                Guid.CreateVersion7(),
                Guid.CreateVersion7(),
                Guid.CreateVersion7(),
                _periodoId.ToString("D"),
                1500.00m,
                0.00m,
                1500.00m,
                1,
                Guid.CreateVersion7(),
                _fechaBase,
                8500.00m,
                "ACTIVADA",
                1));

            await db.SaveChangesAsync();
            await transaccion.RollbackAsync();
        }

        await using (var scopeVerif = provider.CreateAsyncScope())
        {
            var dbVerif = scopeVerif.ServiceProvider.GetRequiredService<ProgramasDbContext>();
            (await dbVerif.Set<OutboxMessage>().CountAsync()).Should().Be(0);
        }
    }

    private static decimal LeerDecimal(JsonElement elemento)
        => elemento.ValueKind == JsonValueKind.String
            ? decimal.Parse(elemento.GetString()!, CultureInfo.InvariantCulture)
            : elemento.GetDecimal();

    private ServiceProvider ConstruirServiceProvider(DateTimeOffset ahoraFijo)
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Mensajeria:Transporte"] = "InMemory"
            })
            .Build();

        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AgregarAplicacionProgramas();
        servicios.AgregarInfraestructuraProgramas(_postgres.GetConnectionString(), configuracion);
        servicios.RemoveAll<IRelojConvocatorias>();
        servicios.AddSingleton<IRelojConvocatorias>(new RelojFijo(ahoraFijo));

        return servicios.BuildServiceProvider();
    }

    private static ProgramaBeca CrearProgramaActivo(string codigo, decimal presupuesto, int cupoTotal)
    {
        var programa = ProgramaBeca.Crear(
            codigo,
            $"Programa {codigo}",
            "Programa para pruebas reales del Outbox de PresupuestoProgramaConfirmado.",
            new PoliticaCobertura(ModalidadCobertura.Total, 100.00m, 0.00m, "USD"),
            cupoTotal,
            8,
            "2026-I",
            new DateOnly(2026, 1, 1),
            new DateOnly(2026, 12, 31),
            false,
            true,
            null,
            _usuarioId,
            _fechaBase);

        programa.AsignarFondoDonante(_donanteId, "2026-I", presupuesto, _usuarioId, _fechaBase);
        programa.ConfigurarElegibilidadYPermanencia(
            new CriteriosElegibilidadPrograma(15.00m, 17, 25, 1200.00m, [Guid.NewGuid()], [Guid.NewGuid()]),
            new CondicionesPermanencia(14.00m, 4, 1, 10, FrecuenciaReporteAcademico.Semestral, ConsecuenciaIncumplimiento.Suspension, 0.50m, 2, true),
            todasLasUniversidadesTienenConvenioVigente: true,
            todasLasCarrerasSonElegibles: true,
            _usuarioId,
            _fechaBase);
        programa.Activar(_usuarioId, _fechaBase);

        return programa;
    }

    private sealed class RelojFijo(DateTimeOffset ahora) : IRelojConvocatorias
    {
        public DateTimeOffset Ahora { get; } = ahora;
    }
}
