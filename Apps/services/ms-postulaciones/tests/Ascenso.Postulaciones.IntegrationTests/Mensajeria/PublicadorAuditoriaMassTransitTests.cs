using System.Text.Json;
using Ascenso.Postulaciones.Application.Auditoria.Eventos;
using Ascenso.Postulaciones.Application.Auditoria.Interfaces;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Infrastructure;
using Ascenso.Postulaciones.Infrastructure.Adapters;
using Ascenso.Postulaciones.Infrastructure.Adapters.Mensajeria;
using Ascenso.Postulaciones.Infrastructure.Adapters.Mensajeria.Contratos;
using Ascenso.Postulaciones.Infrastructure.Persistence;
using Ascenso.Postulaciones.IntegrationTests.Compartido;
using FluentAssertions;
using MassTransit;
using MassTransit.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using AuditoriaContratos = Ascenso.Contratos.Auditoria;

namespace Ascenso.Postulaciones.IntegrationTests.Mensajeria;

// RF-35 / RF-39 / DEC-08: Publicación MassTransit de DecisionAuditable hacia Ascenso.Auditoria:DecisionAuditable, cableado DI y resiliencia.
public sealed class PublicadorAuditoriaMassTransitTests
{
    private static readonly DateTimeOffset _ahoraUtc = new(2026, 12, 24, 15, 30, 0, TimeSpan.Zero);

    private static readonly string[] _tiposAccionValidosMsAud =
    [
        "APROBACION",
        "RECHAZO",
        "OTORGAMIENTO",
        "ACTIVACION",
        "SUSPENSION",
        "REANUDACION",
        "REVOCACION",
        "RENOVACION",
        "CIERRE_OFERTA"
    ];

    // RF-39 / RF-35: PublicarConflictoInteresRegistradoAsync publica EventoIntegracion<DecisionAuditable> compatible 1:1 con MS-AUD y sin PII.
    [Fact]
    public async Task PublicarConflictoInteresRegistrado_EnBusMassTransit_PublicaDecisionAuditableExactaYSinPii()
    {
        // Arrange
        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AddSingleton<TimeProvider>(new FakeTimeProvider(_ahoraUtc));
        servicios.AddMassTransitTestHarness();
        servicios.AddScoped<IPublicadorAuditoria, PublicadorAuditoriaMassTransit>();

        await using var proveedor = servicios.BuildServiceProvider(true);
        var harness = proveedor.GetRequiredService<ITestHarness>();
        await harness.Start();

        try
        {
            var conflictoId = UuidV7.Nuevo(_ahoraUtc);
            var postulacionId = UuidV7.Nuevo(_ahoraUtc);
            var convocatoriaId = UuidV7.Nuevo(_ahoraUtc);
            var evaluadorId = UuidV7.Nuevo(_ahoraUtc);
            var asignacionReasignadaId = UuidV7.Nuevo(_ahoraUtc);
            var asignacionReemplazoId = UuidV7.Nuevo(_ahoraUtc);

            var evento = new EventoConflictoInteresRegistrado(
                EventoConflictoInteresRegistrado.NombreAccion,
                conflictoId,
                postulacionId,
                convocatoriaId,
                evaluadorId,
                "EVALUADOR",
                "Vínculo académico directo con la postulación asignada.",
                IpOrigen: "10.0.0.15",
                "REEMPLAZADO",
                asignacionReasignadaId,
                asignacionReemplazoId,
                _ahoraUtc);

            // Act
            using var scope = proveedor.CreateScope();
            var publicador = scope.ServiceProvider.GetRequiredService<IPublicadorAuditoria>();
            await publicador.PublicarConflictoInteresRegistradoAsync(evento, CancellationToken.None);

            // Assert
            var publicados = harness.Published
                .Select<AuditoriaContratos.EventoIntegracion<AuditoriaContratos.DecisionAuditable>>()
                .ToArray();

            publicados.Should().ContainSingle();
            var contexto = publicados[0].Context;
            var sobre = contexto.Message;

            sobre.EventId.Should().NotBeEmpty();
            sobre.CorrelationId.Should().NotBeEmpty();
            contexto.MessageId.Should().Be(sobre.EventId);
            contexto.CorrelationId.Should().Be(sobre.CorrelationId);
            sobre.OccurredAt.Should().Be(_ahoraUtc);
            sobre.Producer.Should().Be(RutasMensajeriaAuditoria.NombreProductor);
            sobre.AggregateId.Should().Be(conflictoId);
            sobre.AggregateVersion.Should().Be(1);

            var payload = sobre.Payload;
            payload.TipoAccion.Should().Be("SUSPENSION");
            _tiposAccionValidosMsAud.Should().Contain(payload.TipoAccion);
            payload.FechaHoraDecision.Should().Be(_ahoraUtc);
            payload.UsuarioAutorId.Should().Be(evaluadorId);
            payload.RolAutor.Should().Be("EVALUADOR");
            payload.NombreAutor.Should().NotBeNullOrWhiteSpace();
            payload.EntidadAfectada.Should().Be("ConflictoInteres");
            payload.IdEntidadAfectada.Should().Be(conflictoId);
            payload.EstadoAnterior.Should().BeNull();
            payload.EstadoNuevo.Should().Be("REEMPLAZADO");
            payload.MotivoJustificado.Should().Contain("CONFLICTO_INTERES_REGISTRADO");
            payload.MotivoJustificado.Should().Contain("Vínculo académico directo");
            payload.MotivoJustificado.Should().NotContain("10.0.0.15");
            payload.OperacionCriticaConOtp.Should().BeFalse();

            MessageUrn.ForTypeString<AuditoriaContratos.EventoIntegracion<AuditoriaContratos.DecisionAuditable>>()
                .Should().Be("urn:message:Ascenso.Contratos.Auditoria:EventoIntegracion[[Ascenso.Contratos.Auditoria:DecisionAuditable]]");

            var json = JsonSerializer.Serialize(sobre);
            json.Should().Contain("\"eventId\"");
            json.Should().Contain("\"tipoAccion\":\"SUSPENSION\"");
            json.Should().Contain("\"entidadAfectada\":\"ConflictoInteres\"");
            json.Should().Contain("\"motivoJustificado\"");
            json.Should().NotContain("ingresoFamiliar");
            json.Should().NotContain("cedula");
        }
        finally
        {
            await harness.Stop();
        }
    }

