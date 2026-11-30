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

namespace Ascenso.Postulaciones.IntegrationTests.Controllers;

// RF-07 (HU 7.1, HU 7.2 y HU 7.3): Pruebas de integración HTTP, contrato de validación, errores y matriz RBAC de rúbricas.
public sealed class RubricasApiIntegrationTests : IClassFixture<PostulacionesWebApplicationFactory>
{
    private const string CodigoValidacionFallida = "VALIDACION_FALLIDA";
    private const string RolCoordinador = PoliticasAutorizacionRubricas.RolCoordinadorPrograma;
    private const string RolMiembroComite = PoliticasAutorizacionRubricas.RolMiembroComite;
    private const string RolAdminFinanciero = "ADMIN_FINANCIERO";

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
    public async Task Debe_CompletarCicloDeVidaDeRubricaPorHttp_Cuando_SeCreaGestionaCriteriosConsultaYPublica()
    {
        // Given: un coordinador autenticado, reloj fijo determinista y repositorio de rúbricas en memoria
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
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, usuarioId, RolCoordinador);

        // When: el coordinador crea la rúbrica, agrega 3 criterios, edita uno, elimina el temporal, consulta y publica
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

        // Then: cada etapa responde con el contrato HTTP esperado y la rúbrica queda publicada en solo lectura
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

    // HU 7.3 (RF-07 / RN-POS-05): Clonar crea borrador independiente, exige suma 100% al publicar y deja intacta la rúbrica origen.
    [Fact]
    public async Task Debe_ClonarEditarValidarPesosYPublicarSinAlterarOrigen_Cuando_SeEjecutaFlujoHttpDeClonacion()
    {
        // Given: una rúbrica publicada con dos criterios (60% y 40%) disponible para clonar hacia una nueva convocatoria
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
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, usuarioId, RolCoordinador);

        // When: el coordinador clona la rúbrica, descuadra pesos, intenta publicar, corrige pesos y publica el clon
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

        // Then: la clonación responde 201 + Location, el intento con 90% falla con 422 PESOS_INVALIDOS, el clon se publica y el origen queda intacto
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

