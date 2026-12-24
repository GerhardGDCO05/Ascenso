using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Plataforma.Api.Controllers.v1;
using Ascenso.Plataforma.Api.Seguridad;
using Ascenso.Plataforma.Application.Auditoria.Eventos;
using Ascenso.Plataforma.Application.Auditoria.Interfaces;
using Ascenso.Plataforma.Application.Rbac.DTOs;
using Ascenso.Plataforma.Domain.Identidad.Agregados;
using Ascenso.Plataforma.Domain.Identidad.Entidades;
using Ascenso.Plataforma.Domain.Identidad.Enums;
using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Domain.Rbac.Eventos;
using Ascenso.Plataforma.Domain.Rbac.Servicios;
using Ascenso.Plataforma.Infrastructure.Persistence.Semilla;
using Ascenso.Plataforma.IntegrationTests.Compartido;
using Ascenso.Plataforma.IntegrationTests.Persistencia;
using FluentAssertions;
using NSubstitute;

namespace Ascenso.Plataforma.IntegrationTests.Controllers;

[Collection(ColeccionPostgreSql.Nombre)]
public sealed class RolesControllerTests
{
    private static readonly DateTimeOffset _ahoraUtc = new(2026, 12, 15, 22, 50, 0, TimeSpan.Zero);
    private static readonly Guid _actorDireccionId = Guid.Parse("01950000-0000-7000-8000-000000009401");
    private static readonly Guid _actorFinanzasId = Guid.Parse("01950000-0000-7000-8000-000000009402");
    private static readonly Guid _actorComiteId = Guid.Parse("01950000-0000-7000-8000-000000009403");

    private readonly PostgreSqlFixture _pgFixture;

    public RolesControllerTests(PostgreSqlFixture pgFixture)
    {
        _pgFixture = pgFixture;
    }

    [Fact]
    public async Task GetPermisosYRoles_Con2FaYPermisoRolesGestionar_RetornaCatalogoYSemilla200Ok()
    {
        // Arrange
        using var fabrica = await CrearFabricaConPostgresYSemillaAsync();
        using var cliente = CrearClienteDireccionCon2Fa(fabrica);

        // Act
        var respPermisos = await cliente.GetAsync("/api/v1/permisos");
        var respRoles = await cliente.GetAsync("/api/v1/roles");

        // Assert
        respPermisos.StatusCode.Should().Be(HttpStatusCode.OK);
        var permisos = await respPermisos.Content.ReadFromJsonAsync<List<PermisoDto>>();
        permisos.Should().NotBeNull();
        permisos!.Should().HaveCount(38);

        respRoles.StatusCode.Should().Be(HttpStatusCode.OK);
        var roles = await respRoles.Content.ReadFromJsonAsync<List<RolResumenDto>>();
        roles.Should().NotBeNull();
        roles!.Should().Contain(r => r.Codigo == CatalogoRbacSistema.RolDireccion && r.EsSistema);
    }

    [Fact]
    public async Task PostRol_Con2FaYPermisoRolesGestionar_Retorna201YSincronizaKeycloakYPublicaEventos()
    {
        // Arrange
        var keycloakSpy = Substitute.For<ISincronizadorRolesKeycloak>();
        var auditoriaSpy = Substitute.For<IPublicadorAuditoria>();
        var eventosSpy = Substitute.For<IPublicadorEventosPlataforma>();

        using var fabrica = await CrearFabricaConPostgresYSemillaAsync(keycloakSpy, auditoriaSpy, eventosSpy);
        using var cliente = CrearClienteDireccionCon2Fa(fabrica);

        var request = new CrearRolRequest(
            Codigo: "ASISTENTE_SEGUIMIENTO_HTTP",
            Nombre: "Asistente Seguimiento HTTP",
            Descripcion: "Creado desde API REST PBAC+2FA",
            Exige2FA: true,
            PermisosCodigos:
            [
                CatalogoRbacSistema.PermisoConvocatoriasLeer,
                CatalogoRbacSistema.PermisoMensajeriaAtenderBecas
            ]);

        // Act
        var respuesta = await cliente.PostAsJsonAsync("/api/v1/roles", request);

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.Created);
        var creado = await respuesta.Content.ReadFromJsonAsync<RolDto>();
        creado.Should().NotBeNull();
        creado!.Codigo.Should().Be("ASISTENTE_SEGUIMIENTO_HTTP");
        creado.Version.Should().Be(1);
        creado.Exige2FA.Should().BeTrue();
        creado.EsSistema.Should().BeFalse();