    // RF-39 / RF-35: PublicarDelegadoConflictoAsignadoAsync publica DecisionAuditable con delegación, estado anterior y tipoAccion válido para MS-AUD.
    [Fact]
    public async Task PublicarDelegadoConflictoAsignado_EnBusMassTransit_PublicaDecisionAuditableConDelegacionYEstadoAnterior()
    {
        // Arrange
        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AddSingleton<TimeProvider>(new FakeTimeProvider(_ahoraUtc));
        servicios.AddMassTransitTestHarness();
        servicios.AddScoped<IPublicadorAuditoria, PublicadorAuditoriaMassTransit>();

        await using var proveedor = servicios.BuildServiceProvider(true);
        var harness = proveedor.GetRequiredService<ITestHarness>();
        await harness.Start();

        try
        {
            var conflictoId = UuidV7.Nuevo(_ahoraUtc);
            var postulacionId = UuidV7.Nuevo(_ahoraUtc);
            var convocatoriaId = UuidV7.Nuevo(_ahoraUtc);
            var directorId = UuidV7.Nuevo(_ahoraUtc);
            var delegadoId = UuidV7.Nuevo(_ahoraUtc);

            var evento = new EventoDelegadoConflictoAsignado(
                EventoDelegadoConflictoAsignado.NombreAccion,
                conflictoId,
                postulacionId,
                convocatoriaId,
                directorId,
                "DIRECCION",
                "Delegación formal a coordinador sin vínculo con la postulación.",
                IpOrigen: "10.0.0.22",
                "DELEGADO",
                delegadoId,
                "COORDINADOR",
                _ahoraUtc);

            // Act
            using var scope = proveedor.CreateScope();
            var publicador = scope.ServiceProvider.GetRequiredService<IPublicadorAuditoria>();
            await publicador.PublicarDelegadoConflictoAsignadoAsync(evento, CancellationToken.None);

            // Assert
            var publicados = harness.Published
                .Select<AuditoriaContratos.EventoIntegracion<AuditoriaContratos.DecisionAuditable>>()
                .ToArray();

            publicados.Should().ContainSingle();
            var sobre = publicados[0].Context.Message;
            publicados[0].Context.MessageId.Should().Be(sobre.EventId);
            publicados[0].Context.CorrelationId.Should().Be(sobre.CorrelationId);
            sobre.AggregateId.Should().Be(conflictoId);
            sobre.Producer.Should().Be(RutasMensajeriaAuditoria.NombreProductor);

            var payload = sobre.Payload;
            payload.TipoAccion.Should().Be("APROBACION");
            _tiposAccionValidosMsAud.Should().Contain(payload.TipoAccion);
            payload.UsuarioAutorId.Should().Be(directorId);
            payload.RolAutor.Should().Be("DIRECCION");
            payload.EntidadAfectada.Should().Be("ConflictoInteres");
            payload.IdEntidadAfectada.Should().Be(conflictoId);
            payload.EstadoAnterior.Should().Be("DELEGACION_PENDIENTE");
            payload.EstadoNuevo.Should().Be("DELEGADO");
            payload.MotivoJustificado.Should().Contain("DELEGADO_CONFLICTO_ASIGNADO");
            payload.MotivoJustificado.Should().Contain(delegadoId.ToString("D"));
            payload.MotivoJustificado.Should().Contain("COORDINADOR");
        }
        finally
        {
            await harness.Stop();
        }
    }

