using Ascenso.Auditoria.Application.Auditoria.Comandos.RegistrarDecisionAuditada;
using Ascenso.Auditoria.Domain.Auditoria.Agregados;
using Ascenso.Auditoria.Domain.Auditoria.Enums;
using Ascenso.Auditoria.Domain.Excepciones;
using Ascenso.Auditoria.Domain.Interfaces;
using Ascenso.Auditoria.Infrastructure.Adapters.Mensajeria;
using Ascenso.Contratos.Auditoria;
using MassTransit;
using MassTransit.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Auditoria.IntegrationTests.Mensajeria;

/// <summary>
/// Verifica con el arnés de pruebas de MassTransit que cada <see cref="DecisionAuditable"/>
/// recibida se registra en la bitácora, una sola vez por evento (HU-35A).
/// </summary>
public sealed class DecisionAuditableConsumidorTests : IAsyncLifetime
{
    private readonly BitacoraEnMemoria _bitacora = new();
    private ServiceProvider _proveedor = null!;
    private ITestHarness _arnes = null!;

    public async Task InitializeAsync()
    {
        var servicios = new ServiceCollection();
        servicios.AddSingleton<IRegistroAuditoriaRepository>(_bitacora);
        servicios.AddSingleton<IUnitOfWork>(_bitacora);
        servicios.AddSingleton(TimeProvider.System);
        servicios.AddScoped<RegistrarDecisionAuditadaCommandHandler>();
        servicios.AddMassTransitTestHarness(bus =>
        {
            bus.AddConsumer<DecisionAuditableConsumidor>();
            bus.AddConsumer<EventoSeguridadOtpConsumidor>();
        });

        _proveedor = servicios.BuildServiceProvider(true);
        _arnes = _proveedor.GetRequiredService<ITestHarness>();
        await _arnes.Start();
    }

    public async Task DisposeAsync()
    {
        await _arnes.Stop();
        await _proveedor.DisposeAsync();
    }

    [Fact]
    public async Task Debe_RegistrarLaDecision_Cuando_LlegaUnMensajeValido()
    {
        var evento = CrearEvento("SUSPENSION");

        await _arnes.Bus.Publish(evento);

        Assert.True(await _arnes.Consumed.Any<EventoIntegracion<DecisionAuditable>>(
            mensaje => mensaje.Context.Message.EventId == evento.EventId));
        var registro = Assert.Single(_bitacora.Registros);
        Assert.Equal(evento.EventId, registro.EventoOrigenId);
        Assert.Equal("ms-bec", registro.MicroservicioOrigen);
        Assert.Equal(TipoAccionAuditoria.Suspension, registro.TipoAccion);
        Assert.Equal(evento.Payload.MotivoJustificado, registro.MotivoJustificado);
    }

    [Fact]
    public async Task Debe_RegistrarUnaSolaVez_Cuando_ElMensajeSeRecibeDosVeces()
    {
        var evento = CrearEvento("REVOCACION");

        // Simula que RabbitMQ entrega el mismo evento dos veces (dos mensajes, mismo eventId).
        var primeraEntrega = Guid.NewGuid();
        var segundaEntrega = Guid.NewGuid();
        await _arnes.Bus.Publish(evento, contexto => contexto.MessageId = primeraEntrega);
        await _arnes.Bus.Publish(evento, contexto => contexto.MessageId = segundaEntrega);

        var consumidor = _arnes.GetConsumerHarness<DecisionAuditableConsumidor>();
        Assert.True(await consumidor.Consumed.Any<EventoIntegracion<DecisionAuditable>>(
            mensaje => mensaje.Context.MessageId == primeraEntrega));
        Assert.True(await consumidor.Consumed.Any<EventoIntegracion<DecisionAuditable>>(
            mensaje => mensaje.Context.MessageId == segundaEntrega));
        Assert.Single(_bitacora.Registros);
    }

    [Fact]
    public async Task Debe_RechazarElMensaje_Cuando_NoTraeJustificacion()
    {
        var evento = CrearEvento("RECHAZO") with
        {
            Payload = CrearEvento("RECHAZO").Payload with { MotivoJustificado = " " }
        };

        await _arnes.Bus.Publish(evento);

        Assert.True(await _arnes.Published.Any<Fault<EventoIntegracion<DecisionAuditable>>>());
        var falla = _arnes.Published.Select<Fault<EventoIntegracion<DecisionAuditable>>>().First();
        Assert.Contains(
            falla.Context.Message.Exceptions,
            excepcion => excepcion.ExceptionType == typeof(DecisionAuditadaInvalidaException).FullName);
        Assert.Empty(_bitacora.Registros);
    }

    [Fact]
    public async Task Debe_RechazarElMensaje_Cuando_ElTipoDeAccionNoExiste()
    {
        await _arnes.Bus.Publish(CrearEvento("BORRAR_TODO"));

        Assert.True(await _arnes.Published.Any<Fault<EventoIntegracion<DecisionAuditable>>>());
        Assert.Empty(_bitacora.Registros);
    }

    [Fact]
    public async Task Debe_RegistrarLasDecisionesAdministrativasDePlataforma()
    {
        var evento = CrearEvento("ADMINISTRACION");
        evento = evento with
        {
            Producer = "ms-plt",
            Payload = evento.Payload with
            {
                EntidadAfectada = "Rol",
                IdEntidadAfectada = evento.AggregateId,
                EstadoAnterior = null,
                EstadoNuevo = "ROL_PERMISOS_ACTUALIZADO",
                MotivoJustificado = "Actualización de los permisos del rol.",
                BecaId = null
            }
        };

        await _arnes.Bus.Publish(evento);
        Assert.True(await _arnes.Consumed.Any<EventoIntegracion<DecisionAuditable>>());
        var registro = Assert.Single(_bitacora.Registros);
        Assert.Equal("ms-plt", registro.MicroservicioOrigen);
        Assert.Equal(TipoAccionAuditoria.Administracion, registro.TipoAccion);
        Assert.Equal("ROL_PERMISOS_ACTUALIZADO", registro.EstadoNuevo);
    }