        await keycloakSpy.Received(1).SincronizarRolAsync(
            Arg.Is<SolicitudSincronizacionRolKeycloak>(s =>
                s.CodigoRol == "ASISTENTE_SEGUIMIENTO_HTTP"
                && s.Exige2FA
                && s.PermisosCodigos.Count == 2),
            Arg.Any<CancellationToken>());

        await auditoriaSpy.Received(1).PublicarEventoAsync(
            Arg.Is<EventoAuditoriaPlataforma>(e =>
                e.Accion == "ROL_PERMISOS_ACTUALIZADO"
                && e.EntidadId == creado.Id
                && e.UsuarioActorId == _actorDireccionId),
            Arg.Any<CancellationToken>());

        await eventosSpy.Received(1).PublicarRolPermisosActualizadoAsync(
            Arg.Is<RolPermisosActualizadoEvento>(e =>
                e.RolId == creado.Id
                && e.TipoOperacion == RolPermisosActualizadoEvento.OperacionCreado),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EndpointsRbac_SinSegundoFactor2Fa_Retornan401SegundoFactorRequerido()
    {
        // Arrange
        using var fabrica = await CrearFabricaConPostgresYSemillaAsync();
        using var clienteSin2Fa = PlataformaWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            _actorDireccionId,
            roles: [CatalogoRbacSistema.RolDireccion],
            permisos: [PoliticasPermisosPlataforma.PermisoRolesGestionar],
            claimsAdicionales: [new KeyValuePair<string, string>("amr", "pwd")]);

        // Act
        var respuesta = await clienteSin2Fa.PostAsJsonAsync(
            "/api/v1/roles",
            new CrearRolRequest(null, "Sin 2FA", "Rechazado", false, [CatalogoRbacSistema.PermisoConvocatoriasLeer]));

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        using var json = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("codigo").GetString().Should().Be("SEGUNDO_FACTOR_REQUERIDO");
    }

    [Theory]
    [InlineData(CatalogoRbacSistema.RolAdminFinanciero, CatalogoRbacSistema.PermisoDesembolsosConfirmar)]
    [InlineData(CatalogoRbacSistema.RolMiembroComite, CatalogoRbacSistema.PermisoEvaluacionesRegistrarPropia)]
    public async Task EndpointsRbac_UsuarioCon2FaYSinPermisoRolesGestionar_Retorna403Forbidden(
        string rolCodigo,
        string permisoPropio)
    {
        // Arrange
        using var fabrica = await CrearFabricaConPostgresYSemillaAsync();
        var actorId = rolCodigo == CatalogoRbacSistema.RolAdminFinanciero
            ? _actorFinanzasId
            : _actorComiteId;

        using var cliente = PlataformaWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            actorId,
            roles: [rolCodigo],
            permisos: [permisoPropio],
            claimsAdicionales: [new KeyValuePair<string, string>("amr", "totp")]);

        // Act
        var respCrear = await cliente.PostAsJsonAsync(
            "/api/v1/roles",
            new CrearRolRequest(null, "Intento No Autorizado", "Sin permiso", true, [CatalogoRbacSistema.PermisoConvocatoriasLeer]));
        var respListar = await cliente.GetAsync("/api/v1/roles");

        // Assert
        respCrear.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        respListar.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task PostRol_SinPermisosONombreDuplicado_Retorna400Y409Respectivamente()
    {
        // Arrange
        using var fabrica = await CrearFabricaConPostgresYSemillaAsync();
        using var cliente = CrearClienteDireccionCon2Fa(fabrica);

        // Act
        var respVacio = await cliente.PostAsJsonAsync(
            "/api/v1/roles",
            new CrearRolRequest("ROL_SIN_PERMISOS_HTTP", "Rol Sin Permisos HTTP", "Inválido", false, []));

        var respDuplicado = await cliente.PostAsJsonAsync(
            "/api/v1/roles",
            new CrearRolRequest("DIRECCION_DUPLICADA", "Dirección", "Ya existe", true, [CatalogoRbacSistema.PermisoConvocatoriasLeer]));

        // Assert
        respVacio.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        using var jsonVacio = JsonDocument.Parse(await respVacio.Content.ReadAsStringAsync());
        jsonVacio.RootElement.GetProperty("codigo").GetString().Should().Be("PERMISOS_REQUERIDOS");

        respDuplicado.StatusCode.Should().Be(HttpStatusCode.Conflict);
        using var jsonDup = JsonDocument.Parse(await respDuplicado.Content.ReadAsStringAsync());
        jsonDup.RootElement.GetProperty("codigo").GetString().Should().Be("ROL_DUPLICADO");
    }

