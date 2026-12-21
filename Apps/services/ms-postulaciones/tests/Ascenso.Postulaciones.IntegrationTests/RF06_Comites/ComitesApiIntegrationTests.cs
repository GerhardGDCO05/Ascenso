using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Ascenso.Postulaciones.Api.Seguridad;
using Ascenso.Postulaciones.Application.Comites.DTOs;
using Ascenso.Postulaciones.Domain.Comites.Agregados;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.IntegrationTests.Compartido;
using FluentAssertions;
using NSubstitute;

namespace Ascenso.Postulaciones.IntegrationTests.RF06_Comites;

// RF-06 (HU 6.1 y HU 37.1): Integración HTTP de ComitesEvaluadoresController — contratos, validación, errores de dominio y matriz PBAC.
public sealed class ComitesApiIntegrationTests : IClassFixture<PostulacionesWebApplicationFactory>
{
    private const string CodigoValidacionFallida = "VALIDACION_FALLIDA";
    private const string RolCoordinador = PoliticasAutorizacionComites.RolCoordinadorPrograma;
    private const string RolMiembroComite = PoliticasAutorizacionAsignaciones.RolMiembroComite;
    private const string RolDireccion = PoliticasAutorizacionAsignaciones.RolDireccion;
    private const string RolAdminFinanciero = "ADMIN_FINANCIERO";
    private const string RolPersonalizadoOcp = "GESTOR_EVALUACION_CUSTOM";
    private const string PermisoGestionarComites = PoliticasAutorizacionComites.PermisoGestionarComites;
    private const string PermisoCalificarEvaluaciones = PoliticasAutorizacionEvaluaciones.PermisoCalificarEvaluaciones;

    private static readonly DateTimeOffset _fechaBaseUtc = new(2026, 11, 29, 15, 0, 0, TimeSpan.Zero);
    private static readonly Guid _idComiteRuta = Guid.Parse("11111111-1111-7111-8111-111111111111");
    private static readonly Guid _idMiembroRuta = Guid.Parse("22222222-2222-7222-8222-222222222222");
    private static readonly Guid _idProgramaRuta = Guid.Parse("33333333-3333-7333-8333-333333333333");
    private static readonly Guid _idConvocatoriaRuta = Guid.Parse("44444444-4444-7444-8444-444444444444");
    private static readonly Guid _idJefaturaRuta = Guid.Parse("55555555-5555-7555-8555-555555555555");
    private static readonly Guid _idEvaluadorRuta = Guid.Parse("66666666-6666-7666-8666-666666666666");

    private const string PayloadCrearValidoJson =
        """{"programaBecaId":"33333333-3333-7333-8333-333333333333","convocatoriaId":"44444444-4444-7444-8444-444444444444","nombre":"Comité Evaluador Beca Excelencia","jefaturaUsuarioId":"55555555-5555-7555-8555-555555555555"}""";

    private const string PayloadAgregarMiembroValidoJson =
        """{"usuarioEvaluadorId":"66666666-6666-7666-8666-666666666666","tipo":"INTERNO"}""";

    private readonly PostulacionesWebApplicationFactory _fabricaBase;

    public ComitesApiIntegrationTests(PostulacionesWebApplicationFactory fabricaBase)
    {
        _fabricaBase = fabricaBase;
    }

