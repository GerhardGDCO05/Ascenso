using System.Text.Json;
using Ascenso.Contratos.Auditoria;
using Ascenso.Plataforma.Application.Auditoria.Eventos;
using Ascenso.Plataforma.Application.Auditoria.Interfaces;
using Ascenso.Plataforma.Application.Interfaces;
using Ascenso.Plataforma.Infrastructure;
using Ascenso.Plataforma.Infrastructure.Adapters.Auditoria;
using FluentAssertions;
using MassTransit;
using MassTransit.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Ascenso.Plataforma.IntegrationTests.Mensajeria;

public sealed class PublicadorAuditoriaMassTransitTests
{
    [Theory]
    [InlineData(true, typeof(PublicadorAuditoriaMassTransit))]
    [InlineData(false, typeof(PublicadorAuditoriaSinOperacion))]
    public void AgregarInfraestructura_SeleccionaPublicadorSegunMensajeria(bool habilitada, Type tipo)
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Mensajeria:Habilitada"] = habilitada ? "true" : "false"
            })
            .Build();
        var servicios = new ServiceCollection()
            .AgregarInfraestructuraPlataforma("Host=localhost;Database=sin_conexion", configuracion);

        servicios.Single(s => s.ServiceType == typeof(IPublicadorAuditoria)).ImplementationType.Should().Be(tipo);
    }

    [Theory]
    [InlineData("ROL_PERMISOS_ACTUALIZADO", "Rol")]
    [InlineData("USUARIO_INTERNO_CREADO", "Usuario")]
    [InlineData("USUARIO_INTERNO_ROLES_ACTUALIZADOS", "Usuario")]
    [InlineData("USUARIO_INTERNO_ACTIVADO", "Usuario")]
    [InlineData("USUARIO_INTERNO_DESACTIVADO", "Usuario")]
    [InlineData("PERIODO_ACADEMICO_CREADO", "PERIODO_ACADEMICO")]
    [InlineData("PERIODO_ACADEMICO_ACTIVADO", "PERIODO_ACADEMICO")]
    [InlineData("PERIODO_ACADEMICO_ACTUALIZADO", "PERIODO_ACADEMICO")]
    [InlineData("PERIODO_ACADEMICO_ELIMINADO", "PERIODO_ACADEMICO")]
    public async Task PublicarEventoAsync_ConAccionAdministrativa_EmiteDecisionSinDetallePrivado(string accion, string entidad)
    {
        var evento = new EventoAuditoriaPlataforma(Guid.NewGuid(), accion, entidad, Guid.NewGuid(),
            Guid.NewGuid(), """{"email":"privado@example.test","token":"secreto"}""", DateTimeOffset.UtcNow, Guid.NewGuid(), 4,
            accion == "PERIODO_ACADEMICO_ACTUALIZADO" ? "Prórroga del cierre." : null);
        var usuario = Substitute.For<IUsuarioActual>();
        usuario.UsuarioId.Returns(evento.UsuarioActorId);
        usuario.Roles.Returns(["EXIGE_2FA", "DIRECCION"]);
        usuario.NombreAuditoria.Returns("Responsable de prueba");

        await using var proveedor = new ServiceCollection()
            .AddMassTransitTestHarness()
            .AddSingleton(usuario)
            .AddScoped<PublicadorAuditoriaMassTransit>()
            .BuildServiceProvider(true);
        var arnes = proveedor.GetRequiredService<ITestHarness>();
        await arnes.Start();
        try
        {
            await using var scope = proveedor.CreateAsyncScope();
            var publicador = scope.ServiceProvider.GetRequiredService<PublicadorAuditoriaMassTransit>();
            await publicador.PublicarEventoAsync(evento);

            (await arnes.Published.Any<EventoIntegracion<DecisionAuditable>>()).Should().BeTrue();
            var sobre = arnes.Published.Select<EventoIntegracion<DecisionAuditable>>().Single().Context.Message;
            sobre.Producer.Should().Be("ms-plt");
            sobre.EventId.Should().Be(evento.EventId);
            sobre.CorrelationId.Should().Be(evento.CorrelationId.GetValueOrDefault());
            sobre.AggregateId.Should().Be(evento.EntidadId);
            sobre.AggregateVersion.Should().Be(4);
            sobre.Payload.TipoAccion.Should().Be("ADMINISTRACION");
            sobre.Payload.UsuarioAutorId.Should().Be(evento.UsuarioActorId);
            sobre.Payload.RolAutor.Should().Be("DIRECCION");
            sobre.Payload.NombreAutor.Should().Be("Responsable de prueba");
            sobre.Payload.EntidadAfectada.Should().Be(entidad);
            sobre.Payload.EstadoNuevo.Should().Be(accion);
            sobre.Payload.MotivoJustificado.Should().NotBeNullOrWhiteSpace();
            if (evento.Motivo is not null)
            {
                sobre.Payload.MotivoJustificado.Should().Be(evento.Motivo);
            }

            JsonSerializer.Serialize(sobre).Should().NotContain("privado@example.test").And.NotContain("secreto");
        }
        finally
        {
            await arnes.Stop();
        }
    }
}
