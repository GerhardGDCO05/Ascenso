using Ascenso.Plataforma.Application.IntegracionEventos;
using Ascenso.Plataforma.Domain.Calendario.Enums;
using Ascenso.Plataforma.Domain.Calendario.Eventos;
using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Identidad.Enums;
using Ascenso.Plataforma.Domain.Identidad.Eventos;
using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Domain.Mensajeria.Enums;
using Ascenso.Plataforma.Domain.Mensajeria.Eventos;
using Ascenso.Plataforma.Domain.Rbac.Eventos;
using Ascenso.Plataforma.Domain.Rbac.Servicios;
using Ascenso.Plataforma.Infrastructure.Adapters.Mensajeria;
using FluentAssertions;
using MassTransit;
using MassTransit.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Plataforma.IntegrationTests.Mensajeria;

public sealed class PublicadorEventosPlataformaMassTransitTests
{
    private static readonly DateTimeOffset _ahoraUtc = new(2026, 12, 15, 22, 45, 0, TimeSpan.Zero);
    private static readonly Guid _actorId = Guid.Parse("01950000-0000-7000-8000-000000009301");
    private static readonly Guid _programaId = Guid.Parse("01950000-0000-7000-8000-00000000F001");

    [Fact]
    public async Task PublicarRolPermisosActualizadoAsync_ConHarnessEnMemoria_PublicaSobreDeIntegracionCompleto()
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

            var rolId = UuidV7.Nuevo(_ahoraUtc);
            var evento = new RolPermisosActualizadoEvento(
                rolId,
                "ASISTENTE_SEGUIMIENTO",
                "Asistente de Seguimiento",
                RolPermisosActualizadoEvento.OperacionActualizado,
                _actorId,
                versionAgregado: 2,
                permisosAntes: [CatalogoRbacSistema.PermisoConvocatoriasLeer, CatalogoRbacSistema.PermisoRubricasGestionar],
                permisosDespues: [CatalogoRbacSistema.PermisoConvocatoriasLeer, CatalogoRbacSistema.PermisoMensajeriaAtenderBecas],
                permisosAgregados: [CatalogoRbacSistema.PermisoMensajeriaAtenderBecas],
                permisosRevocados: [CatalogoRbacSistema.PermisoRubricasGestionar],
                requiereRevocacionSesiones: true,
                fechaCambio: _ahoraUtc);

            // Act
            await publicador.PublicarRolPermisosActualizadoAsync(evento);

            // Assert
            var publicado = await harness.Published.Any<EventoIntegracion<RolPermisosActualizadoPayload>>();
            publicado.Should().BeTrue();

            var mensajes = harness.Published.Select<EventoIntegracion<RolPermisosActualizadoPayload>>().ToList();
            var sobre = mensajes.Should().ContainSingle().Which.Context.Message;

