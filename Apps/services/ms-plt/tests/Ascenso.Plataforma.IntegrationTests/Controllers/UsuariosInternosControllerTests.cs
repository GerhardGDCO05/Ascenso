using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Plataforma.Api.Controllers.v1;
using Ascenso.Plataforma.Api.Seguridad;
using Ascenso.Plataforma.Application.Auditoria.Eventos;
using Ascenso.Plataforma.Application.Auditoria.Interfaces;
using Ascenso.Plataforma.Application.Identidad.DTOs;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Identidad.Enums;
using Ascenso.Plataforma.Domain.Identidad.Eventos;
using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Domain.Rbac.Servicios;
using Ascenso.Plataforma.Infrastructure.Persistence.Semilla;
using Ascenso.Plataforma.IntegrationTests.Compartido;
using Ascenso.Plataforma.IntegrationTests.Persistencia;
using FluentAssertions;
using NSubstitute;

namespace Ascenso.Plataforma.IntegrationTests.Controllers;

[Collection(ColeccionPostgreSql.Nombre)]
public sealed class UsuariosInternosControllerTests
{
    private static readonly DateTimeOffset _ahoraUtc = new(2026, 12, 15, 23, 35, 0, TimeSpan.Zero);
    private static readonly Guid _actorAdminId = Guid.Parse("01950000-0000-7000-8000-000000009901");
    private static readonly Guid _actorFinanzasId = Guid.Parse("01950000-0000-7000-8000-000000009902");
    private static readonly Guid _actorComiteId = Guid.Parse("01950000-0000-7000-8000-000000009903");
    private static readonly Guid _programaA = Guid.Parse("01950000-0000-7000-8000-00000000A101");
    private static readonly Guid _programaB = Guid.Parse("01950000-0000-7000-8000-00000000A102");

    private readonly PostgreSqlFixture _pgFixture;

    public UsuariosInternosControllerTests(PostgreSqlFixture pgFixture)
    {
        _pgFixture = pgFixture;
    }

    [Fact]
    public async Task PostUsuarioInterno_Con2FaYPermisoAsignacionRoles_Retorna201CreaEnBdSincronizaKeycloakYPublicaEventos()
    {
        // Arrange
        var keycloakSpy = Substitute.For<ISincronizadorUsuariosKeycloak>();
        keycloakSpy.CrearUsuarioAsync(Arg.Any<SolicitudCreacionUsuarioKeycloak>(), Arg.Any<CancellationToken>())
            .Returns(new ResultadoUsuarioKeycloak("kc-http-sub-1001"));
        var validadorSpy = Substitute.For<IValidadorProgramasClient>();
        var auditoriaSpy = Substitute.For<IPublicadorAuditoria>();
        var eventosSpy = Substitute.For<IPublicadorEventosPlataforma>();

        using var fabrica = await CrearFabricaConPostgresYSemillaAsync(keycloakSpy, validadorSpy, auditoriaSpy, eventosSpy);
        using var cliente = CrearClienteAdminCon2Fa(fabrica);

        var request = new RegistrarUsuarioInternoRequest(
            Nombres: "Gabriela",
            Apellidos: "Morales",
            Email: "gabriela.morales@ascenso.org",
            TipoUsuario: TipoUsuario.Interno,
            Solicitar2FA: false,
            Asignaciones:
            [
                new AsignacionRolSolicitudDto(CatalogoRbacSistema.RolCoordinadorPrograma, [_programaA, _programaB])
            ]);

        // Act
        var respuesta = await cliente.PostAsJsonAsync("/api/v1/usuarios-internos", request);

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.Created);
        var creado = await respuesta.Content.ReadFromJsonAsync<UsuarioInternoDto>();
        creado.Should().NotBeNull();
        creado!.EmailLogin.Should().Be("gabriela.morales@ascenso.org");
        creado.Estado.Should().Be("PENDIENTE_ACTIVACION");
        creado.Requiere2FA.Should().BeTrue();
        creado.KeycloakSubjectId.Should().Be("kc-http-sub-1001");
        creado.ProgramaIds.Should().Equal(_programaA, _programaB);

