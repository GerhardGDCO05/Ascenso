using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Identidad.Agregados;
using Ascenso.Plataforma.Domain.Identidad.Entidades;
using Ascenso.Plataforma.Domain.Identidad.Enums;
using Ascenso.Plataforma.Domain.Rbac.Servicios;
using Ascenso.Plataforma.Infrastructure.Adapters.Keycloak;
using Ascenso.Plataforma.Infrastructure.Persistence.Semilla;
using Ascenso.Plataforma.IntegrationTests.Persistencia;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace Ascenso.Plataforma.IntegrationTests.Adapters;

[Collection(ColeccionPostgreSql.Nombre)]
public sealed class DirectorioComiteKeycloakTests(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task Consultar_DistingueSujetoDeUsuarioLocalYFiltraPorDocumentoExacto()
    {
        await using var db = fixture.CrearContexto();
        await InicializadorSemillaRbac.SembrarAsync(db);
        var rol = await db.Roles.FirstAsync(r => r.Codigo == CatalogoRbacSistema.RolMiembroComite);
        var programa = Guid.NewGuid();
        var sujeto = Guid.NewGuid();
        var ahora = DateTimeOffset.UtcNow;
        var persona = Persona.Crear(Guid.NewGuid(), "Clara", "Rojas", $"{sujeto}@example.com",
            "CEDULA", "12345678", null, ahora, UsuarioSistema.Id);
        var usuario = Usuario.RegistrarInterno(Guid.NewGuid(), persona, TipoUsuario.Interno, false,
            [new SolicitudAsignacionRol(rol, [programa])], [], UsuarioSistema.Id, ahora);
        usuario.VincularKeycloakSubject(sujeto.ToString());
        usuario.Activar(UsuarioSistema.Id, ahora);
        db.Usuarios.Add(usuario);
        await db.SaveChangesAsync();

        using var servidor = WireMockServer.Start();
        servidor.Given(Request.Create().WithPath("/realms/ascenso/protocol/openid-connect/token").UsingPost())
            .RespondWith(Response.Create().WithBodyAsJson(new { access_token = "prueba" }));
        static object Cuenta(Guid id, Guid programaId, bool enabled) => new
        {
            id,
            enabled,
            username = "evaluador.local",
            attributes = new { programa_ids = new[] { programaId } }
        };
        servidor.Given(Request.Create().WithPath("/admin/realms/ascenso/roles/MIEMBRO_COMITE/users").UsingGet())
            .RespondWith(Response.Create().WithBodyAsJson(new[]
            {
                Cuenta(sujeto, programa, true), Cuenta(Guid.NewGuid(), programa, false),
                Cuenta(Guid.NewGuid(), Guid.NewGuid(), true), Cuenta(Guid.NewGuid(), programa, true)
            }));
        servidor.Given(Request.Create().WithPath("/admin/realms/ascenso/roles/COORDINADOR_PROGRAMA/users").UsingGet())
            .RespondWith(Response.Create().WithBodyAsJson(new[] { Cuenta(sujeto, programa, true) }));
        using var cliente = new HttpClient { BaseAddress = new Uri(servidor.Url!) };
        var directorio = new DirectorioComiteKeycloak(cliente, new OpcionesKeycloakAdmin { Habilitado = true }, db);
        (await directorio.ConsultarAsync(programa, null, default)).Should().HaveCount(2);
        (await directorio.ConsultarAsync(programa, "1234567", default)).Should().BeEmpty();
        var encontrada = (await directorio.ConsultarAsync(programa, "12345678", default)).Should().ContainSingle().Which;
        encontrada.SubjectId.Should().Be(sujeto);
        encontrada.Nombre.Should().Be("Clara Rojas");
        encontrada.EsEvaluador.Should().BeTrue();
    }
}