            sobre.EventId.Should().Be(evento.EventId);
            sobre.Producer.Should().Be("ms-plt");
            sobre.AggregateId.Should().Be(rolId);
            sobre.AggregateVersion.Should().Be(2);
            sobre.AccionEsperada.Should().Be("REGISTRAR_AUDITORIA_ROL_PERMISOS");
            sobre.Payload.CodigoRol.Should().Be("ASISTENTE_SEGUIMIENTO");
            sobre.Payload.RequiereRevocacionSesiones.Should().BeTrue();
            sobre.Payload.PermisosRevocados.Should().Equal(CatalogoRbacSistema.PermisoRubricasGestionar);
        }
        finally
        {
            await harness.Stop();
        }
    }

    [Fact]
    public async Task PublicarEventosUsuarioInterno_ConHarnessEnMemoria_PublicaSobresCreadoYDesactivado()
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

            var usuarioId = UuidV7.Nuevo(_ahoraUtc);
            var personaId = UuidV7.Nuevo(_ahoraUtc);

            var creado = new UsuarioInternoCreadoEvento(
                usuarioId,
                personaId,
                "coord.bus@ascenso.org",
                "Laura",
                "Gómez",
                TipoUsuario.Interno,
                EstadoUsuario.PendienteActivacion,
                requiere2FA: true,
                [CatalogoRbacSistema.RolCoordinadorPrograma],
                [_programaId],
                _actorId,
                _ahoraUtc);

            var desactivado = new UsuarioInternoDesactivadoEvento(
                usuarioId,
                "kc-sub-bus",
                "coord.bus@ascenso.org",
                "Baja operativa",
                versionAgregado: 2,
                _actorId,
                _ahoraUtc.AddMinutes(5));

            // Act
            await publicador.PublicarUsuarioInternoCreadoAsync(creado);
            await publicador.PublicarUsuarioInternoDesactivadoAsync(desactivado);

            // Assert
            (await harness.Published.Any<EventoIntegracion<UsuarioInternoCreadoPayload>>()).Should().BeTrue();
            (await harness.Published.Any<EventoIntegracion<UsuarioInternoDesactivadoPayload>>()).Should().BeTrue();

            var sobreCreado = harness.Published.Select<EventoIntegracion<UsuarioInternoCreadoPayload>>()
                .Single().Context.Message;
            sobreCreado.Payload.EmailLogin.Should().Be("coord.bus@ascenso.org");
            sobreCreado.Payload.Requiere2FA.Should().BeTrue();
            sobreCreado.Payload.ProgramaIds.Should().Equal(_programaId);

            var sobreDesactivado = harness.Published.Select<EventoIntegracion<UsuarioInternoDesactivadoPayload>>()
                .Single().Context.Message;
            sobreDesactivado.Payload.UsuarioId.Should().Be(usuarioId);
            sobreDesactivado.Payload.Motivo.Should().Be("Baja operativa");
        }
        finally
        {
            await harness.Stop();
        }
    }

    [Fact]
    public async Task PublicarEventosMensajeriaConsulta_ConHarnessEnMemoria_PublicaSobresSinPii()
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

            var consultaId = UuidV7.Nuevo(_ahoraUtc);
            var referenciaId = UuidV7.Nuevo(_ahoraUtc);
            var mensajeId = UuidV7.Nuevo(_ahoraUtc);

            var creada = new ConsultaCreadaEvento(
                consultaId,
                _actorId,
                TipoReferenciaConsulta.Postulacion,
                referenciaId,
                _programaId,
                mensajeId,
                equipoConectadoEnHilo: false,
                versionConsulta: 1,
                _ahoraUtc);

            var enviado = new MensajeConsultaEnviadoEvento(
                consultaId,
                mensajeId,
                _actorId,
                "POSTULANTE",
                TipoReferenciaConsulta.Postulacion,
                referenciaId,
                _programaId,
                EstadoConsulta.Respondida,
                EstadoConsulta.Abierta,
                equipoConectadoEnHilo: false,
                versionConsulta: 2,
                _ahoraUtc.AddMinutes(3));

            // Act
            await publicador.PublicarConsultaCreadaAsync(creada);
            await publicador.PublicarMensajeConsultaEnviadoAsync(enviado);

            // Assert
            (await harness.Published.Any<EventoIntegracion<ConsultaCreadaPayload>>()).Should().BeTrue();
            (await harness.Published.Any<EventoIntegracion<MensajeConsultaEnviadoPayload>>()).Should().BeTrue();

            var sobreCreada = harness.Published.Select<EventoIntegracion<ConsultaCreadaPayload>>()
                .Single().Context.Message;
            sobreCreada.Producer.Should().Be("ms-plt");
            sobreCreada.Payload.TipoReferencia.Should().Be("POSTULACION");
            sobreCreada.Payload.EquipoConectadoEnHilo.Should().BeFalse();

            var sobreEnviado = harness.Published.Select<EventoIntegracion<MensajeConsultaEnviadoPayload>>()
                .Single().Context.Message;
            sobreEnviado.Payload.EstadoAnterior.Should().Be("RESPONDIDA");
            sobreEnviado.Payload.EstadoActual.Should().Be("ABIERTA");
            sobreEnviado.Payload.EquipoConectadoEnHilo.Should().BeFalse();
        }
        finally
        {
            await harness.Stop();
        }
    }

    [Fact]
    public async Task PublicarConsultaCerradaAsync_ConHarnessEnMemoria_PublicaSobreSinPiiNiNotaInterna()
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

            var consultaId = UuidV7.Nuevo(_ahoraUtc);
            var solicitanteId = UuidV7.Nuevo(_ahoraUtc);
            var referenciaId = UuidV7.Nuevo(_ahoraUtc);

            var evento = new ConsultaCerradaEvento(
                consultaId,
                solicitanteId,
                _actorId,
                TipoReferenciaConsulta.Beca,
                referenciaId,
                _programaId,
                EstadoConsulta.Respondida,
                tieneNotaInterna: true,
                versionConsulta: 3,
                fechaCierreUtc: _ahoraUtc);

            // Act
            await publicador.PublicarConsultaCerradaAsync(evento);

            // Assert
            (await harness.Published.Any<EventoIntegracion<ConsultaCerradaPayload>>()).Should().BeTrue();
            var sobre = harness.Published.Select<EventoIntegracion<ConsultaCerradaPayload>>()
                .Single().Context.Message;

            sobre.EventId.Should().Be(evento.EventId);
            sobre.Producer.Should().Be("ms-plt");
            sobre.AggregateId.Should().Be(consultaId);
            sobre.AggregateVersion.Should().Be(3);
            sobre.AccionEsperada.Should().Be("REGISTRAR_CIERRE_CONSULTA");
            sobre.Payload.UsuarioSolicitanteId.Should().Be(solicitanteId);
            sobre.Payload.UsuarioCierreId.Should().Be(_actorId);
            sobre.Payload.TipoReferencia.Should().Be("BECA");
            sobre.Payload.EstadoAnterior.Should().Be("RESPONDIDA");
            sobre.Payload.EstadoActual.Should().Be("CERRADA");
            sobre.Payload.TieneNotaInterna.Should().BeTrue();
            sobre.Payload.FechaCierreUtc.Should().Be(new DateTimeOffset(2026, 12, 15, 22, 45, 0, TimeSpan.Zero));
        }
        finally
        {
            await harness.Stop();
        }
    }

    [Fact]
    public async Task PublicarEventosPeriodoAcademico_ConHarnessEnMemoria_PublicaSobresCreadoYActualizado()
    {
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

            var periodoId = UuidV7.Nuevo(_ahoraUtc);
            var creado = new PeriodoAcademicoCreadoEvento(
                periodoId,
                "2026-1",
                "Primer Semestre 2026",
                1,
                new DateOnly(2026, 1, 15),
                new DateOnly(2026, 7, 15),
                EstadoPeriodo.Programado,
                esActual: false,
                _actorId,
                _ahoraUtc);

            var actualizado = new PeriodoAcademicoActualizadoEvento(
                periodoId,
                new SnapshotPeriodoAcademico(
                    "2026-1",
                    "Primer Semestre 2026",
                    1,
                    new DateOnly(2026, 1, 15),
                    new DateOnly(2026, 7, 15),
                    EstadoPeriodo.Vigente,
                    EsActual: true),
                new SnapshotPeriodoAcademico(
                    "2026-1",
                    "Primer Semestre 2026",
                    1,
                    new DateOnly(2026, 1, 15),
                    new DateOnly(2026, 8, 15),
                    EstadoPeriodo.Vigente,
                    EsActual: true),
                "Extensión por universidad aliada",
                _actorId,
                _ahoraUtc.AddMinutes(10),
                version: 3);

            await publicador.PublicarPeriodoAcademicoCreadoAsync(creado);
            await publicador.PublicarPeriodoAcademicoActualizadoAsync(actualizado);

            (await harness.Published.Any<EventoIntegracion<PeriodoAcademicoCreadoPayload>>()).Should().BeTrue();
            (await harness.Published.Any<EventoIntegracion<PeriodoAcademicoActualizadoPayload>>()).Should().BeTrue();

            var sobreCreado = harness.Published.Select<EventoIntegracion<PeriodoAcademicoCreadoPayload>>()
                .Single().Context.Message;
            sobreCreado.Producer.Should().Be("ms-plt");
            sobreCreado.AggregateId.Should().Be(periodoId);
            sobreCreado.Payload.Codigo.Should().Be("2026-1");
            sobreCreado.Payload.Estado.Should().Be("PROGRAMADO");

            var sobreActualizado = harness.Published.Select<EventoIntegracion<PeriodoAcademicoActualizadoPayload>>()
                .Single().Context.Message;
            sobreActualizado.AggregateVersion.Should().Be(3);
            sobreActualizado.Payload.EstadoAntes.FechaFin.Should().Be(new DateOnly(2026, 7, 15));
            sobreActualizado.Payload.EstadoDespues.FechaFin.Should().Be(new DateOnly(2026, 8, 15));
            sobreActualizado.Payload.Motivo.Should().Be("Extensión por universidad aliada");
        }
        finally
        {
            await harness.Stop();
        }
    }

    [Fact]
    public async Task PublicarPeriodoAcademicoActivadoAsync_ConHarnessEnMemoria_PublicaSobreCompleto()
    {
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

            var salienteId = UuidV7.Nuevo(_ahoraUtc);
            var entranteId = UuidV7.Nuevo(_ahoraUtc.AddSeconds(1));
            var evento = new PeriodoAcademicoActivadoEvento(
                entranteId,
                "2026-2",
                "Segundo Semestre 2026",
                2,
                salienteId,
                "2026-1",
                _actorId,
                _ahoraUtc,
                versionEntrante: 2);

            await publicador.PublicarPeriodoAcademicoActivadoAsync(evento);

            (await harness.Published.Any<EventoIntegracion<PeriodoAcademicoActivadoPayload>>()).Should().BeTrue();
            var sobre = harness.Published.Select<EventoIntegracion<PeriodoAcademicoActivadoPayload>>()
                .Single().Context.Message;

            sobre.EventId.Should().Be(evento.EventId);
            sobre.Producer.Should().Be("ms-plt");
            sobre.AggregateId.Should().Be(entranteId);
            sobre.AggregateVersion.Should().Be(2);
            sobre.AccionEsperada.Should().Be("REGISTRAR_AUDITORIA_PERIODO_ACTIVADO");
            sobre.Payload.PeriodoEntranteId.Should().Be(entranteId);
            sobre.Payload.CodigoEntrante.Should().Be("2026-2");
            sobre.Payload.PeriodoSalienteId.Should().Be(salienteId);
            sobre.Payload.CodigoSaliente.Should().Be("2026-1");
            sobre.Payload.ActorId.Should().Be(_actorId);
            sobre.Payload.FechaUtc.Should().Be(new DateTimeOffset(2026, 12, 15, 22, 45, 0, TimeSpan.Zero));
        }
        finally
        {
            await harness.Stop();
        }
    }
}