        await validadorSpy.Received(1).ValidarExistenciaProgramasAsync(
            Arg.Is<IReadOnlyCollection<Guid>>(p => p.Contains(_programaA) && p.Contains(_programaB)),
            Arg.Any<CancellationToken>());

        await keycloakSpy.Received(1).CrearUsuarioAsync(
            Arg.Is<SolicitudCreacionUsuarioKeycloak>(s =>
                s.Email == "gabriela.morales@ascenso.org"
                && s.Requiere2FA
                && s.ProgramaIds.Count == 2),
            Arg.Any<CancellationToken>());

        await auditoriaSpy.Received(1).PublicarEventoAsync(
            Arg.Is<EventoAuditoriaPlataforma>(e =>
                e.Accion == "USUARIO_INTERNO_CREADO"
                && e.EntidadId == creado.Id),
            Arg.Any<CancellationToken>());

        await eventosSpy.Received(1).PublicarUsuarioInternoCreadoAsync(
            Arg.Is<UsuarioInternoCreadoEvento>(e => e.UsuarioId == creado.Id && e.Requiere2FA),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EndpointsUsuariosInternos_Sin2Fa_Retorna401SegundoFactorRequerido()
    {
        // Arrange
        using var fabrica = await CrearFabricaConPostgresYSemillaAsync();
        using var clienteSin2Fa = PlataformaWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            _actorAdminId,
            roles: [CatalogoRbacSistema.RolDireccion],
            permisos: [PoliticasPermisosPlataforma.PermisoUsuariosAsignarRoles],
            claimsAdicionales: [new KeyValuePair<string, string>("amr", "pwd")]);

        // Act
        var respuesta = await clienteSin2Fa.GetAsync("/api/v1/usuarios-internos");

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        using var json = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("codigo").GetString().Should().Be("SEGUNDO_FACTOR_REQUERIDO");
    }

    [Theory]
    [InlineData(CatalogoRbacSistema.RolAdminFinanciero, CatalogoRbacSistema.PermisoDesembolsosConfirmar)]
    [InlineData(CatalogoRbacSistema.RolMiembroComite, CatalogoRbacSistema.PermisoEvaluacionesRegistrarPropia)]
    public async Task EndpointsUsuariosInternos_SinPermisoAsignarRoles_Retorna403Forbidden(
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
        var respListar = await cliente.GetAsync("/api/v1/usuarios-internos");
        var respCrear = await cliente.PostAsJsonAsync(
            "/api/v1/usuarios-internos",
            new RegistrarUsuarioInternoRequest(
                "No",
                "Autorizado",
                "no.autorizado@ascenso.org",
                TipoUsuario.Interno,
                true,
                [new AsignacionRolSolicitudDto(CatalogoRbacSistema.RolAdminFinanciero)]));

        // Assert
        respListar.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        respCrear.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task PostUsuarioInterno_DuplicadoSinProgramasOProgramaInexistente_Retorna409Y400Respectivamente()
    {
        // Arrange
        var programaFaltante = Guid.Parse("01950000-0000-7000-8000-000000009999");
        var validadorSpy = Substitute.For<IValidadorProgramasClient>();
        validadorSpy
            .ValidarExistenciaProgramasAsync(
                Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(programaFaltante)),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new ProgramaNoEncontradoException([programaFaltante])));

        using var fabrica = await CrearFabricaConPostgresYSemillaAsync(validadorProgramas: validadorSpy);
        using var cliente = CrearClienteAdminCon2Fa(fabrica);

        var inicial = await cliente.PostAsJsonAsync(
            "/api/v1/usuarios-internos",
            new RegistrarUsuarioInternoRequest(
                "Patricio",
                "Vega",
                "patricio.vega.http@ascenso.org",
                TipoUsuario.Interno,
                true,
                [new AsignacionRolSolicitudDto(CatalogoRbacSistema.RolAdminFinanciero)]));
        inicial.StatusCode.Should().Be(HttpStatusCode.Created);

