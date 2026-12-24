using System.Reflection;
using System.Text.Json;
using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Domain.SeguridadOtp.Enums;
using Ascenso.Plataforma.Domain.SeguridadOtp.Eventos;
using Ascenso.Plataforma.Infrastructure.Adapters.Mensajeria;
using Ascenso.Plataforma.Infrastructure.Adapters.Mensajeria.Contratos;
using Ascenso.Plataforma.IntegrationTests.RF_SeguridadOtp.ObjectMothers;
using FluentAssertions;
using MassTransit;
using MassTransit.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Plataforma.IntegrationTests.RF_SeguridadOtp;

// RN-PLT-03: Publicación de EventoSeguridadOTP en exchange/URN dedicado sin código OTP ni hash.
public sealed class EventoSeguridadOtpMassTransitTests
{
    // RN-PLT-03: PublicadorEventosPlataformaMassTransit emite EventoSeguridadOtpMensaje con URN canónico y cero secretos.
    [Fact]
    public async Task PublicarEventoSeguridadOtpAsync_ConHarnessEnMemoria_PublicaSobreCanonicoSinSecretos()
    {
        // Arrange
        await using var proveedor = new ServiceCollection()
            .AddMassTransitTestHarness()
            .AddScoped<IPublicadorEventosPlataforma, PublicadorEventosPlataformaMassTransit>()
            .BuildServiceProvider(true);

        var harness = proveedor.GetRequiredService<ITestHarness>();
        await harness.Start();

        try
        {
            using var alcance = proveedor.CreateScope();
            var publicador = alcance.ServiceProvider.GetRequiredService<IPublicadorEventosPlataforma>();

            var otpId = Guid.Parse("01950000-0000-7000-8000-00000000A101");
            var usuarioId = Guid.Parse("01950000-0000-7000-8000-00000000A102");
            var recursoId = Guid.Parse("01950000-0000-7000-8000-00000000A103");
            var correlationId = Guid.Parse("01950000-0000-7000-8000-00000000A104");
            var bloqueadoHasta = OtpIntegracionMother.FechaBaseUtc.AddMinutes(15);

            var evento = new EventoSeguridadOtpRegistrado(
                otpId,
                usuarioId,
                TipoOperacionOtp.RevocarBeca,
                "BECA",
                recursoId,
                EventoSeguridadOtpRegistrado.MotivoBloqueadoIntentosFallidos,
                intentosFallidos: 3,
                bloqueadoHasta,
                "192.168.1.20",
                versionAgregado: 4,
                correlationId,
                OtpIntegracionMother.FechaBaseUtc);

            // Act
            await publicador.PublicarEventoSeguridadOtpAsync(evento, CancellationToken.None);

            // Assert
            (await harness.Published.Any<EventoSeguridadOtpMensaje>()).Should().BeTrue();
            var mensaje = harness.Published.Select<EventoSeguridadOtpMensaje>().Single().Context.Message;

            var atributoUrn = typeof(EventoSeguridadOtpMensaje).GetCustomAttribute<MessageUrnAttribute>();
            atributoUrn.Should().NotBeNull();
            atributoUrn!.Urn.Should().Be("urn:message:Ascenso.Plataforma:EventoSeguridadOTP");

            mensaje.EventId.Should().Be(evento.EventId);
            mensaje.CorrelationId.Should().Be(correlationId);
            mensaje.Producer.Should().Be("ms-plt");
            mensaje.AggregateId.Should().Be(otpId);
            mensaje.AggregateVersion.Should().Be(4);
            mensaje.Payload.AutorizacionOtpId.Should().Be(otpId);
            mensaje.Payload.UsuarioId.Should().Be(usuarioId);
            mensaje.Payload.Operacion.Should().Be("REVOCAR_BECA");
            mensaje.Payload.MotivoEvento.Should().Be("OTP_BLOQUEADO_INTENTOS_FALLIDOS");
            mensaje.Payload.IntentosFallidos.Should().Be(3);
            mensaje.Payload.BloqueadoHastaUtc.Should().Be(bloqueadoHasta);

            var json = JsonSerializer.Serialize(mensaje);
            json.Should().NotContain("codigoHash");
            json.Should().NotContain("codigo\"");
        }
        finally
        {
            await harness.Stop();
        }
    }
}