    // RF-35: PublicarPostulacionRecibidaAsync y PublicarRevisionDocumentalAsync emiten solo códigos TipoAccion aceptados por CodigoTipoAccionAuditoria de MS-AUD.
    [Fact]
    public async Task PublicarPostulacionYRevisionDocumental_EnBusMassTransit_EmiteCodigosTipoAccionValidosParaMsAud()
    {
        // Arrange
        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AddSingleton<TimeProvider>(new FakeTimeProvider(_ahoraUtc));
        servicios.AddMassTransitTestHarness();
        servicios.AddScoped<IPublicadorAuditoria, PublicadorAuditoriaMassTransit>();

        await using var proveedor = servicios.BuildServiceProvider(true);
        var harness = proveedor.GetRequiredService<ITestHarness>();
        await harness.Start();

        try
        {
            var postulacionId = UuidV7.Nuevo(_ahoraUtc);
            var postulanteId = UuidV7.Nuevo(_ahoraUtc);
            var convocatoriaId = UuidV7.Nuevo(_ahoraUtc);
            var coordinadorId = UuidV7.Nuevo(_ahoraUtc);

            using var scope = proveedor.CreateScope();
            var publicador = scope.ServiceProvider.GetRequiredService<IPublicadorAuditoria>();

            // Act
            await publicador.PublicarPostulacionRecibidaAsync(
                new EventoAuditoriaPostulacionRecibida(
                    EventoAuditoriaPostulacionRecibida.NombreAccion,
                    postulacionId,
                    "POST-2026-AUD001",
                    UuidV7.Nuevo(_ahoraUtc),
                    postulanteId,
                    convocatoriaId,
                    UuidV7.Nuevo(_ahoraUtc),
                    CantidadDocumentosCongelados: 3,
                    _ahoraUtc));

            await publicador.PublicarRevisionDocumentalAsync(
                new EventoAuditoriaRevisionDocumental(
                    EventoAuditoriaRevisionDocumental.AccionDocumentoRechazado,
                    postulacionId,
                    "POST-2026-AUD001",
                    UuidV7.Nuevo(_ahoraUtc),
                    convocatoriaId,
                    coordinadorId,
                    "EN_VERIFICACION",
                    "Constancia ilegible.",
                    _ahoraUtc.AddDays(3),
                    _ahoraUtc));

            await publicador.PublicarRevisionDocumentalAsync(
                new EventoAuditoriaRevisionDocumental(
                    EventoAuditoriaRevisionDocumental.AccionPostulacionRetirada,
                    postulacionId,
                    "POST-2026-AUD001",
                    DocumentoRequeridoId: null,
                    convocatoriaId,
                    UuidV7.Nuevo(_ahoraUtc),
                    "RETIRADA",
                    "Retiro voluntario del postulante.",
                    FechaLimiteCorreccionUtc: null,
                    _ahoraUtc));

            // Assert
            var publicados = harness.Published
                .Select<AuditoriaContratos.EventoIntegracion<AuditoriaContratos.DecisionAuditable>>()
                .Select(p => p.Context.Message.Payload)
                .ToArray();

            publicados.Should().HaveCount(3);
            publicados.Select(p => p.TipoAccion).Should().Equal("ACTIVACION", "RECHAZO", "REVOCACION");
            publicados.Should().OnlyContain(p =>
                _tiposAccionValidosMsAud.Contains(p.TipoAccion)
                && !string.IsNullOrWhiteSpace(p.RolAutor)
                && !string.IsNullOrWhiteSpace(p.NombreAutor)
                && !string.IsNullOrWhiteSpace(p.EstadoNuevo)
                && !string.IsNullOrWhiteSpace(p.MotivoJustificado));
            publicados[0].PostulanteEstudianteId.Should().Be(postulanteId);
        }
        finally
        {
            await harness.Stop();
        }
    }

