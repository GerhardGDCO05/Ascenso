using Ascenso.Plataforma.Application.IntegracionEventos;
using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Identidad.Enums;
using Ascenso.Plataforma.Domain.Identidad.Eventos;
using Ascenso.Plataforma.Domain.Interfaces;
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
}