    [Fact]
    public async Task PutRol_ConVersionObsoletaRetorna409ConcurrencyConflictYConActualRetorna200Ok()
    {
        // Arrange
        using var fabrica = await CrearFabricaConPostgresYSemillaAsync();
        using var cliente = CrearClienteDireccionCon2Fa(fabrica);

        var creacion = await cliente.PostAsJsonAsync(
            "/api/v1/roles",
            new CrearRolRequest(
                "ROL_EDICION_HTTP",
                "Rol Edición HTTP",
                "Inicial",
                true,
                [CatalogoRbacSistema.PermisoConvocatoriasLeer]));

        var rolCreado = (await creacion.Content.ReadFromJsonAsync<RolDto>())!;

        // Act - versión obsoleta
        var respObsoleta = await cliente.PutAsJsonAsync(
            $"/api/v1/roles/{rolCreado.Id}",
            new ActualizarRolRequest(
                "Rol Edición HTTP Modificado",
                "Versión obsoleta",
                true,
                [CatalogoRbacSistema.PermisoConvocatoriasLeer],
                VersionEsperada: 99));

        // Act - versión correcta
        var respValida = await cliente.PutAsJsonAsync(
            $"/api/v1/roles/{rolCreado.Id}",
            new ActualizarRolRequest(
                "Rol Edición HTTP v2",
                "Actualización válida",
                true,
                [CatalogoRbacSistema.PermisoConvocatoriasLeer, CatalogoRbacSistema.PermisoProgramasLeer],
                VersionEsperada: 1));

        // Assert
        respObsoleta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        using var jsonObsoleta = JsonDocument.Parse(await respObsoleta.Content.ReadAsStringAsync());
        jsonObsoleta.RootElement.GetProperty("codigo").GetString().Should().Be("CONCURRENCY_CONFLICT");

        respValida.StatusCode.Should().Be(HttpStatusCode.OK);
        var actualizado = await respValida.Content.ReadFromJsonAsync<RolDto>();
        actualizado!.Version.Should().Be(2);
        actualizado.Nombre.Should().Be("Rol Edición HTTP v2");
        actualizado.PermisosCodigos.Should().Equal(
            CatalogoRbacSistema.PermisoConvocatoriasLeer,
            CatalogoRbacSistema.PermisoProgramasLeer);
    }