    // RF-35: Ramas de mapeo de revisión documental, actor sistema y truncado de motivo (>2000 caracteres).
    public static TheoryData<string, string, Guid, string, string, string, int, int> CasosRevisionDocumental()
    {
        var actorHumanoId = Guid.Parse("01900000-0000-7000-8000-000000000901");
        return new TheoryData<string, string, Guid, string, string, string, int, int>
        {
            {
                EventoAuditoriaRevisionDocumental.AccionSubsanacionVencida,
                "RECHAZADA",
                UsuarioSistema.Id,
                "RECHAZO",
                "SISTEMA",
                "Sistema MS-POS",
                30,
                2000
            },
            {
                EventoAuditoriaRevisionDocumental.AccionDocumentoSubsanado,
                "EN_VERIFICACION",
                actorHumanoId,
                "REANUDACION",
                "POSTULANTE",
                $"POSTULANTE ({actorHumanoId:D})",
                30,
                2000
            },
            {
                EventoAuditoriaRevisionDocumental.AccionSubsanacionReabierta,
                "EN_VERIFICACION",
                actorHumanoId,
                "REANUDACION",
                "COORDINADOR_PROGRAMA",
                $"COORDINADOR_PROGRAMA ({actorHumanoId:D})",
                30,
                2000
            },
            {
                EventoAuditoriaRevisionDocumental.AccionElegibilidadDictaminada,
                "NO_ELEGIBLE",
                UsuarioSistema.Id,
                "RECHAZO",
                "SISTEMA",
                "Sistema MS-POS",
                30,
                2000
            },
            {
                EventoAuditoriaRevisionDocumental.AccionElegibilidadDictaminada,
                "EN_VERIFICACION",
                Guid.Empty,
                "APROBACION",
                "SISTEMA",
                "Sistema MS-POS",
                30,
                2000
            },
            {
                EventoAuditoriaRevisionDocumental.AccionDocumentoAprobado,
                "EN_EVALUACION",
                actorHumanoId,
                "APROBACION",
                "COORDINADOR_PROGRAMA",
                $"COORDINADOR_PROGRAMA ({actorHumanoId:D})",
                2500,
                2000
            }
        };
    }

