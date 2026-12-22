using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Ascenso.Postulaciones.Api.Seguridad;
using Ascenso.Postulaciones.Application.Rubricas.DTOs;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Rubricas.Agregados;
using Ascenso.Postulaciones.IntegrationTests.Compartido;
using FluentAssertions;
using NSubstitute;

namespace Ascenso.Postulaciones.IntegrationTests.RF07_Rubricas;

// RF-07 (HU 7.1, HU 7.2, HU 7.3 y HU 37.1): Integración HTTP de RubricasController — contratos, validación, errores de dominio y matriz PBAC.
public sealed class RubricasApiIntegrationTests : IClassFixture<PostulacionesWebApplicationFactory>
{
    private const string CodigoValidacionFallida = "VALIDACION_FALLIDA";
    private const string RolCoordinador = PoliticasAutorizacionRubricas.RolCoordinadorPrograma;
    private const string RolMiembroComite = PoliticasAutorizacionRubricas.RolMiembroComite;
    private const string RolAdminFinanciero = "ADMIN_FINANCIERO";
    private const string RolPersonalizadoOcp = "GESTOR_EVALUACION_CUSTOM";
    private const string PermisoGestionarRubricas = PoliticasAutorizacionRubricas.PermisoGestionarRubricas;
    private const string PermisoCalificarEvaluaciones = PoliticasAutorizacionRubricas.PermisoCalificarEvaluaciones;
    private const string PermisoRegistrarPropia = "evaluaciones:registrar_propia";

    private static readonly DateTimeOffset _fechaBaseUtc = new(2026, 11, 22, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _fechaPublicacionUtc = new(2026, 11, 22, 14, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _fechaBloqueoUtc = new(2026, 11, 22, 18, 15, 30, TimeSpan.Zero);
    private static readonly Guid _idRubricaRuta = Guid.Parse("11111111-1111-7111-8111-111111111111");
    private static readonly Guid _idCriterioRuta = Guid.Parse("22222222-2222-7222-8222-222222222222");
    private static readonly Guid _idConvocatoriaRuta = Guid.Parse("33333333-3333-7333-8333-333333333333");

    private const string PayloadCriterioValidoJson =
        """{"nombre":"Mérito académico","descripcion":"Promedio ponderado histórico","pesoPorcentual":30.50,"puntajeMinimo":0.00,"puntajeMaximo":10.00}""";

    private const string PayloadCrearValidoJson =
        """{"programaBecaId":"44444444-4444-7444-8444-444444444444","convocatoriaId":"33333333-3333-7333-8333-333333333333","nombre":"Rúbrica Beca Excelencia"}""";

    private const string PayloadClonarValidoJson =
        """{"convocatoriaDestinoId":"33333333-3333-7333-8333-333333333333"}""";

    private readonly PostulacionesWebApplicationFactory _fabricaBase;

    public RubricasApiIntegrationTests(PostulacionesWebApplicationFactory fabricaBase)
    {
        _fabricaBase = fabricaBase;
    }

    // HU 7.1 (RF-07 / RN-POS-05): El flujo HTTP completo crea la rúbrica, gestiona criterios, consulta totales y publica.
    [Fact]
    public async Task CicloVidaHttp_CrearGestionarCriteriosConsultarYPublicar_CompletaFlujoConContratosEsperados()
    {
        // Arrange (Fake de repositorio en memoria + Mock de unidad de trabajo + reloj fijo)
        var usuarioId = UuidV7.Nuevo();
        var programaId = UuidV7.Nuevo();
        var convocatoriaId = UuidV7.Nuevo();
        var reloj = new FakeTimeProvider(_fechaPublicacionUtc);
        var (repositorio, uow) = CrearRepositorioEnMemoria();

        using var fabrica = _fabricaBase.ConConfiguracion(
            servicios =>
            {
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repositorio);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, uow);
            },
            reloj);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            usuarioId,
            roles: [RolCoordinador],
            permisos: [PermisoGestionarRubricas]);

        // Act
        var respCrear = await cliente.PostAsJsonAsync(
            "/api/v1/rubricas",
            new { programaBecaId = programaId, convocatoriaId, nombre = "Rúbrica Beca Excelencia 2026-II" });
        var rubricaCreada = (await respCrear.Content.ReadFromJsonAsync<RubricaDto>())!;