    [Theory]
    [InlineData("SEGURIDAD_OTP", "ms-plt")]
    [InlineData("ADMINISTRACION", "ms-bec")]
    public async Task Debe_RechazarCanalOProductorIncorrectos(string accion, string productor)
    {
        await _arnes.Bus.Publish(CrearEvento(accion) with { Producer = productor });
        Assert.True(await _arnes.Published.Any<Fault<EventoIntegracion<DecisionAuditable>>>());
        Assert.Empty(_bitacora.Registros);
    }

    [Theory]
    [InlineData("OTP_BLOQUEADO_INTENTOS_FALLIDOS")]
    [InlineData("OTP_INTENTO_BAJO_BLOQUEO_VIGENTE")]
    public async Task Debe_RegistrarElBloqueoOtpUnaVezPorEvento(string motivo)
    {
        var id = Guid.NewGuid();
        var evento = new EventoSeguridadOtpMensaje(Guid.NewGuid(), DateTimeOffset.UtcNow, Guid.NewGuid(),
            "ms-plt", id, 4, new SeguridadOtpPayload(id, Guid.NewGuid(), motivo));
        for (var i = 0; i < 2; i++)
        {
            var entrega = Guid.NewGuid();
            await _arnes.Bus.Publish(evento, ctx => ctx.MessageId = entrega);
            Assert.True(await _arnes.Consumed.Any<EventoSeguridadOtpMensaje>(m => m.Context.MessageId == entrega));
        }

        var registro = Assert.Single(_bitacora.Registros);
        Assert.Equal(TipoAccionAuditoria.SeguridadOtp, registro.TipoAccion);
        Assert.Equal(evento.EventId, registro.EventoOrigenId);
        Assert.Equal(evento.Payload.UsuarioId, registro.UsuarioAutorId);
        Assert.Equal(motivo, registro.MotivoJustificado);
        Assert.False(registro.OperacionCriticaConOtp);
    }

    [Theory]
    [InlineData("ms-prg", "OTP_BLOQUEADO_INTENTOS_FALLIDOS", true)]
    [InlineData("ms-plt", "OTP_BLOQUEADO_INTENTOS_FALLIDOS", false)]
    [InlineData("ms-plt", "OTP_NO_RECONOCIDO", true)]
    public async Task Debe_RechazarUnEventoDeSeguridadInconsistente(string productor, string motivo, bool coincide)
    {
        var id = Guid.NewGuid();
        var evento = new EventoSeguridadOtpMensaje(Guid.NewGuid(), DateTimeOffset.UtcNow, Guid.NewGuid(),
            productor, id, 4, new SeguridadOtpPayload(coincide ? id : Guid.NewGuid(), Guid.NewGuid(), motivo));
        await _arnes.Bus.Publish(evento);
        Assert.True(await _arnes.Published.Any<Fault<EventoSeguridadOtpMensaje>>());
        Assert.Empty(_bitacora.Registros);
    }

    private static EventoIntegracion<DecisionAuditable> CrearEvento(string tipoAccion)
        => new()
        {
            EventId = Guid.NewGuid(),
            OccurredAt = DateTimeOffset.UtcNow,
            CorrelationId = Guid.NewGuid(),
            Producer = "ms-bec",
            AggregateId = Guid.NewGuid(),
            AggregateVersion = 1,
            Payload = new DecisionAuditable
            {
                TipoAccion = tipoAccion,
                FechaHoraDecision = DateTimeOffset.UtcNow,
                UsuarioAutorId = Guid.NewGuid(),
                RolAutor = "COORDINADOR_PROGRAMA",
                NombreAutor = "Coordinador de Prueba",
                EntidadAfectada = "Beca",
                IdEntidadAfectada = Guid.NewGuid(),
                EstadoAnterior = "ACTIVA",
                EstadoNuevo = "SUSPENDIDA",
                MotivoJustificado = "Licencia médica aprobada por la universidad.",
                BecaId = Guid.NewGuid()
            }
        };

    /// <summary>
    /// Bitácora en memoria que imita al repositorio y a la unidad de trabajo.
    /// </summary>
    private sealed class BitacoraEnMemoria : IRegistroAuditoriaRepository, IUnitOfWork
    {
        private readonly List<RegistroAuditoria> _registros = [];

        public IReadOnlyList<RegistroAuditoria> Registros => _registros;

        public Task BloquearCadenaAsync(CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task<RegistroAuditoria?> ObtenerUltimoEslabonAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(_registros.LastOrDefault());

        public Task<bool> ExistePorEventoOrigenAsync(Guid eventoOrigenId, CancellationToken cancellationToken = default)
            => Task.FromResult(_registros.Exists(r => r.EventoOrigenId == eventoOrigenId));

        public Task AgregarAsync(RegistroAuditoria registro, CancellationToken cancellationToken = default)
        {
            _registros.Add(registro);
            return Task.CompletedTask;
        }

        public Task EjecutarEnTransaccionAsync(
            Func<CancellationToken, Task> operacion,
            CancellationToken cancellationToken = default)
        {
            // Las operaciones en memoria terminan de forma síncrona, así que el
            // candado serializa los registros igual que el bloqueo de PostgreSQL.
            lock (_registros)
            {
                return operacion(cancellationToken);
            }
        }
    }
}