    // RF-35: Valida ramas no ejercitadas de PublicarRevisionDocumentalAsync (subsanación, NO_ELEGIBLE, UsuarioSistema.Id y truncado a 2000 caracteres).
    [Theory]
    [MemberData(nameof(CasosRevisionDocumental))]
    public async Task PublicarRevisionDocumental_SegunAccionEstadoYActor_MapeaTipoAccionRolYTruncaMotivo(
        string accion,
        string estadoResultante,
        Guid usuarioActorId,
        string tipoAccionEsperado,
        string rolEsperado,
        string nombreEsperado,
        int longitudDetalle,
        int longitudMaximaEsperada)
    {
        // Arrange
        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AddSingleton<TimeProvider>(new FakeTimeProvider(_ahoraUtc));
        servicios.AddMassTransitTestHarness();
        servicios.AddScoped<IPublicadorAuditoria, PublicadorAuditoriaMassTransit>();

        await using var proveedor = servicios.BuildServiceProvider(validateScopes: true);
        var harness = proveedor.GetRequiredService<ITestHarness>();
        await harness.Start();

        try
        {
            var postulacionId = UuidV7.Nuevo(_ahoraUtc);
            var convocatoriaId = UuidV7.Nuevo(_ahoraUtc);
            var detalle = new string('x', longitudDetalle);
            var evento = new EventoAuditoriaRevisionDocumental(
                accion,
                postulacionId,
                "POST-2026-AUD002",
                DocumentoRequeridoId: null,
                convocatoriaId,
                usuarioActorId,
                estadoResultante,
                detalle,
                FechaLimiteCorreccionUtc: null,
                FechaUtc: default);

            // Act
            using var scope = proveedor.CreateScope();
            var publicador = scope.ServiceProvider.GetRequiredService<IPublicadorAuditoria>();
            await publicador.PublicarRevisionDocumentalAsync(evento, CancellationToken.None);

            // Assert
            var publicados = harness.Published
                .Select<AuditoriaContratos.EventoIntegracion<AuditoriaContratos.DecisionAuditable>>()
                .ToArray();

            publicados.Should().ContainSingle();
            var payload = publicados[0].Context.Message.Payload;
            payload.TipoAccion.Should().Be(tipoAccionEsperado);
            _tiposAccionValidosMsAud.Should().Contain(payload.TipoAccion);
            payload.RolAutor.Should().Be(rolEsperado);
            payload.NombreAutor.Should().Be(nombreEsperado);
            payload.FechaHoraDecision.Should().Be(_ahoraUtc);
            payload.EstadoNuevo.Should().Be(estadoResultante);
            payload.MotivoJustificado.Length.Should().BeLessThanOrEqualTo(longitudMaximaEsperada);
        }
        finally
        {
            await harness.Stop();
        }
    }

    // RF-35: Motivo que excede 2000 caracteres se trunca exactamente a 2000 sin fallar la publicación.
    [Fact]
    public async Task PublicarRevisionDocumental_CuandoDetalleSupera2000Caracteres_TruncaExactamenteA2000()
    {
        // Arrange
        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AddSingleton<TimeProvider>(new FakeTimeProvider(_ahoraUtc));
        servicios.AddMassTransitTestHarness();
        servicios.AddScoped<IPublicadorAuditoria, PublicadorAuditoriaMassTransit>();

        await using var proveedor = servicios.BuildServiceProvider(validateScopes: true);
        var harness = proveedor.GetRequiredService<ITestHarness>();
        await harness.Start();

        try
        {
            var evento = new EventoAuditoriaRevisionDocumental(
                EventoAuditoriaRevisionDocumental.AccionDocumentoAprobado,
                UuidV7.Nuevo(_ahoraUtc),
                "POST-2026-AUD003",
                DocumentoRequeridoId: null,
                UuidV7.Nuevo(_ahoraUtc),
                UuidV7.Nuevo(_ahoraUtc),
                "EN_EVALUACION",
                new string('z', 2500),
                FechaLimiteCorreccionUtc: null,
                _ahoraUtc);

            // Act
            using var scope = proveedor.CreateScope();
            var publicador = scope.ServiceProvider.GetRequiredService<IPublicadorAuditoria>();
            await publicador.PublicarRevisionDocumentalAsync(evento, CancellationToken.None);

            // Assert
            var publicados = harness.Published
                .Select<AuditoriaContratos.EventoIntegracion<AuditoriaContratos.DecisionAuditable>>()
                .ToArray();
            publicados.Should().ContainSingle();
            publicados[0].Context.Message.Payload.MotivoJustificado.Length.Should().Be(2000);
        }
        finally
        {
            await harness.Stop();
        }
    }