        // Act - duplicado
        var respDuplicado = await cliente.PostAsJsonAsync(
            "/api/v1/usuarios-internos",
            new RegistrarUsuarioInternoRequest(
                "Patricio",
                "Duplicado",
                "PATRICIO.VEGA.HTTP@ascenso.org",
                TipoUsuario.Interno,
                true,
                [new AsignacionRolSolicitudDto(CatalogoRbacSistema.RolAdminFinanciero)]));

        // Act - coordinador sin programas
        var respSinProgramas = await cliente.PostAsJsonAsync(
            "/api/v1/usuarios-internos",
            new RegistrarUsuarioInternoRequest(
                "Sin",
                "Programas",
                "sin.programas@ascenso.org",
                TipoUsuario.Interno,
                true,
                [new AsignacionRolSolicitudDto(CatalogoRbacSistema.RolCoordinadorPrograma, [])]));

        // Act - programa inexistente en MS-PRG
        var respProgramaInexistente = await cliente.PostAsJsonAsync(
            "/api/v1/usuarios-internos",
            new RegistrarUsuarioInternoRequest(
                "Prog",
                "Faltante",
                "prog.faltante@ascenso.org",
                TipoUsuario.Interno,
                true,
                [new AsignacionRolSolicitudDto(CatalogoRbacSistema.RolCoordinadorPrograma, [programaFaltante])]));

        // Assert
        respDuplicado.StatusCode.Should().Be(HttpStatusCode.Conflict);
        using var jsonDup = JsonDocument.Parse(await respDuplicado.Content.ReadAsStringAsync());
        jsonDup.RootElement.GetProperty("codigo").GetString().Should().Be("USUARIO_DUPLICADO");

        respSinProgramas.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        using var jsonSinProg = JsonDocument.Parse(await respSinProgramas.Content.ReadAsStringAsync());
        jsonSinProg.RootElement.GetProperty("codigo").GetString().Should().Be("ALCANCE_PROGRAMA_REQUERIDO");

