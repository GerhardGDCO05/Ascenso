using System.Text.Json;
using Ascenso.Postulaciones.Application.IntegracionEventos;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Postulaciones.Eventos;
using Ascenso.Postulaciones.Infrastructure.Adapters.Mensajeria;
using Ascenso.Postulaciones.Infrastructure.Adapters.Mensajeria.Contratos;
using FluentAssertions;
using MassTransit;
using MassTransit.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using AuditoriaContratos = Ascenso.Contratos.Auditoria;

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

    // RF-34 / RF-40 / RN-AUD-02: PublicarPostulacionRecibidaAsync conserva PostulacionRecibidaEvento y publica EventoIntegracion<HechoReportable> hacia MS-AUD sin PII.
    [Fact]
    public async Task PublicarPostulacionRecibidaAsync_PublicaEventoDominioYHechoReportableExactoSinPii()
    {
        // Arrange
        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AddMassTransitTestHarness();
        servicios.AddScoped<IPublicadorEventosPostulacion, PublicadorEventosPostulacionMassTransit>();

        await using var proveedor = servicios.BuildServiceProvider(true);
        var harness = proveedor.GetRequiredService<ITestHarness>();
        await harness.Start();

        try
        {
            var postulacionId = Guid.Parse("01900000-0000-7000-8000-000000000831");
            var postulanteId = Guid.Parse("01900000-0000-7000-8000-000000000832");
            var convocatoriaId = Guid.Parse("01900000-0000-7000-8000-000000000833");
            var programaBecaId = Guid.Parse("01900000-0000-7000-8000-000000000834");
            var periodoAcademicoId = Guid.Parse("01900000-0000-7000-8000-000000000835");

            var evento = new PostulacionRecibidaEvento(
                postulacionId,
                "POST-2026-REC83100",
                postulanteId,
                convocatoriaId,
                programaBecaId,
                periodoAcademicoId,
                _ahoraUtc);

            // Act
            using var scope = proveedor.CreateScope();
            var publicador = scope.ServiceProvider.GetRequiredService<IPublicadorEventosPostulacion>();
            await publicador.PublicarPostulacionRecibidaAsync(evento, CancellationToken.None);

            // Assert — 1. Publicación original de PostulacionRecibidaEvento intacta
            var eventosDominio = harness.Published
                .Select<PostulacionRecibidaEvento>()
                .ToArray();
            eventosDominio.Should().ContainSingle();
            eventosDominio[0].Context.Message.Should().BeEquivalentTo(evento);

            // Assert — 2. Publicación de EventoIntegracion<HechoReportable> para HechoReportableConsumidor e IndicadoresDireccionConsumidor de MS-AUD
            var hechosPublicados = harness.Published
                .Select<AuditoriaContratos.EventoIntegracion<AuditoriaContratos.HechoReportable>>()
                .ToArray();
            hechosPublicados.Should().ContainSingle();

            var contexto = hechosPublicados[0].Context;
            var sobre = contexto.Message;
            sobre.EventId.Should().Be(evento.EventId);
            sobre.OccurredAt.Should().Be(_ahoraUtc);
            sobre.CorrelationId.Should().Be(evento.CorrelationId);
            contexto.MessageId.Should().Be(sobre.EventId);
            contexto.CorrelationId.Should().Be(sobre.CorrelationId);
            sobre.Producer.Should().Be(RutasMensajeriaAuditoria.NombreProductor);
            sobre.AggregateId.Should().Be(postulacionId);
            sobre.AggregateVersion.Should().Be(1);

            var payload = sobre.Payload;
            payload.TipoHecho.Should().Be("POSTULACION_RECIBIDA");
            payload.ProgramaBecaId.Should().Be(programaBecaId);
            payload.PeriodoAcademicoId.Should().Be(periodoAcademicoId);
            payload.UniversidadAliadaId.Should().BeNull();
            payload.CarreraId.Should().BeNull();
            payload.PostulanteEstudianteId.Should().Be(postulanteId);
            payload.BecaId.Should().BeNull();
            payload.Monto.Should().BeNull();
            payload.Moneda.Should().BeNull();
            payload.DonanteId.Should().BeNull();
            payload.RangoIngresoFamiliar.Should().BeNull();
            payload.PromedioAcademico.Should().BeNull();

            MessageUrn.ForTypeString<AuditoriaContratos.EventoIntegracion<AuditoriaContratos.HechoReportable>>()
                .Should().Be("urn:message:Ascenso.Contratos.Auditoria:EventoIntegracion[[Ascenso.Contratos.Auditoria:HechoReportable]]");

            var json = JsonSerializer.Serialize(sobre);
            json.Should().Contain("\"eventId\"");
            json.Should().Contain("\"occurredAt\"");
            json.Should().Contain("\"aggregateId\"");
            json.Should().Contain("\"tipoHecho\":\"POSTULACION_RECIBIDA\"");
            json.Should().Contain("\"monto\":null");
            json.Should().Contain("\"moneda\":null");
            json.Should().NotContain("nombreEstudiante");
            json.Should().NotContain("numeroDocumento");
            json.Should().NotContain("ingresoFamiliar");
            json.Should().NotContain("POST-2026-REC83100");
        }
        finally
        {
            await harness.Stop();
        }
    }

    // DEC-08: Si falla el primer Publish (PostulacionRecibidaEvento), registra Warning sin propagar y publica igualmente HechoReportable hacia MS-AUD.
    [Fact]
    public async Task PublicarPostulacionRecibidaAsync_CuandoFallaPrimerPublish_PublicaHechoReportableYRegistraWarningSinPropagar()
    {
        // Arrange (Stub IPublishEndpoint fallando en el primer Publish + Spy ILogger)
        var falloBroker = new InvalidOperationException("Error transitorio en RabbitMQ.");
        var publishEndpoint = Substitute.For<IPublishEndpoint>();
        publishEndpoint.Publish(
                Arg.Any<PostulacionRecibidaEvento>(),
                Arg.Any<CancellationToken>())
            .ThrowsAsync(falloBroker);

        var loggerEspia = new LoggerEspia<PublicadorEventosPostulacionMassTransit>();
        var sut = new PublicadorEventosPostulacionMassTransit(publishEndpoint, loggerEspia);
        var evento = CrearEventoPostulacionRecibida();

        // Act
        var accion = () => sut.PublicarPostulacionRecibidaAsync(evento, CancellationToken.None);

        // Assert
        await accion.Should().NotThrowAsync();
        await publishEndpoint.Received(1).Publish(
            Arg.Is<AuditoriaContratos.EventoIntegracion<AuditoriaContratos.HechoReportable>>(s =>
                s.EventId == evento.EventId
                && s.AggregateId == evento.PostulacionId
                && s.Payload.TipoHecho == RutasMensajeriaAuditoria.TipoHechoPostulacionRecibida),
            Arg.Any<IPipe<PublishContext<AuditoriaContratos.EventoIntegracion<AuditoriaContratos.HechoReportable>>>>(),
            Arg.Any<CancellationToken>());
        loggerEspia.Entradas.Should().ContainSingle(e =>
            e.Nivel == LogLevel.Warning
            && e.EventId.Id == 4203
            && ReferenceEquals(e.Excepcion, falloBroker));
    }

    // DEC-08: Si falla el segundo Publish (HechoReportable), no propaga excepción y registra Warning independiente.
    [Fact]
    public async Task PublicarPostulacionRecibidaAsync_CuandoFallaPublishDeHechoReportable_NoPropagaExcepcionYRegistraWarning()
    {
        // Arrange (Stub IPublishEndpoint fallando en HechoReportable + Spy ILogger)
        var falloBroker = new InvalidOperationException("Exchange HechoReportable no disponible.");
        var publishEndpoint = Substitute.For<IPublishEndpoint>();
        publishEndpoint.Publish(
                Arg.Any<AuditoriaContratos.EventoIntegracion<AuditoriaContratos.HechoReportable>>(),
                Arg.Any<IPipe<PublishContext<AuditoriaContratos.EventoIntegracion<AuditoriaContratos.HechoReportable>>>>(),
                Arg.Any<CancellationToken>())
            .ThrowsAsync(falloBroker);

        var loggerEspia = new LoggerEspia<PublicadorEventosPostulacionMassTransit>();
        var sut = new PublicadorEventosPostulacionMassTransit(publishEndpoint, loggerEspia);
        var evento = CrearEventoPostulacionRecibida();

        // Act
        var accion = () => sut.PublicarPostulacionRecibidaAsync(evento, CancellationToken.None);

        // Assert
        await accion.Should().NotThrowAsync();
        await publishEndpoint.Received(1).Publish(evento, Arg.Any<CancellationToken>());
        loggerEspia.Entradas.Should().ContainSingle(e =>
            e.Nivel == LogLevel.Warning
            && e.EventId.Id == 4204
            && ReferenceEquals(e.Excepcion, falloBroker));
    }

    // DEC-08: OperationCanceledException en el primer Publish se relanza sin intentar la segunda publicación.
    [Fact]
    public async Task PublicarPostulacionRecibidaAsync_CuandoPrimerPublishRecibeCancelacion_RelanzaOperationCanceledException()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        var publishEndpoint = Substitute.For<IPublishEndpoint>();
        publishEndpoint.Publish(
                Arg.Any<PostulacionRecibidaEvento>(),
                Arg.Any<CancellationToken>())
            .ThrowsAsync(new OperationCanceledException(cts.Token));

        var sut = new PublicadorEventosPostulacionMassTransit(
            publishEndpoint,
            new LoggerEspia<PublicadorEventosPostulacionMassTransit>());
        var evento = CrearEventoPostulacionRecibida();

        // Act
        var accion = () => sut.PublicarPostulacionRecibidaAsync(evento, cts.Token);

        // Assert
        await accion.Should().ThrowAsync<OperationCanceledException>();
        await publishEndpoint.DidNotReceiveWithAnyArgs().Publish(
            default(AuditoriaContratos.EventoIntegracion<AuditoriaContratos.HechoReportable>)!,
            default(IPipe<PublishContext<AuditoriaContratos.EventoIntegracion<AuditoriaContratos.HechoReportable>>>)!,
            default);
    }

    // DEC-08: OperationCanceledException en el Publish de HechoReportable también se relanza.
    [Fact]
    public async Task PublicarPostulacionRecibidaAsync_CuandoPublishDeHechoReportableRecibeCancelacion_RelanzaOperationCanceledException()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        var publishEndpoint = Substitute.For<IPublishEndpoint>();
        publishEndpoint.Publish(
                Arg.Any<AuditoriaContratos.EventoIntegracion<AuditoriaContratos.HechoReportable>>(),
                Arg.Any<IPipe<PublishContext<AuditoriaContratos.EventoIntegracion<AuditoriaContratos.HechoReportable>>>>(),
                Arg.Any<CancellationToken>())
            .ThrowsAsync(new OperationCanceledException(cts.Token));

        var sut = new PublicadorEventosPostulacionMassTransit(
            publishEndpoint,
            new LoggerEspia<PublicadorEventosPostulacionMassTransit>());
        var evento = CrearEventoPostulacionRecibida();

        // Act
        var accion = () => sut.PublicarPostulacionRecibidaAsync(evento, cts.Token);

        // Assert
        await accion.Should().ThrowAsync<OperationCanceledException>();
    }

    private static PostulacionRecibidaEvento CrearEventoPostulacionRecibida()
        => new(
            Guid.Parse("01900000-0000-7000-8000-000000000841"),
            "POST-2026-DEC08410",
            Guid.Parse("01900000-0000-7000-8000-000000000842"),
            Guid.Parse("01900000-0000-7000-8000-000000000843"),
            Guid.Parse("01900000-0000-7000-8000-000000000844"),
            Guid.Parse("01900000-0000-7000-8000-000000000845"),
            _ahoraUtc);

    private sealed record EntradaLog(LogLevel Nivel, EventId EventId, Exception? Excepcion, string Mensaje);

    private sealed class LoggerEspia<T> : ILogger<T>
    {
        public List<EntradaLog> Entradas { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
            => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Entradas.Add(new EntradaLog(logLevel, eventId, exception, formatter(state, exception)));
        }
    }
}