    // DEC-08: Si el broker falla con una excepción no-cancelación, registra Warning y no rompe el comando principal.
    [Fact]
    public async Task PublicarDecisionAuditable_CuandoBrokerFallaSinCancelacion_RegistraWarningYSinPropagarExcepcion()
    {
        // Arrange (Stub IPublishEndpoint fallando + Spy ILogger)
        var falloBroker = new InvalidOperationException("RabbitMQ no disponible.");
        var publishEndpoint = Substitute.For<IPublishEndpoint>();
        publishEndpoint.Publish(
                Arg.Any<AuditoriaContratos.EventoIntegracion<AuditoriaContratos.DecisionAuditable>>(),
                Arg.Any<IPipe<PublishContext<AuditoriaContratos.EventoIntegracion<AuditoriaContratos.DecisionAuditable>>>>(),
                Arg.Any<CancellationToken>())
            .ThrowsAsync(falloBroker);

        var loggerEspia = new LoggerEspia<PublicadorAuditoriaMassTransit>();
        var sut = new PublicadorAuditoriaMassTransit(
            publishEndpoint,
            new FakeTimeProvider(_ahoraUtc),
            loggerEspia);

        var conflicto = new EventoConflictoInteresRegistrado(
            EventoConflictoInteresRegistrado.NombreAccion,
            UuidV7.Nuevo(_ahoraUtc),
            UuidV7.Nuevo(_ahoraUtc),
            UuidV7.Nuevo(_ahoraUtc),
            UuidV7.Nuevo(_ahoraUtc),
            "EVALUADOR",
            "Motivo justificado de prueba.",
            IpOrigen: null,
            "REEMPLAZADO",
            AsignacionReasignadaId: null,
            AsignacionReemplazoId: null,
            _ahoraUtc);

        // Act
        var accion = () => sut.PublicarConflictoInteresRegistradoAsync(conflicto, CancellationToken.None);

        // Assert
        await accion.Should().NotThrowAsync();
        loggerEspia.Entradas.Should().ContainSingle(e =>
            e.Nivel == LogLevel.Warning
            && e.EventId.Id == 4402
            && ReferenceEquals(e.Excepcion, falloBroker));
    }

    // DEC-08: La cancelación explícita sí propaga OperationCanceledException.
    [Fact]
    public async Task PublicarConflictoInteresRegistrado_CuandoTokenEstaCancelado_PropagaOperationCanceledException()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        var publishEndpoint = Substitute.For<IPublishEndpoint>();
        publishEndpoint.Publish(
                Arg.Any<AuditoriaContratos.EventoIntegracion<AuditoriaContratos.DecisionAuditable>>(),
                Arg.Any<IPipe<PublishContext<AuditoriaContratos.EventoIntegracion<AuditoriaContratos.DecisionAuditable>>>>(),
                Arg.Any<CancellationToken>())
            .ThrowsAsync(new OperationCanceledException(cts.Token));

        var sut = new PublicadorAuditoriaMassTransit(
            publishEndpoint,
            new FakeTimeProvider(_ahoraUtc),
            new LoggerEspia<PublicadorAuditoriaMassTransit>());

        var evento = new EventoConflictoInteresRegistrado(
            EventoConflictoInteresRegistrado.NombreAccion,
            UuidV7.Nuevo(_ahoraUtc),
            UuidV7.Nuevo(_ahoraUtc),
            UuidV7.Nuevo(_ahoraUtc),
            UuidV7.Nuevo(_ahoraUtc),
            "EVALUADOR",
            "Motivo de cancelación.",
            IpOrigen: null,
            "DELEGACION_PENDIENTE",
            AsignacionReasignadaId: null,
            AsignacionReemplazoId: null,
            _ahoraUtc);

        // Act
        var accion = () => sut.PublicarConflictoInteresRegistradoAsync(evento, cts.Token);

