using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Ascenso.Postulaciones.Api.Seguridad;
using Ascenso.Postulaciones.Application.Asignaciones.DTOs;
using Ascenso.Postulaciones.Domain.Asignaciones.Agregados;
using Ascenso.Postulaciones.Domain.Asignaciones.Entidades;
using Ascenso.Postulaciones.Domain.Comites.Agregados;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using Ascenso.Postulaciones.Domain.Postulaciones.Agregados;
using Ascenso.Postulaciones.Domain.Rubricas.Agregados;
using Ascenso.Postulaciones.IntegrationTests.Compartido;
using FluentAssertions;
using NSubstitute;

namespace Ascenso.Postulaciones.IntegrationTests.RF06_Comites;

// RF-06 (HU 6.2, HU 6.3 y HU 37.1): Integración HTTP de AsignacionesEvaluacionController — contratos, evaluación ciega, excepciones, delegación RN-POS-06 y PBAC.
public sealed class AsignacionesApiIntegrationTests : IClassFixture<PostulacionesWebApplicationFactory>
{
    private const string CodigoValidacionFallida = "VALIDACION_FALLIDA";
    private const string RolCoordinador = PoliticasAutorizacionAsignaciones.RolCoordinadorPrograma;
    private const string RolMiembroComite = PoliticasAutorizacionAsignaciones.RolMiembroComite;
    private const string RolDireccion = PoliticasAutorizacionAsignaciones.RolDireccion;
    private const string RolAdminFinanciero = "ADMIN_FINANCIERO";
    private const string RolPersonalizadoOcp = "GESTOR_EVALUACION_CUSTOM";
    private const string PermisoGestionarComites = PoliticasAutorizacionAsignaciones.PermisoGestionarComites;
    private const string PermisoCalificarEvaluaciones = PoliticasAutorizacionAsignaciones.PermisoCalificarEvaluaciones;
    private const string PermisoAutorizarExcepcion = PoliticasAutorizacionAsignaciones.PermisoAutorizarExcepcion;
    private const string PermisoRegistrarPropia = "evaluaciones:registrar_propia";

    private static readonly DateTimeOffset _fechaBaseUtc = new(2026, 11, 24, 15, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _fechaLimiteValidaUtc = new(2026, 12, 4, 15, 0, 0, TimeSpan.Zero);
    private static readonly Guid _idComiteRuta = Guid.Parse("11111111-1111-7111-8111-111111111111");
    private static readonly Guid _idPostulacionRuta = Guid.Parse("22222222-2222-7222-8222-222222222222");
    private static readonly Guid _idEvaluador1Ruta = Guid.Parse("33333333-3333-7333-8333-333333333333");
    private static readonly Guid _idEvaluador2Ruta = Guid.Parse("44444444-4444-7444-8444-444444444444");

    private const string PayloadAsignarValidoJson =
        """{"comiteId":"11111111-1111-7111-8111-111111111111","postulacionId":"22222222-2222-7222-8222-222222222222","fechaLimiteEvaluacion":"2026-12-04T15:00:00Z","usuariosEvaluadoresIds":["33333333-3333-7333-8333-333333333333","44444444-4444-7444-8444-444444444444"]}""";

    private const string PayloadExcepcionValidoJson =
        """{"justificacion":"Único especialista acreditado en el comité para evaluar el expediente."}""";

    private readonly PostulacionesWebApplicationFactory _fabricaBase;

    public AsignacionesApiIntegrationTests(PostulacionesWebApplicationFactory fabricaBase)
    {
        _fabricaBase = fabricaBase;
    }

    // HU 6.2 (RF-06 / RN-POS-04): La asignación manual válida retorna 201 Created con Location, códigos en mayúsculas y persiste una vez.
    [Fact]
    public async Task AsignarEvaluadoresHttp_EnModoManualValido_Retorna201ConLocationYEstadosEnMayusculas()
    {
        // Arrange (Stubs de repositorios + Mock de unidad de trabajo + reloj fijo)
        var coordinadorId = UuidV7.Nuevo();
        var evaluador1Id = UuidV7.Nuevo();
        var evaluador2Id = UuidV7.Nuevo();
        var comite = ComiteEvaluador.Crear(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            "Comité Asignación Manual",
            evaluador1Id,
            _fechaBaseUtc.AddHours(-1),
            coordinadorId);
        var miembro2 = comite.AgregarMiembro(evaluador2Id, TipoEvaluador.Externo, _fechaBaseUtc.AddMinutes(-30), coordinadorId);
        var postulacion = SemillaPostulacionEvaluacionHelper.CrearEnMemoria(comite.ConvocatoriaId, comite.ProgramaBecaId);
        var postulacionId = postulacion.Id;

        var repoComites = Substitute.For<IComiteEvaluadorRepository>();
        repoComites.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>()).Returns(comite);

        var repoPostulaciones = CrearRepoPostulaciones(postulacion);

        var repoAsignaciones = Substitute.For<IAsignacionEvaluacionRepository>();
        repoAsignaciones.ListarVigentesPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>()).Returns([]);

        var uow = Substitute.For<IUnitOfWork>();

