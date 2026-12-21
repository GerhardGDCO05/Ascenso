using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Ascenso.Postulaciones.Api.Seguridad;
using Ascenso.Postulaciones.Application.Asignaciones.DTOs;
using Ascenso.Postulaciones.Application.Evaluaciones.DTOs;
using Ascenso.Postulaciones.Application.Evaluaciones.Interfaces;
using Ascenso.Postulaciones.Domain.Asignaciones.Agregados;
using Ascenso.Postulaciones.Domain.Comites.Agregados;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Evaluaciones.Agregados;
using Ascenso.Postulaciones.Domain.Evaluaciones.ObjetosValor;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using Ascenso.Postulaciones.Domain.Rubricas.Agregados;
using Ascenso.Postulaciones.Domain.Rubricas.Entidades;
using Ascenso.Postulaciones.IntegrationTests.Compartido;
using FluentAssertions;
using NSubstitute;

namespace Ascenso.Postulaciones.IntegrationTests.RF08_Evaluaciones;

// RF-08 (HU 8.1, HU 8.2 y HU 37.1): Integración HTTP de EvaluacionesController — contratos, evaluación ciega, ventana de revisión, coevaluadores y matriz PBAC.
public sealed class EvaluacionesApiIntegrationTests : IClassFixture<PostulacionesWebApplicationFactory>
{
    private const string CodigoEvaluacionInvalida = "EVALUACION_INVALIDA";
    private const string CodigoValidacionFallida = "VALIDACION_FALLIDA";
    private const string RolCoordinador = PoliticasAutorizacionEvaluaciones.RolCoordinadorPrograma;
    private const string RolMiembroComite = PoliticasAutorizacionEvaluaciones.RolMiembroComite;
    private const string RolAdminFinanciero = "ADMIN_FINANCIERO";
    private const string RolPersonalizadoOcp = "GESTOR_EVALUACION_CUSTOM";
    private const string PermisoCalificarEvaluaciones = PoliticasAutorizacionEvaluaciones.PermisoCalificarEvaluaciones;
    private const string PermisoGestionarComites = PoliticasAutorizacionEvaluaciones.PermisoGestionarComites;
    private const string PermisoRegistrarPropia = "evaluaciones:registrar_propia";

    private static readonly JsonSerializerOptions _opcionesJsonWeb = new(JsonSerializerDefaults.Web);
    private static readonly DateTimeOffset _fechaBaseUtc = new(2026, 11, 25, 14, 0, 0, TimeSpan.Zero);
    private static readonly Guid _idAsignacionRuta = Guid.Parse("11111111-1111-7111-8111-111111111111");
    private static readonly Guid _idPostulacionRuta = Guid.Parse("22222222-2222-7222-8222-222222222222");
    private static readonly Guid _idCriterioRuta = Guid.Parse("33333333-3333-7333-8333-333333333333");

    private const string PayloadBorradorValidoJson =
        """{"calificaciones":[{"criterioEvaluacionId":"33333333-3333-7333-8333-333333333333","puntajeAsignado":15.00,"comentario":"Observación"}]}""";

    private readonly PostulacionesWebApplicationFactory _fabricaBase;

    public EvaluacionesApiIntegrationTests(PostulacionesWebApplicationFactory fabricaBase)
    {
        _fabricaBase = fabricaBase;
    }

    // HU 8.1 (RF-08 / RN-POS-06): Guardar borrador crea con 201 + Location, bloquea rúbrica y luego actualiza con 200.
    [Fact]
    public async Task GuardarBorradorHttp_AlCrearYActualizar_Retorna201ConLocationLuego200YBloqueaRubrica()
    {
        // Arrange (Stubs de lectura + Mock de bloqueador + reloj fijo)
        var (comite, rubrica, criterio1, criterio2, asignacion, evaluadorId) = CrearEscenario();
        Evaluacion? evaluacionActiva = null;

        var repoAsignacion = Substitute.For<IConsultaAsignacionParaEvaluacionRepository>();
        repoAsignacion.ObtenerParaActualizarPorIdAsync(asignacion.Id, Arg.Any<CancellationToken>())
            .Returns(_ => asignacion);

        var repoComites = Substitute.For<IComiteEvaluadorRepository>();
        repoComites.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>())
            .Returns(comite);

        var repoRubrica = Substitute.For<IConsultaRubricaParaEvaluacionRepository>();
        repoRubrica.ObtenerPorProgramaYConvocatoriaAsync(
                comite.ProgramaBecaId,
                comite.ConvocatoriaId,
                Arg.Any<CancellationToken>())
            .Returns(rubrica);

        var repoEvaluacion = Substitute.For<IEvaluacionRepository>();
        repoEvaluacion.ObtenerParaActualizarPorAsignacionAsync(asignacion.Id, Arg.Any<CancellationToken>())
            .Returns(_ => evaluacionActiva);
        repoEvaluacion
            .When(r => r.AgregarAsync(Arg.Any<Evaluacion>(), Arg.Any<CancellationToken>()))
            .Do(llamada => evaluacionActiva = llamada.Arg<Evaluacion>());

        var bloqueadorRubrica = Substitute.For<IBloqueadorRubricaEvaluacion>();
        var convocatoriaClient = CrearClienteVentanaAbierta(asignacion.ConvocatoriaId);
        var uow = CrearUnitOfWorkTransaccional();

