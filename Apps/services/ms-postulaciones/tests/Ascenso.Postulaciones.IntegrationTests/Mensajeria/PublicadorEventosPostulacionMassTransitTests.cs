using System.Text.Json;
using Ascenso.Postulaciones.Application.IntegracionEventos;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Postulaciones.Eventos;
using Ascenso.Postulaciones.Infrastructure.Adapters.Mensajeria;
using FluentAssertions;
using MassTransit;
using MassTransit.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Postulaciones.IntegrationTests.Mensajeria;

public sealed class PublicadorEventosPostulacionMassTransitTests
{
    private static readonly DateTimeOffset _ahoraUtc = new(2026, 12, 15, 16, 30, 0, TimeSpan.Zero);

    [Fact]
    public async Task PublicarPostulacionDictaminadaNoElegibleAsync_PublicaSobreSinPiiConEventIdYUrlAccion()
    {
        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AddMassTransitTestHarness();
        servicios.AddScoped<IPublicadorEventosPostulacion, PublicadorEventosPostulacionMassTransit>();

        await using var proveedor = servicios.BuildServiceProvider(true);
        var harness = proveedor.GetRequiredService<ITestHarness>();
        await harness.Start();

        try
        {
            var postulacionId = Guid.Parse("01900000-0000-7000-8000-000000000801");
            var postulanteId = Guid.Parse("01900000-0000-7000-8000-000000000802");
            var convocatoriaId = Guid.Parse("01900000-0000-7000-8000-000000000803");

            var evento = new PostulacionDictaminadaNoElegibleEvento(
                postulacionId,
                "POST-2026-1234ABCD",
                postulanteId,
                convocatoriaId,
                CausaNoElegibilidad.ReglaElegibilidad,
                [CodigoReglaElegibilidad.TopeIngresoFamiliar],
                "Tu postulación fue dictaminada como No elegible por incumplimiento de requisitos básicos de la convocatoria.",
                $"/postulaciones/{postulacionId}/verificacion-elegibilidad",
                permiteConsultaMensajeria: true,
                versionAgregado: 2,
                _ahoraUtc);

            using var scope = proveedor.CreateScope();
            var publicador = scope.ServiceProvider.GetRequiredService<IPublicadorEventosPostulacion>();

            await publicador.PublicarPostulacionDictaminadaNoElegibleAsync(evento);

            var publicados = harness.Published
                .Select<EventoIntegracion<PostulacionDictaminadaNoElegiblePayload>>()
                .ToArray();

            publicados.Should().ContainSingle();
            var mensaje = publicados[0].Context.Message;

            mensaje.EventId.Should().Be(evento.EventId);
            mensaje.Producer.Should().Be("ms-postulaciones");
            mensaje.AggregateId.Should().Be(postulacionId);
            mensaje.AggregateVersion.Should().Be(2);
            mensaje.AccionEsperada.Should().Be("NOTIFICAR_POSTULACION_NO_ELEGIBLE");
            mensaje.Payload.PostulacionId.Should().Be(postulacionId);
            mensaje.Payload.CodigoPostulacion.Should().Be("POST-2026-1234ABCD");
            mensaje.Payload.CausaNoElegibilidad.Should().Be("REGLA_ELEGIBILIDAD");
            mensaje.Payload.CodigosReglasIncumplidas.Should().Equal("TOPE_INGRESO_FAMILIAR");
            mensaje.Payload.UrlAccion.Should().Be($"/postulaciones/{postulacionId}/verificacion-elegibilidad");
            mensaje.Payload.PermiteConsultaMensajeria.Should().BeTrue();
            mensaje.Payload.UrlCanalConsultas.Should().Be($"/postulaciones/{postulacionId}/consultas");

            var json = JsonSerializer.Serialize(mensaje);
            json.Should().Contain("\"eventId\"");
            json.Should().Contain("\"urlAccion\"");
            json.Should().NotContain("ingresoFamiliar");
            json.Should().NotContain("miembrosFamiliares");
        }
        finally
        {
            await harness.Stop();
        }
    }

