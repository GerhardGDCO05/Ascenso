using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Ascenso.Postulaciones.Api.Seguridad;
using Ascenso.Postulaciones.Application.Asignaciones.DTOs;
using Ascenso.Postulaciones.Application.Consolidacion.DTOs;
using Ascenso.Postulaciones.Domain.Asignaciones.Agregados;
using Ascenso.Postulaciones.Domain.Asignaciones.Entidades;
using Ascenso.Postulaciones.Domain.Comites.Agregados;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Consolidacion.Agregados;
using Ascenso.Postulaciones.Domain.Consolidacion.ObjetosValor;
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
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Ascenso.Postulaciones.IntegrationTests.RF09_Consolidacion;

// RF-09 (HU 9.1 y HU 37.1): Integración HTTP de ResultadosConsolidadosController — contratos, consolidación manual, revisión de discrepancias y matriz PBAC.
public sealed class ResultadosConsolidadosApiIntegrationTests : IClassFixture<PostulacionesWebApplicationFactory>
{
    private const string CodigoValidacionFallida = "VALIDACION_FALLIDA";
    private const string RolCoordinador = PoliticasAutorizacionConsolidacion.RolCoordinadorPrograma;
    private const string RolDireccion = PoliticasAutorizacionConsolidacion.RolDireccion;
    private const string RolMiembroComite = PoliticasAutorizacionConsolidacion.RolMiembroComite;
    private const string RolAdminFinanciero = "ADMIN_FINANCIERO";
    private const string RolPersonalizadoOcp = "GESTOR_EVALUACION_CUSTOM";
    private const string PermisoLeerResultados = PoliticasAutorizacionConsolidacion.PermisoLeerResultados;
    private const string PermisoConsolidarEvaluaciones = PoliticasAutorizacionConsolidacion.PermisoConsolidarEvaluaciones;
    private const string PermisoCalificarEvaluaciones = PoliticasAutorizacionConsolidacion.PermisoCalificarEvaluaciones;
    private const string PermisoRegistrarPropia = "evaluaciones:registrar_propia";

    private static readonly DateTimeOffset _fechaBaseUtc = new(2026, 11, 26, 14, 0, 0, TimeSpan.Zero);
    private static readonly Guid _idPostulacionRuta = Guid.Parse("11111111-1111-7111-8111-111111111111");
    private static readonly Guid _idConvocatoriaRuta = Guid.Parse("22222222-2222-7222-8222-222222222222");

    private readonly PostulacionesWebApplicationFactory _fabricaBase;

    public ResultadosConsolidadosApiIntegrationTests(PostulacionesWebApplicationFactory fabricaBase)
    {
        _fabricaBase = fabricaBase;
    }

    // HU 9.1 (RF-09 / RN-POS-07): Consolidar manualmente retorna 201 + Location al crear y 200 al recalcular de forma idempotente.
    [Fact]
    public async Task ConsolidarPostulacionHttp_AlCrearYRecalcular_Retorna201ConLocationLuego200()
    {
        // Arrange (Stubs de lectura + Mock de UnitOfWork + reloj fijo)
        var (_, _, _, asignacion1, asignacion2, evaluacion1, evaluacion2) =
            CrearEscenarioPostulacionCompleta(nota1: 14.00m, nota2: 19.00m);
        var postulacionId = asignacion1.PostulacionId;
        var coordinadorId = UuidV7.Nuevo();
        ResultadoConsolidadoRanking? resultadoPersistido = null;

        var repoResultados = Substitute.For<IResultadoConsolidadoRepository>();
        repoResultados.ObtenerParaActualizarPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns(_ => resultadoPersistido);
        repoResultados
            .When(r => r.AgregarAsync(Arg.Any<ResultadoConsolidadoRanking>(), Arg.Any<CancellationToken>()))
            .Do(llamada => resultadoPersistido = llamada.Arg<ResultadoConsolidadoRanking>());

        var repoDatos = CrearStubDatosCompletos(postulacionId, asignacion1, asignacion2, evaluacion1, evaluacion2);
        var uow = Substitute.For<IUnitOfWork>();

        using var fabrica = CrearFabrica(repoResultados: repoResultados, repoDatos: repoDatos, uow: uow);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            coordinadorId,
            roles: [RolCoordinador],
            permisos: [PermisoConsolidarEvaluaciones]);

        // Act
        var respCreacion = await cliente.PostAsync(
            $"/api/v1/resultados-consolidados/postulaciones/{postulacionId}",
            content: null);
        var dtoCreado = await respCreacion.Content.ReadFromJsonAsync<ResultadoConsolidadoDto>();

        var respRecalculo = await cliente.PostAsync(
            $"/api/v1/resultados-consolidados/postulaciones/{postulacionId}",
            content: null);
        var dtoRecalculo = await respRecalculo.Content.ReadFromJsonAsync<ResultadoConsolidadoDto>();

        // Assert
        respCreacion.StatusCode.Should().Be(HttpStatusCode.Created);
        respCreacion.Headers.Location.Should().NotBeNull();
        respCreacion.Headers.Location!.ToString()
            .Should().Contain($"/api/v1/resultados-consolidados/postulaciones/{postulacionId}");
        dtoCreado.Should().NotBeNull();
        dtoCreado!.PostulacionId.Should().Be(postulacionId);
        dtoCreado.CantidadEvaluacionesValidas.Should().Be(2);
        dtoCreado.PuntajeConsolidado.Should().Be(82.50m);
        dtoCreado.DiferenciaEntreEvaluadores.Should().Be(25.00m);
        dtoCreado.UmbralDiscrepanciaAplicado.Should().Be(20.00m);
        dtoCreado.AlertaDiscrepancia.Should().BeTrue();
        dtoCreado.DiscrepanciaRevisada.Should().BeFalse();
        dtoCreado.EstadoConfirmacionRanking.Should().Be("PROVISIONAL");
        dtoCreado.FechaConsolidacion.Should().Be(_fechaBaseUtc);
        dtoCreado.Version.Should().Be(1);