    // HU 6.1 (RF-06): Crear un comité válido retorna 201 Created con Location, jefatura como primer miembro activo y persiste una vez.
    [Fact]
    public async Task CrearComiteHttp_ConDatosValidos_Retorna201ConLocationYJefaturaComoPrimerMiembro()
    {
        // Arrange (Stub de repositorio + Mock de unidad de trabajo + reloj fijo)
        var usuarioId = UuidV7.Nuevo();
        var programaId = UuidV7.Nuevo();
        var convocatoriaId = UuidV7.Nuevo();
        var jefaturaId = UuidV7.Nuevo();
        var reloj = new FakeTimeProvider(_fechaBaseUtc);
        var repo = Substitute.For<IComiteEvaluadorRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        repo.ExistePorProgramaYConvocatoriaAsync(programaId, convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(false);

        using var fabrica = _fabricaBase.ConConfiguracion(
            servicios =>
            {
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repo);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, uow);
            },
            reloj);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            usuarioId,
            roles: [RolCoordinador],
            permisos: [PermisoGestionarComites]);

        // Act
        var respuesta = await cliente.PostAsJsonAsync(
            "/api/v1/comites-evaluadores",
            new
            {
                programaBecaId = programaId,
                convocatoriaId,
                nombre = "Comité Evaluador Beca Excelencia 2026-II",
                jefaturaUsuarioId = jefaturaId
            });
        var dto = await respuesta.Content.ReadFromJsonAsync<ComiteEvaluadorDto>();

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.Created);
        respuesta.Headers.Location.Should().NotBeNull();
        dto.Should().NotBeNull();
        respuesta.Headers.Location!.ToString().Should().Contain($"/api/v1/comites-evaluadores/{dto!.Id}");
        dto.ProgramaBecaId.Should().Be(programaId);
        dto.ConvocatoriaId.Should().Be(convocatoriaId);
        dto.Nombre.Should().Be("Comité Evaluador Beca Excelencia 2026-II");
        dto.JefaturaUsuarioId.Should().Be(jefaturaId);
        dto.ConformadoPorUsuarioId.Should().Be(usuarioId);
        dto.FechaConformacion.Should().Be(new DateOnly(2026, 11, 29));
        dto.Activo.Should().BeTrue();
        dto.Version.Should().Be(1);
        dto.Miembros.Should().ContainSingle();
        dto.Miembros[0].UsuarioEvaluadorId.Should().Be(jefaturaId);
        dto.Miembros[0].Tipo.Should().Be("INTERNO");
        dto.Miembros[0].Rol.Should().Be("JEFATURA");
        dto.Miembros[0].Activo.Should().BeTrue();
        dto.Miembros[0].FechaDesvinculacion.Should().BeNull();
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // HU 6.1 (RF-06): Consultar un comité por ID o por programa y convocatoria retorna 200 OK con códigos en mayúsculas.
    [Fact]
    public async Task ObtenerComiteHttp_PorIdYPorProgramaYConvocatoria_Retorna200ConMiembrosYCodigosEnMayusculas()
    {
        // Arrange (Stub de repositorio con comité que contiene jefatura, miembro externo activo y miembro interno desvinculado)
        var usuarioId = UuidV7.Nuevo();
        var comite = ComiteEvaluador.Crear(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            "Comité Consulta Integral",
            UuidV7.Nuevo(),
            _fechaBaseUtc,
            usuarioId);
        var miembroInterno = comite.AgregarMiembro(UuidV7.Nuevo(), TipoEvaluador.Interno, _fechaBaseUtc.AddMinutes(1), usuarioId);
        comite.AgregarMiembro(UuidV7.Nuevo(), TipoEvaluador.Externo, _fechaBaseUtc.AddMinutes(2), usuarioId);
        comite.DesvincularMiembro(miembroInterno.Id, _fechaBaseUtc.AddMinutes(3), usuarioId);

        var repo = Substitute.For<IComiteEvaluadorRepository>();
        repo.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>())
            .Returns(comite);
        repo.ObtenerPorProgramaYConvocatoriaAsync(comite.ProgramaBecaId, comite.ConvocatoriaId, Arg.Any<CancellationToken>())
            .Returns(comite);

        using var fabrica = _fabricaBase.ConConfiguracion(
            servicios => PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repo));
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            usuarioId,
            roles: [RolCoordinador],
            permisos: [PermisoGestionarComites]);

        // Act
        var respPorId = await cliente.GetAsync($"/api/v1/comites-evaluadores/{comite.Id}");
        var jsonPorId = await respPorId.Content.ReadAsStringAsync();
        var dtoPorId = await respPorId.Content.ReadFromJsonAsync<ComiteEvaluadorDto>();

        var respPorPrograma = await cliente.GetAsync(
            $"/api/v1/comites-evaluadores/programas/{comite.ProgramaBecaId}/convocatorias/{comite.ConvocatoriaId}");
        var dtoPorPrograma = await respPorPrograma.Content.ReadFromJsonAsync<ComiteEvaluadorDto>();

        // Assert
        respPorId.StatusCode.Should().Be(HttpStatusCode.OK);
        using var doc = JsonDocument.Parse(jsonPorId);
        doc.RootElement.GetProperty("miembros").GetArrayLength().Should().Be(3);

        dtoPorId.Should().NotBeNull();
        dtoPorId!.Id.Should().Be(comite.Id);
        dtoPorId.Miembros.Should().Contain(m => m.Rol == "JEFATURA" && m.Tipo == "INTERNO" && m.Activo);
        dtoPorId.Miembros.Should().Contain(m =>
            m.Id == miembroInterno.Id
            && m.Rol == "EVALUADOR"
            && m.Tipo == "INTERNO"
            && !m.Activo
            && m.FechaDesvinculacion == new DateOnly(2026, 11, 29));
        dtoPorId.Miembros.Should().Contain(m => m.Rol == "EVALUADOR" && m.Tipo == "EXTERNO" && m.Activo);

        respPorPrograma.StatusCode.Should().Be(HttpStatusCode.OK);
        dtoPorPrograma.Should().NotBeNull();
        dtoPorPrograma!.Id.Should().Be(comite.Id);
        dtoPorPrograma.ProgramaBecaId.Should().Be(comite.ProgramaBecaId);
        dtoPorPrograma.ConvocatoriaId.Should().Be(comite.ConvocatoriaId);
    }

    // HU 6.1 (RF-06): Agregar un miembro interno o externo válido retorna 201 Created con Location y persiste una vez.
    [Theory]
    [InlineData("INTERNO")]
    [InlineData("EXTERNO")]
    public async Task AgregarMiembroHttp_ConTipoInternoOExterno_Retorna201ConLocationYMiembroActivo(string tipo)
    {
        // Arrange (Stub de repositorio + Mock de unidad de trabajo)
        var usuarioId = UuidV7.Nuevo();
        var evaluadorId = UuidV7.Nuevo();
        var comite = ComiteEvaluador.Crear(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            "Comité Alta Miembros",
            UuidV7.Nuevo(),
            _fechaBaseUtc,
            usuarioId);
        var repo = Substitute.For<IComiteEvaluadorRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        repo.ObtenerParaActualizarPorIdAsync(comite.Id, Arg.Any<CancellationToken>())
            .Returns(comite);

        using var fabrica = _fabricaBase.ConConfiguracion(
            servicios =>
            {
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repo);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, uow);
            },
            new FakeTimeProvider(_fechaBaseUtc.AddMinutes(5)));
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            usuarioId,
            roles: [RolCoordinador],
            permisos: [PermisoGestionarComites]);

        // Act
        var respuesta = await cliente.PostAsJsonAsync(
            $"/api/v1/comites-evaluadores/{comite.Id}/miembros",
            new { usuarioEvaluadorId = evaluadorId, tipo });
        var dto = await respuesta.Content.ReadFromJsonAsync<ComiteEvaluadorDto>();

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.Created);
        respuesta.Headers.Location.Should().NotBeNull();
        respuesta.Headers.Location!.ToString().Should().Contain($"/api/v1/comites-evaluadores/{comite.Id}");
        dto.Should().NotBeNull();
        dto!.Miembros.Should().HaveCount(2);
        dto.Miembros.Should().Contain(m =>
            m.UsuarioEvaluadorId == evaluadorId
            && m.Tipo == tipo
            && m.Rol == "EVALUADOR"
            && m.Activo);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // HU 6.1 (RF-06): Desvincular un miembro evaluador retorna 200 OK y la segunda llamada es idempotente sin volver a persistir.
    [Fact]
    public async Task DesvincularMiembroHttp_PrimeraYSegundaVez_Retorna200YEsIdempotenteSinGuardarDeNuevo()
    {
        // Arrange (Stub con comité y miembro activo + Mock de unidad de trabajo + reloj fijo)
        var usuarioId = UuidV7.Nuevo();
        var fechaDesvinculacionUtc = _fechaBaseUtc.AddHours(2);
        var comite = ComiteEvaluador.Crear(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            "Comité Desvinculación",
            UuidV7.Nuevo(),
            _fechaBaseUtc,
            usuarioId);
        var miembro = comite.AgregarMiembro(
            UuidV7.Nuevo(),
            TipoEvaluador.Externo,
            _fechaBaseUtc.AddMinutes(10),
            usuarioId);

        var repo = Substitute.For<IComiteEvaluadorRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        repo.ObtenerParaActualizarPorIdAsync(comite.Id, Arg.Any<CancellationToken>())
            .Returns(comite);

        using var fabrica = _fabricaBase.ConConfiguracion(
            servicios =>
            {
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repo);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, uow);
            },
            new FakeTimeProvider(fechaDesvinculacionUtc));
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            usuarioId,
            roles: [RolCoordinador],
            permisos: [PermisoGestionarComites]);

        // Act
        var primera = await cliente.DeleteAsync($"/api/v1/comites-evaluadores/{comite.Id}/miembros/{miembro.Id}");
        var dtoPrimera = await primera.Content.ReadFromJsonAsync<ComiteEvaluadorDto>();

        var segunda = await cliente.DeleteAsync($"/api/v1/comites-evaluadores/{comite.Id}/miembros/{miembro.Id}");
        var dtoSegunda = await segunda.Content.ReadFromJsonAsync<ComiteEvaluadorDto>();

        // Assert
        primera.StatusCode.Should().Be(HttpStatusCode.OK);
        dtoPrimera.Should().NotBeNull();
        var miembroPrimera = dtoPrimera!.Miembros.Single(m => m.Id == miembro.Id);
        miembroPrimera.Activo.Should().BeFalse();
        miembroPrimera.FechaDesvinculacion.Should().Be(new DateOnly(2026, 11, 29));

        segunda.StatusCode.Should().Be(HttpStatusCode.OK);
        dtoSegunda.Should().NotBeNull();
        dtoSegunda!.Version.Should().Be(dtoPrimera.Version);
        var miembroSegunda = dtoSegunda.Miembros.Single(m => m.Id == miembro.Id);
        miembroSegunda.Activo.Should().BeFalse();
        miembroSegunda.FechaDesvinculacion.Should().Be(miembroPrimera.FechaDesvinculacion);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // HU 6.1 (RF-06): Los payloads inválidos, campos null/ausentes, Tipo inválido y Guid.Empty en ruta responden 400 VALIDACION_FALLIDA.
    [Theory]
    [MemberData(nameof(SolicitudesConValidacionFallida))]
    public async Task ValidacionHttp_ConPayloadCamposNulosTipoInvalidoORutaVacia_Retorna400ValidacionFallida(
        string metodoHttp,
        string ruta,
        string? jsonPayload)
    {
        // Arrange (Mock de unidad de trabajo para verificar no-persistencia)
        var uow = Substitute.For<IUnitOfWork>();
        using var fabrica = _fabricaBase.ConConfiguracion(
            servicios => PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, uow));
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            UuidV7.Nuevo(),
            roles: [RolCoordinador],
            permisos: [PermisoGestionarComites]);
        using var solicitud = CrearSolicitudHttp(metodoHttp, ruta, jsonPayload);

        // Act
        var respuesta = await cliente.SendAsync(solicitud);

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        await VerificarCodigoErrorAsync(respuesta, CodigoValidacionFallida);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 6.1 (RF-06): Los errores de negocio y ausencia de entidades se traducen a 404, 409 y 422 con código contractual sin persistir.
    [Theory]
    [MemberData(nameof(EscenariosTraduccionErroresDominio))]
    public async Task ErroresDominioHttp_AlFallarOperacionDeComites_TraduceACodigoHttpYNegocioEsperados(
        string metodoHttp,
        string plantillaRuta,
        string? plantillaPayloadJson,
        HttpStatusCode estadoEsperado,
        string codigoErrorEsperado)
    {
        // Arrange (Fake de repositorio con comité precargado + Mock de unidad de trabajo)
        var usuarioId = UuidV7.Nuevo();
        var comiteExistente = ComiteEvaluador.Crear(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            "Comité Semilla Errores",
            UuidV7.Nuevo(),
            _fechaBaseUtc,
            usuarioId);
        var miembroJefaturaId = comiteExistente.Miembros.Single().Id;
        var (repositorio, uow) = CrearRepositorioEnMemoria(comiteExistente);

        using var fabrica = _fabricaBase.ConConfiguracion(servicios =>
        {
            PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repositorio);
            PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, uow);
        });
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            usuarioId,
            roles: [RolCoordinador],
            permisos: [PermisoGestionarComites]);

        var ruta = ResolverMarcadores(plantillaRuta, comiteExistente, miembroJefaturaId);
        var payload = ResolverMarcadoresOpcional(plantillaPayloadJson, comiteExistente, miembroJefaturaId);
        using var solicitud = CrearSolicitudHttp(metodoHttp, ruta, payload);

        // Act
        var respuesta = await cliente.SendAsync(solicitud);

        // Assert
        respuesta.StatusCode.Should().Be(estadoEsperado);
        await VerificarCodigoErrorAsync(respuesta, codigoErrorEsperado);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 6.1 (RF-06): Todas las rutas de comités evaluadores exigen autenticación y responden 401 sin token.
    [Theory]
    [MemberData(nameof(TodasLasRutasDeComites))]
    public async Task AutenticacionHttp_SinTokenEnRutasDeComites_Retorna401Unauthorized(
        string metodoHttp,
        string ruta,
        string? jsonPayload)
    {
        // Arrange
        using var cliente = _fabricaBase.CrearClienteAnonimo();
        using var solicitud = CrearSolicitudHttp(metodoHttp, ruta, jsonPayload);

        // Act
        var respuesta = await cliente.SendAsync(solicitud);

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // HU 6.1 y HU 37.1 (RF-06 / PBAC): Roles legados sin permissions y permisos ajenos reciben 403 PERMISO_DENEGADO.
    [Theory]
    [MemberData(nameof(EscenariosDenegadosPorPbac))]
    public async Task AutorizacionHttp_SinPermisoComitesGestionar_Retorna403PermisoDenegado(
        string rol,
        string[] permisos,
        string metodoHttp,
        string ruta,
        string? jsonPayload)
    {
        // Arrange
        using var cliente = permisos.Length == 0
            ? _fabricaBase.CrearClienteAutenticado(UuidV7.Nuevo(), rol)
            : _fabricaBase.CrearClienteConClaims(UuidV7.Nuevo(), roles: [rol], permisos: permisos);
        using var solicitud = CrearSolicitudHttp(metodoHttp, ruta, jsonPayload);

        // Act
        var respuesta = await cliente.SendAsync(solicitud);

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await VerificarCodigoErrorAsync(respuesta, ManejadorResultadoAutorizacionRubricas.CodigoPermisoDenegado);
    }

    // HU 37.1 (RF-06 / OCP): Un rol personalizado con comites:gestionar crea y consulta comités sin cambios de código.
    [Fact]
    public async Task AutorizacionPbacHttp_ConRolPersonalizadoOcpYPermisoComitesGestionar_ConcedeAcceso()
    {
        // Arrange (Fake de repositorio en memoria + cliente con rol personalizado OCP)
        var usuarioOcpId = UuidV7.Nuevo();
        var (repositorio, uow) = CrearRepositorioEnMemoria();

        using var fabrica = _fabricaBase.ConConfiguracion(
            servicios =>
            {
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repositorio);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, uow);
            },
            new FakeTimeProvider(_fechaBaseUtc));
        using var clienteOcp = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            usuarioOcpId,
            roles: [RolPersonalizadoOcp],
            permisos: [PermisoGestionarComites]);

        // Act
        var respCrear = await clienteOcp.PostAsJsonAsync(
            "/api/v1/comites-evaluadores",
            new
            {
                programaBecaId = UuidV7.Nuevo(),
                convocatoriaId = UuidV7.Nuevo(),
                nombre = "Comité OCP PBAC",
                jefaturaUsuarioId = UuidV7.Nuevo()
            });
        var creado = await respCrear.Content.ReadFromJsonAsync<ComiteEvaluadorDto>();
        var respConsultar = await clienteOcp.GetAsync($"/api/v1/comites-evaluadores/{creado!.Id}");

        // Assert
        respCrear.StatusCode.Should().Be(HttpStatusCode.Created);
        respConsultar.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    public static TheoryData<string, string, string?> SolicitudesConValidacionFallida()
        => new()
        {
            { "POST", "/api/v1/comites-evaluadores", """{"programaBecaId":"00000000-0000-0000-0000-000000000000","convocatoriaId":"00000000-0000-0000-0000-000000000000","nombre":"","jefaturaUsuarioId":"00000000-0000-0000-0000-000000000000"}""" },
            { "POST", "/api/v1/comites-evaluadores", $$"""{"programaBecaId":"{{_idProgramaRuta}}","convocatoriaId":"{{_idConvocatoriaRuta}}","nombre":null,"jefaturaUsuarioId":"{{_idJefaturaRuta}}"}""" },
            { "POST", "/api/v1/comites-evaluadores", $$"""{"programaBecaId":"{{_idProgramaRuta}}","convocatoriaId":"{{_idConvocatoriaRuta}}","jefaturaUsuarioId":"{{_idJefaturaRuta}}"}""" },
            { "POST", "/api/v1/comites-evaluadores", $$"""{"programaBecaId":"{{_idProgramaRuta}}","convocatoriaId":"{{_idConvocatoriaRuta}}","nombre":"   ","jefaturaUsuarioId":"{{_idJefaturaRuta}}"}""" },
            { "POST", "/api/v1/comites-evaluadores", $$"""{"programaBecaId":"{{_idProgramaRuta}}","convocatoriaId":"{{_idConvocatoriaRuta}}","nombre":"{{new string('C', ComiteEvaluador.LongitudMaximaNombre + 1)}}","jefaturaUsuarioId":"{{_idJefaturaRuta}}"}""" },
            { "POST", $"/api/v1/comites-evaluadores/{_idComiteRuta}/miembros", $$"""{"usuarioEvaluadorId":"{{_idEvaluadorRuta}}","tipo":"INVITADO"}""" },
            { "POST", $"/api/v1/comites-evaluadores/{_idComiteRuta}/miembros", $$"""{"usuarioEvaluadorId":"{{_idEvaluadorRuta}}","tipo":null}""" },
            { "POST", $"/api/v1/comites-evaluadores/{_idComiteRuta}/miembros", $$"""{"usuarioEvaluadorId":"{{_idEvaluadorRuta}}"}""" },
            { "POST", $"/api/v1/comites-evaluadores/{_idComiteRuta}/miembros", """{"usuarioEvaluadorId":"00000000-0000-0000-0000-000000000000","tipo":"INTERNO"}""" },
            { "POST", "/api/v1/comites-evaluadores/00000000-0000-0000-0000-000000000000/miembros", PayloadAgregarMiembroValidoJson },
            { "GET", "/api/v1/comites-evaluadores/00000000-0000-0000-0000-000000000000", null },
            { "GET", $"/api/v1/comites-evaluadores/programas/00000000-0000-0000-0000-000000000000/convocatorias/{_idConvocatoriaRuta}", null },
            { "GET", $"/api/v1/comites-evaluadores/programas/{_idProgramaRuta}/convocatorias/00000000-0000-0000-0000-000000000000", null },
            { "DELETE", $"/api/v1/comites-evaluadores/00000000-0000-0000-0000-000000000000/miembros/{_idMiembroRuta}", null },
            { "DELETE", $"/api/v1/comites-evaluadores/{_idComiteRuta}/miembros/00000000-0000-0000-0000-000000000000", null }
        };

    public static TheoryData<string, string, string?, HttpStatusCode, string> EscenariosTraduccionErroresDominio()
        => new()
        {
            { "GET", $"/api/v1/comites-evaluadores/{_idComiteRuta}", null, HttpStatusCode.NotFound, ComiteNoEncontradoException.CodigoError },
            { "GET", $"/api/v1/comites-evaluadores/programas/{_idProgramaRuta}/convocatorias/{_idConvocatoriaRuta}", null, HttpStatusCode.NotFound, ComiteNoEncontradoException.CodigoError },
            { "POST", $"/api/v1/comites-evaluadores/{_idComiteRuta}/miembros", PayloadAgregarMiembroValidoJson, HttpStatusCode.NotFound, ComiteNoEncontradoException.CodigoError },
            { "DELETE", $"/api/v1/comites-evaluadores/{_idComiteRuta}/miembros/{_idMiembroRuta}", null, HttpStatusCode.NotFound, ComiteNoEncontradoException.CodigoError },
            { "DELETE", $"/api/v1/comites-evaluadores/{{comiteId}}/miembros/{_idMiembroRuta}", null, HttpStatusCode.NotFound, MiembroComiteNoEncontradoException.CodigoError },
            { "POST", "/api/v1/comites-evaluadores", """{"programaBecaId":"{programaDuplicadoId}","convocatoriaId":"{convocatoriaDuplicadaId}","nombre":"Comité Duplicado","jefaturaUsuarioId":"55555555-5555-7555-8555-555555555555"}""", HttpStatusCode.Conflict, ComiteDuplicadoException.CodigoError },
            { "POST", "/api/v1/comites-evaluadores/{comiteId}/miembros", """{"usuarioEvaluadorId":"{jefaturaUsuarioId}","tipo":"INTERNO"}""", HttpStatusCode.Conflict, MiembroComiteDuplicadoException.CodigoError },
            { "DELETE", "/api/v1/comites-evaluadores/{comiteId}/miembros/{miembroJefaturaId}", null, HttpStatusCode.UnprocessableEntity, JefaturaNoDesvinculableException.CodigoError }
        };

    public static TheoryData<string, string, string?> TodasLasRutasDeComites()
        => new()
        {
            { "POST", "/api/v1/comites-evaluadores", PayloadCrearValidoJson },
            { "GET", $"/api/v1/comites-evaluadores/{_idComiteRuta}", null },
            { "GET", $"/api/v1/comites-evaluadores/programas/{_idProgramaRuta}/convocatorias/{_idConvocatoriaRuta}", null },
            { "POST", $"/api/v1/comites-evaluadores/{_idComiteRuta}/miembros", PayloadAgregarMiembroValidoJson },
            { "DELETE", $"/api/v1/comites-evaluadores/{_idComiteRuta}/miembros/{_idMiembroRuta}", null }
        };

    public static TheoryData<string, string[], string, string, string?> EscenariosDenegadosPorPbac()
        => new()
        {
            { RolCoordinador, [], "POST", "/api/v1/comites-evaluadores", PayloadCrearValidoJson },
            { RolCoordinador, [], "GET", $"/api/v1/comites-evaluadores/{_idComiteRuta}", null },
            { RolCoordinador, [], "GET", $"/api/v1/comites-evaluadores/programas/{_idProgramaRuta}/convocatorias/{_idConvocatoriaRuta}", null },
            { RolCoordinador, [], "POST", $"/api/v1/comites-evaluadores/{_idComiteRuta}/miembros", PayloadAgregarMiembroValidoJson },
            { RolCoordinador, [], "DELETE", $"/api/v1/comites-evaluadores/{_idComiteRuta}/miembros/{_idMiembroRuta}", null },
            { RolAdminFinanciero, [], "POST", "/api/v1/comites-evaluadores", PayloadCrearValidoJson },
            { RolAdminFinanciero, [], "GET", $"/api/v1/comites-evaluadores/{_idComiteRuta}", null },
            { RolAdminFinanciero, [], "GET", $"/api/v1/comites-evaluadores/programas/{_idProgramaRuta}/convocatorias/{_idConvocatoriaRuta}", null },
            { RolAdminFinanciero, [], "POST", $"/api/v1/comites-evaluadores/{_idComiteRuta}/miembros", PayloadAgregarMiembroValidoJson },
            { RolAdminFinanciero, [], "DELETE", $"/api/v1/comites-evaluadores/{_idComiteRuta}/miembros/{_idMiembroRuta}", null },
            { RolMiembroComite, [PermisoCalificarEvaluaciones], "POST", "/api/v1/comites-evaluadores", PayloadCrearValidoJson },
            { RolMiembroComite, [PermisoCalificarEvaluaciones], "GET", $"/api/v1/comites-evaluadores/{_idComiteRuta}", null },
            { RolMiembroComite, [PermisoCalificarEvaluaciones], "GET", $"/api/v1/comites-evaluadores/programas/{_idProgramaRuta}/convocatorias/{_idConvocatoriaRuta}", null },
            { RolMiembroComite, [PermisoCalificarEvaluaciones], "POST", $"/api/v1/comites-evaluadores/{_idComiteRuta}/miembros", PayloadAgregarMiembroValidoJson },
            { RolMiembroComite, [PermisoCalificarEvaluaciones], "DELETE", $"/api/v1/comites-evaluadores/{_idComiteRuta}/miembros/{_idMiembroRuta}", null },
            { RolDireccion, [], "POST", "/api/v1/comites-evaluadores", PayloadCrearValidoJson },
            { RolDireccion, [], "GET", $"/api/v1/comites-evaluadores/{_idComiteRuta}", null },
            { RolDireccion, [], "GET", $"/api/v1/comites-evaluadores/programas/{_idProgramaRuta}/convocatorias/{_idConvocatoriaRuta}", null },
            { RolDireccion, [], "POST", $"/api/v1/comites-evaluadores/{_idComiteRuta}/miembros", PayloadAgregarMiembroValidoJson },
            { RolDireccion, [], "DELETE", $"/api/v1/comites-evaluadores/{_idComiteRuta}/miembros/{_idMiembroRuta}", null }
        };

    private static (IComiteEvaluadorRepository Repositorio, IUnitOfWork UnitOfWork) CrearRepositorioEnMemoria(
        params ComiteEvaluador[] comitesIniciales)
    {
        var almacen = comitesIniciales.ToDictionary(comite => comite.Id);
        var repositorio = Substitute.For<IComiteEvaluadorRepository>();
        var uow = Substitute.For<IUnitOfWork>();

        repositorio.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(llamada => almacen.GetValueOrDefault(llamada.Arg<Guid>()));
        repositorio.ObtenerParaActualizarPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(llamada => almacen.GetValueOrDefault(llamada.Arg<Guid>()));
        repositorio.ObtenerPorProgramaYConvocatoriaAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(llamada => almacen.Values.SingleOrDefault(comite =>
                comite.ProgramaBecaId == llamada.ArgAt<Guid>(0)
                && comite.ConvocatoriaId == llamada.ArgAt<Guid>(1)));
        repositorio.ExistePorProgramaYConvocatoriaAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(llamada => almacen.Values.Any(comite =>
                comite.ProgramaBecaId == llamada.ArgAt<Guid>(0)
                && comite.ConvocatoriaId == llamada.ArgAt<Guid>(1)));
        repositorio.AgregarAsync(Arg.Any<ComiteEvaluador>(), Arg.Any<CancellationToken>())
            .Returns(llamada =>
            {
                var nuevo = llamada.Arg<ComiteEvaluador>();
                almacen[nuevo.Id] = nuevo;
                return Task.CompletedTask;
            });

        return (repositorio, uow);
    }

    private static HttpRequestMessage CrearSolicitudHttp(
        string metodoHttp,
        string ruta,
        string? jsonPayload)
    {
        var solicitud = new HttpRequestMessage(HttpMethod.Parse(metodoHttp), ruta);
        if (jsonPayload is not null)
        {
            solicitud.Content = new StringContent(jsonPayload, Encoding.UTF8, "application/json");
        }

        return solicitud;
    }

    private static string ResolverMarcadores(
        string plantilla,
        ComiteEvaluador comite,
        Guid miembroJefaturaId)
        => plantilla
            .Replace("{comiteId}", comite.Id.ToString(), StringComparison.Ordinal)
            .Replace("{programaDuplicadoId}", comite.ProgramaBecaId.ToString(), StringComparison.Ordinal)
            .Replace("{convocatoriaDuplicadaId}", comite.ConvocatoriaId.ToString(), StringComparison.Ordinal)
            .Replace("{jefaturaUsuarioId}", comite.JefaturaUsuarioId.ToString(), StringComparison.Ordinal)
            .Replace("{miembroJefaturaId}", miembroJefaturaId.ToString(), StringComparison.Ordinal);

    private static string? ResolverMarcadoresOpcional(
        string? plantilla,
        ComiteEvaluador comite,
        Guid miembroJefaturaId)
        => plantilla is null ? null : ResolverMarcadores(plantilla, comite, miembroJefaturaId);

    private static async Task VerificarCodigoErrorAsync(HttpResponseMessage respuesta, string codigoEsperado)
    {
        using var documento = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        documento.RootElement.GetProperty("codigo").GetString().Should().Be(codigoEsperado);
    }
}