    [Fact]
    public async Task PublicarElegibilidadAnuladaPorExcepcionAsync_PublicaSobreConEventIdJustificacionYEstadoResultante()
    {
        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AddMassTransitTestHarness();
        servicios.AddScoped<IPublicadorEventosPostulacion, PublicadorEventosPostulacionMassTransit>();

        await using var proveedor = servicios.BuildServiceProvider(true);
        var harness = proveedor.GetRequiredService<ITestHarness>();
        await harness.Start();

        try
        {
            var postulacionId = Guid.Parse("01900000-0000-7000-8000-000000000811");
            var postulanteId = Guid.Parse("01900000-0000-7000-8000-000000000812");
            var convocatoriaId = Guid.Parse("01900000-0000-7000-8000-000000000813");
            var verificacionId = Guid.Parse("01900000-0000-7000-8000-000000000814");
            var coordinadorId = Guid.Parse("01900000-0000-7000-8000-000000000815");

            var evento = new ElegibilidadAnuladaPorExcepcionEvento(
                postulacionId,
                "POST-2026-ABCD5678",
                postulanteId,
                convocatoriaId,
                verificacionId,
                coordinadorId,
                "Caso límite validado por coordinación académica.",
                EstadoPostulacion.EnVerificacion,
                $"/postulaciones/{postulacionId}/verificacion-elegibilidad",
                versionAgregado: 3,
                _ahoraUtc);

            using var scope = proveedor.CreateScope();
            var publicador = scope.ServiceProvider.GetRequiredService<IPublicadorEventosPostulacion>();

            await publicador.PublicarElegibilidadAnuladaPorExcepcionAsync(evento);

            var publicados = harness.Published
                .Select<EventoIntegracion<ElegibilidadAnuladaPorExcepcionPayload>>()
                .ToArray();

            publicados.Should().ContainSingle();
            var mensaje = publicados[0].Context.Message;

            mensaje.EventId.Should().Be(evento.EventId);
            mensaje.Producer.Should().Be("ms-postulaciones");
            mensaje.AggregateId.Should().Be(postulacionId);
            mensaje.AggregateVersion.Should().Be(3);
            mensaje.AccionEsperada.Should().Be("NOTIFICAR_ELEGIBILIDAD_ANULADA_POR_EXCEPCION");
            mensaje.Payload.PostulacionId.Should().Be(postulacionId);
            mensaje.Payload.EstadoResultante.Should().Be("EN_VERIFICACION");
            mensaje.Payload.CoordinadorAnuladorId.Should().Be(coordinadorId);
            mensaje.Payload.JustificacionAnulacion.Should().Be("Caso límite validado por coordinación académica.");
            mensaje.Payload.UrlAccion.Should().Be($"/postulaciones/{postulacionId}/verificacion-elegibilidad");
        }
        finally
        {
            await harness.Stop();
        }
    }

    [Fact]
    public async Task PublicarPostulacionRetiradaVoluntariamenteAsync_PublicaSobreConEventIdCierrePlazosYSinPii()
    {
        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AddMassTransitTestHarness();
        servicios.AddScoped<IPublicadorEventosPostulacion, PublicadorEventosPostulacionMassTransit>();

        await using var proveedor = servicios.BuildServiceProvider(true);
        var harness = proveedor.GetRequiredService<ITestHarness>();
        await harness.Start();

        try
        {
            var postulacionId = Guid.Parse("01900000-0000-7000-8000-000000000821");
            var postulanteId = Guid.Parse("01900000-0000-7000-8000-000000000822");
            var convocatoriaId = Guid.Parse("01900000-0000-7000-8000-000000000823");

            var evento = new PostulacionRetiradaVoluntariamenteEvento(
                postulacionId,
                "POST-2026-RET82100",
                postulanteId,
                convocatoriaId,
                EstadoPostulacion.EnVerificacion,
                versionAgregado: 2,
                _ahoraUtc);

            using var scope = proveedor.CreateScope();
            var publicador = scope.ServiceProvider.GetRequiredService<IPublicadorEventosPostulacion>();

            await publicador.PublicarPostulacionRetiradaVoluntariamenteAsync(evento);

            var publicados = harness.Published
                .Select<EventoIntegracion<PostulacionRetiradaVoluntariamentePayload>>()
                .ToArray();

            publicados.Should().ContainSingle();
            var mensaje = publicados[0].Context.Message;

            mensaje.EventId.Should().Be(evento.EventId);
            mensaje.Producer.Should().Be("ms-postulaciones");
            mensaje.AggregateId.Should().Be(postulacionId);
            mensaje.AggregateVersion.Should().Be(2);
            mensaje.AccionEsperada.Should().Be("NOTIFICAR_RETIRO_POSTULACION_Y_CERRAR_PLAZOS");
            mensaje.Payload.PostulacionId.Should().Be(postulacionId);
            mensaje.Payload.CodigoPostulacion.Should().Be("POST-2026-RET82100");
            mensaje.Payload.EstadoAnterior.Should().Be("EN_VERIFICACION");
            mensaje.Payload.EstadoActual.Should().Be("RETIRADA");
            mensaje.Payload.CerrarPlazosVigilados.Should().BeTrue();

            var json = JsonSerializer.Serialize(mensaje);
            json.Should().Contain("\"eventId\"");
            json.Should().Contain("\"cerrarPlazosVigilados\":true");
            json.Should().NotContain("ingresoFamiliar");
            json.Should().NotContain("miembrosFamiliares");
        }
        finally
        {
            await harness.Stop();
        }
    }
}