        respProgramaInexistente.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        using var jsonFaltante = JsonDocument.Parse(await respProgramaInexistente.Content.ReadAsStringAsync());
        jsonFaltante.RootElement.GetProperty("codigo").GetString().Should().Be("PROGRAMA_NO_ENCONTRADO");
    }

    [Fact]
    public async Task DesactivarYActualizarAsignaciones_ProteccionesConcurrenciaYRevocacion_CumplenReglas()
    {
        // Arrange
        var keycloakSpy = Substitute.For<ISincronizadorUsuariosKeycloak>();
        keycloakSpy.CrearUsuarioAsync(Arg.Any<SolicitudCreacionUsuarioKeycloak>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new ResultadoUsuarioKeycloak(
                $"kc-sub-{callInfo.Arg<SolicitudCreacionUsuarioKeycloak>().UsuarioPlataformaId:N}"));

        using var fabrica = await CrearFabricaConPostgresYSemillaAsync(keycloakSpy);
        using var cliente = CrearClienteAdminCon2Fa(fabrica);

        // Registrar y activar único usuario DIRECCION en BD
        var respDir = await cliente.PostAsJsonAsync(
            "/api/v1/usuarios-internos",
            new RegistrarUsuarioInternoRequest(
                "Único",
                "Director",
                "unico.director.http@ascenso.org",
                TipoUsuario.Interno,
                true,
                [new AsignacionRolSolicitudDto(CatalogoRbacSistema.RolDireccion)]));
        var director = (await respDir.Content.ReadFromJsonAsync<UsuarioInternoDto>())!;

        var respActivarDir = await cliente.PostAsJsonAsync(
            $"/api/v1/usuarios-internos/{director.Id}/activar",
            new ActivarUsuarioInternoRequest(director.Version));
        respActivarDir.StatusCode.Should().Be(HttpStatusCode.OK);
        var directorActivo = (await respActivarDir.Content.ReadFromJsonAsync<UsuarioInternoDto>())!;

        // Intentar desactivar único DIRECCION activo -> 409 ULTIMO_DIRECCION_ACTIVO
        var respUltimoDir = await cliente.PostAsJsonAsync(
            $"/api/v1/usuarios-internos/{directorActivo.Id}/desactivar",
            new DesactivarUsuarioInternoRequest("Intento inválido", directorActivo.Version));

        respUltimoDir.StatusCode.Should().Be(HttpStatusCode.Conflict);
        using var jsonUltimoDir = JsonDocument.Parse(await respUltimoDir.Content.ReadAsStringAsync());
        jsonUltimoDir.RootElement.GetProperty("codigo").GetString().Should().Be("ULTIMO_DIRECCION_ACTIVO");

        // Registrar evaluador, actualizar asignaciones con concurrencia y luego desactivar lógicamente
        var respEval = await cliente.PostAsJsonAsync(
            "/api/v1/usuarios-internos",
            new RegistrarUsuarioInternoRequest(
                "Evaluador",
                "Comité",
                "evaluador.http@ascenso.org",
                TipoUsuario.Interno,
                false,
                [new AsignacionRolSolicitudDto(CatalogoRbacSistema.RolMiembroComite, [_programaA])]));
        var evaluador = (await respEval.Content.ReadFromJsonAsync<UsuarioInternoDto>())!;

        var respObsoleta = await cliente.PutAsJsonAsync(
            $"/api/v1/usuarios-internos/{evaluador.Id}/asignaciones",
            new ActualizarAsignacionesUsuarioRequest(
                true,
                [new AsignacionRolSolicitudDto(CatalogoRbacSistema.RolMiembroComite, [_programaA, _programaB])],
                VersionEsperada: 99));

        respObsoleta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        using var jsonObsoleta = JsonDocument.Parse(await respObsoleta.Content.ReadAsStringAsync());
        jsonObsoleta.RootElement.GetProperty("codigo").GetString().Should().Be("CONCURRENCY_CONFLICT");

        var respAsignacionOk = await cliente.PutAsJsonAsync(
            $"/api/v1/usuarios-internos/{evaluador.Id}/asignaciones",
            new ActualizarAsignacionesUsuarioRequest(
                true,
                [new AsignacionRolSolicitudDto(CatalogoRbacSistema.RolMiembroComite, [_programaA, _programaB])],
                VersionEsperada: evaluador.Version));
        respAsignacionOk.StatusCode.Should().Be(HttpStatusCode.OK);
        var evaluadorV2 = (await respAsignacionOk.Content.ReadFromJsonAsync<UsuarioInternoDto>())!;
        evaluadorV2.ProgramaIds.Should().Equal(_programaA, _programaB);

        // Revocar _programaA dejando solo _programaB y verificar persistencia real vía GET + listado filtrado
        var respRevocarProg = await cliente.PutAsJsonAsync(
            $"/api/v1/usuarios-internos/{evaluador.Id}/asignaciones",
            new ActualizarAsignacionesUsuarioRequest(
                true,
                [new AsignacionRolSolicitudDto(CatalogoRbacSistema.RolMiembroComite, [_programaB])],
                VersionEsperada: evaluadorV2.Version));
        respRevocarProg.StatusCode.Should().Be(HttpStatusCode.OK);
        var evaluadorV3 = (await respRevocarProg.Content.ReadFromJsonAsync<UsuarioInternoDto>())!;

        var recargado = await cliente.GetFromJsonAsync<UsuarioInternoDto>($"/api/v1/usuarios-internos/{evaluador.Id}");
        recargado.Should().NotBeNull();
        recargado!.ProgramaIds.Should().Equal(_programaB);

        var listadoFiltrado = await cliente.GetFromJsonAsync<ListaPaginadaDto<UsuarioInternoResumenDto>>(
            $"/api/v1/usuarios-internos?codigoRol={CatalogoRbacSistema.RolMiembroComite}&programaId={_programaB}");
        listadoFiltrado.Should().NotBeNull();
        listadoFiltrado!.Elementos.Should().Contain(u => u.Id == evaluador.Id);

        var respDesactivarOk = await cliente.PostAsJsonAsync(
            $"/api/v1/usuarios-internos/{evaluadorV3.Id}/desactivar",
            new DesactivarUsuarioInternoRequest("Fin de convenio", evaluadorV3.Version));
        respDesactivarOk.StatusCode.Should().Be(HttpStatusCode.OK);
        var desactivado = (await respDesactivarOk.Content.ReadFromJsonAsync<UsuarioInternoDto>())!;
        desactivado.Estado.Should().Be("INACTIVO");

        // Auto-desactivación usando sub == directorActivo.Id -> 409 AUTO_DESACTIVACION_NO_PERMITIDA
        using var clienteAuto = PlataformaWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            directorActivo.Id,
            roles: [CatalogoRbacSistema.RolDireccion],
            permisos: [PoliticasPermisosPlataforma.PermisoUsuariosAsignarRoles],
            claimsAdicionales: [new KeyValuePair<string, string>("amr", "totp")]);

        var respAuto = await clienteAuto.PostAsJsonAsync(
            $"/api/v1/usuarios-internos/{directorActivo.Id}/desactivar",
            new DesactivarUsuarioInternoRequest("Auto bloqueo", directorActivo.Version));

        respAuto.StatusCode.Should().Be(HttpStatusCode.Conflict);
        using var jsonAuto = JsonDocument.Parse(await respAuto.Content.ReadAsStringAsync());
        jsonAuto.RootElement.GetProperty("codigo").GetString().Should().Be("AUTO_DESACTIVACION_NO_PERMITIDA");

        await keycloakSpy.Received(1).DesactivarUsuarioAsync(
            evaluadorV2.KeycloakSubjectId,
            "evaluador.http@ascenso.org",
            Arg.Any<CancellationToken>());
    }

    private async Task<PlataformaWebApplicationFactory> CrearFabricaConPostgresYSemillaAsync(
        ISincronizadorUsuariosKeycloak? keycloak = null,
        IValidadorProgramasClient? validadorProgramas = null,
        IPublicadorAuditoria? auditoria = null,
        IPublicadorEventosPlataforma? eventos = null)
    {
        await using var ctx = _pgFixture.CrearContexto();
        await InicializadorSemillaRbac.SembrarAsync(ctx);

        var reloj = new FakeTimeProvider(_ahoraUtc);
        var keycloakPorDefecto = keycloak ?? CrearKeycloakPorDefecto();

        return PlataformaWebApplicationFactory.Crear(
            _pgFixture.CadenaConexion,
            reloj,
            servicios =>
            {
                PlataformaWebApplicationFactory.ReemplazarServicio(servicios, keycloakPorDefecto);
                PlataformaWebApplicationFactory.ReemplazarServicio(
                    servicios,
                    validadorProgramas ?? Substitute.For<IValidadorProgramasClient>());
                PlataformaWebApplicationFactory.ReemplazarServicio(
                    servicios,
                    auditoria ?? Substitute.For<IPublicadorAuditoria>());
                PlataformaWebApplicationFactory.ReemplazarServicio(
                    servicios,
                    eventos ?? Substitute.For<IPublicadorEventosPlataforma>());
            });
    }

    private static ISincronizadorUsuariosKeycloak CrearKeycloakPorDefecto()
    {
        var mock = Substitute.For<ISincronizadorUsuariosKeycloak>();
        mock.CrearUsuarioAsync(Arg.Any<SolicitudCreacionUsuarioKeycloak>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new ResultadoUsuarioKeycloak(
                $"kc-sub-{callInfo.Arg<SolicitudCreacionUsuarioKeycloak>().UsuarioPlataformaId:N}"));
        return mock;
    }

    private static HttpClient CrearClienteAdminCon2Fa(PlataformaWebApplicationFactory fabrica)
        => PlataformaWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            _actorAdminId,
            roles: [CatalogoRbacSistema.RolDireccion],
            permisos: [PoliticasPermisosPlataforma.PermisoUsuariosAsignarRoles],
            claimsAdicionales: [new KeyValuePair<string, string>("amr", "totp")]);
}