        respRecalculo.StatusCode.Should().Be(HttpStatusCode.OK);
        dtoRecalculo.Should().NotBeNull();
        dtoRecalculo!.Id.Should().Be(dtoCreado.Id);
        dtoRecalculo.PuntajeConsolidado.Should().Be(82.50m);
        dtoRecalculo.Version.Should().Be(1);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // HU 9.1 (RF-09 / RN-POS-07): Revisar discrepancia activa registra comentario recortado, actor, fecha fija y persiste.
    [Fact]
    public async Task RevisarDiscrepanciaHttp_ConDiscrepanciaActivaYComentarioValido_Retorna200ConRevisionRegistrada()
    {
        // Arrange (Stub de lectura + Mock de persistencia + reloj fijo)
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var resultado = CrearResultadoConsolidado(convocatoriaId, postulacionId, 82.50m, 25.00m, alertaDiscrepancia: true);

        var repoResultados = Substitute.For<IResultadoConsolidadoRepository>();
        repoResultados.ObtenerParaActualizarPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns(resultado);
        var uow = Substitute.For<IUnitOfWork>();

        using var fabrica = CrearFabrica(repoResultados: repoResultados, uow: uow);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            coordinadorId,
            roles: [RolCoordinador],
            permisos: [PermisoConsolidarEvaluaciones]);

        // Act
        var respuesta = await cliente.PostAsJsonAsync(
            $"/api/v1/resultados-consolidados/postulaciones/{postulacionId}/discrepancia/revisar",
            new { comentario = "  Se verificó el acta de ambos evaluadores y se valida el promedio consolidado.  " });
        var dto = await respuesta.Content.ReadFromJsonAsync<ResultadoConsolidadoDto>();

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        dto.Should().NotBeNull();
        dto!.PostulacionId.Should().Be(postulacionId);
        dto.AlertaDiscrepancia.Should().BeTrue();
        dto.DiscrepanciaRevisada.Should().BeTrue();
        dto.ComentarioRevisionDiscrepancia.Should().Be(
            "Se verificó el acta de ambos evaluadores y se valida el promedio consolidado.");
        dto.RevisadoPorUsuarioId.Should().Be(coordinadorId);
        dto.FechaRevisionDiscrepancia.Should().Be(_fechaBaseUtc);
        dto.Version.Should().Be(2);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // HU 9.1 (RF-09): Consultar por postulación retorna 200 con detalle consolidado y notas individuales ordenadas por envío.
    [Fact]
    public async Task ObtenerPorPostulacionHttp_CuandoExisteResultado_Retorna200ConDetalleYNotasOrdenadas()
    {
        // Arrange (Stubs de lectura)
        var (_, _, _, asignacion1, _, evaluacion1, evaluacion2) =
            CrearEscenarioPostulacionCompleta(nota1: 15.00m, nota2: 18.00m);
        var postulacionId = asignacion1.PostulacionId;
        var resultado = CrearResultadoConsolidado(asignacion1.ConvocatoriaId, postulacionId, 82.50m, 15.00m, alertaDiscrepancia: false);

        var repoResultados = Substitute.For<IResultadoConsolidadoRepository>();
        repoResultados.ObtenerPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns(resultado);

        var repoDatos = Substitute.For<IConsultaDatosConsolidacionRepository>();
        repoDatos.ListarEvaluacionesDefinitivasPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([evaluacion2, evaluacion1]);

        using var fabrica = CrearFabrica(repoResultados: repoResultados, repoDatos: repoDatos);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            UuidV7.Nuevo(),
            roles: [RolDireccion],
            permisos: [PermisoLeerResultados]);