        using var fabrica = _fabricaBase.ConConfiguracion(
            servicios =>
            {
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoComites);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoPostulaciones);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoAsignaciones);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, uow);
            },
            new FakeTimeProvider(_fechaBaseUtc));
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            coordinadorId,
            roles: [RolCoordinador],
            permisos: [PermisoGestionarComites]);

        // Act
        var respuesta = await cliente.PostAsJsonAsync(
            "/api/v1/asignaciones-evaluacion",
            new
            {
                comiteId = comite.Id,
                postulacionId,
                fechaLimiteEvaluacion = _fechaLimiteValidaUtc,
                usuariosEvaluadoresIds = new[] { evaluador1Id, evaluador2Id }
            });
        var json = await respuesta.Content.ReadAsStringAsync();
        var dto = await respuesta.Content.ReadFromJsonAsync<AsignacionesPostulacionDto>();

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.Created);
        respuesta.Headers.Location.Should().NotBeNull();
        respuesta.Headers.Location!.ToString()
            .Should().Contain($"/api/v1/asignaciones-evaluacion/postulaciones/{postulacionId}");

        using var doc = JsonDocument.Parse(json);
        var asignacionesJson = doc.RootElement.GetProperty("asignaciones");
        asignacionesJson.GetArrayLength().Should().Be(2);
        asignacionesJson[0].GetProperty("estado").GetString().Should().Be("PENDIENTE");
        asignacionesJson[1].GetProperty("estado").GetString().Should().Be("PENDIENTE");

        dto.Should().NotBeNull();
        dto!.PostulacionId.Should().Be(postulacionId);
        dto.Asignaciones.Should().HaveCount(2);
        dto.Asignaciones.Should().Contain(a =>
            a.ComiteEvaluadorId == comite.Id
            && a.ConvocatoriaId == comite.ConvocatoriaId
            && a.UsuarioEvaluadorId == evaluador1Id
            && a.Estado == "PENDIENTE"
            && a.Version == 1);
        dto.Asignaciones.Should().Contain(a =>
            a.MiembroComiteId == miembro2.Id
            && a.UsuarioEvaluadorId == evaluador2Id
            && a.Estado == "PENDIENTE");
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // HU 6.2 (RF-06): La asignación automática selecciona a los miembros activos con menor carga abierta y retorna 201 Created.
    [Fact]
    public async Task AsignarEvaluadoresHttp_EnModoAutomaticoPorMenorCarga_Retorna201ConEvaluadoresDeMenorCarga()
    {
        // Arrange (Stubs con comité de 3 miembros y cargas 4, 1 y 0 + Mock de unidad de trabajo)
        var coordinadorId = UuidV7.Nuevo();
        var comite = ComiteEvaluador.Crear(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            "Comité Asignación Automática",
            UuidV7.Nuevo(),
            _fechaBaseUtc.AddHours(-1),
            coordinadorId);
        var miembro1 = comite.Miembros.Single();
        var miembro2 = comite.AgregarMiembro(UuidV7.Nuevo(), TipoEvaluador.Interno, _fechaBaseUtc.AddMinutes(-30), coordinadorId);
        var miembro3 = comite.AgregarMiembro(UuidV7.Nuevo(), TipoEvaluador.Externo, _fechaBaseUtc.AddMinutes(-20), coordinadorId);
        var postulacion = SemillaPostulacionEvaluacionHelper.CrearEnMemoria(comite.ConvocatoriaId, comite.ProgramaBecaId);
        var postulacionId = postulacion.Id;

        var repoComites = Substitute.For<IComiteEvaluadorRepository>();
        repoComites.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>()).Returns(comite);

        var repoPostulaciones = CrearRepoPostulaciones(postulacion);

        var repoAsignaciones = Substitute.For<IAsignacionEvaluacionRepository>();
        repoAsignaciones.ListarVigentesPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>()).Returns([]);
        repoAsignaciones.ObtenerCargaPorMiembroAsync(comite.Id, Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, int>
            {
                [miembro1.Id] = 4,
                [miembro2.Id] = 1
            });

        var uow = Substitute.For<IUnitOfWork>();

        using var fabrica = _fabricaBase.ConConfiguracion(
            servicios =>
            {
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoComites);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoPostulaciones);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoAsignaciones);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, uow);
            },
            new FakeTimeProvider(_fechaBaseUtc));
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            coordinadorId,
            roles: [RolCoordinador],
            permisos: [PermisoGestionarComites]);

        // Act
        var respuesta = await cliente.PostAsJsonAsync(
            "/api/v1/asignaciones-evaluacion",
            new
            {
                comiteId = comite.Id,
                postulacionId,
                fechaLimiteEvaluacion = _fechaLimiteValidaUtc,
                cantidadEvaluadores = 2
            });
        var dto = await respuesta.Content.ReadFromJsonAsync<AsignacionesPostulacionDto>();

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.Created);
        dto.Should().NotBeNull();
        dto!.Asignaciones.Select(a => a.MiembroComiteId).Should().Equal(miembro3.Id, miembro2.Id);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // HU 6.2 (RF-06): El coordinador consulta asignaciones por postulación y carga por comité con 200 OK y códigos en mayúsculas.
    [Fact]
    public async Task ConsultarAsignacionesYCargaHttp_ComoCoordinador_Retorna200ConListasYCodigosEnMayusculas()
    {
        // Arrange (Stubs con comité, asignaciones y carga abierta)
        var coordinadorId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var comite = ComiteEvaluador.Crear(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            "Comité Consultas",
            UuidV7.Nuevo(),
            _fechaBaseUtc.AddHours(-1),
            coordinadorId);
        var miembro1 = comite.Miembros.Single();
        var miembro2 = comite.AgregarMiembro(UuidV7.Nuevo(), TipoEvaluador.Externo, _fechaBaseUtc.AddMinutes(-30), coordinadorId);

        var asignacion1 = AsignacionEvaluacion.Crear(
            comite,
            miembro1.Id,
            postulacionId,
            _fechaBaseUtc.AddMinutes(-10),
            _fechaLimiteValidaUtc,
            coordinadorId);
        var asignacion2 = AsignacionEvaluacion.Crear(
            comite,
            miembro2.Id,
            postulacionId,
            _fechaBaseUtc.AddMinutes(-9),
            _fechaLimiteValidaUtc,
            coordinadorId);

        var repoComites = Substitute.For<IComiteEvaluadorRepository>();
        repoComites.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>()).Returns(comite);

        var repoAsignaciones = Substitute.For<IAsignacionEvaluacionRepository>();
        repoAsignaciones.ListarPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([asignacion1, asignacion2]);
        repoAsignaciones.ObtenerCargaPorMiembroAsync(comite.Id, Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, int> { [miembro1.Id] = 2 });

        using var fabrica = _fabricaBase.ConConfiguracion(servicios =>
        {
            PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoComites);
            PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoAsignaciones);
        });
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            coordinadorId,
            roles: [RolCoordinador],
            permisos: [PermisoGestionarComites]);

        // Act
        var respPostulacion = await cliente.GetAsync($"/api/v1/asignaciones-evaluacion/postulaciones/{postulacionId}");
        var dtoPostulacion = await respPostulacion.Content.ReadFromJsonAsync<AsignacionesPostulacionDto>();

        var respCarga = await cliente.GetAsync($"/api/v1/asignaciones-evaluacion/comites/{comite.Id}/carga");
        var carga = await respCarga.Content.ReadFromJsonAsync<IReadOnlyList<CargaEvaluadorDto>>();

        // Assert
        respPostulacion.StatusCode.Should().Be(HttpStatusCode.OK);
        dtoPostulacion.Should().NotBeNull();
        dtoPostulacion!.PostulacionId.Should().Be(postulacionId);
        dtoPostulacion.Asignaciones.Should().HaveCount(2);
        dtoPostulacion.Asignaciones.Should().OnlyContain(a => a.Estado == "PENDIENTE");

        respCarga.StatusCode.Should().Be(HttpStatusCode.OK);
        carga.Should().NotBeNull();
        carga.Should().HaveCount(2);
        carga![0].MiembroComiteId.Should().Be(miembro2.Id);
        carga[0].Tipo.Should().Be("EXTERNO");
        carga[0].Rol.Should().Be("EVALUADOR");
        carga[0].AsignacionesAbiertas.Should().Be(0);
        carga[1].MiembroComiteId.Should().Be(miembro1.Id);
        carga[1].Tipo.Should().Be("INTERNO");
        carga[1].Rol.Should().Be("JEFATURA");
        carga[1].AsignacionesAbiertas.Should().Be(2);
    }

    // HU 6.2 (RF-06 / RF-08 / RN-PLT-02): Mis asignaciones devuelve solo datos del evaluador autenticado, resuelve rubricaEvaluacionId y cumple evaluación ciega.
    [Fact]
    public async Task ObtenerMisAsignacionesHttp_ComoMiembroComite_Retorna200ConEvaluacionCiegaSinCamposSensibles()
    {
        // Arrange (Stubs con asignación del evaluador del token, comité y rúbrica asociada)
        var coordinadorId = UuidV7.Nuevo();
        var evaluadorId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var comite = ComiteEvaluador.Crear(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            "Comité Evaluación Ciega",
            evaluadorId,
            _fechaBaseUtc.AddHours(-1),
            coordinadorId);
        var rubrica = RubricaEvaluacion.Crear(
            comite.ProgramaBecaId,
            comite.ConvocatoriaId,
            "Rúbrica Evaluación Ciega",
            _fechaBaseUtc.AddHours(-2),
            coordinadorId);
        var asignacion = AsignacionEvaluacion.Crear(
            comite,
            comite.Miembros.Single().Id,
            postulacionId,
            _fechaBaseUtc.AddMinutes(-10),
            _fechaLimiteValidaUtc,
            coordinadorId);

        var repoAsignaciones = Substitute.For<IAsignacionEvaluacionRepository>();
        repoAsignaciones.ListarPorEvaluadorAsync(
                evaluadorId,
                EstadoAsignacionEvaluacion.Pendiente,
                1,
                10,
                Arg.Any<CancellationToken>())
            .Returns(new PaginaResultado<AsignacionEvaluacion>([asignacion], 1));

        var repoComites = Substitute.For<IComiteEvaluadorRepository>();
        repoComites.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>()).Returns(comite);

        var repoRubricas = Substitute.For<IConsultaRubricaParaEvaluacionRepository>();
        repoRubricas.ObtenerPorProgramaYConvocatoriaAsync(
                comite.ProgramaBecaId,
                comite.ConvocatoriaId,
                Arg.Any<CancellationToken>())
            .Returns(rubrica);

        using var fabrica = _fabricaBase.ConConfiguracion(servicios =>
        {
            PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoAsignaciones);
            PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoComites);
            PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoRubricas);
        });
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            evaluadorId,
            roles: [RolMiembroComite],
            permisos: [PermisoCalificarEvaluaciones]);

        // Act
        var respuesta = await cliente.GetAsync(
            "/api/v1/asignaciones-evaluacion/mis-asignaciones?estado=PENDIENTE&pagina=1&tamano=10");
        var json = await respuesta.Content.ReadAsStringAsync();
        var pagina = await respuesta.Content.ReadFromJsonAsync<PaginaDto<MiAsignacionDto>>();

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        using var doc = JsonDocument.Parse(json);
        var propiedades = doc.RootElement.GetProperty("items")[0]
            .EnumerateObject()
            .Select(p => p.Name)
            .ToArray();
        propiedades.Should().BeEquivalentTo([
            "asignacionEvaluacionId",
            "postulacionId",
            "convocatoriaId",
            "estado",
            "fechaAsignacion",
            "fechaLimiteEvaluacion",
            "rubricaEvaluacionId"
        ]);

        pagina.Should().NotBeNull();
        pagina!.Pagina.Should().Be(1);
        pagina.Tamano.Should().Be(10);
        pagina.Total.Should().Be(1);
        pagina.Items.Should().ContainSingle();
        pagina.Items[0].AsignacionEvaluacionId.Should().Be(asignacion.Id);
        pagina.Items[0].PostulacionId.Should().Be(postulacionId);
        pagina.Items[0].ConvocatoriaId.Should().Be(comite.ConvocatoriaId);
        pagina.Items[0].Estado.Should().Be("PENDIENTE");
        pagina.Items[0].RubricaEvaluacionId.Should().Be(rubrica.Id);
    }

    // HU 6.2 (RF-06 / RF-08 / RN-PLT-02): Si la convocatoria aún no tiene rúbrica vinculada, mis-asignaciones retorna 200 OK con rubricaEvaluacionId nulo.
    [Fact]
    public async Task ObtenerMisAsignacionesHttp_CuandoConvocatoriaNoTieneRubrica_Retorna200ConRubricaEvaluacionIdNulo()
    {
        // Arrange (Stubs con comité existente y rúbrica inexistente)
        var coordinadorId = UuidV7.Nuevo();
        var evaluadorId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var comite = ComiteEvaluador.Crear(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            "Comité Sin Rúbrica",
            evaluadorId,
            _fechaBaseUtc.AddHours(-1),
            coordinadorId);
        var asignacion = AsignacionEvaluacion.Crear(
            comite,
            comite.Miembros.Single().Id,
            postulacionId,
            _fechaBaseUtc.AddMinutes(-10),
            _fechaLimiteValidaUtc,
            coordinadorId);

        var repoAsignaciones = Substitute.For<IAsignacionEvaluacionRepository>();
        repoAsignaciones.ListarPorEvaluadorAsync(
                evaluadorId,
                null,
                1,
                20,
                Arg.Any<CancellationToken>())
            .Returns(new PaginaResultado<AsignacionEvaluacion>([asignacion], 1));

        var repoComites = Substitute.For<IComiteEvaluadorRepository>();
        repoComites.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>()).Returns(comite);

        var repoRubricas = Substitute.For<IConsultaRubricaParaEvaluacionRepository>();
        repoRubricas.ObtenerPorProgramaYConvocatoriaAsync(
                comite.ProgramaBecaId,
                comite.ConvocatoriaId,
                Arg.Any<CancellationToken>())
            .Returns((RubricaEvaluacion?)null);

        using var fabrica = _fabricaBase.ConConfiguracion(servicios =>
        {
            PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoAsignaciones);
            PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoComites);
            PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoRubricas);
        });
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            evaluadorId,
            roles: [RolMiembroComite],
            permisos: [PermisoCalificarEvaluaciones]);

        // Act
        var respuesta = await cliente.GetAsync("/api/v1/asignaciones-evaluacion/mis-asignaciones");
        var json = await respuesta.Content.ReadAsStringAsync();
        var pagina = await respuesta.Content.ReadFromJsonAsync<PaginaDto<MiAsignacionDto>>();

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        using var doc = JsonDocument.Parse(json);
        doc.RootElement.GetProperty("items")[0]
            .GetProperty("rubricaEvaluacionId")
            .ValueKind.Should().Be(JsonValueKind.Null);

        pagina.Should().NotBeNull();
        pagina!.Items.Should().ContainSingle();
        pagina.Items[0].AsignacionEvaluacionId.Should().Be(asignacion.Id);
        pagina.Items[0].RubricaEvaluacionId.Should().BeNull();
    }

    // HU 6.3 (RF-06 / RN-POS-04): Autorizar excepción de evaluador único retorna 201 Created con Location, justificación recortada y autor del token.
    [Fact]
    public async Task AutorizarExcepcionHttp_ComoCoordinadorConJustificacionValida_Retorna201ConLocationYAutorDelToken()
    {
        // Arrange (Stubs sin excepción previa + Mocks de persistencia + reloj fijo)
        var coordinadorId = UuidV7.Nuevo();
        var postulacion = SemillaPostulacionEvaluacionHelper.CrearEnMemoria(UuidV7.Nuevo());
        var postulacionId = postulacion.Id;
        var repoPostulaciones = CrearRepoPostulaciones(postulacion);
        var repoExcepciones = Substitute.For<IExcepcionEvaluadorUnicoRepository>();
        var repoAsignaciones = Substitute.For<IAsignacionEvaluacionRepository>();
        var uow = Substitute.For<IUnitOfWork>();

        repoExcepciones.ObtenerPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns((AutorizacionExcepcionEvaluadorUnico?)null);
        repoAsignaciones.ListarVigentesPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([]);

        using var fabrica = _fabricaBase.ConConfiguracion(
            servicios =>
            {
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoPostulaciones);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoExcepciones);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoAsignaciones);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, uow);
            },
            new FakeTimeProvider(_fechaBaseUtc));
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            coordinadorId,
            roles: [RolCoordinador],
            permisos: [PermisoAutorizarExcepcion]);

        // Act
        var respuesta = await cliente.PostAsJsonAsync(
            $"/api/v1/asignaciones-evaluacion/postulaciones/{postulacionId}/excepcion-evaluador-unico",
            new { justificacion = "  Único especialista disponible en inteligencia artificial aplicada.  " });
        var dto = await respuesta.Content.ReadFromJsonAsync<ExcepcionEvaluadorUnicoDto>();

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.Created);
        respuesta.Headers.Location.Should().NotBeNull();
        respuesta.Headers.Location!.ToString()
            .Should().Contain($"/api/v1/asignaciones-evaluacion/postulaciones/{postulacionId}/excepcion-evaluador-unico");

        dto.Should().NotBeNull();
        dto!.Id.Should().NotBeEmpty();
        dto.PostulacionId.Should().Be(postulacionId);
        dto.Justificacion.Should().Be("Único especialista disponible en inteligencia artificial aplicada.");
        dto.UsuarioAutorizadorId.Should().Be(coordinadorId);
        dto.FechaAutorizacion.Should().Be(_fechaBaseUtc);
        dto.FechaAutorizacion.Offset.Should().Be(TimeSpan.Zero);

        await repoExcepciones.Received(1)
            .AgregarAsync(Arg.Is<AutorizacionExcepcionEvaluadorUnico>(e => e.PostulacionId == postulacionId), Arg.Any<CancellationToken>());
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // HU 6.3 (RF-06): Consultar la excepción de evaluador único existente retorna 200 OK con sus metadatos.
    [Fact]
    public async Task ObtenerExcepcionHttp_CuandoExisteParaPostulacion_Retorna200ConDetalleDeAutorizacion()
    {
        // Arrange (Stub con excepción previamente autorizada)
        var coordinadorId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var fechaAutorizacion = new DateTimeOffset(2026, 11, 24, 18, 30, 0, TimeSpan.Zero);
        var autorizacion = AutorizacionExcepcionEvaluadorUnico.Crear(
            postulacionId,
            "Solo un evaluador externo disponible en la especialidad requerida.",
            fechaAutorizacion,
            coordinadorId,
            UuidV7.Nuevo());

        var repoExcepciones = Substitute.For<IExcepcionEvaluadorUnicoRepository>();
        repoExcepciones.ObtenerPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns(autorizacion);

        using var fabrica = _fabricaBase.ConConfiguracion(
            servicios => PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoExcepciones));
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            coordinadorId,
            roles: [RolCoordinador],
            permisos: [PermisoGestionarComites]);

        // Act
        var respuesta = await cliente.GetAsync(
            $"/api/v1/asignaciones-evaluacion/postulaciones/{postulacionId}/excepcion-evaluador-unico");
        var dto = await respuesta.Content.ReadFromJsonAsync<ExcepcionEvaluadorUnicoDto>();

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        dto.Should().NotBeNull();
        dto!.Id.Should().Be(autorizacion.Id);
        dto.PostulacionId.Should().Be(postulacionId);
        dto.Justificacion.Should().Be("Solo un evaluador externo disponible en la especialidad requerida.");
        dto.UsuarioAutorizadorId.Should().Be(coordinadorId);
        dto.FechaAutorizacion.Should().Be(fechaAutorizacion);
    }

    // HU 6.3 (RF-06 / RN-POS-04): Sin excepción rechaza 1 evaluador (422); tras autorizar excepción, habilita asignar 1 evaluador (201).
    [Fact]
    public async Task FlujoExcepcionEvaluadorUnicoHttp_SinExcepcionRechaza422YLuegoAutorizaYAsignaUnEvaluador()
    {
        // Arrange (Fake en memoria para excepción + Stubs de comité, postulación y asignaciones + reloj fijo)
        var coordinadorId = UuidV7.Nuevo();
        var evaluadorUnicoId = UuidV7.Nuevo();
        var comite = ComiteEvaluador.Crear(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            "Comité Flujo Excepción",
            evaluadorUnicoId,
            _fechaBaseUtc.AddHours(-1),
            coordinadorId);
        var postulacion = SemillaPostulacionEvaluacionHelper.CrearEnMemoria(comite.ConvocatoriaId, comite.ProgramaBecaId);
        var postulacionId = postulacion.Id;

        AutorizacionExcepcionEvaluadorUnico? excepcionPersistida = null;

        var repoComites = Substitute.For<IComiteEvaluadorRepository>();
        repoComites.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>()).Returns(comite);

        var repoPostulaciones = CrearRepoPostulaciones(postulacion);

        var repoAsignaciones = Substitute.For<IAsignacionEvaluacionRepository>();
        repoAsignaciones.ListarVigentesPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>()).Returns([]);

        var repoExcepciones = Substitute.For<IExcepcionEvaluadorUnicoRepository>();
        repoExcepciones.ObtenerPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns(_ => excepcionPersistida);
        repoExcepciones.AgregarAsync(
                Arg.Do<AutorizacionExcepcionEvaluadorUnico>(autorizacion => excepcionPersistida = autorizacion),
                Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        using var fabrica = _fabricaBase.ConConfiguracion(
            servicios =>
            {
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoComites);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoPostulaciones);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoAsignaciones);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoExcepciones);
            },
            new FakeTimeProvider(_fechaBaseUtc));
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            coordinadorId,
            roles: [RolCoordinador],
            permisos: [PermisoGestionarComites, PermisoAutorizarExcepcion]);

        // Act
        var respSinExcepcion = await cliente.PostAsJsonAsync(
            "/api/v1/asignaciones-evaluacion",
            new
            {
                comiteId = comite.Id,
                postulacionId,
                fechaLimiteEvaluacion = _fechaLimiteValidaUtc,
                usuariosEvaluadoresIds = new[] { evaluadorUnicoId }
            });

        var respAutorizar = await cliente.PostAsJsonAsync(
            $"/api/v1/asignaciones-evaluacion/postulaciones/{postulacionId}/excepcion-evaluador-unico",
            new { justificacion = "El comité solo cuenta con un especialista activo en esta línea de investigación." });

        var respConExcepcion = await cliente.PostAsJsonAsync(
            "/api/v1/asignaciones-evaluacion",
            new
            {
                comiteId = comite.Id,
                postulacionId,
                fechaLimiteEvaluacion = _fechaLimiteValidaUtc,
                usuariosEvaluadoresIds = new[] { evaluadorUnicoId }
            });
        var dtoAsignacion = await respConExcepcion.Content.ReadFromJsonAsync<AsignacionesPostulacionDto>();

        // Assert
        respSinExcepcion.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await VerificarCodigoErrorAsync(respSinExcepcion, EvaluadoresInsuficientesException.CodigoError);

        respAutorizar.StatusCode.Should().Be(HttpStatusCode.Created);

        respConExcepcion.StatusCode.Should().Be(HttpStatusCode.Created);
        dtoAsignacion.Should().NotBeNull();
        dtoAsignacion!.PostulacionId.Should().Be(postulacionId);
        dtoAsignacion.Asignaciones.Should().ContainSingle();
        dtoAsignacion.Asignaciones[0].UsuarioEvaluadorId.Should().Be(evaluadorUnicoId);
        dtoAsignacion.Asignaciones[0].Estado.Should().Be("PENDIENTE");
    }

    // HU 6.3 y HU 37.1 (RF-06 / RN-POS-06 / PBAC): Usuario con solo asignaciones:autorizar_excepcion (sin comites:gestionar) autoriza (201) y sigue Location con GET recibiendo 200 OK.
    [Fact]
    public async Task AutorizarExcepcionHttp_ConSoloPermisoAutorizarExcepcionYSeguirLocation_Retorna201Y200Ok()
    {
        // Arrange (Fake en memoria para excepción + Mock de unidad de trabajo + cliente sin comites:gestionar)
        var direccionId = UuidV7.Nuevo();
        var postulacion = SemillaPostulacionEvaluacionHelper.CrearEnMemoria(UuidV7.Nuevo());
        var postulacionId = postulacion.Id;
        AutorizacionExcepcionEvaluadorUnico? excepcionGuardada = null;

        var repoPostulaciones = CrearRepoPostulaciones(postulacion);
        var repoExcepciones = Substitute.For<IExcepcionEvaluadorUnicoRepository>();
        var repoAsignaciones = Substitute.For<IAsignacionEvaluacionRepository>();
        var uow = Substitute.For<IUnitOfWork>();

        repoExcepciones.ObtenerPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns(_ => excepcionGuardada);
        repoExcepciones.AgregarAsync(
                Arg.Do<AutorizacionExcepcionEvaluadorUnico>(autorizacion => excepcionGuardada = autorizacion),
                Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        repoAsignaciones.ListarVigentesPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([]);

        using var fabrica = _fabricaBase.ConConfiguracion(
            servicios =>
            {
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoPostulaciones);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoExcepciones);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoAsignaciones);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, uow);
            },
            new FakeTimeProvider(_fechaBaseUtc));
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            direccionId,
            roles: [RolDireccion],
            permisos: [PermisoAutorizarExcepcion]);

        // Act
        var respPost = await cliente.PostAsJsonAsync(
            $"/api/v1/asignaciones-evaluacion/postulaciones/{postulacionId}/excepcion-evaluador-unico",
            new { justificacion = "Autorización delegada a Dirección ante conflicto de interés del coordinador." });
        var dtoCreado = await respPost.Content.ReadFromJsonAsync<ExcepcionEvaluadorUnicoDto>();
        var respGetLocation = await cliente.GetAsync(respPost.Headers.Location);
        var dtoConsultado = await respGetLocation.Content.ReadFromJsonAsync<ExcepcionEvaluadorUnicoDto>();

        // Assert
        respPost.StatusCode.Should().Be(HttpStatusCode.Created);
        respPost.Headers.Location.Should().NotBeNull();
        dtoCreado.Should().NotBeNull();
        dtoCreado!.UsuarioAutorizadorId.Should().Be(direccionId);

        respGetLocation.StatusCode.Should().Be(HttpStatusCode.OK);
        dtoConsultado.Should().NotBeNull();
        dtoConsultado!.Id.Should().Be(dtoCreado.Id);
        dtoConsultado.PostulacionId.Should().Be(postulacionId);
        dtoConsultado.UsuarioAutorizadorId.Should().Be(direccionId);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // HU 6.3 (RF-06 / RN-POS-06): Un decisor con conflicto de interés declarado recibe 403 CONFLICTO_INTERES_DECISOR sin persistir.
    [Fact]
    public async Task AutorizarExcepcionHttp_CuandoDecisorTieneConflictoDeInteres_Retorna403ConflictoInteresDecisor()
    {
        // Arrange (Stubs indicando conflicto de interés del decisor + Mock de unidad de trabajo)
        var coordinadorId = UuidV7.Nuevo();
        var convocatoriaId = UuidV7.Nuevo();
        var postulacion = SemillaPostulacionEvaluacionHelper.CrearEnMemoria(convocatoriaId);
        var postulacionId = postulacion.Id;

        var repoPostulaciones = CrearRepoPostulaciones(postulacion);

        var repoExcepciones = Substitute.For<IExcepcionEvaluadorUnicoRepository>();
        repoExcepciones.ObtenerPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns((AutorizacionExcepcionEvaluadorUnico?)null);

        var repoAsignaciones = Substitute.For<IAsignacionEvaluacionRepository>();
        repoAsignaciones.ListarVigentesPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([]);

        var verificadorConflicto = Substitute.For<IVerificadorConflictoInteresDecisor>();
        verificadorConflicto.TieneConflictoEnPostulacionesAsync(
                convocatoriaId,
                coordinadorId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>())
            .Returns(true);

        var uow = Substitute.For<IUnitOfWork>();

        using var fabrica = _fabricaBase.ConConfiguracion(servicios =>
        {
            PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoPostulaciones);
            PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoExcepciones);
            PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoAsignaciones);
            PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, verificadorConflicto);
            PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, uow);
        });
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            coordinadorId,
            roles: [RolCoordinador],
            permisos: [PermisoAutorizarExcepcion]);

        // Act
        var respuesta = await cliente.PostAsJsonAsync(
            $"/api/v1/asignaciones-evaluacion/postulaciones/{postulacionId}/excepcion-evaluador-unico",
            new { justificacion = "Intento de autorización con conflicto de interés activo del decisor." });

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await VerificarCodigoErrorAsync(respuesta, ConflictoInteresDecisorExcepcionEvaluadorUnicoException.CodigoError);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 6.2 y HU 6.3 (RF-06): Los payloads inválidos, estado inválido, justificación nula/vacía/corta/larga y Guid.Empty responden 400 con código contractual.
    [Theory]
    [MemberData(nameof(SolicitudesConValidacionFallida))]
    public async Task ValidacionHttp_ConPayloadEstadoJustificacionORutaInvalida_Retorna400ConCodigoContractual(
        string permiso,
        string metodoHttp,
        string ruta,
        string? jsonPayload,
        string codigoEsperado)
    {
        // Arrange (Mock de unidad de trabajo para verificar no-persistencia)
        var uow = Substitute.For<IUnitOfWork>();
        using var fabrica = _fabricaBase.ConConfiguracion(
            servicios => PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, uow));
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            UuidV7.Nuevo(),
            roles: [RolPersonalizadoOcp],
            permisos: [permiso]);
        using var solicitud = CrearSolicitudHttp(metodoHttp, ruta, jsonPayload);

        // Act
        var respuesta = await cliente.SendAsync(solicitud);

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        await VerificarCodigoErrorAsync(respuesta, codigoEsperado);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 6.2 y HU 6.3 (RF-06 / INT-12): Los errores de negocio de asignaciones y excepciones se traducen a 404, 409 y 422 sin persistir.
    [Theory]
    [MemberData(nameof(EscenariosTraduccionErroresDominio))]
    public async Task ErroresDominioHttp_AlFallarOperacionDeAsignaciones_TraduceACodigoHttpYNegocioEsperados(
        string metodoHttp,
        string plantillaRuta,
        string? plantillaPayloadJson,
        HttpStatusCode estadoEsperado,
        string codigoErrorEsperado)
    {
        // Arrange (Stubs preparados para cada escenario de dominio + Mock de unidad de trabajo + reloj fijo)
        var coordinadorId = UuidV7.Nuevo();
        var evaluador1Id = UuidV7.Nuevo();
        var evaluador2Id = UuidV7.Nuevo();
        var evaluadorConflictoId = UuidV7.Nuevo();

        var comiteActivo = ComiteEvaluador.Crear(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            "Comité Activo Errores",
            evaluador1Id,
            _fechaBaseUtc.AddHours(-1),
            coordinadorId);
        var miembro1 = comiteActivo.Miembros.Single();
        var miembro2 = comiteActivo.AgregarMiembro(evaluador2Id, TipoEvaluador.Externo, _fechaBaseUtc.AddMinutes(-30), coordinadorId);
        comiteActivo.AgregarMiembro(evaluadorConflictoId, TipoEvaluador.Externo, _fechaBaseUtc.AddMinutes(-20), coordinadorId);

        var comiteInactivo = CrearComiteInactivo(
            comiteActivo.ConvocatoriaId,
            coordinadorId,
            evaluador1Id,
            evaluador2Id);

        var postulacionVacia = SemillaPostulacionEvaluacionHelper.CrearEnMemoria(
            comiteActivo.ConvocatoriaId,
            comiteActivo.ProgramaBecaId);
        var postulacionConDosVigentes = SemillaPostulacionEvaluacionHelper.CrearEnMemoria(
            comiteActivo.ConvocatoriaId,
            comiteActivo.ProgramaBecaId);
        var postulacionConExcepcion = SemillaPostulacionEvaluacionHelper.CrearEnMemoria(
            comiteActivo.ConvocatoriaId,
            comiteActivo.ProgramaBecaId);
        var postulacionConConflicto = SemillaPostulacionEvaluacionHelper.CrearEnMemoria(
            comiteActivo.ConvocatoriaId,
            comiteActivo.ProgramaBecaId);
        var postulacionOtraConvocatoria = SemillaPostulacionEvaluacionHelper.CrearEnMemoria(
            UuidV7.Nuevo(),
            comiteActivo.ProgramaBecaId);
        var postulacionNoEnEvaluacion = SemillaPostulacionEvaluacionHelper.CrearEnMemoria(
            comiteActivo.ConvocatoriaId,
            comiteActivo.ProgramaBecaId,
            EstadoPostulacion.EnVerificacion);
        var postulacionInexistenteId = UuidV7.Nuevo();

        var asignacionPrevia1 = AsignacionEvaluacion.Crear(
            comiteActivo,
            miembro1.Id,
            postulacionConDosVigentes.Id,
            _fechaBaseUtc.AddMinutes(-10),
            _fechaLimiteValidaUtc,
            coordinadorId);
        var asignacionPrevia2 = AsignacionEvaluacion.Crear(
            comiteActivo,
            miembro2.Id,
            postulacionConDosVigentes.Id,
            _fechaBaseUtc.AddMinutes(-9),
            _fechaLimiteValidaUtc,
            coordinadorId);

        var excepcionExistente = AutorizacionExcepcionEvaluadorUnico.Crear(
            postulacionConExcepcion.Id,
            "Justificación previa registrada para la postulación.",
            _fechaBaseUtc.AddMinutes(-5),
            coordinadorId,
            UuidV7.Nuevo());

        var repoComites = Substitute.For<IComiteEvaluadorRepository>();
        repoComites.ObtenerPorIdAsync(comiteActivo.Id, Arg.Any<CancellationToken>()).Returns(comiteActivo);
        repoComites.ObtenerPorIdAsync(comiteInactivo.Id, Arg.Any<CancellationToken>()).Returns(comiteInactivo);
        repoComites.ObtenerPorIdAsync(_idComiteRuta, Arg.Any<CancellationToken>()).Returns((ComiteEvaluador?)null);

        var repoPostulaciones = CrearRepoPostulaciones(
            postulacionVacia,
            postulacionConDosVigentes,
            postulacionConExcepcion,
            postulacionConConflicto,
            postulacionOtraConvocatoria,
            postulacionNoEnEvaluacion);
        repoPostulaciones.ObtenerPorIdAsync(postulacionInexistenteId, Arg.Any<CancellationToken>())
            .Returns((Postulacion?)null);

        var repoAsignaciones = Substitute.For<IAsignacionEvaluacionRepository>();
        repoAsignaciones.ListarVigentesPorPostulacionAsync(postulacionVacia.Id, Arg.Any<CancellationToken>()).Returns([]);
        repoAsignaciones.ListarVigentesPorPostulacionAsync(postulacionConExcepcion.Id, Arg.Any<CancellationToken>()).Returns([]);
        repoAsignaciones.ListarVigentesPorPostulacionAsync(postulacionConConflicto.Id, Arg.Any<CancellationToken>()).Returns([]);
        repoAsignaciones.ListarVigentesPorPostulacionAsync(postulacionConDosVigentes.Id, Arg.Any<CancellationToken>())
            .Returns([asignacionPrevia1, asignacionPrevia2]);

        var repoExcepciones = Substitute.For<IExcepcionEvaluadorUnicoRepository>();
        repoExcepciones.ObtenerPorPostulacionAsync(postulacionConExcepcion.Id, Arg.Any<CancellationToken>())
            .Returns(excepcionExistente);
        repoExcepciones.ObtenerPorPostulacionAsync(_idPostulacionRuta, Arg.Any<CancellationToken>())
            .Returns((AutorizacionExcepcionEvaluadorUnico?)null);

        var repoConflictos = Substitute.For<IConflictoInteresRepository>();
        repoConflictos.ListarUsuariosConConflictoPorPostulacionAsync(postulacionConConflicto.Id, Arg.Any<CancellationToken>())
            .Returns([evaluadorConflictoId]);

        var uow = Substitute.For<IUnitOfWork>();

        using var fabrica = _fabricaBase.ConConfiguracion(
            servicios =>
            {
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoComites);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoPostulaciones);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoAsignaciones);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoExcepciones);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoConflictos);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, uow);
            },
            new FakeTimeProvider(_fechaBaseUtc));
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            coordinadorId,
            roles: [RolCoordinador],
            permisos: [PermisoGestionarComites, PermisoAutorizarExcepcion]);

        var marcadores = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["{comiteActivoId}"] = comiteActivo.Id.ToString(),
            ["{comiteInactivoId}"] = comiteInactivo.Id.ToString(),
            ["{evaluador1Id}"] = evaluador1Id.ToString(),
            ["{evaluador2Id}"] = evaluador2Id.ToString(),
            ["{evaluadorConflictoId}"] = evaluadorConflictoId.ToString(),
            ["{postulacionVaciaId}"] = postulacionVacia.Id.ToString(),
            ["{postulacionConDosVigentesId}"] = postulacionConDosVigentes.Id.ToString(),
            ["{postulacionConExcepcionId}"] = postulacionConExcepcion.Id.ToString(),
            ["{postulacionConConflictoId}"] = postulacionConConflicto.Id.ToString(),
            ["{postulacionInexistenteId}"] = postulacionInexistenteId.ToString(),
            ["{postulacionOtraConvocatoriaId}"] = postulacionOtraConvocatoria.Id.ToString(),
            ["{postulacionNoEnEvaluacionId}"] = postulacionNoEnEvaluacion.Id.ToString()
        };

        var ruta = ResolverMarcadores(plantillaRuta, marcadores);
        var payload = ResolverMarcadoresOpcional(plantillaPayloadJson, marcadores);
        using var solicitud = CrearSolicitudHttp(metodoHttp, ruta, payload);

        // Act
        var respuesta = await cliente.SendAsync(solicitud);

        // Assert
        respuesta.StatusCode.Should().Be(estadoEsperado);
        await VerificarCodigoErrorAsync(respuesta, codigoErrorEsperado);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 6.2 y HU 6.3 (RF-06): Todas las rutas de asignaciones y excepciones exigen autenticación y responden 401 sin token.
    [Theory]
    [MemberData(nameof(TodasLasRutasDeAsignaciones))]
    public async Task AutenticacionHttp_SinTokenEnRutasDeAsignaciones_Retorna401Unauthorized(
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

    // HU 6.2, HU 6.3 y HU 37.1 (RF-06 / PBAC): Roles legados sin permissions, permisos cruzados y evaluaciones:registrar_propia reciben 403 PERMISO_DENEGADO.
    [Theory]
    [MemberData(nameof(EscenariosDenegadosPorPbac))]
    public async Task AutorizacionHttp_SinPermisoPbacRequeridoEnRutasDeAsignaciones_Retorna403PermisoDenegado(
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

    // HU 37.1 (RF-06 / OCP): Roles personalizados portando comites:gestionar, evaluaciones:calificar o asignaciones:autorizar_excepcion acceden a sus rutas correspondientes.
    [Fact]
    public async Task AutorizacionPbacHttp_ConRolPersonalizadoOcpYPermisosDeAsignaciones_ConcedeAcceso()
    {
        // Arrange (Stubs mínimos + tres clientes con rol personalizado OCP)
        var postulacion = SemillaPostulacionEvaluacionHelper.CrearEnMemoria(UuidV7.Nuevo());
        var evaluadorOcpId = UuidV7.Nuevo();
        AutorizacionExcepcionEvaluadorUnico? excepcionGuardada = null;

        var repoPostulaciones = CrearRepoPostulaciones(postulacion);
        var repoAsignaciones = Substitute.For<IAsignacionEvaluacionRepository>();
        repoAsignaciones.ListarPorPostulacionAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns([]);
        repoAsignaciones.ListarVigentesPorPostulacionAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns([]);
        repoAsignaciones.ListarPorEvaluadorAsync(evaluadorOcpId, null, 1, 20, Arg.Any<CancellationToken>())
            .Returns(new PaginaResultado<AsignacionEvaluacion>([], 0));

        var repoExcepciones = Substitute.For<IExcepcionEvaluadorUnicoRepository>();
        repoExcepciones.ObtenerPorPostulacionAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns(_ => excepcionGuardada);
        repoExcepciones.AgregarAsync(
                Arg.Do<AutorizacionExcepcionEvaluadorUnico>(excepcion => excepcionGuardada = excepcion),
                Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        using var fabrica = _fabricaBase.ConConfiguracion(
            servicios =>
            {
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoPostulaciones);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoAsignaciones);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoExcepciones);
            },
            new FakeTimeProvider(_fechaBaseUtc));

        using var clienteComitesOcp = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            UuidV7.Nuevo(),
            roles: [RolPersonalizadoOcp],
            permisos: [PermisoGestionarComites]);
        using var clienteEvaluadorOcp = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            evaluadorOcpId,
            roles: [RolPersonalizadoOcp],
            permisos: [PermisoCalificarEvaluaciones]);
        using var clienteExcepcionOcp = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            UuidV7.Nuevo(),
            roles: [RolPersonalizadoOcp],
            permisos: [PermisoAutorizarExcepcion]);

        // Act
        var respPostulacion = await clienteComitesOcp.GetAsync($"/api/v1/asignaciones-evaluacion/postulaciones/{postulacion.Id}");
        var respMisAsignaciones = await clienteEvaluadorOcp.GetAsync("/api/v1/asignaciones-evaluacion/mis-asignaciones");
        var respPostExcepcion = await clienteExcepcionOcp.PostAsJsonAsync(
            $"/api/v1/asignaciones-evaluacion/postulaciones/{postulacion.Id}/excepcion-evaluador-unico",
            new { justificacion = "Autorización por rol personalizado OCP con permiso de excepción." });
        var respGetExcepcionPorAutorizador = await clienteExcepcionOcp.GetAsync(respPostExcepcion.Headers.Location);
        var respGetExcepcionPorComites = await clienteComitesOcp.GetAsync(respPostExcepcion.Headers.Location);

        // Assert
        respPostulacion.StatusCode.Should().Be(HttpStatusCode.OK);
        respMisAsignaciones.StatusCode.Should().Be(HttpStatusCode.OK);
        respPostExcepcion.StatusCode.Should().Be(HttpStatusCode.Created);
        respGetExcepcionPorAutorizador.StatusCode.Should().Be(HttpStatusCode.OK);
        respGetExcepcionPorComites.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    public static TheoryData<string, string, string, string?, string> SolicitudesConValidacionFallida()
        => new()
        {
            { PermisoGestionarComites, "POST", "/api/v1/asignaciones-evaluacion", """{"comiteId":"00000000-0000-0000-0000-000000000000","postulacionId":"00000000-0000-0000-0000-000000000000","fechaLimiteEvaluacion":"0001-01-01T00:00:00Z"}""", CodigoValidacionFallida },
            { PermisoGestionarComites, "POST", "/api/v1/asignaciones-evaluacion", $$"""{"comiteId":"{{_idComiteRuta}}","postulacionId":"{{_idPostulacionRuta}}","fechaLimiteEvaluacion":"2026-12-04T15:00:00Z","usuariosEvaluadoresIds":["{{_idEvaluador1Ruta}}"],"cantidadEvaluadores":2}""", CodigoValidacionFallida },
            { PermisoGestionarComites, "GET", "/api/v1/asignaciones-evaluacion/postulaciones/00000000-0000-0000-0000-000000000000", null, CodigoValidacionFallida },
            { PermisoGestionarComites, "GET", "/api/v1/asignaciones-evaluacion/comites/00000000-0000-0000-0000-000000000000/carga", null, CodigoValidacionFallida },
            { PermisoCalificarEvaluaciones, "GET", "/api/v1/asignaciones-evaluacion/mis-asignaciones?estado=INVALIDO", null, CodigoValidacionFallida },
            { PermisoCalificarEvaluaciones, "GET", "/api/v1/asignaciones-evaluacion/mis-asignaciones?pagina=0", null, CodigoValidacionFallida },
            { PermisoCalificarEvaluaciones, "GET", "/api/v1/asignaciones-evaluacion/mis-asignaciones?tamano=0", null, CodigoValidacionFallida },
            { PermisoCalificarEvaluaciones, "GET", "/api/v1/asignaciones-evaluacion/mis-asignaciones?tamano=101", null, CodigoValidacionFallida },
            { PermisoAutorizarExcepcion, "POST", "/api/v1/asignaciones-evaluacion/postulaciones/00000000-0000-0000-0000-000000000000/excepcion-evaluador-unico", PayloadExcepcionValidoJson, CodigoValidacionFallida },
            { PermisoGestionarComites, "GET", "/api/v1/asignaciones-evaluacion/postulaciones/00000000-0000-0000-0000-000000000000/excepcion-evaluador-unico", null, CodigoValidacionFallida },
            { PermisoAutorizarExcepcion, "POST", $"/api/v1/asignaciones-evaluacion/postulaciones/{_idPostulacionRuta}/excepcion-evaluador-unico", """{"justificacion":null}""", JustificacionExcepcionInvalidaException.CodigoError },
            { PermisoAutorizarExcepcion, "POST", $"/api/v1/asignaciones-evaluacion/postulaciones/{_idPostulacionRuta}/excepcion-evaluador-unico", "{}", JustificacionExcepcionInvalidaException.CodigoError },
            { PermisoAutorizarExcepcion, "POST", $"/api/v1/asignaciones-evaluacion/postulaciones/{_idPostulacionRuta}/excepcion-evaluador-unico", """{"justificacion":""}""", JustificacionExcepcionInvalidaException.CodigoError },
            { PermisoAutorizarExcepcion, "POST", $"/api/v1/asignaciones-evaluacion/postulaciones/{_idPostulacionRuta}/excepcion-evaluador-unico", """{"justificacion":"     "}""", JustificacionExcepcionInvalidaException.CodigoError },
            { PermisoAutorizarExcepcion, "POST", $"/api/v1/asignaciones-evaluacion/postulaciones/{_idPostulacionRuta}/excepcion-evaluador-unico", """{"justificacion":"123456789"}""", JustificacionExcepcionInvalidaException.CodigoError },
            { PermisoAutorizarExcepcion, "POST", $"/api/v1/asignaciones-evaluacion/postulaciones/{_idPostulacionRuta}/excepcion-evaluador-unico", $$"""{"justificacion":"{{new string('x', AutorizacionExcepcionEvaluadorUnico.LongitudMaximaJustificacion + 1)}}"}""", JustificacionExcepcionInvalidaException.CodigoError }
        };

    public static TheoryData<string, string, string?, HttpStatusCode, string> EscenariosTraduccionErroresDominio()
        => new()
        {
            { "POST", "/api/v1/asignaciones-evaluacion", PayloadAsignarValidoJson, HttpStatusCode.NotFound, ComiteNoEncontradoException.CodigoError },
            { "GET", $"/api/v1/asignaciones-evaluacion/comites/{_idComiteRuta}/carga", null, HttpStatusCode.NotFound, ComiteNoEncontradoException.CodigoError },
            { "GET", $"/api/v1/asignaciones-evaluacion/postulaciones/{_idPostulacionRuta}/excepcion-evaluador-unico", null, HttpStatusCode.NotFound, ExcepcionEvaluadorUnicoNoEncontradaException.CodigoError },
            { "POST", "/api/v1/asignaciones-evaluacion", """{"comiteId":"{comiteActivoId}","postulacionId":"{postulacionConDosVigentesId}","fechaLimiteEvaluacion":"2026-12-04T15:00:00Z","usuariosEvaluadoresIds":["{evaluador1Id}"]}""", HttpStatusCode.Conflict, AsignacionDuplicadaException.CodigoError },
            { "POST", "/api/v1/asignaciones-evaluacion/postulaciones/{postulacionConExcepcionId}/excepcion-evaluador-unico", PayloadExcepcionValidoJson, HttpStatusCode.Conflict, ExcepcionEvaluadorUnicoYaAutorizadaException.CodigoError },
            { "POST", "/api/v1/asignaciones-evaluacion", """{"comiteId":"{comiteActivoId}","postulacionId":"{postulacionVaciaId}","fechaLimiteEvaluacion":"2026-12-04T15:00:00Z","usuariosEvaluadoresIds":["{evaluador1Id}","{evaluador1Id}"]}""", HttpStatusCode.UnprocessableEntity, EvaluadoresInsuficientesException.CodigoError },
            { "POST", "/api/v1/asignaciones-evaluacion", $$"""{"comiteId":"{comiteActivoId}","postulacionId":"{postulacionVaciaId}","fechaLimiteEvaluacion":"2026-12-04T15:00:00Z","usuariosEvaluadoresIds":["{evaluador1Id}","{{_idEvaluador2Ruta}}"]}""", HttpStatusCode.UnprocessableEntity, EvaluadorNoMiembroActivoException.CodigoError },
            { "POST", "/api/v1/asignaciones-evaluacion", """{"comiteId":"{comiteActivoId}","postulacionId":"{postulacionVaciaId}","fechaLimiteEvaluacion":"2026-11-24T14:45:00Z","usuariosEvaluadoresIds":["{evaluador1Id}","{evaluador2Id}"]}""", HttpStatusCode.UnprocessableEntity, AsignacionEvaluacionInvalidaException.CodigoError },
            { "POST", "/api/v1/asignaciones-evaluacion", """{"comiteId":"{comiteInactivoId}","postulacionId":"{postulacionVaciaId}","fechaLimiteEvaluacion":"2026-12-04T15:00:00Z","usuariosEvaluadoresIds":["{evaluador1Id}","{evaluador2Id}"]}""", HttpStatusCode.UnprocessableEntity, ComiteInactivoException.CodigoError },
            { "POST", "/api/v1/asignaciones-evaluacion", """{"comiteId":"{comiteActivoId}","postulacionId":"{postulacionConConflictoId}","fechaLimiteEvaluacion":"2026-12-04T15:00:00Z","usuariosEvaluadoresIds":["{evaluador1Id}","{evaluadorConflictoId}"]}""", HttpStatusCode.UnprocessableEntity, EvaluadorConConflictoInteresException.CodigoError },
            { "POST", "/api/v1/asignaciones-evaluacion/postulaciones/{postulacionConDosVigentesId}/excepcion-evaluador-unico", PayloadExcepcionValidoJson, HttpStatusCode.UnprocessableEntity, ExcepcionEvaluadorUnicoNoAplicableException.CodigoError },
            { "POST", "/api/v1/asignaciones-evaluacion", """{"comiteId":"{comiteActivoId}","postulacionId":"{postulacionInexistenteId}","fechaLimiteEvaluacion":"2026-12-04T15:00:00Z","usuariosEvaluadoresIds":["{evaluador1Id}","{evaluador2Id}"]}""", HttpStatusCode.NotFound, PostulacionNoEncontradaException.CodigoError },
            { "POST", "/api/v1/asignaciones-evaluacion", """{"comiteId":"{comiteActivoId}","postulacionId":"{postulacionOtraConvocatoriaId}","fechaLimiteEvaluacion":"2026-12-04T15:00:00Z","usuariosEvaluadoresIds":["{evaluador1Id}","{evaluador2Id}"]}""", HttpStatusCode.UnprocessableEntity, AsignacionEvaluacionInvalidaException.CodigoError },
            { "POST", "/api/v1/asignaciones-evaluacion", """{"comiteId":"{comiteActivoId}","postulacionId":"{postulacionNoEnEvaluacionId}","fechaLimiteEvaluacion":"2026-12-04T15:00:00Z","usuariosEvaluadoresIds":["{evaluador1Id}","{evaluador2Id}"]}""", HttpStatusCode.Conflict, PostulacionNoEnEvaluacionException.CodigoError },
            { "POST", "/api/v1/asignaciones-evaluacion/postulaciones/{postulacionInexistenteId}/excepcion-evaluador-unico", PayloadExcepcionValidoJson, HttpStatusCode.NotFound, PostulacionNoEncontradaException.CodigoError },
            { "POST", "/api/v1/asignaciones-evaluacion/postulaciones/{postulacionNoEnEvaluacionId}/excepcion-evaluador-unico", PayloadExcepcionValidoJson, HttpStatusCode.Conflict, PostulacionNoEnEvaluacionException.CodigoError }
        };

    public static TheoryData<string, string, string?> TodasLasRutasDeAsignaciones()
        => new()
        {
            { "POST", "/api/v1/asignaciones-evaluacion", PayloadAsignarValidoJson },
            { "GET", $"/api/v1/asignaciones-evaluacion/postulaciones/{_idPostulacionRuta}", null },
            { "GET", $"/api/v1/asignaciones-evaluacion/comites/{_idComiteRuta}/carga", null },
            { "GET", "/api/v1/asignaciones-evaluacion/mis-asignaciones", null },
            { "POST", $"/api/v1/asignaciones-evaluacion/postulaciones/{_idPostulacionRuta}/excepcion-evaluador-unico", PayloadExcepcionValidoJson },
            { "GET", $"/api/v1/asignaciones-evaluacion/postulaciones/{_idPostulacionRuta}/excepcion-evaluador-unico", null }
        };

    public static TheoryData<string, string[], string, string, string?> EscenariosDenegadosPorPbac()
        => new()
        {
            { RolAdminFinanciero, [], "POST", "/api/v1/asignaciones-evaluacion", PayloadAsignarValidoJson },
            { RolAdminFinanciero, [], "GET", $"/api/v1/asignaciones-evaluacion/postulaciones/{_idPostulacionRuta}", null },
            { RolAdminFinanciero, [], "GET", $"/api/v1/asignaciones-evaluacion/comites/{_idComiteRuta}/carga", null },
            { RolAdminFinanciero, [], "GET", "/api/v1/asignaciones-evaluacion/mis-asignaciones", null },
            { RolAdminFinanciero, [], "POST", $"/api/v1/asignaciones-evaluacion/postulaciones/{_idPostulacionRuta}/excepcion-evaluador-unico", PayloadExcepcionValidoJson },
            { RolAdminFinanciero, [], "GET", $"/api/v1/asignaciones-evaluacion/postulaciones/{_idPostulacionRuta}/excepcion-evaluador-unico", null },
            { RolCoordinador, [], "POST", "/api/v1/asignaciones-evaluacion", PayloadAsignarValidoJson },
            { RolCoordinador, [], "GET", $"/api/v1/asignaciones-evaluacion/postulaciones/{_idPostulacionRuta}", null },
            { RolCoordinador, [], "POST", $"/api/v1/asignaciones-evaluacion/postulaciones/{_idPostulacionRuta}/excepcion-evaluador-unico", PayloadExcepcionValidoJson },
            { RolMiembroComite, [], "GET", "/api/v1/asignaciones-evaluacion/mis-asignaciones", null },
            { RolDireccion, [], "POST", $"/api/v1/asignaciones-evaluacion/postulaciones/{_idPostulacionRuta}/excepcion-evaluador-unico", PayloadExcepcionValidoJson },
            { RolDireccion, [], "GET", $"/api/v1/asignaciones-evaluacion/postulaciones/{_idPostulacionRuta}/excepcion-evaluador-unico", null },
            { RolMiembroComite, [PermisoCalificarEvaluaciones], "POST", "/api/v1/asignaciones-evaluacion", PayloadAsignarValidoJson },
            { RolMiembroComite, [PermisoCalificarEvaluaciones], "GET", $"/api/v1/asignaciones-evaluacion/postulaciones/{_idPostulacionRuta}", null },
            { RolMiembroComite, [PermisoCalificarEvaluaciones], "GET", $"/api/v1/asignaciones-evaluacion/comites/{_idComiteRuta}/carga", null },
            { RolMiembroComite, [PermisoCalificarEvaluaciones], "POST", $"/api/v1/asignaciones-evaluacion/postulaciones/{_idPostulacionRuta}/excepcion-evaluador-unico", PayloadExcepcionValidoJson },
            { RolMiembroComite, [PermisoCalificarEvaluaciones], "GET", $"/api/v1/asignaciones-evaluacion/postulaciones/{_idPostulacionRuta}/excepcion-evaluador-unico", null },
            { RolCoordinador, [PermisoGestionarComites], "GET", "/api/v1/asignaciones-evaluacion/mis-asignaciones", null },
            { RolCoordinador, [PermisoGestionarComites], "POST", $"/api/v1/asignaciones-evaluacion/postulaciones/{_idPostulacionRuta}/excepcion-evaluador-unico", PayloadExcepcionValidoJson },
            { RolDireccion, [PermisoAutorizarExcepcion], "POST", "/api/v1/asignaciones-evaluacion", PayloadAsignarValidoJson },
            { RolDireccion, [PermisoAutorizarExcepcion], "GET", $"/api/v1/asignaciones-evaluacion/postulaciones/{_idPostulacionRuta}", null },
            { RolDireccion, [PermisoAutorizarExcepcion], "GET", $"/api/v1/asignaciones-evaluacion/comites/{_idComiteRuta}/carga", null },
            { RolDireccion, [PermisoAutorizarExcepcion], "GET", "/api/v1/asignaciones-evaluacion/mis-asignaciones", null },
            { RolPersonalizadoOcp, [PermisoRegistrarPropia], "GET", "/api/v1/asignaciones-evaluacion/mis-asignaciones", null }
        };

    private static IPostulacionRepository CrearRepoPostulaciones(params Postulacion[] postulaciones)
    {
        var repo = Substitute.For<IPostulacionRepository>();
        foreach (var postulacion in postulaciones)
        {
            repo.ObtenerPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(postulacion);
        }

        return repo;
    }

    private static ComiteEvaluador CrearComiteInactivo(
        Guid convocatoriaId,
        Guid coordinadorId,
        Guid evaluador1Id,
        Guid evaluador2Id)
    {
        var comite = ComiteEvaluador.Crear(
            UuidV7.Nuevo(),
            convocatoriaId,
            "Comité Inactivo",
            evaluador1Id,
            _fechaBaseUtc.AddHours(-1),
            coordinadorId);
        comite.AgregarMiembro(evaluador2Id, TipoEvaluador.Externo, _fechaBaseUtc.AddMinutes(-30), coordinadorId);
        typeof(ComiteEvaluador).GetProperty(nameof(ComiteEvaluador.Activo))!
            .SetValue(comite, false);
        return comite;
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
        IReadOnlyDictionary<string, string> marcadores)
    {
        var resultado = plantilla;
        foreach (var (clave, valor) in marcadores)
        {
            resultado = resultado.Replace(clave, valor, StringComparison.Ordinal);
        }

        return resultado;
    }

    private static string? ResolverMarcadoresOpcional(
        string? plantilla,
        IReadOnlyDictionary<string, string> marcadores)
        => plantilla is null ? null : ResolverMarcadores(plantilla, marcadores);

    private static async Task VerificarCodigoErrorAsync(HttpResponseMessage respuesta, string codigoEsperado)
    {
        using var documento = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        documento.RootElement.GetProperty("codigo").GetString().Should().Be(codigoEsperado);
    }
}