    // HU 7.1 y 7.3 (RF-07): Los payloads inválidos en creación, criterios o clonación y los Guid.Empty en ruta responden 400 VALIDACION_FALLIDA.
    [Theory]
    [MemberData(nameof(SolicitudesConValidacionFallida))]
    public async Task Debe_Retornar400ValidacionFallida_Cuando_PayloadOIdentificadorDeRutaEsInvalido(
        string metodoHttp,
        string ruta,
        string? jsonPayload)
    {
        // Given: un coordinador autenticado y una solicitud con payload inválido o Guid.Empty en ruta
        var uow = Substitute.For<IUnitOfWork>();
        using var fabrica = _fabricaBase.ConConfiguracion(
            servicios => PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, uow));
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, UuidV7.Nuevo(), RolCoordinador);
        using var solicitud = CrearSolicitudHttp(metodoHttp, ruta, jsonPayload);

        // When: se envía la solicitud HTTP a la API de rúbricas
        var respuesta = await cliente.SendAsync(solicitud);

        // Then: responde 400 BadRequest con código VALIDACION_FALLIDA y sin persistir cambios
        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        await VerificarCodigoErrorAsync(respuesta, CodigoValidacionFallida);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // HU 7.2 (RF-07 / RN-POS-05): Toda mutación sobre una rúbrica bloqueada responde 409 RUBRICA_BLOQUEADA con fecha UTC y motivo.
    [Theory]
    [MemberData(nameof(MutacionesSobreRubricaBloqueada))]
    public async Task Debe_Retornar409RubricaBloqueadaConFechaYMotivo_Cuando_SeIntentaMutacionSobreRubricaBloqueada(
        string metodoHttp,
        string plantillaRuta,
        string? jsonPayload)
    {
        // Given: una rúbrica bloqueada por inicio de evaluación en una fecha UTC conocida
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
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, usuarioId, RolCoordinador);
        var ruta = plantillaRuta
            .Replace("{rubricaId}", rubrica.Id.ToString(), StringComparison.Ordinal)
            .Replace("{criterioId}", criterioId.ToString(), StringComparison.Ordinal);
        using var solicitud = CrearSolicitudHttp(metodoHttp, ruta, jsonPayload);

        // When: el coordinador intenta mutar o republicar la rúbrica bloqueada
        var respuesta = await cliente.SendAsync(solicitud);

        // Then: responde 409 RUBRICA_BLOQUEADA incluyendo fecha UTC y motivo explicativo sin persistir
        respuesta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        using var documento = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        documento.RootElement.GetProperty("codigo").GetString().Should().Be(RubricaBloqueadaException.CodigoError);
        var detalle = documento.RootElement.GetProperty("detail").GetString();
        detalle.Should().Contain("2026-11-22 18:15:30 UTC");
        detalle.Should().Contain("inicio de la etapa de evaluación");
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // HU 7.2 (RF-07): El bloqueo es exclusivamente automático e interno y no existe endpoint HTTP /bloquear.
    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    public async Task Debe_Retornar404NotFound_Cuando_SeInvocaEndpointHttpDeBloqueoInexistente(string metodoHttp)
    {
        // Given: un coordinador autenticado intentando invocar una ruta HTTP de bloqueo manual
        using var cliente = _fabricaBase.CrearClienteAutenticado(UuidV7.Nuevo(), RolCoordinador);
        using var solicitud = CrearSolicitudHttp(metodoHttp, $"/api/v1/rubricas/{_idRubricaRuta}/bloquear", jsonPayload: null);

        // When: envía la solicitud a /api/v1/rubricas/{id}/bloquear
        var respuesta = await cliente.SendAsync(solicitud);

        // Then: la API responde 404 NotFound porque la ruta no existe
        respuesta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    // HU 7.1, 7.2 y 7.3 (RF-07): Todas las rutas de rúbricas exigen autenticación y rechazan solicitudes sin token con 401.
    [Theory]
    [MemberData(nameof(TodasLasRutasDeRubricas))]
    public async Task Debe_Retornar401Unauthorized_Cuando_SolicitudNoIncluyeTokenEnRutasDeRubricas(
        string metodoHttp,
        string ruta,
        string? jsonPayload)
    {
        // Given: un cliente anónimo sin encabezado de autenticación
        using var cliente = _fabricaBase.CrearClienteAnonimo();
        using var solicitud = CrearSolicitudHttp(metodoHttp, ruta, jsonPayload);

        // When: invoca cualquier endpoint expuesto del controlador de rúbricas
        var respuesta = await cliente.SendAsync(solicitud);

        // Then: el pipeline de autenticación responde 401 Unauthorized
        respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // HU 7.1, 7.2 y 7.3 (RF-07 / RBAC): ADMIN_FINANCIERO recibe 403 en todas las rutas y MIEMBRO_COMITE en escritura y clonación.
    [Theory]
    [MemberData(nameof(RutasDenegadasPorRol))]
    public async Task Debe_Retornar403PermisoDenegado_Cuando_RolNoEstaAutorizadoEnRutasDeRubricas(
        string rol,
        string metodoHttp,
        string ruta,
        string? jsonPayload)
    {
        // Given: un usuario autenticado con un rol sin permiso para la operación solicitada
        using var cliente = _fabricaBase.CrearClienteAutenticado(UuidV7.Nuevo(), rol);
        using var solicitud = CrearSolicitudHttp(metodoHttp, ruta, jsonPayload);

        // When: invoca la ruta de rúbricas restringida por política RBAC
        var respuesta = await cliente.SendAsync(solicitud);

        // Then: responde 403 Forbidden con código estandarizado PERMISO_DENEGADO
        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await VerificarCodigoErrorAsync(respuesta, ManejadorResultadoAutorizacionRubricas.CodigoPermisoDenegado);
    }

    // HU 7.2 (RF-07 / RBAC): MIEMBRO_COMITE tiene acceso de solo lectura (200 OK) y recibe estado, soloLectura, motivo y fecha de bloqueo.
    [Fact]
    public async Task Debe_PermitirLectura200AMiembroComiteConMetadatosDeBloqueo_Cuando_ConsultaRubricaBloqueada()
    {
        // Given: una rúbrica bloqueada y un usuario autenticado con rol MIEMBRO_COMITE
        var usuarioId = UuidV7.Nuevo();
        var rubrica = CrearRubricaBloqueada(usuarioId, MotivoBloqueoRubrica.InicioEvaluacion, _fechaBloqueoUtc);
        var repositorio = Substitute.For<IRubricaRepository>();
        repositorio.ObtenerPorIdAsync(rubrica.Id, Arg.Any<CancellationToken>())
            .Returns(rubrica);

        using var fabrica = _fabricaBase.ConConfiguracion(
            servicios => PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repositorio));
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, usuarioId, RolMiembroComite);

        // When: el miembro del comité consulta la rúbrica por GET
        var respuesta = await cliente.GetAsync($"/api/v1/rubricas/{rubrica.Id}");
        var dto = await respuesta.Content.ReadFromJsonAsync<RubricaDto>();

        // Then: responde 200 OK exponiendo el estado BLOQUEADA, soloLectura y metadatos del bloqueo
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        dto.Should().NotBeNull();
        dto!.Estado.Should().Be("BLOQUEADA");
        dto.SoloLectura.Should().BeTrue();
        dto.MotivoBloqueo.Should().Be("INICIO_EVALUACION");
        dto.FechaBloqueo.Should().Be(_fechaBloqueoUtc);
    }

    // HU 7.1, 7.2 y 7.3 (RF-07): El middleware traduce errores de dominio y aplicación de rúbricas a 404, 409 y 422 con su código de negocio.
    [Theory]
    [MemberData(nameof(EscenariosTraduccionErroresDominio))]
    public async Task Debe_TraducirErroresDeDominioYAplicacionACodigoHttpEsperado_Cuando_FallaOperacion(
        string metodoHttp,
        string plantillaRuta,
        string? plantillaPayloadJson,
        HttpStatusCode estadoEsperado,
        string codigoErrorEsperado)
    {
        // Given: un repositorio con rúbricas semilla (borrador, incompleta y publicada) y un coordinador autenticado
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
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, usuarioId, RolCoordinador);

        var ruta = ResolverMarcadores(plantillaRuta, borrador, incompleta, publicada);
        var payload = ResolverMarcadoresOpcional(plantillaPayloadJson, borrador, incompleta, publicada);
        using var solicitud = CrearSolicitudHttp(metodoHttp, ruta, payload);

        // When: el coordinador ejecuta una operación que incumple una regla de dominio o existencia
        var respuesta = await cliente.SendAsync(solicitud);

        // Then: la API traduce la excepción al código HTTP y código de negocio esperados sin guardar cambios
        respuesta.StatusCode.Should().Be(estadoEsperado);
        await VerificarCodigoErrorAsync(respuesta, codigoErrorEsperado);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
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

    public static TheoryData<string, string, string, string?> RutasDenegadasPorRol()
        => new()
        {
            { RolAdminFinanciero, "GET", $"/api/v1/rubricas/{_idRubricaRuta}", null },
            { RolAdminFinanciero, "POST", "/api/v1/rubricas", PayloadCrearValidoJson },
            { RolAdminFinanciero, "POST", $"/api/v1/rubricas/{_idRubricaRuta}/criterios", PayloadCriterioValidoJson },
            { RolAdminFinanciero, "PUT", $"/api/v1/rubricas/{_idRubricaRuta}/criterios/{_idCriterioRuta}", PayloadCriterioValidoJson },
            { RolAdminFinanciero, "DELETE", $"/api/v1/rubricas/{_idRubricaRuta}/criterios/{_idCriterioRuta}", null },
            { RolAdminFinanciero, "POST", $"/api/v1/rubricas/{_idRubricaRuta}/publicar", null },
            { RolAdminFinanciero, "POST", $"/api/v1/rubricas/{_idRubricaRuta}/clonar", PayloadClonarValidoJson },
            { RolMiembroComite, "POST", "/api/v1/rubricas", PayloadCrearValidoJson },
            { RolMiembroComite, "POST", $"/api/v1/rubricas/{_idRubricaRuta}/criterios", PayloadCriterioValidoJson },
            { RolMiembroComite, "PUT", $"/api/v1/rubricas/{_idRubricaRuta}/criterios/{_idCriterioRuta}", PayloadCriterioValidoJson },
            { RolMiembroComite, "DELETE", $"/api/v1/rubricas/{_idRubricaRuta}/criterios/{_idCriterioRuta}", null },
            { RolMiembroComite, "POST", $"/api/v1/rubricas/{_idRubricaRuta}/publicar", null },
            { RolMiembroComite, "POST", $"/api/v1/rubricas/{_idRubricaRuta}/clonar", PayloadClonarValidoJson }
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