        // Assert
        await accion.Should().ThrowAsync<OperationCanceledException>();
    }

    // DI: Con Mensajeria:Habilitada=false mantiene PublicadorAuditoriaSinOperacion; con true cablea PublicadorAuditoriaMassTransit y los exchanges de MS-AUD.
    [Fact]
    public async Task RegistroInfraestructura_SegunMensajeriaHabilitada_CableaPublicadorAuditoriaYExchangesExactos()
    {
        // Arrange — Caso 1: Mensajeria:Habilitada = false
        var configDeshabilitada = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Mensajeria:Habilitada"] = "false"
            })
            .Build();
        var serviciosDeshabilitada = new ServiceCollection();
        serviciosDeshabilitada.AddLogging();

        // Arrange — Caso 2: Mensajeria:Habilitada = true
        var configHabilitada = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Mensajeria:Habilitada"] = "true",
                ["Mensajeria:Host"] = "rabbitmq",
                ["Mensajeria:Puerto"] = "5672",
                ["Mensajeria:VirtualHost"] = "/",
                ["Mensajeria:Usuario"] = "guest",
                ["Mensajeria:Contrasena"] = "guest"
            })
            .Build();
        var serviciosHabilitada = new ServiceCollection();
        serviciosHabilitada.AddLogging();

        // Act
        serviciosDeshabilitada.AgregarInfraestructuraPostulaciones(
            PostulacionesDbContextFactory.CadenaConexionPorDefecto,
            configDeshabilitada);
        serviciosHabilitada.AgregarInfraestructuraPostulaciones(
            PostulacionesDbContextFactory.CadenaConexionPorDefecto,
            configHabilitada);

        // Assert — Deshabilitada mantiene SinOperacion y resuelve en scope con validateScopes: true
        serviciosDeshabilitada.Should().ContainSingle(d =>
            d.ServiceType == typeof(IPublicadorAuditoria)
            && d.ImplementationType == typeof(PublicadorAuditoriaSinOperacion)
            && d.Lifetime == ServiceLifetime.Scoped);

        await using var proveedorDeshabilitada = serviciosDeshabilitada.BuildServiceProvider(validateScopes: true);
        using (var scopeDeshabilitada = proveedorDeshabilitada.CreateScope())
        {
            scopeDeshabilitada.ServiceProvider.GetRequiredService<IPublicadorAuditoria>()
                .Should().BeOfType<PublicadorAuditoriaSinOperacion>();
        }

        // Assert — Habilitada registra MassTransit, resuelve IPublicadorAuditoria en scope y expone los dos exchanges exactos de MS-AUD
        serviciosHabilitada.Should().ContainSingle(d =>
            d.ServiceType == typeof(IPublicadorAuditoria)
            && d.ImplementationType == typeof(PublicadorAuditoriaMassTransit)
            && d.Lifetime == ServiceLifetime.Scoped);

        await using var proveedorHabilitada = serviciosHabilitada.BuildServiceProvider(validateScopes: true);
        using (var scopeHabilitada = proveedorHabilitada.CreateScope())
        {
            scopeHabilitada.ServiceProvider.GetRequiredService<IPublicadorAuditoria>()
                .Should().BeOfType<PublicadorAuditoriaMassTransit>();
        }

        var bus = proveedorHabilitada.GetRequiredService<IBus>();

        var tieneDecision = bus.Topology
            .Publish<AuditoriaContratos.EventoIntegracion<AuditoriaContratos.DecisionAuditable>>()
            .TryGetPublishAddress(bus.Address, out var direccionDecision);
        tieneDecision.Should().BeTrue();
        direccionDecision.Should().NotBeNull();
        direccionDecision!.AbsolutePath.Should().EndWith($"/{RutasMensajeriaAuditoria.ExchangeDecisionAuditable}");

        var tieneHecho = bus.Topology
            .Publish<AuditoriaContratos.EventoIntegracion<AuditoriaContratos.HechoReportable>>()
            .TryGetPublishAddress(bus.Address, out var direccionHecho);
        tieneHecho.Should().BeTrue();
        direccionHecho.Should().NotBeNull();
        direccionHecho!.AbsolutePath.Should().EndWith($"/{RutasMensajeriaAuditoria.ExchangeHechoReportable}");
    }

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