        var respCriterio1 = await cliente.PostAsJsonAsync(
            $"/api/v1/rubricas/{rubricaCreada.Id}/criterios",
            new { nombre = "Promedio académico", descripcion = "Promedio histórico", pesoPorcentual = 40.00m, puntajeMinimo = 0.00m, puntajeMaximo = 20.00m });
        var dtoTrasCriterio1 = (await respCriterio1.Content.ReadFromJsonAsync<RubricaDto>())!;
        var criterio1Id = dtoTrasCriterio1.Criterios[0].Id;

        var respCriterio2 = await cliente.PostAsJsonAsync(
            $"/api/v1/rubricas/{rubricaCreada.Id}/criterios",
            new { nombre = "Criterio temporal", descripcion = "Será eliminado", pesoPorcentual = 20.00m, puntajeMinimo = 0.00m, puntajeMaximo = 10.00m });
        var dtoTrasCriterio2 = (await respCriterio2.Content.ReadFromJsonAsync<RubricaDto>())!;
        var criterio2Id = dtoTrasCriterio2.Criterios[1].Id;

        var respCriterio3 = await cliente.PostAsJsonAsync(
            $"/api/v1/rubricas/{rubricaCreada.Id}/criterios",
            new { nombre = "Entrevista", descripcion = "Evaluación cualitativa", pesoPorcentual = 40.00m, puntajeMinimo = 0.00m, puntajeMaximo = 100.00m });

        var respEditar = await cliente.PutAsJsonAsync(
            $"/api/v1/rubricas/{rubricaCreada.Id}/criterios/{criterio1Id}",
            new { nombre = "Promedio ponderado", descripcion = "Promedio verificado", pesoPorcentual = 60.00m, puntajeMinimo = 10.00m, puntajeMaximo = 20.00m });

        var respEliminar = await cliente.DeleteAsync($"/api/v1/rubricas/{rubricaCreada.Id}/criterios/{criterio2Id}");
        var respConsulta = await cliente.GetAsync($"/api/v1/rubricas/{rubricaCreada.Id}");
        var dtoConsultado = (await respConsulta.Content.ReadFromJsonAsync<RubricaDto>())!;

        var respPublicar = await cliente.PostAsync($"/api/v1/rubricas/{rubricaCreada.Id}/publicar", content: null);
        var dtoPublicado = (await respPublicar.Content.ReadFromJsonAsync<RubricaDto>())!;

        // Assert
        respCrear.StatusCode.Should().Be(HttpStatusCode.Created);
        respCrear.Headers.Location!.ToString().Should().Contain($"/api/v1/rubricas/{rubricaCreada.Id}");
        rubricaCreada.Estado.Should().Be("BORRADOR");
        rubricaCreada.SoloLectura.Should().BeFalse();

        respCriterio1.StatusCode.Should().Be(HttpStatusCode.Created);
        respCriterio2.StatusCode.Should().Be(HttpStatusCode.Created);
        respCriterio3.StatusCode.Should().Be(HttpStatusCode.Created);
        respEditar.StatusCode.Should().Be(HttpStatusCode.OK);
        respEliminar.StatusCode.Should().Be(HttpStatusCode.OK);

        respConsulta.StatusCode.Should().Be(HttpStatusCode.OK);
        dtoConsultado.Estado.Should().Be("BORRADOR");
        dtoConsultado.SoloLectura.Should().BeFalse();
        dtoConsultado.Criterios.Should().HaveCount(2);
        dtoConsultado.Criterios[0].Nombre.Should().Be("Promedio ponderado");
        dtoConsultado.Criterios[0].PesoPorcentual.Should().Be(60.00m);
        dtoConsultado.Criterios[1].Nombre.Should().Be("Entrevista");
        dtoConsultado.Criterios[1].PesoPorcentual.Should().Be(40.00m);
        dtoConsultado.SumaPesos.Should().Be(100.00m);
        dtoConsultado.DiferenciaPara100.Should().Be(0.00m);