        using var fabrica = _fabricaBase.ConConfiguracion(
            servicios =>
            {
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoAsignacion);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoComites);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoRubrica);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoEvaluacion);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, bloqueadorRubrica);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, convocatoriaClient);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, uow);
            },
            new FakeTimeProvider(_fechaBaseUtc));
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            evaluadorId,
            roles: [RolMiembroComite],
            permisos: [PermisoCalificarEvaluaciones]);

        // Act
        var respCreacion = await cliente.PutAsJsonAsync(
            $"/api/v1/evaluaciones/asignaciones/{asignacion.Id}/borrador",
            new
            {
                calificaciones = new[]
                {
                    new { criterioEvaluacionId = criterio1.Id, puntajeAsignado = 15.00m, comentario = "Buen promedio" }
                },
                comentariosGenerales = "Borrador inicial"
            });
        var dtoCreado = await respCreacion.Content.ReadFromJsonAsync<EvaluacionDto>();

        var respActualizacion = await cliente.PutAsJsonAsync(
            $"/api/v1/evaluaciones/asignaciones/{asignacion.Id}/borrador",
            new
            {
                calificaciones = new[]
                {
                    new { criterioEvaluacionId = criterio1.Id, puntajeAsignado = 18.00m, comentario = "Promedio verificado" },
                    new { criterioEvaluacionId = criterio2.Id, puntajeAsignado = 9.00m, comentario = "Excelente liderazgo" }
                },
                comentariosGenerales = "Borrador completo"
            });
        var dtoActualizado = await respActualizacion.Content.ReadFromJsonAsync<EvaluacionDto>();

        // Assert
        respCreacion.StatusCode.Should().Be(HttpStatusCode.Created);
        respCreacion.Headers.Location.Should().NotBeNull();
        respCreacion.Headers.Location!.ToString().Should().Contain($"/api/v1/evaluaciones/asignaciones/{asignacion.Id}");
        dtoCreado.Should().NotBeNull();
        dtoCreado!.AsignacionEvaluacionId.Should().Be(asignacion.Id);
        dtoCreado.Estado.Should().Be("BORRADOR");
        dtoCreado.PuntajeTotalPonderado.Should().BeNull();
        dtoCreado.FechaEnvio.Should().BeNull();
        dtoCreado.ComentariosGenerales.Should().Be("Borrador inicial");
        dtoCreado.Calificaciones.Should().ContainSingle();
        dtoCreado.Version.Should().Be(1);
        asignacion.Estado.Should().Be(EstadoAsignacionEvaluacion.EnProgreso);

        respActualizacion.StatusCode.Should().Be(HttpStatusCode.OK);
        dtoActualizado.Should().NotBeNull();
        dtoActualizado!.Estado.Should().Be("BORRADOR");
        dtoActualizado.Calificaciones.Should().HaveCount(2);
        dtoActualizado.ComentariosGenerales.Should().Be("Borrador completo");
        dtoActualizado.Version.Should().Be(2);

        await bloqueadorRubrica.Received(2)
            .BloquearPorPrimeraCalificacionAsync(rubrica.Id, Arg.Any<CancellationToken>());
        await uow.Received(2).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // HU 8.1 (RF-08 / RN-POS-06): Enviar evaluación completa retorna 200 OK con ENVIADA_DEFINITIVA y puntaje ponderado exacto.
    [Fact]
    public async Task EnviarEvaluacionDefinitivaHttp_ConCriteriosCompletos_Retorna200ConPuntajeTotalPonderado()
    {
        // Arrange (Stubs con borrador completo + Mock de UoW + reloj fijo)
        var (comite, rubrica, criterio1, criterio2, asignacion, evaluadorId) = CrearEscenario(EstadoRubrica.Bloqueada);
        asignacion.IniciarEvaluacion(_fechaBaseUtc.AddMinutes(-5), evaluadorId);
        var evaluacion = Evaluacion.CrearBorrador(
            asignacion,
            rubrica,
            [
                new DatosCalificacionCriterio(criterio1.Id, 15.00m, "C1"),
                new DatosCalificacionCriterio(criterio2.Id, 8.00m, "C2")
            ],
            "Evaluación lista para envío",
            _fechaBaseUtc.AddMinutes(-5),
            evaluadorId);

        var repoAsignacion = Substitute.For<IConsultaAsignacionParaEvaluacionRepository>();
        repoAsignacion.ObtenerParaActualizarPorIdAsync(asignacion.Id, Arg.Any<CancellationToken>())
            .Returns(asignacion);

        var repoEvaluacion = Substitute.For<IEvaluacionRepository>();
        repoEvaluacion.ObtenerParaActualizarPorAsignacionAsync(asignacion.Id, Arg.Any<CancellationToken>())
            .Returns(evaluacion);

        var repoComites = Substitute.For<IComiteEvaluadorRepository>();
        repoComites.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>())
            .Returns(comite);

        var repoRubrica = Substitute.For<IConsultaRubricaParaEvaluacionRepository>();
        repoRubrica.ObtenerPorProgramaYConvocatoriaAsync(
                comite.ProgramaBecaId,
                comite.ConvocatoriaId,
                Arg.Any<CancellationToken>())
            .Returns(rubrica);

        var convocatoriaClient = CrearClienteVentanaAbierta(asignacion.ConvocatoriaId);
        var uow = CrearUnitOfWorkTransaccional();

        using var fabrica = _fabricaBase.ConConfiguracion(
            servicios =>
            {
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoAsignacion);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoComites);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoRubrica);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoEvaluacion);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, convocatoriaClient);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, uow);
            },
            new FakeTimeProvider(_fechaBaseUtc));
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            evaluadorId,
            roles: [RolMiembroComite],
            permisos: [PermisoCalificarEvaluaciones]);

        // Act
        var respuesta = await cliente.PostAsync($"/api/v1/evaluaciones/asignaciones/{asignacion.Id}/enviar", content: null);
        var dto = await respuesta.Content.ReadFromJsonAsync<EvaluacionDto>();

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        dto.Should().NotBeNull();
        dto!.Estado.Should().Be("ENVIADA_DEFINITIVA");
        dto.PuntajeTotalPonderado.Should().Be(77.00m);
        dto.FechaEnvio.Should().Be(_fechaBaseUtc);
        asignacion.Estado.Should().Be(EstadoAsignacionEvaluacion.Completada);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // HU 8.1 (RF-08 / RN-POS-06): El evaluador dueño puede consultar su evaluación propia (200 OK).
    [Fact]
    public async Task ObtenerMiEvaluacionHttp_CuandoEsElEvaluadorAsignado_Retorna200ConBorradorPropio()
    {
        // Arrange (Stubs con asignación y borrador del evaluador)
        var (_, rubrica, criterio1, _, asignacion, evaluadorId) = CrearEscenario();
        var evaluacion = Evaluacion.CrearBorrador(
            asignacion,
            rubrica,
            [new DatosCalificacionCriterio(criterio1.Id, 16.00m, "Observación")],
            "Comentario propio",
            _fechaBaseUtc,
            evaluadorId);

        var repoAsignacion = Substitute.For<IConsultaAsignacionParaEvaluacionRepository>();
        repoAsignacion.ObtenerPorIdAsync(asignacion.Id, Arg.Any<CancellationToken>())
            .Returns(asignacion);

        var repoEvaluacion = Substitute.For<IEvaluacionRepository>();
        repoEvaluacion.ObtenerPorAsignacionAsync(asignacion.Id, Arg.Any<CancellationToken>())
            .Returns(evaluacion);

        using var fabrica = _fabricaBase.ConConfiguracion(
            servicios =>
            {
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoAsignacion);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoEvaluacion);
            },
            new FakeTimeProvider(_fechaBaseUtc));
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            evaluadorId,
            roles: [RolMiembroComite],
            permisos: [PermisoCalificarEvaluaciones]);

        // Act
        var respuesta = await cliente.GetAsync($"/api/v1/evaluaciones/asignaciones/{asignacion.Id}");
        var dto = await respuesta.Content.ReadFromJsonAsync<EvaluacionDto>();

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        dto.Should().NotBeNull();
        dto!.Id.Should().Be(evaluacion.Id);
        dto.Estado.Should().Be("BORRADOR");
    }

    // HU 8.1 (RF-08 / RN-POS-06): Evaluación ciega rechaza con 403 EVALUACION_CONFIDENCIAL cuando otro evaluador intenta leer, guardar o enviar una asignación ajena.
    [Theory]
    [MemberData(nameof(OperacionesSobreAsignacionAjena))]
    public async Task EvaluacionCiegaHttp_CuandoOtroEvaluadorAccedeAAsignacionAjena_Retorna403EvaluacionConfidencial(
        string metodoHttp,
        string plantillaRuta,
        string? jsonPayload)
    {
        // Arrange (Stub con asignación de otro evaluador + Mock de UoW)
        var (_, _, _, _, asignacion, _) = CrearEscenario();
        var otroEvaluadorId = UuidV7.Nuevo();

        var repoAsignacion = Substitute.For<IConsultaAsignacionParaEvaluacionRepository>();
        repoAsignacion.ObtenerPorIdAsync(asignacion.Id, Arg.Any<CancellationToken>())
            .Returns(asignacion);
        repoAsignacion.ObtenerParaActualizarPorIdAsync(asignacion.Id, Arg.Any<CancellationToken>())
            .Returns(asignacion);

        var uow = CrearUnitOfWorkTransaccional();

        using var fabrica = _fabricaBase.ConConfiguracion(
            servicios =>
            {
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoAsignacion);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, uow);
            },
            new FakeTimeProvider(_fechaBaseUtc));
        using var clienteAjeno = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            otroEvaluadorId,
            roles: [RolMiembroComite],
            permisos: [PermisoCalificarEvaluaciones]);
        var ruta = plantillaRuta.Replace("{asignacionId}", asignacion.Id.ToString(), StringComparison.Ordinal);
        using var solicitud = CrearSolicitudHttp(metodoHttp, ruta, jsonPayload);

        // Act
        var respuesta = await clienteAjeno.SendAsync(solicitud);

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await VerificarCodigoErrorAsync(respuesta, EvaluacionConfidencialException.CodigoError);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 8.1 (RF-08): El evaluador consulta sus propias evaluaciones paginadas y filtradas por estado (200 OK).
    [Fact]
    public async Task ObtenerMisEvaluacionesHttp_ConFiltroEstadoYPaginacion_Retorna200ConPaginaEsperada()
    {
        // Arrange (Stub con página de evaluaciones del evaluador)
        var (_, rubrica, criterio1, _, asignacion, evaluadorId) = CrearEscenario();
        var evaluacion = Evaluacion.CrearBorrador(
            asignacion,
            rubrica,
            [new DatosCalificacionCriterio(criterio1.Id, 14.00m, null)],
            null,
            _fechaBaseUtc,
            evaluadorId);

        var repoEvaluacion = Substitute.For<IEvaluacionRepository>();
        repoEvaluacion.ListarPorEvaluadorAsync(
                evaluadorId,
                EstadoEvaluacion.Borrador,
                1,
                10,
                Arg.Any<CancellationToken>())
            .Returns(new PaginaResultado<Evaluacion>([evaluacion], 1));

        using var fabrica = _fabricaBase.ConConfiguracion(
            servicios => PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoEvaluacion),
            new FakeTimeProvider(_fechaBaseUtc));
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            evaluadorId,
            roles: [RolMiembroComite],
            permisos: [PermisoCalificarEvaluaciones]);

        // Act
        var respuesta = await cliente.GetAsync("/api/v1/evaluaciones/mis-evaluaciones?estado=BORRADOR&pagina=1&tamano=10");
        var pagina = await respuesta.Content.ReadFromJsonAsync<PaginaDto<ResumenMiEvaluacionDto>>();

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        pagina.Should().NotBeNull();
        pagina!.Total.Should().Be(1);
        pagina.Pagina.Should().Be(1);
        pagina.Tamano.Should().Be(10);
        pagina.Items.Should().ContainSingle();
        pagina.Items[0].EvaluacionId.Should().Be(evaluacion.Id);
        pagina.Items[0].AsignacionEvaluacionId.Should().Be(asignacion.Id);
        pagina.Items[0].Estado.Should().Be("BORRADOR");
        pagina.Items[0].CantidadCriteriosCalificados.Should().Be(1);
    }

    // HU 8.1 (RF-08 / RN-POS-06): Supervisión de coordinador retorna 200 OK solo con evaluaciones definitivas excluyendo borradores.
    [Fact]
    public async Task ObtenerPorPostulacionHttp_ComoCoordinador_Retorna200SoloConEvaluacionesDefinitivas()
    {
        // Arrange (Stub con una evaluación definitiva y un borrador privado)
        var (comite, rubrica, criterio1, criterio2, asignacion1, evaluador1Id) = CrearEscenario(EstadoRubrica.Bloqueada);
        var miembro2 = comite.Miembros.First(m => m.UsuarioEvaluadorId != evaluador1Id);
        var evaluador2Id = miembro2.UsuarioEvaluadorId;
        var postulacionId = asignacion1.PostulacionId;
        var asignacion2 = AsignacionEvaluacion.Crear(
            comite,
            miembro2.Id,
            postulacionId,
            _fechaBaseUtc.AddMinutes(-25),
            asignacion1.FechaLimiteEvaluacion,
            UuidV7.Nuevo());

        var evaluacionDefinitiva = Evaluacion.CrearBorrador(
            asignacion1,
            rubrica,
            [
                new DatosCalificacionCriterio(criterio1.Id, 20.00m, "C1"),
                new DatosCalificacionCriterio(criterio2.Id, 10.00m, "C2")
            ],
            "Definitiva",
            _fechaBaseUtc.AddMinutes(-10),
            evaluador1Id);
        evaluacionDefinitiva.EnviarDefinitiva(
            rubrica,
            asignacion1.FechaLimiteEvaluacion,
            _fechaBaseUtc.AddMinutes(-5),
            evaluador1Id);

        var evaluacionBorrador = Evaluacion.CrearBorrador(
            asignacion2,
            rubrica,
            [new DatosCalificacionCriterio(criterio1.Id, 12.00m, "Parcial")],
            "Borrador privado",
            _fechaBaseUtc.AddMinutes(-8),
            evaluador2Id);

        var repoEvaluacion = Substitute.For<IEvaluacionRepository>();
        repoEvaluacion.ListarDefinitivasPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([evaluacionDefinitiva, evaluacionBorrador]);

        using var fabrica = _fabricaBase.ConConfiguracion(
            servicios => PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoEvaluacion),
            new FakeTimeProvider(_fechaBaseUtc));
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            UuidV7.Nuevo(),
            roles: [RolCoordinador],
            permisos: [PermisoGestionarComites]);

        // Act
        var respuesta = await cliente.GetAsync($"/api/v1/evaluaciones/postulaciones/{postulacionId}");
        var dto = await respuesta.Content.ReadFromJsonAsync<EvaluacionesPostulacionDto>();

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        dto.Should().NotBeNull();
        dto!.PostulacionId.Should().Be(postulacionId);
        dto.Evaluaciones.Should().ContainSingle();
        dto.Evaluaciones[0].Id.Should().Be(evaluacionDefinitiva.Id);
        dto.Evaluaciones[0].EvaluadorId.Should().Be(evaluador1Id);
        dto.Evaluaciones[0].Estado.Should().Be("ENVIADA_DEFINITIVA");
        dto.Evaluaciones[0].PuntajeTotalPonderado.Should().Be(100.00m);
    }

    // HU 8.2 (RF-08 / RN-POS-06): Tras cerrar el periodo de revisión, coevaluadores retorna 200 OK sin exponer identidad del par.
    [Fact]
    public async Task ObtenerCoevaluadoresHttp_TrasCierreDePeriodoRevision_Retorna200SinIdentidadDelPar()
    {
        // Arrange (Stubs de coevaluadores y ventana cerrada en MS-PRG + reloj fijo)
        var (comite, rubrica, criterio1, criterio2, asignacionPropia, evaluadorId) = CrearEscenario(EstadoRubrica.Bloqueada);
        var postulacionId = asignacionPropia.PostulacionId;
        var miembro2 = comite.Miembros.First(m => m.UsuarioEvaluadorId != evaluadorId);
        var coevaluadorId = miembro2.UsuarioEvaluadorId;
        var asignacionCoevaluador = AsignacionEvaluacion.Crear(
            comite,
            miembro2.Id,
            postulacionId,
            _fechaBaseUtc.AddDays(-5),
            _fechaBaseUtc.AddDays(5),
            UuidV7.Nuevo());

        var evaluacionCoevaluador = Evaluacion.CrearBorrador(
            asignacionCoevaluador,
            rubrica,
            [
                new DatosCalificacionCriterio(criterio1.Id, 18.00m, "Excelente promedio"),
                new DatosCalificacionCriterio(criterio2.Id, 9.00m, "Gran proyección")
            ],
            "Evaluación definitiva del coevaluador",
            _fechaBaseUtc.AddHours(-4),
            coevaluadorId);
        evaluacionCoevaluador.EnviarDefinitiva(
            rubrica,
            asignacionCoevaluador.FechaLimiteEvaluacion,
            _fechaBaseUtc.AddHours(-3),
            coevaluadorId);

        var fechaCierreRevision = _fechaBaseUtc.AddHours(-1);
        var repoCoevaluadores = Substitute.For<IConsultaEvaluacionesCoevaluadoresRepository>();
        repoCoevaluadores.ObtenerAsignacionVigenteEvaluadorAsync(postulacionId, evaluadorId, Arg.Any<CancellationToken>())
            .Returns(asignacionPropia);
        repoCoevaluadores.ListarDefinitivasDeCoevaluadoresAsync(postulacionId, evaluadorId, Arg.Any<CancellationToken>())
            .Returns([evaluacionCoevaluador]);

        var convocatoriaClient = Substitute.For<IConvocatoriaEvaluacionClient>();
        convocatoriaClient.ObtenerVentanaRevisionAsync(asignacionPropia.ConvocatoriaId, Arg.Any<CancellationToken>())
            .Returns(new VentanaRevisionConvocatoria(
                asignacionPropia.ConvocatoriaId,
                EstadoConvocatoriaExterna.Cerrada,
                _fechaBaseUtc.AddDays(-10),
                fechaCierreRevision));

        using var fabrica = _fabricaBase.ConConfiguracion(
            servicios =>
            {
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoCoevaluadores);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, convocatoriaClient);
            },
            new FakeTimeProvider(_fechaBaseUtc));
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            evaluadorId,
            roles: [RolMiembroComite],
            permisos: [PermisoCalificarEvaluaciones]);

        // Act
        var respuesta = await cliente.GetAsync($"/api/v1/evaluaciones/postulaciones/{postulacionId}/coevaluadores");
        var json = await respuesta.Content.ReadAsStringAsync();
        var dto = JsonSerializer.Deserialize<EvaluacionesCoevaluadoresPostulacionDto>(
            json,
            _opcionesJsonWeb);

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        using var doc = JsonDocument.Parse(json);
        var itemJson = doc.RootElement.GetProperty("evaluaciones")[0];
        itemJson.TryGetProperty("evaluadorId", out _).Should().BeFalse();
        itemJson.TryGetProperty("asignacionEvaluacionId", out _).Should().BeFalse();

        dto.Should().NotBeNull();
        dto!.PostulacionId.Should().Be(postulacionId);
        dto.ConvocatoriaId.Should().Be(asignacionPropia.ConvocatoriaId);
        dto.FechaCierreRevision.Should().Be(fechaCierreRevision);
        dto.Evaluaciones.Should().ContainSingle();
        dto.Evaluaciones[0].EvaluacionId.Should().Be(evaluacionCoevaluador.Id);
        dto.Evaluaciones[0].Estado.Should().Be("ENVIADA_DEFINITIVA");
        dto.Evaluaciones[0].PuntajeTotalPonderado.Should().Be(90.00m);
        dto.Evaluaciones[0].Calificaciones.Should().HaveCount(2);
    }

    // HU 8.2 (RF-08): Si no existen evaluaciones definitivas de coevaluadores tras el cierre, retorna 200 OK con lista vacía.
    [Fact]
    public async Task ObtenerCoevaluadoresHttp_SinEvaluacionesDefinitivasDeParesTrasCierre_Retorna200ConListaVacia()
    {
        // Arrange (Stubs con lista vacía de coevaluadores y ventana cerrada por fecha)
        var (_, _, _, _, asignacionPropia, evaluadorId) = CrearEscenario();
        var postulacionId = asignacionPropia.PostulacionId;
        var fechaCierreRevision = _fechaBaseUtc.AddMinutes(-30);

        var repoCoevaluadores = Substitute.For<IConsultaEvaluacionesCoevaluadoresRepository>();
        repoCoevaluadores.ObtenerAsignacionVigenteEvaluadorAsync(postulacionId, evaluadorId, Arg.Any<CancellationToken>())
            .Returns(asignacionPropia);
        repoCoevaluadores.ListarDefinitivasDeCoevaluadoresAsync(postulacionId, evaluadorId, Arg.Any<CancellationToken>())
            .Returns([]);

        var convocatoriaClient = Substitute.For<IConvocatoriaEvaluacionClient>();
        convocatoriaClient.ObtenerVentanaRevisionAsync(asignacionPropia.ConvocatoriaId, Arg.Any<CancellationToken>())
            .Returns(new VentanaRevisionConvocatoria(
                asignacionPropia.ConvocatoriaId,
                EstadoConvocatoriaExterna.Publicada,
                _fechaBaseUtc.AddDays(-5),
                fechaCierreRevision));

        using var fabrica = _fabricaBase.ConConfiguracion(
            servicios =>
            {
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoCoevaluadores);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, convocatoriaClient);
            },
            new FakeTimeProvider(_fechaBaseUtc));
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            evaluadorId,
            roles: [RolMiembroComite],
            permisos: [PermisoCalificarEvaluaciones]);

        // Act
        var respuesta = await cliente.GetAsync($"/api/v1/evaluaciones/postulaciones/{postulacionId}/coevaluadores");
        var dto = await respuesta.Content.ReadFromJsonAsync<EvaluacionesCoevaluadoresPostulacionDto>();

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        dto.Should().NotBeNull();
        dto!.PostulacionId.Should().Be(postulacionId);
        dto.Evaluaciones.Should().BeEmpty();
    }

    // HU 8.1 y HU 8.2 (RF-08): Entradas inválidas (cuerpo nulo/ausente, ítems nulos, Guid.Empty y ?estado=/paginación inválidos) retornan 400 con código contractual sin persistir.
    [Theory]
    [MemberData(nameof(SolicitudesConValidacionFallida))]
    public async Task ValidacionHttp_ConPayloadNuloParametroORutaInvalida_Retorna400ConCodigoContractual(
        string permiso,
        string metodoHttp,
        string ruta,
        string? jsonPayload,
        string codigoEsperado)
    {
        // Arrange (Mock de unidad de trabajo para confirmar no-persistencia)
        var uow = CrearUnitOfWorkTransaccional();
        using var fabrica = _fabricaBase.ConConfiguracion(
            servicios => PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, uow),
            new FakeTimeProvider(_fechaBaseUtc));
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

    // HU 8.1 y HU 8.2 (RF-08): Los 6 endpoints de evaluaciones exigen autenticación y retornan 401 sin token.
    [Theory]
    [MemberData(nameof(TodasLasRutasDeEvaluaciones))]
    public async Task AutenticacionHttp_SinTokenEnRutasDeEvaluaciones_Retorna401Unauthorized(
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

    // HU 8.1, HU 8.2 y HU 37.1 (RF-08 / PBAC): Roles legados sin permissions, permisos cruzados y evaluaciones:registrar_propia reciben 403 PERMISO_DENEGADO.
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
        using var cliente = CrearClientePruebaAutorizacion(rol, permisos);
        using var solicitud = CrearSolicitudHttp(metodoHttp, ruta, jsonPayload);

        // Act
        var respuesta = await cliente.SendAsync(solicitud);

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await VerificarCodigoErrorAsync(respuesta, ManejadorResultadoAutorizacionRubricas.CodigoPermisoDenegado);
    }

    // HU 37.1 (RF-08 / OCP): Roles personalizados con evaluaciones:calificar o comites:gestionar acceden a sus endpoints respectivos sin cambios de código.
    [Fact]
    public async Task AutorizacionPbacHttp_ConRolPersonalizadoOcpYPermisosDeEvaluaciones_ConcedeAcceso()
    {
        // Arrange (Stubs de lectura + dos clientes con rol personalizado OCP)
        var evaluadorOcpId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var repoEvaluacion = Substitute.For<IEvaluacionRepository>();
        repoEvaluacion.ListarPorEvaluadorAsync(evaluadorOcpId, null, 1, 20, Arg.Any<CancellationToken>())
            .Returns(new PaginaResultado<Evaluacion>([], 0));
        repoEvaluacion.ListarDefinitivasPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([]);

        using var fabrica = _fabricaBase.ConConfiguracion(
            servicios => PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoEvaluacion),
            new FakeTimeProvider(_fechaBaseUtc));
        using var clienteEvaluadorOcp = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            evaluadorOcpId,
            roles: [RolPersonalizadoOcp],
            permisos: [PermisoCalificarEvaluaciones]);
        using var clienteSupervisorOcp = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            UuidV7.Nuevo(),
            roles: [RolPersonalizadoOcp],
            permisos: [PermisoGestionarComites]);

        // Act
        var respMisEvaluaciones = await clienteEvaluadorOcp.GetAsync("/api/v1/evaluaciones/mis-evaluaciones");
        var respSupervision = await clienteSupervisorOcp.GetAsync($"/api/v1/evaluaciones/postulaciones/{postulacionId}");

        // Assert
        respMisEvaluaciones.StatusCode.Should().Be(HttpStatusCode.OK);
        respSupervision.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // HU 8.2 (RF-08 / RN-POS-06): Un evaluador sin asignación vigente recibe 403 EVALUACION_CONFIDENCIAL al consultar coevaluadores.
    [Fact]
    public async Task ObtenerCoevaluadoresHttp_SinAsignacionVigente_Retorna403EvaluacionConfidencial()
    {
        // Arrange (Stub sin asignación vigente para el evaluador solicitante)
        var postulacionId = UuidV7.Nuevo();
        var evaluadorNoAsignadoId = UuidV7.Nuevo();
        var repoCoevaluadores = Substitute.For<IConsultaEvaluacionesCoevaluadoresRepository>();
        repoCoevaluadores.ObtenerAsignacionVigenteEvaluadorAsync(
                postulacionId,
                evaluadorNoAsignadoId,
                Arg.Any<CancellationToken>())
            .Returns((AsignacionEvaluacion?)null);

        using var fabrica = _fabricaBase.ConConfiguracion(
            servicios => PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoCoevaluadores),
            new FakeTimeProvider(_fechaBaseUtc));
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            evaluadorNoAsignadoId,
            roles: [RolMiembroComite],
            permisos: [PermisoCalificarEvaluaciones]);

        // Act
        var respuesta = await cliente.GetAsync($"/api/v1/evaluaciones/postulaciones/{postulacionId}/coevaluadores");

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await VerificarCodigoErrorAsync(respuesta, EvaluacionConfidencialException.CodigoError);
    }

    // HU 8.2 (RF-08 / DEC-08): Los estados de la ventana de revisión de MS-PRG y su indisponibilidad se traducen a 404, 409 y 503.
    [Theory]
    [MemberData(nameof(EscenariosVentanaRevisionYDependencia))]
    public async Task VentanaRevisionHttp_SegunEstadoDeConvocatoriaEnMsPrg_TraduceACodigoHttpYNegocioEsperado(
        string metodoHttp,
        string plantillaRuta,
        string? plantillaPayloadJson,
        EstadoConvocatoriaExterna? estadoConvocatoria,
        int desplazamientoInicioDias,
        int desplazamientoCierreMinutos,
        bool lanzarDependenciaNoDisponible,
        HttpStatusCode estadoEsperado,
        string codigoErrorEsperado)
    {
        // Arrange (Stubs del escenario de evaluación + respuesta parametrizada de MS-PRG)
        var (comite, rubrica, criterio1, _, asignacion, evaluadorId) = CrearEscenario();

        var repoAsignacion = Substitute.For<IConsultaAsignacionParaEvaluacionRepository>();
        repoAsignacion.ObtenerParaActualizarPorIdAsync(asignacion.Id, Arg.Any<CancellationToken>())
            .Returns(asignacion);

        var repoComites = Substitute.For<IComiteEvaluadorRepository>();
        repoComites.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>())
            .Returns(comite);

        var repoRubrica = Substitute.For<IConsultaRubricaParaEvaluacionRepository>();
        repoRubrica.ObtenerPorProgramaYConvocatoriaAsync(
                comite.ProgramaBecaId,
                comite.ConvocatoriaId,
                Arg.Any<CancellationToken>())
            .Returns(rubrica);

        var repoCoevaluadores = Substitute.For<IConsultaEvaluacionesCoevaluadoresRepository>();
        repoCoevaluadores.ObtenerAsignacionVigenteEvaluadorAsync(
                asignacion.PostulacionId,
                evaluadorId,
                Arg.Any<CancellationToken>())
            .Returns(asignacion);

        var convocatoriaClient = CrearClienteVentanaPersonalizada(
            asignacion.ConvocatoriaId,
            estadoConvocatoria,
            desplazamientoInicioDias,
            desplazamientoCierreMinutos,
            lanzarDependenciaNoDisponible);
        var uow = CrearUnitOfWorkTransaccional();

        using var fabrica = _fabricaBase.ConConfiguracion(
            servicios =>
            {
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoAsignacion);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoComites);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoRubrica);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoCoevaluadores);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, convocatoriaClient);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, uow);
            },
            new FakeTimeProvider(_fechaBaseUtc));
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            evaluadorId,
            roles: [RolMiembroComite],
            permisos: [PermisoCalificarEvaluaciones]);

        var ruta = plantillaRuta
            .Replace("{asignacionId}", asignacion.Id.ToString(), StringComparison.Ordinal)
            .Replace("{postulacionId}", asignacion.PostulacionId.ToString(), StringComparison.Ordinal);
        var payload = plantillaPayloadJson?.Replace("{criterio1Id}", criterio1.Id.ToString(), StringComparison.Ordinal);
        using var solicitud = CrearSolicitudHttp(metodoHttp, ruta, payload);

        // Act
        var respuesta = await cliente.SendAsync(solicitud);

        // Assert
        respuesta.StatusCode.Should().Be(estadoEsperado);
        await VerificarCodigoErrorAsync(respuesta, codigoErrorEsperado);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 8.1 (RF-08): El middleware traduce errores de dominio de evaluaciones a 404, 409 y 422 en ProblemDetails sin persistir.
    [Theory]
    [MemberData(nameof(EscenariosTraduccionErroresDominio))]
    public async Task ErroresDominioHttp_AlViolarReglaDeEvaluacion_TraduceACodigoHttpYNegocioEsperado(
        string metodoHttp,
        string plantillaRuta,
        string? plantillaPayloadJson,
        HttpStatusCode estadoEsperado,
        string codigoErrorEsperado)
    {
        // Arrange (Stubs con semillas: sin evaluación, borrador incompleto y evaluación ya enviada)
        var (comite, rubrica, criterio1, criterio2, asignacionSinEval, evaluadorId) = CrearEscenario(EstadoRubrica.Bloqueada);
        var miembro = comite.Miembros.First(m => m.UsuarioEvaluadorId == evaluadorId);

        var asignacionIncompleta = AsignacionEvaluacion.Crear(
            comite,
            miembro.Id,
            UuidV7.Nuevo(),
            _fechaBaseUtc.AddMinutes(-30),
            _fechaBaseUtc.AddDays(7),
            UuidV7.Nuevo());
        var borradorIncompleto = Evaluacion.CrearBorrador(
            asignacionIncompleta,
            rubrica,
            [new DatosCalificacionCriterio(criterio1.Id, 15.00m, null)],
            null,
            _fechaBaseUtc.AddMinutes(-10),
            evaluadorId);

        var asignacionEnviada = AsignacionEvaluacion.Crear(
            comite,
            miembro.Id,
            UuidV7.Nuevo(),
            _fechaBaseUtc.AddMinutes(-30),
            _fechaBaseUtc.AddDays(7),
            UuidV7.Nuevo());
        asignacionEnviada.IniciarEvaluacion(_fechaBaseUtc.AddMinutes(-10), evaluadorId);
        var evaluacionEnviada = Evaluacion.CrearBorrador(
            asignacionEnviada,
            rubrica,
            [
                new DatosCalificacionCriterio(criterio1.Id, 18.00m, null),
                new DatosCalificacionCriterio(criterio2.Id, 9.00m, null)
            ],
            null,
            _fechaBaseUtc.AddMinutes(-10),
            evaluadorId);
        evaluacionEnviada.EnviarDefinitiva(
            rubrica,
            asignacionEnviada.FechaLimiteEvaluacion,
            _fechaBaseUtc.AddMinutes(-5),
            evaluadorId);
        asignacionEnviada.CompletarEvaluacion(_fechaBaseUtc.AddMinutes(-5), evaluadorId);

        var asignaciones = new Dictionary<Guid, AsignacionEvaluacion>
        {
            [asignacionSinEval.Id] = asignacionSinEval,
            [asignacionIncompleta.Id] = asignacionIncompleta,
            [asignacionEnviada.Id] = asignacionEnviada
        };
        var evaluaciones = new Dictionary<Guid, Evaluacion>
        {
            [asignacionIncompleta.Id] = borradorIncompleto,
            [asignacionEnviada.Id] = evaluacionEnviada
        };

        var repoAsignacion = Substitute.For<IConsultaAsignacionParaEvaluacionRepository>();
        repoAsignacion.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(llamada => asignaciones.GetValueOrDefault(llamada.Arg<Guid>()));
        repoAsignacion.ObtenerParaActualizarPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(llamada => asignaciones.GetValueOrDefault(llamada.Arg<Guid>()));

        var repoComites = Substitute.For<IComiteEvaluadorRepository>();
        repoComites.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>())
            .Returns(comite);

        var repoRubrica = Substitute.For<IConsultaRubricaParaEvaluacionRepository>();
        repoRubrica.ObtenerPorProgramaYConvocatoriaAsync(
                comite.ProgramaBecaId,
                comite.ConvocatoriaId,
                Arg.Any<CancellationToken>())
            .Returns(rubrica);

        var repoEvaluacion = Substitute.For<IEvaluacionRepository>();
        repoEvaluacion.ObtenerPorAsignacionAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(llamada => evaluaciones.GetValueOrDefault(llamada.Arg<Guid>()));
        repoEvaluacion.ObtenerParaActualizarPorAsignacionAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(llamada => evaluaciones.GetValueOrDefault(llamada.Arg<Guid>()));

        var convocatoriaClient = CrearClienteVentanaAbierta(comite.ConvocatoriaId);
        var uow = CrearUnitOfWorkTransaccional();

        using var fabrica = _fabricaBase.ConConfiguracion(
            servicios =>
            {
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoAsignacion);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoComites);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoRubrica);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, repoEvaluacion);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, convocatoriaClient);
                PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, uow);
            },
            new FakeTimeProvider(_fechaBaseUtc));
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            evaluadorId,
            roles: [RolMiembroComite],
            permisos: [PermisoCalificarEvaluaciones]);

        var ruta = plantillaRuta
            .Replace("{asignacionSinEvalId}", asignacionSinEval.Id.ToString(), StringComparison.Ordinal)
            .Replace("{asignacionIncompletaId}", asignacionIncompleta.Id.ToString(), StringComparison.Ordinal)
            .Replace("{asignacionEnviadaId}", asignacionEnviada.Id.ToString(), StringComparison.Ordinal);
        var payload = plantillaPayloadJson?.Replace("{criterio1Id}", criterio1.Id.ToString(), StringComparison.Ordinal);
        using var solicitud = CrearSolicitudHttp(metodoHttp, ruta, payload);

        // Act
        var respuesta = await cliente.SendAsync(solicitud);

        // Assert
        respuesta.StatusCode.Should().Be(estadoEsperado);
        await VerificarCodigoErrorAsync(respuesta, codigoErrorEsperado);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    public static TheoryData<string, string, string?> OperacionesSobreAsignacionAjena()
        => new()
        {
            { "GET", "/api/v1/evaluaciones/asignaciones/{asignacionId}", null },
            { "PUT", "/api/v1/evaluaciones/asignaciones/{asignacionId}/borrador", PayloadBorradorValidoJson },
            { "POST", "/api/v1/evaluaciones/asignaciones/{asignacionId}/enviar", null }
        };

    public static TheoryData<string, string, string, string?, string> SolicitudesConValidacionFallida()
        => new()
        {
            { PermisoCalificarEvaluaciones, "PUT", $"/api/v1/evaluaciones/asignaciones/{_idAsignacionRuta}/borrador", null, CodigoEvaluacionInvalida },
            { PermisoCalificarEvaluaciones, "PUT", $"/api/v1/evaluaciones/asignaciones/{_idAsignacionRuta}/borrador", "null", CodigoEvaluacionInvalida },
            { PermisoCalificarEvaluaciones, "PUT", $"/api/v1/evaluaciones/asignaciones/{_idAsignacionRuta}/borrador", "{}", CodigoEvaluacionInvalida },
            { PermisoCalificarEvaluaciones, "PUT", $"/api/v1/evaluaciones/asignaciones/{_idAsignacionRuta}/borrador", """{"calificaciones":[]}""", CodigoEvaluacionInvalida },
            { PermisoCalificarEvaluaciones, "PUT", $"/api/v1/evaluaciones/asignaciones/{_idAsignacionRuta}/borrador", """{"calificaciones":[null]}""", CodigoEvaluacionInvalida },
            { PermisoCalificarEvaluaciones, "PUT", $"/api/v1/evaluaciones/asignaciones/{_idAsignacionRuta}/borrador", """{"calificaciones":[{}]}""", CodigoEvaluacionInvalida },
            { PermisoCalificarEvaluaciones, "PUT", "/api/v1/evaluaciones/asignaciones/00000000-0000-0000-0000-000000000000/borrador", PayloadBorradorValidoJson, CodigoEvaluacionInvalida },
            { PermisoCalificarEvaluaciones, "POST", "/api/v1/evaluaciones/asignaciones/00000000-0000-0000-0000-000000000000/enviar", null, CodigoValidacionFallida },
            { PermisoCalificarEvaluaciones, "GET", "/api/v1/evaluaciones/asignaciones/00000000-0000-0000-0000-000000000000", null, CodigoValidacionFallida },
            { PermisoGestionarComites, "GET", "/api/v1/evaluaciones/postulaciones/00000000-0000-0000-0000-000000000000", null, CodigoValidacionFallida },
            { PermisoCalificarEvaluaciones, "GET", "/api/v1/evaluaciones/postulaciones/00000000-0000-0000-0000-000000000000/coevaluadores", null, CodigoEvaluacionInvalida },
            { PermisoCalificarEvaluaciones, "GET", "/api/v1/evaluaciones/mis-evaluaciones?estado=INVALIDO", null, CodigoValidacionFallida },
            { PermisoCalificarEvaluaciones, "GET", "/api/v1/evaluaciones/mis-evaluaciones?pagina=0", null, CodigoValidacionFallida },
            { PermisoCalificarEvaluaciones, "GET", "/api/v1/evaluaciones/mis-evaluaciones?tamano=0", null, CodigoValidacionFallida },
            { PermisoCalificarEvaluaciones, "GET", "/api/v1/evaluaciones/mis-evaluaciones?tamano=101", null, CodigoValidacionFallida }
        };

    public static TheoryData<string, string, string?> TodasLasRutasDeEvaluaciones()
        => new()
        {
            { "PUT", $"/api/v1/evaluaciones/asignaciones/{_idAsignacionRuta}/borrador", PayloadBorradorValidoJson },
            { "POST", $"/api/v1/evaluaciones/asignaciones/{_idAsignacionRuta}/enviar", null },
            { "GET", $"/api/v1/evaluaciones/asignaciones/{_idAsignacionRuta}", null },
            { "GET", "/api/v1/evaluaciones/mis-evaluaciones", null },
            { "GET", $"/api/v1/evaluaciones/postulaciones/{_idPostulacionRuta}", null },
            { "GET", $"/api/v1/evaluaciones/postulaciones/{_idPostulacionRuta}/coevaluadores", null }
        };

    public static TheoryData<string, string[], string, string, string?> EscenariosDenegadosPorPbac()
        => new()
        {
            { RolAdminFinanciero, [], "PUT", $"/api/v1/evaluaciones/asignaciones/{_idAsignacionRuta}/borrador", PayloadBorradorValidoJson },
            { RolAdminFinanciero, [], "POST", $"/api/v1/evaluaciones/asignaciones/{_idAsignacionRuta}/enviar", null },
            { RolAdminFinanciero, [], "GET", $"/api/v1/evaluaciones/asignaciones/{_idAsignacionRuta}", null },
            { RolAdminFinanciero, [], "GET", "/api/v1/evaluaciones/mis-evaluaciones", null },
            { RolAdminFinanciero, [], "GET", $"/api/v1/evaluaciones/postulaciones/{_idPostulacionRuta}", null },
            { RolAdminFinanciero, [], "GET", $"/api/v1/evaluaciones/postulaciones/{_idPostulacionRuta}/coevaluadores", null },
            { RolMiembroComite, [], "PUT", $"/api/v1/evaluaciones/asignaciones/{_idAsignacionRuta}/borrador", PayloadBorradorValidoJson },
            { RolMiembroComite, [], "POST", $"/api/v1/evaluaciones/asignaciones/{_idAsignacionRuta}/enviar", null },
            { RolMiembroComite, [], "GET", "/api/v1/evaluaciones/mis-evaluaciones", null },
            { RolCoordinador, [], "GET", $"/api/v1/evaluaciones/postulaciones/{_idPostulacionRuta}", null },
            { RolCoordinador, [PermisoGestionarComites], "PUT", $"/api/v1/evaluaciones/asignaciones/{_idAsignacionRuta}/borrador", PayloadBorradorValidoJson },
            { RolCoordinador, [PermisoGestionarComites], "POST", $"/api/v1/evaluaciones/asignaciones/{_idAsignacionRuta}/enviar", null },
            { RolCoordinador, [PermisoGestionarComites], "GET", $"/api/v1/evaluaciones/asignaciones/{_idAsignacionRuta}", null },
            { RolCoordinador, [PermisoGestionarComites], "GET", "/api/v1/evaluaciones/mis-evaluaciones", null },
            { RolCoordinador, [PermisoGestionarComites], "GET", $"/api/v1/evaluaciones/postulaciones/{_idPostulacionRuta}/coevaluadores", null },
            { RolMiembroComite, [PermisoCalificarEvaluaciones], "GET", $"/api/v1/evaluaciones/postulaciones/{_idPostulacionRuta}", null },
            { RolPersonalizadoOcp, [PermisoRegistrarPropia], "PUT", $"/api/v1/evaluaciones/asignaciones/{_idAsignacionRuta}/borrador", PayloadBorradorValidoJson },
            { RolPersonalizadoOcp, [PermisoRegistrarPropia], "POST", $"/api/v1/evaluaciones/asignaciones/{_idAsignacionRuta}/enviar", null },
            { RolPersonalizadoOcp, [PermisoRegistrarPropia], "GET", $"/api/v1/evaluaciones/asignaciones/{_idAsignacionRuta}", null },
            { RolPersonalizadoOcp, [PermisoRegistrarPropia], "GET", "/api/v1/evaluaciones/mis-evaluaciones", null },
            { RolPersonalizadoOcp, [PermisoRegistrarPropia], "GET", $"/api/v1/evaluaciones/postulaciones/{_idPostulacionRuta}", null },
            { RolPersonalizadoOcp, [PermisoRegistrarPropia], "GET", $"/api/v1/evaluaciones/postulaciones/{_idPostulacionRuta}/coevaluadores", null }
        };

    public static TheoryData<string, string, string?, EstadoConvocatoriaExterna?, int, int, bool, HttpStatusCode, string> EscenariosVentanaRevisionYDependencia()
        => new()
        {
            {
                "GET",
                "/api/v1/evaluaciones/postulaciones/{postulacionId}/coevaluadores",
                null,
                null,
                0,
                0,
                false,
                HttpStatusCode.NotFound,
                ConvocatoriaNoEncontradaException.CodigoError
            },
            {
                "GET",
                "/api/v1/evaluaciones/postulaciones/{postulacionId}/coevaluadores",
                null,
                EstadoConvocatoriaExterna.Publicada,
                -2,
                7200,
                false,
                HttpStatusCode.Conflict,
                PeriodoRevisionAbiertoException.CodigoError
            },
            {
                "PUT",
                "/api/v1/evaluaciones/asignaciones/{asignacionId}/borrador",
                """{"calificaciones":[{"criterioEvaluacionId":"{criterio1Id}","puntajeAsignado":15.00}]}""",
                EstadoConvocatoriaExterna.Cerrada,
                -10,
                -5,
                false,
                HttpStatusCode.Conflict,
                PeriodoRevisionCerradoException.CodigoError
            },
            {
                "PUT",
                "/api/v1/evaluaciones/asignaciones/{asignacionId}/borrador",
                """{"calificaciones":[{"criterioEvaluacionId":"{criterio1Id}","puntajeAsignado":15.00}]}""",
                EstadoConvocatoriaExterna.Borrador,
                2,
                14400,
                false,
                HttpStatusCode.Conflict,
                PeriodoRevisionNoIniciadoException.CodigoError
            },
            {
                "GET",
                "/api/v1/evaluaciones/postulaciones/{postulacionId}/coevaluadores",
                null,
                EstadoConvocatoriaExterna.Cancelada,
                -5,
                7200,
                false,
                HttpStatusCode.Conflict,
                ConvocatoriaCanceladaException.CodigoError
            },
            {
                "GET",
                "/api/v1/evaluaciones/postulaciones/{postulacionId}/coevaluadores",
                null,
                null,
                0,
                0,
                true,
                HttpStatusCode.ServiceUnavailable,
                DependenciaNoDisponibleException.CodigoError
            }
        };

    public static TheoryData<string, string, string?, HttpStatusCode, string> EscenariosTraduccionErroresDominio()
        => new()
        {
            {
                "GET",
                $"/api/v1/evaluaciones/asignaciones/{_idAsignacionRuta}",
                null,
                HttpStatusCode.NotFound,
                AsignacionEvaluacionNoEncontradaException.CodigoError
            },
            {
                "GET",
                "/api/v1/evaluaciones/asignaciones/{asignacionSinEvalId}",
                null,
                HttpStatusCode.NotFound,
                EvaluacionNoEncontradaException.CodigoError
            },
            {
                "PUT",
                "/api/v1/evaluaciones/asignaciones/{asignacionSinEvalId}/borrador",
                """{"calificaciones":[{"criterioEvaluacionId":"{criterio1Id}","puntajeAsignado":25.00}]}""",
                HttpStatusCode.UnprocessableEntity,
                PuntajeFueraDeRangoException.CodigoError
            },
            {
                "PUT",
                "/api/v1/evaluaciones/asignaciones/{asignacionSinEvalId}/borrador",
                $$"""{"calificaciones":[{"criterioEvaluacionId":"{{_idCriterioRuta}}","puntajeAsignado":10.00}]}""",
                HttpStatusCode.UnprocessableEntity,
                CriterioNoPerteneceARubricaException.CodigoError
            },
            {
                "POST",
                "/api/v1/evaluaciones/asignaciones/{asignacionIncompletaId}/enviar",
                null,
                HttpStatusCode.UnprocessableEntity,
                EvaluacionIncompletaException.CodigoError
            },
            {
                "POST",
                "/api/v1/evaluaciones/asignaciones/{asignacionEnviadaId}/enviar",
                null,
                HttpStatusCode.Conflict,
                EvaluacionYaEnviadaException.CodigoError
            }
        };

    private static (
        ComiteEvaluador Comite,
        RubricaEvaluacion Rubrica,
        CriterioEvaluacion Criterio1,
        CriterioEvaluacion Criterio2,
        AsignacionEvaluacion Asignacion,
        Guid EvaluadorId) CrearEscenario(
        EstadoRubrica estadoRubrica = EstadoRubrica.Publicada)
    {
        var programaBecaId = UuidV7.Nuevo();
        var convocatoriaId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var evaluadorId = UuidV7.Nuevo();

        var rubrica = RubricaEvaluacion.Crear(
            programaBecaId,
            convocatoriaId,
            "Rúbrica Mérito 2026",
            _fechaBaseUtc.AddHours(-2),
            coordinadorId);
        var criterio1 = rubrica.AgregarCriterio(
            "Promedio académico",
            "Rendimiento académico",
            60.00m,
            0.00m,
            20.00m,
            _fechaBaseUtc.AddHours(-2).AddMinutes(1),
            coordinadorId);
        var criterio2 = rubrica.AgregarCriterio(
            "Proyección social",
            "Liderazgo comunitario",
            40.00m,
            0.00m,
            10.00m,
            _fechaBaseUtc.AddHours(-2).AddMinutes(2),
            coordinadorId);

        if (estadoRubrica != EstadoRubrica.Borrador)
        {
            rubrica.Publicar(_fechaBaseUtc.AddHours(-2).AddMinutes(3), coordinadorId);
        }

        if (estadoRubrica == EstadoRubrica.Bloqueada)
        {
            rubrica.Bloquear(
                MotivoBloqueoRubrica.PrimeraCalificacion,
                _fechaBaseUtc.AddHours(-2).AddMinutes(4),
                UsuarioSistema.Id);
        }

        var comite = ComiteEvaluador.Crear(
            programaBecaId,
            convocatoriaId,
            "Comité Evaluación 2026",
            evaluadorId,
            _fechaBaseUtc.AddHours(-1),
            coordinadorId);
        comite.AgregarMiembro(
            UuidV7.Nuevo(),
            TipoEvaluador.Externo,
            _fechaBaseUtc.AddHours(-1).AddMinutes(1),
            coordinadorId);

        var miembro = comite.Miembros.First(m => m.UsuarioEvaluadorId == evaluadorId);
        var asignacion = AsignacionEvaluacion.Crear(
            comite,
            miembro.Id,
            UuidV7.Nuevo(),
            _fechaBaseUtc.AddMinutes(-30),
            _fechaBaseUtc.AddDays(7),
            coordinadorId);

        return (comite, rubrica, criterio1, criterio2, asignacion, evaluadorId);
    }

    private static IConvocatoriaEvaluacionClient CrearClienteVentanaAbierta(Guid convocatoriaId)
    {
        var cliente = Substitute.For<IConvocatoriaEvaluacionClient>();
        cliente.ObtenerVentanaRevisionAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(new VentanaRevisionConvocatoria(
                convocatoriaId,
                EstadoConvocatoriaExterna.Publicada,
                _fechaBaseUtc.AddDays(-10),
                _fechaBaseUtc.AddDays(30)));
        return cliente;
    }

    private static IConvocatoriaEvaluacionClient CrearClienteVentanaPersonalizada(
        Guid convocatoriaId,
        EstadoConvocatoriaExterna? estadoConvocatoria,
        int desplazamientoInicioDias,
        int desplazamientoCierreMinutos,
        bool lanzarDependenciaNoDisponible)
    {
        var cliente = Substitute.For<IConvocatoriaEvaluacionClient>();
        if (lanzarDependenciaNoDisponible)
        {
            cliente.ObtenerVentanaRevisionAsync(convocatoriaId, Arg.Any<CancellationToken>())
                .Returns<Task<VentanaRevisionConvocatoria?>>(_ => throw new DependenciaNoDisponibleException());
            return cliente;
        }

        var ventana = estadoConvocatoria.HasValue
            ? new VentanaRevisionConvocatoria(
                convocatoriaId,
                estadoConvocatoria.Value,
                _fechaBaseUtc.AddDays(desplazamientoInicioDias),
                _fechaBaseUtc.AddMinutes(desplazamientoCierreMinutos))
            : null;

        cliente.ObtenerVentanaRevisionAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(ventana);
        return cliente;
    }

    private static IUnitOfWork CrearUnitOfWorkTransaccional()
    {
        var uow = Substitute.For<IUnitOfWork>();
        uow.EjecutarEnTransaccionAsync(Arg.Any<Func<CancellationToken, Task>>(), Arg.Any<CancellationToken>())
            .Returns(llamada => llamada.Arg<Func<CancellationToken, Task>>()(llamada.Arg<CancellationToken>()));
        return uow;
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

    private HttpClient CrearClientePruebaAutorizacion(string rol, string[] permisos)
        => permisos.Length == 0
            ? _fabricaBase.CrearClienteAutenticado(UuidV7.Nuevo(), rol)
            : _fabricaBase.CrearClienteConClaims(UuidV7.Nuevo(), roles: [rol], permisos: permisos);

    private static async Task VerificarCodigoErrorAsync(HttpResponseMessage respuesta, string codigoEsperado)
    {
        using var documento = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        documento.RootElement.GetProperty("codigo").GetString().Should().Be(codigoEsperado);
    }
}