    [Fact]
    public async Task DeleteRol_SobreRolSistemaRetorna409YSobreRolPersonalizadoRetorna204NoContent()
    {
        // Arrange
        using var fabrica = await CrearFabricaConPostgresYSemillaAsync();
        using var cliente = CrearClienteDireccionCon2Fa(fabrica);

        var roles = (await cliente.GetFromJsonAsync<List<RolResumenDto>>("/api/v1/roles"))!;
        var direccion = roles.Single(r => r.Codigo == CatalogoRbacSistema.RolDireccion);

        var respCreacion = await cliente.PostAsJsonAsync(
            "/api/v1/roles",
            new CrearRolRequest(
                "ROL_BORRABLE_HTTP",
                "Rol Borrable HTTP",
                "Temporal",
                false,
                [CatalogoRbacSistema.PermisoConvocatoriasLeer]));
        var creado = (await respCreacion.Content.ReadFromJsonAsync<RolDto>())!;

        // Act
        var respEliminarSistema = await cliente.DeleteAsync($"/api/v1/roles/{direccion.Id}");
        var respEliminarPersonalizado = await cliente.DeleteAsync($"/api/v1/roles/{creado.Id}");
        var respConsultarEliminado = await cliente.GetAsync($"/api/v1/roles/{creado.Id}");

        // Assert
        respEliminarSistema.StatusCode.Should().Be(HttpStatusCode.Conflict);
        using var jsonSistema = JsonDocument.Parse(await respEliminarSistema.Content.ReadAsStringAsync());
        jsonSistema.RootElement.GetProperty("codigo").GetString().Should().Be("ROL_SISTEMA_PROTEGIDO");

        respEliminarPersonalizado.StatusCode.Should().Be(HttpStatusCode.NoContent);
        respConsultarEliminado.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GetRoles_ConPermisoUsuariosAsignarRoles_Retorna200PeroBloqueaMutaciones403()
    {
        // Arrange
        using var fabrica = await CrearFabricaConPostgresYSemillaAsync();
        using var cliente = PlataformaWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            _actorDireccionId,
            roles: ["GESTOR_USUARIOS_TEST"],
            permisos: [PoliticasPermisosPlataforma.PermisoUsuariosAsignarRoles],
            claimsAdicionales: [new KeyValuePair<string, string>("amr", "totp")]);

        // Act
        var respListar = await cliente.GetAsync("/api/v1/roles");
        var respCrear = await cliente.PostAsJsonAsync(
            "/api/v1/roles",
            new CrearRolRequest(null, "Sin Permiso Crear", "Bloqueado", true, [CatalogoRbacSistema.PermisoConvocatoriasLeer]));

        // Assert
        respListar.StatusCode.Should().Be(HttpStatusCode.OK);
        respCrear.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task DeleteRol_ConUsuarioAsignado_Retorna409RolEnUso()
    {
        // Arrange
        using var fabrica = await CrearFabricaConPostgresYSemillaAsync();
        using var cliente = CrearClienteDireccionCon2Fa(fabrica);

        var respCreacion = await cliente.PostAsJsonAsync(
            "/api/v1/roles",
            new CrearRolRequest(
                "ROL_EN_USO_HTTP",
                "Rol En Uso HTTP",
                "Asignado a un usuario",
                false,
                [CatalogoRbacSistema.PermisoConvocatoriasLeer]));
        var rolCreado = (await respCreacion.Content.ReadFromJsonAsync<RolDto>())!;

        await using (var ctx = _pgFixture.CrearContexto())
        {
            var rol = (await ctx.Roles.FindAsync(rolCreado.Id))!;
            var persona = Persona.Crear(
                Guid.Parse("01950000-0000-7000-8000-000000009481"),
                "Carlos",
                "Ruiz",
                "carlos.rolenuso@ascenso.edu",
                null,
                null,
                null,
                _ahoraUtc,
                _actorDireccionId);
            var usuario = Usuario.RegistrarInterno(
                Guid.Parse("01950000-0000-7000-8000-000000009482"),
                persona,
                TipoUsuario.Interno,
                solicitar2FA: false,
                [new SolicitudAsignacionRol(rol)],
                [],
                _actorDireccionId,
                _ahoraUtc);
            await ctx.Personas.AddAsync(persona);
            await ctx.Usuarios.AddAsync(usuario);
            await ctx.GuardarCambiosAsync();
        }

        // Act
        var respEliminar = await cliente.DeleteAsync($"/api/v1/roles/{rolCreado.Id}");

        // Assert
        respEliminar.StatusCode.Should().Be(HttpStatusCode.Conflict);
        using var json = JsonDocument.Parse(await respEliminar.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("codigo").GetString().Should().Be("ROL_EN_USO");
    }

    private async Task<PlataformaWebApplicationFactory> CrearFabricaConPostgresYSemillaAsync(
        ISincronizadorRolesKeycloak? keycloak = null,
        IPublicadorAuditoria? auditoria = null,
        IPublicadorEventosPlataforma? eventos = null)
    {
        await using var ctx = _pgFixture.CrearContexto();
        await InicializadorSemillaRbac.SembrarAsync(ctx);

        var reloj = new FakeTimeProvider(_ahoraUtc);

        return PlataformaWebApplicationFactory.Crear(
            _pgFixture.CadenaConexion,
            reloj,
            servicios =>
            {
                PlataformaWebApplicationFactory.ReemplazarServicio(
                    servicios,
                    keycloak ?? Substitute.For<ISincronizadorRolesKeycloak>());
                PlataformaWebApplicationFactory.ReemplazarServicio(
                    servicios,
                    auditoria ?? Substitute.For<IPublicadorAuditoria>());
                PlataformaWebApplicationFactory.ReemplazarServicio(
                    servicios,
                    eventos ?? Substitute.For<IPublicadorEventosPlataforma>());
            });
    }

    private static HttpClient CrearClienteDireccionCon2Fa(PlataformaWebApplicationFactory fabrica)
        => PlataformaWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            _actorDireccionId,
            roles: [CatalogoRbacSistema.RolDireccion],
            permisos: [PoliticasPermisosPlataforma.PermisoRolesGestionar],
            claimsAdicionales: [new KeyValuePair<string, string>("amr", "totp")]);
}