        respPublicar.StatusCode.Should().Be(HttpStatusCode.OK);
        dtoPublicado.Estado.Should().Be("PUBLICADA");
        dtoPublicado.SoloLectura.Should().BeTrue();
        dtoPublicado.FechaPublicacion.Should().Be(_fechaPublicacionUtc);
        dtoPublicado.SumaPesos.Should().Be(100.00m);
        await uow.Received(7).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // HU 7.3 (RF-07 / RN-POS-05): Clonar crea borrador independiente, exige suma 100.00 al publicar y deja intacta la rúbrica origen.
    [Fact]
    public async Task ClonarHttp_EditarDescuadrarCorregirYPublicar_MantieneIntactaRubricaOrigen()
    {
        // Arrange (Fake de repositorio en memoria precargado con rúbrica publicada)
        var usuarioId = UuidV7.Nuevo();
        var convocatoriaDestinoId = UuidV7.Nuevo();
        var rubricaOrigen = CrearRubricaPublicada(
            usuarioId,
            ("Mérito académico", 60.00m),
            ("Entrevista", 40.00m));
        var (repositorio, uow) = CrearRepositorioEnMemoria(rubricaOrigen);

        using var fabrica = _fabricaBase.ConConfiguracion(
            servicios =>
            {
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repositorio);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, uow);
            },
            new FakeTimeProvider(_fechaPublicacionUtc.AddDays(1)));
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            usuarioId,
            roles: [RolCoordinador],
            permisos: [PermisoGestionarRubricas]);

        // Act
        var respClonar = await cliente.PostAsJsonAsync(
            $"/api/v1/rubricas/{rubricaOrigen.Id}/clonar",
            new { convocatoriaDestinoId });
        var clonDto = (await respClonar.Content.ReadFromJsonAsync<RubricaDto>())!;
        var criterioAEditarId = clonDto.Criterios[0].Id;

        var respEditarInvalido = await cliente.PutAsJsonAsync(
            $"/api/v1/rubricas/{clonDto.Id}/criterios/{criterioAEditarId}",
            new { nombre = "Mérito ajustado", descripcion = "Peso temporal", pesoPorcentual = 50.00m, puntajeMinimo = 0.00m, puntajeMaximo = 20.00m });

        var respPublicarInvalido = await cliente.PostAsync($"/api/v1/rubricas/{clonDto.Id}/publicar", content: null);

        var respEditarValido = await cliente.PutAsJsonAsync(
            $"/api/v1/rubricas/{clonDto.Id}/criterios/{criterioAEditarId}",
            new { nombre = "Mérito académico 2027", descripcion = "Peso ajustado a 60%", pesoPorcentual = 60.00m, puntajeMinimo = 0.00m, puntajeMaximo = 20.00m });

        var respPublicarValido = await cliente.PostAsync($"/api/v1/rubricas/{clonDto.Id}/publicar", content: null);
        var clonPublicado = (await respPublicarValido.Content.ReadFromJsonAsync<RubricaDto>())!;

        var respOriginal = await cliente.GetAsync($"/api/v1/rubricas/{rubricaOrigen.Id}");
        var originalDto = (await respOriginal.Content.ReadFromJsonAsync<RubricaDto>())!;

        // Assert
        respClonar.StatusCode.Should().Be(HttpStatusCode.Created);
        respClonar.Headers.Location!.ToString().Should().Contain($"/api/v1/rubricas/{clonDto.Id}");
        clonDto.Id.Should().NotBe(rubricaOrigen.Id);
        clonDto.RubricaOrigenClonadaId.Should().Be(rubricaOrigen.Id);
        clonDto.Estado.Should().Be("BORRADOR");
        clonDto.SoloLectura.Should().BeFalse();
        clonDto.Criterios.Select(c => c.Id).Should().NotIntersectWith(rubricaOrigen.Criterios.Select(c => c.Id));

        respEditarInvalido.StatusCode.Should().Be(HttpStatusCode.OK);
        respPublicarInvalido.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await VerificarCodigoErrorAsync(respPublicarInvalido, PesosInvalidosException.CodigoError);

        respEditarValido.StatusCode.Should().Be(HttpStatusCode.OK);
        respPublicarValido.StatusCode.Should().Be(HttpStatusCode.OK);
        clonPublicado.Estado.Should().Be("PUBLICADA");
        clonPublicado.RubricaOrigenClonadaId.Should().Be(rubricaOrigen.Id);
        clonPublicado.SumaPesos.Should().Be(100.00m);

        respOriginal.StatusCode.Should().Be(HttpStatusCode.OK);
        originalDto.Estado.Should().Be("PUBLICADA");
        originalDto.RubricaOrigenClonadaId.Should().BeNull();
        originalDto.Criterios.Should().HaveCount(2);
        originalDto.Criterios[0].Nombre.Should().Be("Mérito académico");
        originalDto.Criterios[0].PesoPorcentual.Should().Be(60.00m);
        originalDto.Criterios[1].Nombre.Should().Be("Entrevista");
        originalDto.Criterios[1].PesoPorcentual.Should().Be(40.00m);
    }

    // HU 7.1 y HU 7.3 (RF-07): Los payloads inválidos y los Guid.Empty en ruta responden 400 VALIDACION_FALLIDA sin persistir.
    [Theory]
    [MemberData(nameof(SolicitudesConValidacionFallida))]
    public async Task ValidacionHttp_ConPayloadOIdentificadorDeRutaInvalido_Retorna400ValidacionFallida(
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
            permisos: [PermisoGestionarRubricas]);
        using var solicitud = CrearSolicitudHttp(metodoHttp, ruta, jsonPayload);

        // Act
        var respuesta = await cliente.SendAsync(solicitud);

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        await VerificarCodigoErrorAsync(respuesta, CodigoValidacionFallida);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 7.2 (RF-07 / RN-POS-05): Toda mutación sobre una rúbrica bloqueada responde 409 RUBRICA_BLOQUEADA con la fecha UTC de bloqueo.
    [Theory]
    [MemberData(nameof(MutacionesSobreRubricaBloqueada))]
    public async Task MutacionHttp_SobreRubricaBloqueada_Retorna409RubricaBloqueadaConFechaUtc(
        string metodoHttp,
        string plantillaRuta,
        string? jsonPayload)
    {
        // Arrange (Stub con rúbrica bloqueada + Mock de unidad de trabajo)
        var usuarioId = UuidV7.Nuevo();
        var rubrica = CrearRubricaBloqueada(usuarioId, MotivoBloqueoRubrica.InicioEvaluacion, _fechaBloqueoUtc);
        var criterioId = rubrica.Criterios.First().Id;
        var repositorio = Substitute.For<IRubricaRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        repositorio.ObtenerParaActualizarPorIdAsync(rubrica.Id, Arg.Any<CancellationToken>())
            .Returns(rubrica);

        using var fabrica = _fabricaBase.ConConfiguracion(servicios =>
        {
            PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repositorio);
            PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, uow);
        });
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            usuarioId,
            roles: [RolCoordinador],
            permisos: [PermisoGestionarRubricas]);
        var ruta = plantillaRuta
            .Replace("{rubricaId}", rubrica.Id.ToString(), StringComparison.Ordinal)
            .Replace("{criterioId}", criterioId.ToString(), StringComparison.Ordinal);
        using var solicitud = CrearSolicitudHttp(metodoHttp, ruta, jsonPayload);

        // Act
        var respuesta = await cliente.SendAsync(solicitud);

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        using var documento = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        documento.RootElement.GetProperty("codigo").GetString().Should().Be(RubricaBloqueadaException.CodigoError);
        documento.RootElement.GetProperty("detail").GetString().Should().Contain("2026-11-22 18:15:30 UTC");
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 7.2 (RF-07): El bloqueo es exclusivamente automático e interno y no existe endpoint HTTP /bloquear.
    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    public async Task BloqueoHttp_AlInvocarEndpointInexistente_Retorna404NotFound(string metodoHttp)
    {
        // Arrange
        using var cliente = _fabricaBase.CrearClienteConClaims(
            UuidV7.Nuevo(),
            roles: [RolCoordinador],
            permisos: [PermisoGestionarRubricas]);
        using var solicitud = CrearSolicitudHttp(metodoHttp, $"/api/v1/rubricas/{_idRubricaRuta}/bloquear", jsonPayload: null);

        // Act
        var respuesta = await cliente.SendAsync(solicitud);

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    // HU 7.1, HU 7.2 y HU 7.3 (RF-07): Todas las rutas de rúbricas exigen autenticación y responden 401 sin token.
    [Theory]
    [MemberData(nameof(TodasLasRutasDeRubricas))]
    public async Task AutenticacionHttp_SinTokenEnRutasDeRubricas_Retorna401Unauthorized(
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

    // HU 7.1, HU 7.2, HU 7.3 y HU 37.1 (RF-07 / PBAC): Roles legados sin permissions, evaluaciones:registrar_propia y evaluadores en escritura reciben 403 PERMISO_DENEGADO.
    [Theory]
    [MemberData(nameof(EscenariosDenegadosPorPbac))]
    public async Task AutorizacionHttp_SinPermisoPbacRequerido_Retorna403PermisoDenegado(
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

    // HU 37.1 (RF-07 / OCP): Rol personalizado portando rubricas:gestionar o evaluaciones:calificar accede sin depender de roles fijos.
    [Fact]
    public async Task AutorizacionPbacHttp_ConRolPersonalizadoOcpYPermisos_ConcedeAccesoEnEscrituraYLectura()
    {
        // Arrange (Fake de repositorio en memoria + dos clientes con rol personalizado OCP)
        var gestorId = UuidV7.Nuevo();
        var evaluadorId = UuidV7.Nuevo();
        var (repositorio, uow) = CrearRepositorioEnMemoria();

        using var fabrica = _fabricaBase.ConConfiguracion(
            servicios =>
            {
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repositorio);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, uow);
            },
            new FakeTimeProvider(_fechaBaseUtc));
        using var clienteGestorOcp = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            gestorId,
            roles: [RolPersonalizadoOcp],
            permisos: [PermisoGestionarRubricas]);
        using var clienteEvaluadorOcp = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            evaluadorId,
            roles: [RolPersonalizadoOcp],
            permisos: [PermisoCalificarEvaluaciones]);

        // Act
        var respCrear = await clienteGestorOcp.PostAsJsonAsync(
            "/api/v1/rubricas",
            new { programaBecaId = UuidV7.Nuevo(), convocatoriaId = UuidV7.Nuevo(), nombre = "Rúbrica OCP 2026" });
        var creada = await respCrear.Content.ReadFromJsonAsync<RubricaDto>();
        var respLeerGestor = await clienteGestorOcp.GetAsync($"/api/v1/rubricas/{creada!.Id}");
        var respLeerEvaluador = await clienteEvaluadorOcp.GetAsync($"/api/v1/rubricas/{creada.Id}");

        // Assert
        respCrear.StatusCode.Should().Be(HttpStatusCode.Created);
        respLeerGestor.StatusCode.Should().Be(HttpStatusCode.OK);
        respLeerEvaluador.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // HU 7.2 (RF-07 / PBAC): Usuario con evaluaciones:calificar tiene acceso de solo lectura (200 OK) y recibe estado, soloLectura, motivo y fecha de bloqueo.
    [Fact]
    public async Task ObtenerRubricaHttp_ConPermisoCalificarSobreBloqueada_Retorna200ConMetadatosDeBloqueo()
    {
        // Arrange (Stub con rúbrica bloqueada)
        var usuarioId = UuidV7.Nuevo();
        var rubrica = CrearRubricaBloqueada(usuarioId, MotivoBloqueoRubrica.InicioEvaluacion, _fechaBloqueoUtc);
        var repositorio = Substitute.For<IRubricaRepository>();
        repositorio.ObtenerPorIdAsync(rubrica.Id, Arg.Any<CancellationToken>())
            .Returns(rubrica);

        using var fabrica = _fabricaBase.ConConfiguracion(
            servicios => PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repositorio));
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            usuarioId,
            roles: [RolMiembroComite],
            permisos: [PermisoCalificarEvaluaciones]);

        // Act
        var respuesta = await cliente.GetAsync($"/api/v1/rubricas/{rubrica.Id}");
        var dto = await respuesta.Content.ReadFromJsonAsync<RubricaDto>();

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        dto.Should().NotBeNull();
        dto!.Estado.Should().Be("BLOQUEADA");
        dto.SoloLectura.Should().BeTrue();
        dto.MotivoBloqueo.Should().Be("INICIO_EVALUACION");
        dto.FechaBloqueo.Should().Be(_fechaBloqueoUtc);
    }

    // HU 7.1, HU 7.2 y HU 7.3 (RF-07): El middleware traduce errores de dominio y aplicación de rúbricas a 404, 409 y 422.
    [Theory]
    [MemberData(nameof(EscenariosTraduccionErroresDominio))]
    public async Task ErroresDominioHttp_AlFallarOperacionDeRubricas_TraduceACodigoHttpYNegocioEsperados(
        string metodoHttp,
        string plantillaRuta,
        string? plantillaPayloadJson,
        HttpStatusCode estadoEsperado,
        string codigoErrorEsperado)
    {
        // Arrange (Fake de repositorio con semillas + Mock de unidad de trabajo)
        var usuarioId = UuidV7.Nuevo();
        var borrador = CrearRubricaEnBorrador(usuarioId, ("Criterio único", 100.00m));
        var incompleta = CrearRubricaEnBorrador(usuarioId, ("Criterio incompleto", 99.99m));
        var publicada = CrearRubricaPublicada(usuarioId, ("Criterio publicado", 100.00m));
        var (repositorio, uow) = CrearRepositorioEnMemoria(borrador, incompleta, publicada);

        using var fabrica = _fabricaBase.ConConfiguracion(servicios =>
        {
            PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repositorio);
            PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, uow);
        });
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            usuarioId,
            roles: [RolCoordinador],
            permisos: [PermisoGestionarRubricas]);

        var ruta = ResolverMarcadores(plantillaRuta, borrador, incompleta, publicada);
        var payload = ResolverMarcadoresOpcional(plantillaPayloadJson, borrador, incompleta, publicada);
        using var solicitud = CrearSolicitudHttp(metodoHttp, ruta, payload);

        // Act
        var respuesta = await cliente.SendAsync(solicitud);

        // Assert
        respuesta.StatusCode.Should().Be(estadoEsperado);
        await VerificarCodigoErrorAsync(respuesta, codigoErrorEsperado);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    public static TheoryData<string, string, string?> SolicitudesConValidacionFallida()
        => new()
        {
            { "POST", "/api/v1/rubricas", """{"programaBecaId":"00000000-0000-0000-0000-000000000000","convocatoriaId":"00000000-0000-0000-0000-000000000000","nombre":""}""" },
            { "POST", $"/api/v1/rubricas/{_idRubricaRuta}/criterios", """{"nombre":"","descripcion":"Desc","pesoPorcentual":40,"puntajeMinimo":0,"puntajeMaximo":20}""" },
            { "POST", $"/api/v1/rubricas/{_idRubricaRuta}/criterios", """{"nombre":"   ","descripcion":"Desc","pesoPorcentual":40,"puntajeMinimo":0,"puntajeMaximo":20}""" },
            { "POST", $"/api/v1/rubricas/{_idRubricaRuta}/criterios", """{"nombre":null,"descripcion":"Desc","pesoPorcentual":40,"puntajeMinimo":0,"puntajeMaximo":20}""" },
            { "PUT", $"/api/v1/rubricas/{_idRubricaRuta}/criterios/{_idCriterioRuta}", """{"nombre":"","descripcion":"Desc","pesoPorcentual":40,"puntajeMinimo":0,"puntajeMaximo":20}""" },
            { "PUT", $"/api/v1/rubricas/{_idRubricaRuta}/criterios/{_idCriterioRuta}", """{"nombre":"   ","descripcion":"Desc","pesoPorcentual":40,"puntajeMinimo":0,"puntajeMaximo":20}""" },
            { "PUT", $"/api/v1/rubricas/{_idRubricaRuta}/criterios/{_idCriterioRuta}", """{"nombre":null,"descripcion":"Desc","pesoPorcentual":40,"puntajeMinimo":0,"puntajeMaximo":20}""" },
            { "POST", $"/api/v1/rubricas/{_idRubricaRuta}/clonar", "{}" },
            { "POST", $"/api/v1/rubricas/{_idRubricaRuta}/clonar", $$"""{"convocatoriaDestinoId":"{{_idConvocatoriaRuta}}","programaBecaDestinoId":"00000000-0000-0000-0000-000000000000"}""" },
            { "POST", $"/api/v1/rubricas/{_idRubricaRuta}/clonar", $$"""{"convocatoriaDestinoId":"{{_idConvocatoriaRuta}}","nombre":"   "}""" },
            { "GET", "/api/v1/rubricas/00000000-0000-0000-0000-000000000000", null },
            { "DELETE", $"/api/v1/rubricas/00000000-0000-0000-0000-000000000000/criterios/{_idCriterioRuta}", null },
            { "DELETE", $"/api/v1/rubricas/{_idRubricaRuta}/criterios/00000000-0000-0000-0000-000000000000", null },
            { "POST", "/api/v1/rubricas/00000000-0000-0000-0000-000000000000/publicar", null }
        };

    public static TheoryData<string, string, string?> MutacionesSobreRubricaBloqueada()
        => new()
        {
            { "POST", "/api/v1/rubricas/{rubricaId}/criterios", PayloadCriterioValidoJson },
            { "PUT", "/api/v1/rubricas/{rubricaId}/criterios/{criterioId}", PayloadCriterioValidoJson },
            { "DELETE", "/api/v1/rubricas/{rubricaId}/criterios/{criterioId}", null },
            { "POST", "/api/v1/rubricas/{rubricaId}/publicar", null }
        };

    public static TheoryData<string, string, string?> TodasLasRutasDeRubricas()
        => new()
        {
            { "POST", "/api/v1/rubricas", PayloadCrearValidoJson },
            { "GET", $"/api/v1/rubricas/{_idRubricaRuta}", null },
            { "POST", $"/api/v1/rubricas/{_idRubricaRuta}/criterios", PayloadCriterioValidoJson },
            { "PUT", $"/api/v1/rubricas/{_idRubricaRuta}/criterios/{_idCriterioRuta}", PayloadCriterioValidoJson },
            { "DELETE", $"/api/v1/rubricas/{_idRubricaRuta}/criterios/{_idCriterioRuta}", null },
            { "POST", $"/api/v1/rubricas/{_idRubricaRuta}/publicar", null },
            { "POST", $"/api/v1/rubricas/{_idRubricaRuta}/clonar", PayloadClonarValidoJson }
        };

    public static TheoryData<string, string[], string, string, string?> EscenariosDenegadosPorPbac()
        => new()
        {
            { RolAdminFinanciero, [], "GET", $"/api/v1/rubricas/{_idRubricaRuta}", null },
            { RolAdminFinanciero, [], "POST", "/api/v1/rubricas", PayloadCrearValidoJson },
            { RolAdminFinanciero, [], "POST", $"/api/v1/rubricas/{_idRubricaRuta}/criterios", PayloadCriterioValidoJson },
            { RolAdminFinanciero, [], "PUT", $"/api/v1/rubricas/{_idRubricaRuta}/criterios/{_idCriterioRuta}", PayloadCriterioValidoJson },
            { RolAdminFinanciero, [], "DELETE", $"/api/v1/rubricas/{_idRubricaRuta}/criterios/{_idCriterioRuta}", null },
            { RolAdminFinanciero, [], "POST", $"/api/v1/rubricas/{_idRubricaRuta}/publicar", null },
            { RolAdminFinanciero, [], "POST", $"/api/v1/rubricas/{_idRubricaRuta}/clonar", PayloadClonarValidoJson },
            { RolCoordinador, [], "GET", $"/api/v1/rubricas/{_idRubricaRuta}", null },
            { RolCoordinador, [], "POST", "/api/v1/rubricas", PayloadCrearValidoJson },
            { RolCoordinador, [], "POST", $"/api/v1/rubricas/{_idRubricaRuta}/publicar", null },
            { RolMiembroComite, [], "GET", $"/api/v1/rubricas/{_idRubricaRuta}", null },
            { RolMiembroComite, [PermisoCalificarEvaluaciones], "POST", "/api/v1/rubricas", PayloadCrearValidoJson },
            { RolMiembroComite, [PermisoCalificarEvaluaciones], "POST", $"/api/v1/rubricas/{_idRubricaRuta}/criterios", PayloadCriterioValidoJson },
            { RolMiembroComite, [PermisoCalificarEvaluaciones], "PUT", $"/api/v1/rubricas/{_idRubricaRuta}/criterios/{_idCriterioRuta}", PayloadCriterioValidoJson },
            { RolMiembroComite, [PermisoCalificarEvaluaciones], "DELETE", $"/api/v1/rubricas/{_idRubricaRuta}/criterios/{_idCriterioRuta}", null },
            { RolMiembroComite, [PermisoCalificarEvaluaciones], "POST", $"/api/v1/rubricas/{_idRubricaRuta}/publicar", null },
            { RolMiembroComite, [PermisoCalificarEvaluaciones], "POST", $"/api/v1/rubricas/{_idRubricaRuta}/clonar", PayloadClonarValidoJson },
            { RolPersonalizadoOcp, [PermisoRegistrarPropia], "GET", $"/api/v1/rubricas/{_idRubricaRuta}", null },
            { RolPersonalizadoOcp, [PermisoRegistrarPropia], "POST", "/api/v1/rubricas", PayloadCrearValidoJson }
        };

    public static TheoryData<string, string, string?, HttpStatusCode, string> EscenariosTraduccionErroresDominio()
        => new()
        {
            { "GET", $"/api/v1/rubricas/{_idRubricaRuta}", null, HttpStatusCode.NotFound, RubricaNoEncontradaException.CodigoError },
            { "DELETE", $"/api/v1/rubricas/{{borradorId}}/criterios/{_idCriterioRuta}", null, HttpStatusCode.NotFound, CriterioNoEncontradoException.CodigoError },
            { "POST", "/api/v1/rubricas", """{"programaBecaId":"{programaDuplicadoId}","convocatoriaId":"{convocatoriaDuplicadaId}","nombre":"Rúbrica Duplicada"}""", HttpStatusCode.Conflict, RubricaDuplicadaException.CodigoError },
            { "POST", "/api/v1/rubricas/{publicadaId}/criterios", PayloadCriterioValidoJson, HttpStatusCode.Conflict, RubricaBloqueadaException.CodigoError },
            { "POST", "/api/v1/rubricas/{incompletaId}/publicar", null, HttpStatusCode.UnprocessableEntity, PesosInvalidosException.CodigoError },
            { "POST", "/api/v1/rubricas/{borradorId}/clonar", PayloadClonarValidoJson, HttpStatusCode.UnprocessableEntity, RubricaOrigenNoClonableException.CodigoError }
        };

    private static (IRubricaRepository Repositorio, IUnitOfWork UnitOfWork) CrearRepositorioEnMemoria(
        params RubricaEvaluacion[] rubricasIniciales)
    {
        var almacen = rubricasIniciales.ToDictionary(rubrica => rubrica.Id);
        var repositorio = Substitute.For<IRubricaRepository>();
        var uow = Substitute.For<IUnitOfWork>();

        repositorio.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(llamada => almacen.GetValueOrDefault(llamada.Arg<Guid>()));
        repositorio.ObtenerParaActualizarPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(llamada => almacen.GetValueOrDefault(llamada.Arg<Guid>()));
        repositorio.ExistePorProgramaYConvocatoriaAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(llamada => almacen.Values.Any(rubrica =>
                rubrica.ProgramaBecaId == llamada.ArgAt<Guid>(0)
                && rubrica.ConvocatoriaId == llamada.ArgAt<Guid>(1)));
        repositorio.AgregarAsync(Arg.Any<RubricaEvaluacion>(), Arg.Any<CancellationToken>())
            .Returns(llamada =>
            {
                var nueva = llamada.Arg<RubricaEvaluacion>();
                almacen[nueva.Id] = nueva;
                return Task.CompletedTask;
            });

        return (repositorio, uow);
    }

    private static RubricaEvaluacion CrearRubricaEnBorrador(
        Guid usuarioId,
        params (string Nombre, decimal Peso)[] criterios)
    {
        var rubrica = RubricaEvaluacion.Crear(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            "Rúbrica de Evaluación",
            _fechaBaseUtc,
            usuarioId);

        foreach (var (nombre, peso) in criterios)
        {
            rubrica.AgregarCriterio(
                nombre,
                $"Descripción de {nombre}",
                peso,
                0.00m,
                20.00m,
                _fechaBaseUtc.AddMinutes(1),
                usuarioId);
        }

        return rubrica;
    }

    private static RubricaEvaluacion CrearRubricaPublicada(
        Guid usuarioId,
        params (string Nombre, decimal Peso)[] criterios)
    {
        var rubrica = CrearRubricaEnBorrador(usuarioId, criterios);
        rubrica.Publicar(_fechaPublicacionUtc, usuarioId);
        return rubrica;
    }

    private static RubricaEvaluacion CrearRubricaBloqueada(
        Guid usuarioId,
        MotivoBloqueoRubrica motivo,
        DateTimeOffset fechaBloqueo)
    {
        var rubrica = CrearRubricaPublicada(usuarioId, ("Criterio único", 100.00m));
        rubrica.Bloquear(motivo, fechaBloqueo, UsuarioSistema.Id);
        return rubrica;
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
        RubricaEvaluacion borrador,
        RubricaEvaluacion incompleta,
        RubricaEvaluacion publicada)
        => plantilla
            .Replace("{borradorId}", borrador.Id.ToString(), StringComparison.Ordinal)
            .Replace("{incompletaId}", incompleta.Id.ToString(), StringComparison.Ordinal)
            .Replace("{publicadaId}", publicada.Id.ToString(), StringComparison.Ordinal)
            .Replace("{programaDuplicadoId}", borrador.ProgramaBecaId.ToString(), StringComparison.Ordinal)
            .Replace("{convocatoriaDuplicadaId}", borrador.ConvocatoriaId.ToString(), StringComparison.Ordinal);

    private static string? ResolverMarcadoresOpcional(
        string? plantilla,
        RubricaEvaluacion borrador,
        RubricaEvaluacion incompleta,
        RubricaEvaluacion publicada)
        => plantilla is null ? null : ResolverMarcadores(plantilla, borrador, incompleta, publicada);

    private static async Task VerificarCodigoErrorAsync(HttpResponseMessage respuesta, string codigoEsperado)
    {
        using var documento = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        documento.RootElement.GetProperty("codigo").GetString().Should().Be(codigoEsperado);
    }
}