        // Act
        var respuesta = await cliente.GetAsync($"/api/v1/resultados-consolidados/postulaciones/{postulacionId}");
        var detalle = await respuesta.Content.ReadFromJsonAsync<DetalleResultadoConsolidadoDto>();

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        detalle.Should().NotBeNull();
        detalle!.Id.Should().Be(resultado.Id);
        detalle.PostulacionId.Should().Be(postulacionId);
        detalle.EstadoConfirmacionRanking.Should().Be("PROVISIONAL");
        detalle.Evaluaciones.Should().HaveCount(2);
        detalle.Evaluaciones.Select(e => e.EvaluacionId).Should().Equal(evaluacion1.Id, evaluacion2.Id);
        detalle.Evaluaciones[0].PuntajeTotalPonderado.Should().Be(75.00m);
        detalle.Evaluaciones[1].PuntajeTotalPonderado.Should().Be(90.00m);
    }

    // HU 9.1 (RF-09): Listar por convocatoria propaga filtros de discrepancia y paginación retornando 200 OK.
    [Fact]
    public async Task ListarPorConvocatoriaHttp_ConFiltrosYPaginacion_Retorna200ConPaginaEsperada()
    {
        // Arrange (Stub de lectura)
        var convocatoriaId = UuidV7.Nuevo();
        var resultado = CrearResultadoConsolidado(convocatoriaId, UuidV7.Nuevo(), 84.00m, 24.00m, alertaDiscrepancia: true);

        var repoResultados = Substitute.For<IResultadoConsolidadoRepository>();
        repoResultados.ListarPorConvocatoriaAsync(
                convocatoriaId,
                alertaDiscrepancia: true,
                discrepanciaRevisada: false,
                pagina: 1,
                tamano: 10,
                Arg.Any<CancellationToken>())
            .Returns(new PaginaResultado<ResultadoConsolidadoRanking>([resultado], 1));

        using var fabrica = CrearFabrica(repoResultados: repoResultados);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            UuidV7.Nuevo(),
            roles: [RolCoordinador],
            permisos: [PermisoLeerResultados]);

        // Act
        var respuesta = await cliente.GetAsync(
            $"/api/v1/resultados-consolidados/convocatorias/{convocatoriaId}?alertaDiscrepancia=true&discrepanciaRevisada=false&pagina=1&tamano=10");
        var pagina = await respuesta.Content.ReadFromJsonAsync<PaginaDto<ResultadoConsolidadoDto>>();

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        pagina.Should().NotBeNull();
        pagina!.Total.Should().Be(1);
        pagina.Pagina.Should().Be(1);
        pagina.Tamano.Should().Be(10);
        pagina.Items.Should().ContainSingle();
        pagina.Items[0].Id.Should().Be(resultado.Id);
        pagina.Items[0].AlertaDiscrepancia.Should().BeTrue();
        pagina.Items[0].DiscrepanciaRevisada.Should().BeFalse();
        pagina.Items[0].EstadoConfirmacionRanking.Should().Be("PROVISIONAL");
    }

    // HU 9.1 (RF-09): Consolidar con postulacionId vacío retorna 400 CONSOLIDACION_INVALIDA.
    [Fact]
    public async Task ConsolidarPostulacionHttp_ConPostulacionIdVacio_Retorna400ConsolidacionInvalida()
    {
        // Arrange
        using var fabrica = CrearFabrica();
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            UuidV7.Nuevo(),
            roles: [RolCoordinador],
            permisos: [PermisoConsolidarEvaluaciones]);

        // Act
        var respuesta = await cliente.PostAsync(
            $"/api/v1/resultados-consolidados/postulaciones/{Guid.Empty}",
            content: null);

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        await VerificarCodigoErrorAsync(respuesta, ConsolidacionInvalidaException.CodigoError);
    }

    // HU 9.1 (RF-09): Revisar discrepancia con cuerpo nulo, vacío o comentario inválido retorna 400 COMENTARIO_REVISION_REQUERIDO.
    [Theory]
    [InlineData(null)]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{"comentario":null}""")]
    [InlineData("""{"comentario":""}""")]
    [InlineData("""{"comentario":"   "}""")]
    [InlineData("""{"comentario":"corto"}""")]
    public async Task RevisarDiscrepanciaHttp_ConCuerpoNuloOComentarioInvalido_Retorna400ComentarioRevisionRequerido(
        string? cuerpoJson)
    {
        // Arrange
        using var fabrica = CrearFabrica();
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            UuidV7.Nuevo(),
            roles: [RolCoordinador],
            permisos: [PermisoConsolidarEvaluaciones]);
        using var contenido = CrearContenidoJsonOpcional(cuerpoJson);

        // Act
        var respuesta = await cliente.PostAsync(
            $"/api/v1/resultados-consolidados/postulaciones/{_idPostulacionRuta}/discrepancia/revisar",
            contenido);

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        await VerificarCodigoErrorAsync(respuesta, ComentarioRevisionDiscrepanciaInvalidoException.CodigoError);
    }

    // HU 9.1 (RF-09): Consultas con identificadores vacíos o paginación fuera de rango retornan 400 VALIDACION_FALLIDA.
    [Theory]
    [InlineData("/api/v1/resultados-consolidados/postulaciones/00000000-0000-0000-0000-000000000000")]
    [InlineData("/api/v1/resultados-consolidados/convocatorias/00000000-0000-0000-0000-000000000000")]
    [InlineData("/api/v1/resultados-consolidados/convocatorias/22222222-2222-7222-8222-222222222222?pagina=0")]
    [InlineData("/api/v1/resultados-consolidados/convocatorias/22222222-2222-7222-8222-222222222222?tamano=101")]
    public async Task ConsultarConsolidacionHttp_ConParametrosInvalidos_Retorna400ValidacionFallida(string ruta)
    {
        // Arrange
        using var fabrica = CrearFabrica();
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            UuidV7.Nuevo(),
            roles: [RolCoordinador],
            permisos: [PermisoLeerResultados]);

        // Act
        var respuesta = await cliente.GetAsync(ruta);

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        await VerificarCodigoErrorAsync(respuesta, CodigoValidacionFallida);
    }

    // HU 9.1 (RF-09): Consultar o revisar una postulación sin resultado consolidado retorna 404 RESULTADO_CONSOLIDADO_NO_ENCONTRADO.
    [Theory]
    [InlineData("GET", "/api/v1/resultados-consolidados/postulaciones/11111111-1111-7111-8111-111111111111", null)]
    [InlineData("POST", "/api/v1/resultados-consolidados/postulaciones/11111111-1111-7111-8111-111111111111/discrepancia/revisar", """{"comentario":"Comentario válido con longitud suficiente."}""")]
    public async Task OperarResultadoInexistenteHttp_CuandoNoExisteConsolidado_Retorna404ResultadoNoEncontrado(
        string metodo,
        string ruta,
        string? cuerpoJson)
    {
        // Arrange
        var repoResultados = Substitute.For<IResultadoConsolidadoRepository>();
        using var fabrica = CrearFabrica(repoResultados: repoResultados);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            UuidV7.Nuevo(),
            roles: [RolCoordinador],
            permisos: [PermisoLeerResultados, PermisoConsolidarEvaluaciones]);

        // Act
        var respuesta = await EnviarSolicitudAsync(cliente, metodo, ruta, cuerpoJson);

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await VerificarCodigoErrorAsync(respuesta, ResultadoConsolidadoNoEncontradoException.CodigoError);
    }

    // HU 9.1 (RF-09): Consolidar con una asignación vigente pendiente retorna 409 EVALUACIONES_PENDIENTES.
    [Fact]
    public async Task ConsolidarPostulacionHttp_ConEvaluacionesPendientes_Retorna409EvaluacionesPendientes()
    {
        // Arrange
        var (_, _, _, asignacion1, _, evaluacion1, _) = CrearEscenarioPostulacionCompleta(nota1: 15.00m, nota2: 18.00m);
        var postulacionId = asignacion1.PostulacionId;
        var coordinadorId = UuidV7.Nuevo();
        var comitePendiente = ComiteEvaluador.Crear(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            "Comité Pendiente",
            UuidV7.Nuevo(),
            _fechaBaseUtc.AddHours(-1),
            coordinadorId);
        var asignacionPendiente = AsignacionEvaluacion.Crear(
            comitePendiente,
            comitePendiente.Miembros.First().Id,
            postulacionId,
            _fechaBaseUtc.AddMinutes(-30),
            _fechaBaseUtc.AddDays(5),
            coordinadorId);

        var repoDatos = Substitute.For<IConsultaDatosConsolidacionRepository>();
        repoDatos.ListarAsignacionesVigentesPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([asignacion1, asignacionPendiente]);
        repoDatos.ListarEvaluacionesDefinitivasPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([evaluacion1]);

        using var fabrica = CrearFabrica(repoDatos: repoDatos);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            coordinadorId,
            roles: [RolCoordinador],
            permisos: [PermisoConsolidarEvaluaciones]);

        // Act
        var respuesta = await cliente.PostAsync(
            $"/api/v1/resultados-consolidados/postulaciones/{postulacionId}",
            content: null);

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await VerificarCodigoErrorAsync(respuesta, EvaluacionesPendientesParaConsolidarException.CodigoError);
    }

    // HU 9.1 (RF-09 / RN-POS-07): Consolidar con una sola evaluación definitiva sin excepción retorna 422 EVALUACIONES_INSUFICIENTES.
    [Fact]
    public async Task ConsolidarPostulacionHttp_ConEvaluacionesInsuficientesSinExcepcion_Retorna422EvaluacionesInsuficientes()
    {
        // Arrange
        var (_, _, _, asignacion1, asignacion2, evaluacion1, _) = CrearEscenarioPostulacionCompleta(nota1: 15.00m, nota2: 18.00m);
        var postulacionId = asignacion1.PostulacionId;

        var repoDatos = Substitute.For<IConsultaDatosConsolidacionRepository>();
        repoDatos.ListarAsignacionesVigentesPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([asignacion1, asignacion2]);
        repoDatos.ListarEvaluacionesDefinitivasPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([evaluacion1]);
        repoDatos.ObtenerExcepcionEvaluadorUnicoPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns((AutorizacionExcepcionEvaluadorUnico?)null);

        using var fabrica = CrearFabrica(repoDatos: repoDatos);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            UuidV7.Nuevo(),
            roles: [RolCoordinador],
            permisos: [PermisoConsolidarEvaluaciones]);

        // Act
        var respuesta = await cliente.PostAsync(
            $"/api/v1/resultados-consolidados/postulaciones/{postulacionId}",
            content: null);

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await VerificarCodigoErrorAsync(respuesta, EvaluadoresInsuficientesException.CodigoError);
    }

    // HU 9.1 (RF-09): Revisar discrepancia sobre resultado sin alerta activa retorna 422 DISCREPANCIA_NO_DETECTADA.
    [Fact]
    public async Task RevisarDiscrepanciaHttp_CuandoNoExisteAlertaActiva_Retorna422DiscrepanciaNoDetectada()
    {
        // Arrange
        var postulacionId = UuidV7.Nuevo();
        var resultadoSinAlerta = CrearResultadoConsolidado(UuidV7.Nuevo(), postulacionId, 82.50m, 15.00m, alertaDiscrepancia: false);

        var repoResultados = Substitute.For<IResultadoConsolidadoRepository>();
        repoResultados.ObtenerParaActualizarPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns(resultadoSinAlerta);

        using var fabrica = CrearFabrica(repoResultados: repoResultados);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            UuidV7.Nuevo(),
            roles: [RolCoordinador],
            permisos: [PermisoConsolidarEvaluaciones]);

        // Act
        var respuesta = await cliente.PostAsJsonAsync(
            $"/api/v1/resultados-consolidados/postulaciones/{postulacionId}/discrepancia/revisar",
            new { comentario = "Comentario válido con longitud suficiente." });

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await VerificarCodigoErrorAsync(respuesta, DiscrepanciaNoDetectadaException.CodigoError);
    }

    // HU 9.1 (RF-09): Intentar revisar una discrepancia ya revisada retorna 409 DISCREPANCIA_YA_REVISADA.
    [Fact]
    public async Task RevisarDiscrepanciaHttp_CuandoDiscrepanciaYaFueRevisada_Retorna409DiscrepanciaYaRevisada()
    {
        // Arrange
        var postulacionId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var resultadoYaRevisado = CrearResultadoConsolidado(UuidV7.Nuevo(), postulacionId, 80.00m, 25.00m, alertaDiscrepancia: true);
        resultadoYaRevisado.MarcarDiscrepanciaRevisada(
            "Revisión inicial ya registrada en el expediente.",
            _fechaBaseUtc.AddMinutes(-5),
            coordinadorId);

        var repoResultados = Substitute.For<IResultadoConsolidadoRepository>();
        repoResultados.ObtenerParaActualizarPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns(resultadoYaRevisado);

        using var fabrica = CrearFabrica(repoResultados: repoResultados);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            coordinadorId,
            roles: [RolCoordinador],
            permisos: [PermisoConsolidarEvaluaciones]);

        // Act
        var respuesta = await cliente.PostAsJsonAsync(
            $"/api/v1/resultados-consolidados/postulaciones/{postulacionId}/discrepancia/revisar",
            new { comentario = "Segundo intento de revisión sobre discrepancia." });

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await VerificarCodigoErrorAsync(respuesta, DiscrepanciaYaRevisadaException.CodigoError);
    }

    // HU 9.1 y HU 37.1 (RF-09 / PBAC): Las políticas ConsultaConsolidacion y GestionConsolidacion autorizan estrictamente por permiso PBAC y rechazan roles legados sin permissions.
    [Theory]
    [InlineData(PoliticasAutorizacionConsolidacion.ConsultaConsolidacion, RolPersonalizadoOcp, new[] { PermisoLeerResultados }, true)]
    [InlineData(PoliticasAutorizacionConsolidacion.ConsultaConsolidacion, RolDireccion, new[] { PermisoLeerResultados }, true)]
    [InlineData(PoliticasAutorizacionConsolidacion.ConsultaConsolidacion, RolCoordinador, new string[0], false)]
    [InlineData(PoliticasAutorizacionConsolidacion.ConsultaConsolidacion, RolDireccion, new string[0], false)]
    [InlineData(PoliticasAutorizacionConsolidacion.ConsultaConsolidacion, RolCoordinador, new[] { PermisoConsolidarEvaluaciones }, false)]
    [InlineData(PoliticasAutorizacionConsolidacion.ConsultaConsolidacion, RolMiembroComite, new[] { PermisoCalificarEvaluaciones }, false)]
    [InlineData(PoliticasAutorizacionConsolidacion.ConsultaConsolidacion, RolAdminFinanciero, new string[0], false)]
    [InlineData(PoliticasAutorizacionConsolidacion.GestionConsolidacion, RolPersonalizadoOcp, new[] { PermisoConsolidarEvaluaciones }, true)]
    [InlineData(PoliticasAutorizacionConsolidacion.GestionConsolidacion, RolDireccion, new[] { PermisoConsolidarEvaluaciones }, true)]
    [InlineData(PoliticasAutorizacionConsolidacion.GestionConsolidacion, RolDireccion, new[] { PermisoLeerResultados }, false)]
    [InlineData(PoliticasAutorizacionConsolidacion.GestionConsolidacion, RolCoordinador, new string[0], false)]
    [InlineData(PoliticasAutorizacionConsolidacion.GestionConsolidacion, RolMiembroComite, new[] { PermisoCalificarEvaluaciones }, false)]
    [InlineData(PoliticasAutorizacionConsolidacion.GestionConsolidacion, RolAdminFinanciero, new string[0], false)]
    public async Task PoliticasConsolidacion_EvaluadasPorPermisosPbac_AplicanMatrizAutorizacionEsperada(
        string nombrePolitica,
        string rol,
        string[] permisos,
        bool autorizadoEsperado)
    {
        // Arrange
        using var scope = _fabricaBase.Services.CreateScope();
        var proveedorPoliticas = scope.ServiceProvider.GetRequiredService<IAuthorizationPolicyProvider>();
        var servicioAutorizacion = scope.ServiceProvider.GetRequiredService<IAuthorizationService>();
        var politica = await proveedorPoliticas.GetPolicyAsync(nombrePolitica);
        var principal = CrearPrincipal(rol, permisos);

        // Act
        var resultado = await servicioAutorizacion.AuthorizeAsync(principal, resource: null, politica!);

        // Assert
        politica.Should().NotBeNull();
        resultado.Succeeded.Should().Be(autorizadoEsperado);
    }

    // HU 9.1 y HU 37.1 (RF-09 / OCP): Rol personalizado con evaluaciones:leer_resultados y evaluaciones:consolidar accede a los 4 endpoints.
    [Fact]
    public async Task EndpointsConsolidacionHttp_ConRolPersonalizadoOcpYPermisosPbac_PermitenAccesoEnLosCuatroEndpoints()
    {
        // Arrange
        var (postulacionId, convocatoriaId, repoResultados, repoDatos) = CrearEscenarioActivoRbac();
        using var fabrica = CrearFabrica(repoResultados: repoResultados, repoDatos: repoDatos);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            UuidV7.Nuevo(),
            roles: [RolPersonalizadoOcp],
            permisos: [PermisoLeerResultados, PermisoConsolidarEvaluaciones]);

        // Act
        var respConsolidar = await cliente.PostAsync(
            $"/api/v1/resultados-consolidados/postulaciones/{postulacionId}",
            content: null);
        var respObtener = await cliente.GetAsync(
            $"/api/v1/resultados-consolidados/postulaciones/{postulacionId}");
        var respListar = await cliente.GetAsync(
            $"/api/v1/resultados-consolidados/convocatorias/{convocatoriaId}");
        var respRevisar = await cliente.PostAsJsonAsync(
            $"/api/v1/resultados-consolidados/postulaciones/{postulacionId}/discrepancia/revisar",
            new { comentario = "Revisión validada por rol personalizado OCP." });

        // Assert
        respConsolidar.StatusCode.Should().Be(HttpStatusCode.Created);
        respObtener.StatusCode.Should().Be(HttpStatusCode.OK);
        respListar.StatusCode.Should().Be(HttpStatusCode.OK);
        respRevisar.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // HU 9.1 y HU 37.1 (RF-09 / PBAC): Usuario con solo evaluaciones:leer_resultados accede a los dos GET (200) y recibe 403 PERMISO_DENEGADO en los dos POST.
    [Fact]
    public async Task EndpointsConsolidacionHttp_ConSoloPermisoLeerResultados_PermitenLecturaYDenieganEscrituraCon403()
    {
        // Arrange
        var (postulacionId, convocatoriaId, repoResultados, repoDatos) = CrearEscenarioActivoRbac();
        using var fabrica = CrearFabrica(repoResultados: repoResultados, repoDatos: repoDatos);
        using var clienteConsolidador = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            UuidV7.Nuevo(),
            roles: [RolCoordinador],
            permisos: [PermisoConsolidarEvaluaciones]);
        using var clienteSoloLectura = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            UuidV7.Nuevo(),
            roles: [RolDireccion],
            permisos: [PermisoLeerResultados]);
        await clienteConsolidador.PostAsync($"/api/v1/resultados-consolidados/postulaciones/{postulacionId}", content: null);

        // Act
        var respObtener = await clienteSoloLectura.GetAsync(
            $"/api/v1/resultados-consolidados/postulaciones/{postulacionId}");
        var respListar = await clienteSoloLectura.GetAsync(
            $"/api/v1/resultados-consolidados/convocatorias/{convocatoriaId}");
        var respConsolidar = await clienteSoloLectura.PostAsync(
            $"/api/v1/resultados-consolidados/postulaciones/{postulacionId}",
            content: null);
        var respRevisar = await clienteSoloLectura.PostAsJsonAsync(
            $"/api/v1/resultados-consolidados/postulaciones/{postulacionId}/discrepancia/revisar",
            new { comentario = "Intento de revisión sin permiso evaluaciones:consolidar." });

        // Assert
        respObtener.StatusCode.Should().Be(HttpStatusCode.OK);
        respListar.StatusCode.Should().Be(HttpStatusCode.OK);
        await VerificarPermisoDenegadoAsync(respConsolidar);
        await VerificarPermisoDenegadoAsync(respRevisar);
    }

    // HU 9.1 y HU 37.1 (RF-09 / PBAC): Roles legados sin permissions, permisos cruzados y evaluaciones:registrar_propia reciben 403 PERMISO_DENEGADO.
    [Theory]
    [InlineData(RolCoordinador, new string[0], "POST", "/api/v1/resultados-consolidados/postulaciones/11111111-1111-7111-8111-111111111111", null)]
    [InlineData(RolCoordinador, new string[0], "POST", "/api/v1/resultados-consolidados/postulaciones/11111111-1111-7111-8111-111111111111/discrepancia/revisar", """{"comentario":"Intento con rol legado sin permissions."}""")]
    [InlineData(RolCoordinador, new string[0], "GET", "/api/v1/resultados-consolidados/postulaciones/11111111-1111-7111-8111-111111111111", null)]
    [InlineData(RolDireccion, new string[0], "GET", "/api/v1/resultados-consolidados/convocatorias/22222222-2222-7222-8222-222222222222", null)]
    [InlineData(RolMiembroComite, new[] { PermisoCalificarEvaluaciones }, "POST", "/api/v1/resultados-consolidados/postulaciones/11111111-1111-7111-8111-111111111111", null)]
    [InlineData(RolMiembroComite, new[] { PermisoCalificarEvaluaciones }, "POST", "/api/v1/resultados-consolidados/postulaciones/11111111-1111-7111-8111-111111111111/discrepancia/revisar", """{"comentario":"Intento con rol no autorizado."}""")]
    [InlineData(RolMiembroComite, new[] { PermisoCalificarEvaluaciones }, "GET", "/api/v1/resultados-consolidados/postulaciones/11111111-1111-7111-8111-111111111111", null)]
    [InlineData(RolMiembroComite, new[] { PermisoCalificarEvaluaciones }, "GET", "/api/v1/resultados-consolidados/convocatorias/22222222-2222-7222-8222-222222222222", null)]
    [InlineData(RolAdminFinanciero, new string[0], "POST", "/api/v1/resultados-consolidados/postulaciones/11111111-1111-7111-8111-111111111111", null)]
    [InlineData(RolAdminFinanciero, new string[0], "POST", "/api/v1/resultados-consolidados/postulaciones/11111111-1111-7111-8111-111111111111/discrepancia/revisar", """{"comentario":"Intento con rol no autorizado."}""")]
    [InlineData(RolAdminFinanciero, new string[0], "GET", "/api/v1/resultados-consolidados/postulaciones/11111111-1111-7111-8111-111111111111", null)]
    [InlineData(RolAdminFinanciero, new string[0], "GET", "/api/v1/resultados-consolidados/convocatorias/22222222-2222-7222-8222-222222222222", null)]
    [InlineData(RolPersonalizadoOcp, new[] { PermisoRegistrarPropia }, "GET", "/api/v1/resultados-consolidados/postulaciones/11111111-1111-7111-8111-111111111111", null)]
    [InlineData(RolPersonalizadoOcp, new[] { PermisoRegistrarPropia }, "POST", "/api/v1/resultados-consolidados/postulaciones/11111111-1111-7111-8111-111111111111", null)]
    public async Task EndpointsConsolidacionHttp_SinPermisoPbacRequerido_Retornan403PermisoDenegado(
        string rol,
        string[] permisos,
        string metodo,
        string ruta,
        string? cuerpoJson)
    {
        // Arrange
        using var cliente = CrearClientePruebaAutorizacion(rol, permisos);

        // Act
        var respuesta = await EnviarSolicitudAsync(cliente, metodo, ruta, cuerpoJson);

        // Assert
        await VerificarPermisoDenegadoAsync(respuesta);
    }

    // HU 9.1 (RF-09 / RBAC): Sin token de autenticación los 4 endpoints de consolidación retornan 401 Unauthorized.
    [Theory]
    [InlineData("POST", "/api/v1/resultados-consolidados/postulaciones/11111111-1111-7111-8111-111111111111", null)]
    [InlineData("POST", "/api/v1/resultados-consolidados/postulaciones/11111111-1111-7111-8111-111111111111/discrepancia/revisar", """{"comentario":"Intento sin token de autenticación."}""")]
    [InlineData("GET", "/api/v1/resultados-consolidados/postulaciones/11111111-1111-7111-8111-111111111111", null)]
    [InlineData("GET", "/api/v1/resultados-consolidados/convocatorias/22222222-2222-7222-8222-222222222222", null)]
    public async Task EndpointsConsolidacionHttp_SinTokenDeAutenticacion_Retornan401Unauthorized(
        string metodo,
        string ruta,
        string? cuerpoJson)
    {
        // Arrange
        using var cliente = _fabricaBase.CrearClienteAnonimo();

        // Act
        var respuesta = await EnviarSolicitudAsync(cliente, metodo, ruta, cuerpoJson);

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    private Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> CrearFabrica(
        IResultadoConsolidadoRepository? repoResultados = null,
        IConsultaDatosConsolidacionRepository? repoDatos = null,
        IProveedorParametrosConsolidacion? proveedorParametros = null,
        IUnitOfWork? uow = null)
    {
        var proveedorPorDefecto = Substitute.For<IProveedorParametrosConsolidacion>();
        proveedorPorDefecto.ObtenerParametrosAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>())
            .Returns(ParametrosConsolidacion.PorDefecto);

        return _fabricaBase.ConConfiguracion(
            servicios =>
            {
                PostulacionesWebApplicationFactory.ReemplazarServicio(
                    servicios,
                    repoResultados ?? Substitute.For<IResultadoConsolidadoRepository>());
                PostulacionesWebApplicationFactory.ReemplazarServicio(
                    servicios,
                    repoDatos ?? Substitute.For<IConsultaDatosConsolidacionRepository>());
                PostulacionesWebApplicationFactory.ReemplazarServicio(
                    servicios,
                    proveedorParametros ?? proveedorPorDefecto);
                PostulacionesWebApplicationFactory.ReemplazarServicio(
                    servicios,
                    uow ?? Substitute.For<IUnitOfWork>());
            },
            new FakeTimeProvider(_fechaBaseUtc));
    }

    private static (
        ComiteEvaluador Comite,
        RubricaEvaluacion Rubrica,
        CriterioEvaluacion Criterio,
        AsignacionEvaluacion Asignacion1,
        AsignacionEvaluacion Asignacion2,
        Evaluacion Evaluacion1,
        Evaluacion Evaluacion2) CrearEscenarioPostulacionCompleta(
        decimal nota1 = 14.00m,
        decimal nota2 = 19.00m)
    {
        var programaBecaId = UuidV7.Nuevo();
        var convocatoriaId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var evaluador1Id = UuidV7.Nuevo();
        var evaluador2Id = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();

        var rubrica = RubricaEvaluacion.Crear(
            programaBecaId,
            convocatoriaId,
            "Rúbrica Consolidación 2026",
            _fechaBaseUtc.AddHours(-3),
            coordinadorId);
        var criterio = rubrica.AgregarCriterio(
            "Mérito global",
            "Puntaje sobre 20",
            100.00m,
            0.00m,
            20.00m,
            _fechaBaseUtc.AddHours(-3).AddMinutes(1),
            coordinadorId);
        rubrica.Publicar(_fechaBaseUtc.AddHours(-3).AddMinutes(2), coordinadorId);
        rubrica.Bloquear(MotivoBloqueoRubrica.PrimeraCalificacion, _fechaBaseUtc.AddHours(-2), coordinadorId);

        var comite = ComiteEvaluador.Crear(
            programaBecaId,
            convocatoriaId,
            "Comité Consolidación 2026",
            evaluador1Id,
            _fechaBaseUtc.AddHours(-2),
            coordinadorId);
        var miembro1 = comite.Miembros.First();
        var miembro2 = comite.AgregarMiembro(
            evaluador2Id,
            TipoEvaluador.Externo,
            _fechaBaseUtc.AddHours(-2).AddMinutes(1),
            coordinadorId);

        var asignacion1 = AsignacionEvaluacion.Crear(
            comite,
            miembro1.Id,
            postulacionId,
            _fechaBaseUtc.AddHours(-1),
            _fechaBaseUtc.AddDays(5),
            coordinadorId);
        asignacion1.IniciarEvaluacion(_fechaBaseUtc.AddMinutes(-50), evaluador1Id);
        var evaluacion1 = Evaluacion.CrearBorrador(
            asignacion1,
            rubrica,
            [new DatosCalificacionCriterio(criterio.Id, nota1, "Nota E1")],
            "Evaluación definitiva 1",
            _fechaBaseUtc.AddMinutes(-50),
            evaluador1Id);
        evaluacion1.EnviarDefinitiva(rubrica, asignacion1.FechaLimiteEvaluacion, _fechaBaseUtc.AddMinutes(-45), evaluador1Id);
        asignacion1.CompletarEvaluacion(_fechaBaseUtc.AddMinutes(-45), evaluador1Id);

        var asignacion2 = AsignacionEvaluacion.Crear(
            comite,
            miembro2.Id,
            postulacionId,
            _fechaBaseUtc.AddHours(-1),
            _fechaBaseUtc.AddDays(5),
            coordinadorId);
        asignacion2.IniciarEvaluacion(_fechaBaseUtc.AddMinutes(-40), evaluador2Id);
        var evaluacion2 = Evaluacion.CrearBorrador(
            asignacion2,
            rubrica,
            [new DatosCalificacionCriterio(criterio.Id, nota2, "Nota E2")],
            "Evaluación definitiva 2",
            _fechaBaseUtc.AddMinutes(-40),
            evaluador2Id);
        evaluacion2.EnviarDefinitiva(rubrica, asignacion2.FechaLimiteEvaluacion, _fechaBaseUtc.AddMinutes(-35), evaluador2Id);
        asignacion2.CompletarEvaluacion(_fechaBaseUtc.AddMinutes(-35), evaluador2Id);

        return (comite, rubrica, criterio, asignacion1, asignacion2, evaluacion1, evaluacion2);
    }

    private static ResultadoConsolidadoRanking CrearResultadoConsolidado(
        Guid convocatoriaId,
        Guid postulacionId,
        decimal puntajeConsolidado,
        decimal diferenciaEntreEvaluadores,
        bool alertaDiscrepancia)
        => ResultadoConsolidadoRanking.Crear(
            new ResultadoCalculoConsolidacion(
                convocatoriaId,
                postulacionId,
                excepcionEvaluadorUnico: false,
                justificacionEvaluadorUnico: null,
                autorizadorExcepcionId: null,
                cantidadEvaluacionesValidas: 2,
                puntajeConsolidado: puntajeConsolidado,
                diferenciaEntreEvaluadores: diferenciaEntreEvaluadores,
                umbralDiscrepanciaAplicado: 20.00m,
                alertaDiscrepancia: alertaDiscrepancia),
            _fechaBaseUtc.AddMinutes(-10),
            UuidV7.Nuevo());

    private static IConsultaDatosConsolidacionRepository CrearStubDatosCompletos(
        Guid postulacionId,
        AsignacionEvaluacion asignacion1,
        AsignacionEvaluacion asignacion2,
        Evaluacion evaluacion1,
        Evaluacion evaluacion2)
    {
        var repoDatos = Substitute.For<IConsultaDatosConsolidacionRepository>();
        repoDatos.ListarAsignacionesVigentesPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([asignacion1, asignacion2]);
        repoDatos.ListarEvaluacionesDefinitivasPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([evaluacion1, evaluacion2]);
        repoDatos.ObtenerExcepcionEvaluadorUnicoPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns((AutorizacionExcepcionEvaluadorUnico?)null);
        return repoDatos;
    }

    private static (
        Guid PostulacionId,
        Guid ConvocatoriaId,
        IResultadoConsolidadoRepository RepoResultados,
        IConsultaDatosConsolidacionRepository RepoDatos) CrearEscenarioActivoRbac()
    {
        var (_, _, _, asignacion1, asignacion2, evaluacion1, evaluacion2) =
            CrearEscenarioPostulacionCompleta(nota1: 13.00m, nota2: 19.00m);
        var postulacionId = asignacion1.PostulacionId;
        var convocatoriaId = asignacion1.ConvocatoriaId;
        ResultadoConsolidadoRanking? resultadoActivo = null;

        var repoResultados = Substitute.For<IResultadoConsolidadoRepository>();
        repoResultados.ObtenerParaActualizarPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns(_ => resultadoActivo);
        repoResultados.ObtenerPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns(_ => resultadoActivo);
        repoResultados
            .When(r => r.AgregarAsync(Arg.Any<ResultadoConsolidadoRanking>(), Arg.Any<CancellationToken>()))
            .Do(llamada => resultadoActivo = llamada.Arg<ResultadoConsolidadoRanking>());
        repoResultados.ListarPorConvocatoriaAsync(
                convocatoriaId,
                Arg.Any<bool?>(),
                Arg.Any<bool?>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>())
            .Returns(_ => new PaginaResultado<ResultadoConsolidadoRanking>(
                resultadoActivo is null ? [] : [resultadoActivo],
                resultadoActivo is null ? 0 : 1));

        var repoDatos = CrearStubDatosCompletos(postulacionId, asignacion1, asignacion2, evaluacion1, evaluacion2);
        return (postulacionId, convocatoriaId, repoResultados, repoDatos);
    }

    private HttpClient CrearClientePruebaAutorizacion(string rol, string[] permisos)
        => permisos.Length == 0
            ? _fabricaBase.CrearClienteAutenticado(UuidV7.Nuevo(), rol)
            : _fabricaBase.CrearClienteConClaims(UuidV7.Nuevo(), roles: [rol], permisos: permisos);

    private static ClaimsPrincipal CrearPrincipal(string rol, params string[] permisos)
    {
        var claims = new List<Claim>
        {
            new("sub", UuidV7.Nuevo().ToString()),
            new("roles", rol)
        };
        claims.AddRange(permisos.Select(permiso => new Claim(EvaluadorPermisosPbac.ClaimPermissions, permiso)));

        var identidad = new ClaimsIdentity(
            claims,
            authenticationType: PostulacionesWebApplicationFactory.EsquemaAutenticacionPrueba,
            nameType: "sub",
            roleType: "roles");

        return new ClaimsPrincipal(identidad);
    }

    private static StringContent? CrearContenidoJsonOpcional(string? cuerpoJson)
        => cuerpoJson is null ? null : new StringContent(cuerpoJson, Encoding.UTF8, "application/json");

    private static Task<HttpResponseMessage> EnviarSolicitudAsync(
        HttpClient cliente,
        string metodo,
        string ruta,
        string? cuerpoJson)
    {
        var solicitud = new HttpRequestMessage(new HttpMethod(metodo), ruta)
        {
            Content = CrearContenidoJsonOpcional(cuerpoJson)
        };
        return cliente.SendAsync(solicitud);
    }

    private static async Task VerificarCodigoErrorAsync(HttpResponseMessage respuesta, string codigoEsperado)
    {
        using var documento = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        documento.RootElement.GetProperty("codigo").GetString().Should().Be(codigoEsperado);
    }

    private static async Task VerificarPermisoDenegadoAsync(HttpResponseMessage respuesta)
    {
        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        using var documento = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        documento.RootElement.GetProperty("status").GetInt32().Should().Be((int)HttpStatusCode.Forbidden);
        documento.RootElement.GetProperty("codigo").GetString()
            .Should().Be(ManejadorResultadoAutorizacionRubricas.CodigoPermisoDenegado);
    }
}
