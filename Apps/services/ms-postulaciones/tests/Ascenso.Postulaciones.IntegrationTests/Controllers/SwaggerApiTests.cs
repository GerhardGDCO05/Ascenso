using System.Net;
using System.Text.Json;
using Ascenso.Postulaciones.Application.Auditoria.Interfaces;
using Ascenso.Postulaciones.Application.IntegracionEventos;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Domain.Interfaces;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Ascenso.Postulaciones.IntegrationTests.Controllers;

public sealed class SwaggerApiTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _fabricaBase;

    public SwaggerApiTests(WebApplicationFactory<Program> fabricaBase)
    {
        _fabricaBase = fabricaBase;
    }

    [Fact]
    public async Task Debe_DocumentarPutSocioeconomicoYSusEsquemas_Cuando_EntornoEsDevelopment()
    {
        using var fabrica = _fabricaBase.WithWebHostBuilder(constructor =>
        {
            constructor.UseEnvironment("Development");
            constructor.ConfigureTestServices(servicios =>
            {
                servicios.AddSingleton(Substitute.For<IUsuarioActual>());
                servicios.AddSingleton(Substitute.For<IPostulanteRepository>());
                servicios.AddSingleton(Substitute.For<IRubricaRepository>());
                servicios.AddSingleton(Substitute.For<IComiteEvaluadorRepository>());
                servicios.AddSingleton(Substitute.For<IAsignacionEvaluacionRepository>());
                servicios.AddSingleton(Substitute.For<IExcepcionEvaluadorUnicoRepository>());
                servicios.AddSingleton(Substitute.For<IEvaluacionRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaAsignacionParaEvaluacionRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaRubricaParaEvaluacionRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaEvaluacionesCoevaluadoresRepository>());
                servicios.AddSingleton(Substitute.For<IResultadoConsolidadoRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaDatosConsolidacionRepository>());
                servicios.AddSingleton(Substitute.For<IProveedorParametrosConsolidacion>());
                servicios.AddSingleton(Substitute.For<IRankingConvocatoriaRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaEstadoEvaluacionesConvocatoriaRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaJefaturaComiteRepository>());
                servicios.AddSingleton(Substitute.For<IVerificadorConflictoInteresDecisor>());
                servicios.AddSingleton(Substitute.For<IEntradaListaEsperaRepository>());
                servicios.AddSingleton(Substitute.For<IGestorConcurrenciaListaEspera>());
                servicios.AddSingleton(Substitute.For<IConflictoInteresRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaContextoConflictoInteresRepository>());
                servicios.AddSingleton(Substitute.For<IPublicadorAuditoria>());
                servicios.AddSingleton(Substitute.For<IRegistradorFalloAuditoria>());
                servicios.AddSingleton(Substitute.For<IDisponibilidadRankingClient>());
                servicios.AddSingleton(Substitute.For<IProveedorMontoEstimadoBeca>());
                servicios.AddSingleton(Substitute.For<IPeriodoAcademicoClient>());
                servicios.AddSingleton(Substitute.For<ICatalogoAcademicoClient>());
                servicios.AddSingleton(Substitute.For<IConvocatoriasClient>());
                servicios.AddSingleton(Substitute.For<IAlmacenamientoArchivosBorrador>());
                servicios.AddSingleton(Substitute.For<IPostulacionRepository>());
                servicios.AddSingleton(Substitute.For<IPublicadorEventosPostulacion>());
                servicios.AddSingleton(Substitute.For<IConsultaCodigoExpedientePostulacion>());
                servicios.AddSingleton(Substitute.For<IPublicadorEventosComite>());
                servicios.AddSingleton(Substitute.For<IBorradorPostulacionRepository>());
                servicios.AddSingleton(Substitute.For<IProgramasClient>());
                servicios.AddSingleton(Substitute.For<IBecasActivasClient>());
                servicios.AddSingleton(Substitute.For<IConvocatoriaEvaluacionClient>());
                servicios.AddSingleton(Substitute.For<IUnitOfWork>());
                servicios.AddSingleton(TimeProvider.System);
            });
        });
        using var cliente = fabrica.CreateClient();

        var respuesta = await cliente.GetAsync("/swagger/v1/swagger.json");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);

        using var documento = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        var raiz = documento.RootElement;

        var ruta = raiz.GetProperty("paths")
            .GetProperty("/api/v1/postulantes/mio/socioeconomico");
        var operacionPut = ruta.GetProperty("put");
        var respuestas = operacionPut.GetProperty("responses");

        foreach (var codigo in new[] { "200", "400", "401", "404", "409", "422" })
        {
            respuestas.TryGetProperty(codigo, out _).Should().BeTrue();
        }

        var esquemaRespuesta = respuestas.GetProperty("200")
            .GetProperty("content")
            .GetProperty("application/json")
            .GetProperty("schema")
            .GetProperty("$ref")
            .GetString();
        esquemaRespuesta.Should().Contain("PostulanteDto");

        var esquemaSolicitud = operacionPut.GetProperty("requestBody")
            .GetProperty("content")
            .GetProperty("application/json")
            .GetProperty("schema")
            .GetProperty("$ref")
            .GetString();
        esquemaSolicitud.Should().Contain("ActualizarPerfilSocioeconomicoRequest");

        var esquemas = raiz.GetProperty("components").GetProperty("schemas");
        esquemas.TryGetProperty("ActualizarPerfilSocioeconomicoRequest", out _).Should().BeTrue();
        esquemas.TryGetProperty("DatosMiembroFamiliarRequest", out _).Should().BeTrue();
        esquemas.TryGetProperty("PostulanteDto", out _).Should().BeTrue();
    }

    [Fact]
    public async Task Debe_DocumentarEndpointsDeRubricasYSusEsquemas_Cuando_EntornoEsDevelopment()
    {
        using var fabrica = _fabricaBase.WithWebHostBuilder(constructor =>
        {
            constructor.UseEnvironment("Development");
            constructor.ConfigureTestServices(servicios =>
            {
                servicios.AddSingleton(Substitute.For<IUsuarioActual>());
                servicios.AddSingleton(Substitute.For<IPostulanteRepository>());
                servicios.AddSingleton(Substitute.For<IRubricaRepository>());
                servicios.AddSingleton(Substitute.For<IComiteEvaluadorRepository>());
                servicios.AddSingleton(Substitute.For<IAsignacionEvaluacionRepository>());
                servicios.AddSingleton(Substitute.For<IExcepcionEvaluadorUnicoRepository>());
                servicios.AddSingleton(Substitute.For<IEvaluacionRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaAsignacionParaEvaluacionRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaRubricaParaEvaluacionRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaEvaluacionesCoevaluadoresRepository>());
                servicios.AddSingleton(Substitute.For<IResultadoConsolidadoRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaDatosConsolidacionRepository>());
                servicios.AddSingleton(Substitute.For<IProveedorParametrosConsolidacion>());
                servicios.AddSingleton(Substitute.For<IRankingConvocatoriaRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaEstadoEvaluacionesConvocatoriaRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaJefaturaComiteRepository>());
                servicios.AddSingleton(Substitute.For<IVerificadorConflictoInteresDecisor>());
                servicios.AddSingleton(Substitute.For<IEntradaListaEsperaRepository>());
                servicios.AddSingleton(Substitute.For<IGestorConcurrenciaListaEspera>());
                servicios.AddSingleton(Substitute.For<IConflictoInteresRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaContextoConflictoInteresRepository>());
                servicios.AddSingleton(Substitute.For<IPublicadorAuditoria>());
                servicios.AddSingleton(Substitute.For<IRegistradorFalloAuditoria>());
                servicios.AddSingleton(Substitute.For<IDisponibilidadRankingClient>());
                servicios.AddSingleton(Substitute.For<IProveedorMontoEstimadoBeca>());
                servicios.AddSingleton(Substitute.For<IPeriodoAcademicoClient>());
                servicios.AddSingleton(Substitute.For<ICatalogoAcademicoClient>());
                servicios.AddSingleton(Substitute.For<IConvocatoriasClient>());
                servicios.AddSingleton(Substitute.For<IAlmacenamientoArchivosBorrador>());
                servicios.AddSingleton(Substitute.For<IPostulacionRepository>());
                servicios.AddSingleton(Substitute.For<IPublicadorEventosPostulacion>());
                servicios.AddSingleton(Substitute.For<IConsultaCodigoExpedientePostulacion>());
                servicios.AddSingleton(Substitute.For<IPublicadorEventosComite>());
                servicios.AddSingleton(Substitute.For<IBorradorPostulacionRepository>());
                servicios.AddSingleton(Substitute.For<IProgramasClient>());
                servicios.AddSingleton(Substitute.For<IBecasActivasClient>());
                servicios.AddSingleton(Substitute.For<IConvocatoriaEvaluacionClient>());
                servicios.AddSingleton(Substitute.For<IUnitOfWork>());
                servicios.AddSingleton(TimeProvider.System);
            });
        });
        using var cliente = fabrica.CreateClient();

        var respuesta = await cliente.GetAsync("/swagger/v1/swagger.json");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);

        using var documento = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        var raiz = documento.RootElement;
        var rutas = raiz.GetProperty("paths");

        VerificarRespuestas(rutas.GetProperty("/api/v1/rubricas").GetProperty("post"), "201", ["201", "400", "401", "403", "409"]);
        VerificarRespuestas(rutas.GetProperty("/api/v1/rubricas/{id}").GetProperty("get"), "200", ["200", "401", "403", "404"]);
        VerificarRespuestas(rutas.GetProperty("/api/v1/rubricas/{id}/criterios").GetProperty("post"), "201", ["201", "400", "401", "403", "404", "409"]);

        var rutaCriterio = rutas.GetProperty("/api/v1/rubricas/{id}/criterios/{criterioId}");
        VerificarRespuestas(rutaCriterio.GetProperty("put"), "200", ["200", "400", "401", "403", "404", "409"]);
        VerificarRespuestas(rutaCriterio.GetProperty("delete"), "200", ["200", "401", "403", "404", "409"]);

        VerificarRespuestas(rutas.GetProperty("/api/v1/rubricas/{id}/publicar").GetProperty("post"), "200", ["200", "401", "403", "404", "409", "422"]);
        VerificarRespuestas(rutas.GetProperty("/api/v1/rubricas/{rubricaOrigenId}/clonar").GetProperty("post"), "201", ["201", "400", "401", "403", "404", "409", "422"]);
        rutas.TryGetProperty("/api/v1/rubricas/{id}/bloquear", out _).Should().BeFalse();

        var esquemas = raiz.GetProperty("components").GetProperty("schemas");
        esquemas.TryGetProperty("CrearRubricaRequest", out _).Should().BeTrue();
        esquemas.TryGetProperty("ClonarRubricaRequest", out _).Should().BeTrue();
        esquemas.TryGetProperty("GuardarCriterioRequest", out _).Should().BeTrue();
        esquemas.TryGetProperty("RubricaDto", out var esquemaRubricaDto).Should().BeTrue();
        esquemas.TryGetProperty("CriterioEvaluacionDto", out _).Should().BeTrue();

        var propiedadesRubricaDto = esquemaRubricaDto.GetProperty("properties");
        propiedadesRubricaDto.TryGetProperty("motivoBloqueo", out _).Should().BeTrue();
        propiedadesRubricaDto.TryGetProperty("fechaBloqueo", out _).Should().BeTrue();
        propiedadesRubricaDto.TryGetProperty("soloLectura", out _).Should().BeTrue();
        propiedadesRubricaDto.TryGetProperty("rubricaOrigenClonadaId", out _).Should().BeTrue();
    }

    [Fact]
    public async Task Debe_DocumentarEndpointsDeComitesEvaluadoresYSusEsquemas_Cuando_EntornoEsDevelopment()
    {
        using var fabrica = _fabricaBase.WithWebHostBuilder(constructor =>
        {
            constructor.UseEnvironment("Development");
            constructor.ConfigureTestServices(servicios =>
            {
                servicios.AddSingleton(Substitute.For<IUsuarioActual>());
                servicios.AddSingleton(Substitute.For<IPostulanteRepository>());
                servicios.AddSingleton(Substitute.For<IRubricaRepository>());
                servicios.AddSingleton(Substitute.For<IComiteEvaluadorRepository>());
                servicios.AddSingleton(Substitute.For<IAsignacionEvaluacionRepository>());
                servicios.AddSingleton(Substitute.For<IExcepcionEvaluadorUnicoRepository>());
                servicios.AddSingleton(Substitute.For<IEvaluacionRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaAsignacionParaEvaluacionRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaRubricaParaEvaluacionRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaEvaluacionesCoevaluadoresRepository>());
                servicios.AddSingleton(Substitute.For<IResultadoConsolidadoRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaDatosConsolidacionRepository>());
                servicios.AddSingleton(Substitute.For<IProveedorParametrosConsolidacion>());
                servicios.AddSingleton(Substitute.For<IRankingConvocatoriaRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaEstadoEvaluacionesConvocatoriaRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaJefaturaComiteRepository>());
                servicios.AddSingleton(Substitute.For<IVerificadorConflictoInteresDecisor>());
                servicios.AddSingleton(Substitute.For<IEntradaListaEsperaRepository>());
                servicios.AddSingleton(Substitute.For<IGestorConcurrenciaListaEspera>());
                servicios.AddSingleton(Substitute.For<IConflictoInteresRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaContextoConflictoInteresRepository>());
                servicios.AddSingleton(Substitute.For<IPublicadorAuditoria>());
                servicios.AddSingleton(Substitute.For<IRegistradorFalloAuditoria>());
                servicios.AddSingleton(Substitute.For<IDisponibilidadRankingClient>());
                servicios.AddSingleton(Substitute.For<IProveedorMontoEstimadoBeca>());
                servicios.AddSingleton(Substitute.For<IPeriodoAcademicoClient>());
                servicios.AddSingleton(Substitute.For<ICatalogoAcademicoClient>());
                servicios.AddSingleton(Substitute.For<IConvocatoriasClient>());
                servicios.AddSingleton(Substitute.For<IAlmacenamientoArchivosBorrador>());
                servicios.AddSingleton(Substitute.For<IPostulacionRepository>());
                servicios.AddSingleton(Substitute.For<IPublicadorEventosPostulacion>());
                servicios.AddSingleton(Substitute.For<IConsultaCodigoExpedientePostulacion>());
                servicios.AddSingleton(Substitute.For<IPublicadorEventosComite>());
                servicios.AddSingleton(Substitute.For<IBorradorPostulacionRepository>());
                servicios.AddSingleton(Substitute.For<IProgramasClient>());
                servicios.AddSingleton(Substitute.For<IBecasActivasClient>());
                servicios.AddSingleton(Substitute.For<IConvocatoriaEvaluacionClient>());
                servicios.AddSingleton(Substitute.For<IUnitOfWork>());
                servicios.AddSingleton(TimeProvider.System);
            });
        });
        using var cliente = fabrica.CreateClient();

        var respuesta = await cliente.GetAsync("/swagger/v1/swagger.json");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);

        using var documento = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        var raiz = documento.RootElement;
        var rutas = raiz.GetProperty("paths");

        VerificarRespuestasConEsquema(
            rutas.GetProperty("/api/v1/comites-evaluadores").GetProperty("post"),
            "201",
            ["201", "400", "401", "403", "409", "422"],
            "ComiteEvaluadorDto");
        VerificarRespuestasConEsquema(
            rutas.GetProperty("/api/v1/comites-evaluadores/{id}").GetProperty("get"),
            "200",
            ["200", "401", "403", "404"],
            "ComiteEvaluadorDto");
        VerificarRespuestasConEsquema(
            rutas.GetProperty("/api/v1/comites-evaluadores/programas/{programaBecaId}/convocatorias/{convocatoriaId}").GetProperty("get"),
            "200",
            ["200", "401", "403", "404"],
            "ComiteEvaluadorDto");
        VerificarRespuestasConEsquema(
            rutas.GetProperty("/api/v1/comites-evaluadores/{id}/miembros").GetProperty("post"),
            "201",
            ["201", "400", "401", "403", "404", "409"],
            "ComiteEvaluadorDto");
        VerificarRespuestasConEsquema(
            rutas.GetProperty("/api/v1/comites-evaluadores/{id}/miembros/{miembroId}").GetProperty("delete"),
            "200",
            ["200", "401", "403", "404", "422"],
            "ComiteEvaluadorDto");

        var esquemas = raiz.GetProperty("components").GetProperty("schemas");
        esquemas.TryGetProperty("CrearComiteEvaluadorRequest", out _).Should().BeTrue();
        esquemas.TryGetProperty("AgregarMiembroComiteRequest", out _).Should().BeTrue();
        esquemas.TryGetProperty("ComiteEvaluadorDto", out _).Should().BeTrue();
        esquemas.TryGetProperty("MiembroComiteDto", out _).Should().BeTrue();
    }

    [Fact]
    public async Task Debe_DocumentarEndpointsDeAsignacionesEvaluacionYSusEsquemas_Cuando_EntornoEsDevelopment()
    {
        using var fabrica = _fabricaBase.WithWebHostBuilder(constructor =>
        {
            constructor.UseEnvironment("Development");
            constructor.ConfigureTestServices(servicios =>
            {
                servicios.AddSingleton(Substitute.For<IUsuarioActual>());
                servicios.AddSingleton(Substitute.For<IPostulanteRepository>());
                servicios.AddSingleton(Substitute.For<IRubricaRepository>());
                servicios.AddSingleton(Substitute.For<IComiteEvaluadorRepository>());
                servicios.AddSingleton(Substitute.For<IAsignacionEvaluacionRepository>());
                servicios.AddSingleton(Substitute.For<IExcepcionEvaluadorUnicoRepository>());
                servicios.AddSingleton(Substitute.For<IEvaluacionRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaAsignacionParaEvaluacionRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaRubricaParaEvaluacionRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaEvaluacionesCoevaluadoresRepository>());
                servicios.AddSingleton(Substitute.For<IResultadoConsolidadoRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaDatosConsolidacionRepository>());
                servicios.AddSingleton(Substitute.For<IProveedorParametrosConsolidacion>());
                servicios.AddSingleton(Substitute.For<IRankingConvocatoriaRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaEstadoEvaluacionesConvocatoriaRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaJefaturaComiteRepository>());
                servicios.AddSingleton(Substitute.For<IVerificadorConflictoInteresDecisor>());
                servicios.AddSingleton(Substitute.For<IEntradaListaEsperaRepository>());
                servicios.AddSingleton(Substitute.For<IGestorConcurrenciaListaEspera>());
                servicios.AddSingleton(Substitute.For<IConflictoInteresRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaContextoConflictoInteresRepository>());
                servicios.AddSingleton(Substitute.For<IPublicadorAuditoria>());
                servicios.AddSingleton(Substitute.For<IRegistradorFalloAuditoria>());
                servicios.AddSingleton(Substitute.For<IDisponibilidadRankingClient>());
                servicios.AddSingleton(Substitute.For<IProveedorMontoEstimadoBeca>());
                servicios.AddSingleton(Substitute.For<IPeriodoAcademicoClient>());
                servicios.AddSingleton(Substitute.For<ICatalogoAcademicoClient>());
                servicios.AddSingleton(Substitute.For<IConvocatoriasClient>());
                servicios.AddSingleton(Substitute.For<IAlmacenamientoArchivosBorrador>());
                servicios.AddSingleton(Substitute.For<IPostulacionRepository>());
                servicios.AddSingleton(Substitute.For<IPublicadorEventosPostulacion>());
                servicios.AddSingleton(Substitute.For<IConsultaCodigoExpedientePostulacion>());
                servicios.AddSingleton(Substitute.For<IPublicadorEventosComite>());
                servicios.AddSingleton(Substitute.For<IBorradorPostulacionRepository>());
                servicios.AddSingleton(Substitute.For<IProgramasClient>());
                servicios.AddSingleton(Substitute.For<IBecasActivasClient>());
                servicios.AddSingleton(Substitute.For<IConvocatoriaEvaluacionClient>());
                servicios.AddSingleton(Substitute.For<IUnitOfWork>());
                servicios.AddSingleton(TimeProvider.System);
            });
        });
        using var cliente = fabrica.CreateClient();

        var respuesta = await cliente.GetAsync("/swagger/v1/swagger.json");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);

        using var documento = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        var raiz = documento.RootElement;
        var rutas = raiz.GetProperty("paths");

        VerificarRespuestasConEsquema(
            rutas.GetProperty("/api/v1/asignaciones-evaluacion").GetProperty("post"),
            "201",
            ["201", "400", "401", "403", "404", "409", "422"],
            "AsignacionesPostulacionDto");
        VerificarRespuestasConEsquema(
            rutas.GetProperty("/api/v1/asignaciones-evaluacion/postulaciones/{postulacionId}").GetProperty("get"),
            "200",
            ["200", "401", "403"],
            "AsignacionesPostulacionDto");

        var respuestasCarga = rutas
            .GetProperty("/api/v1/asignaciones-evaluacion/comites/{comiteId}/carga")
            .GetProperty("get")
            .GetProperty("responses");
        foreach (var codigo in new[] { "200", "401", "403", "404" })
        {
            respuestasCarga.TryGetProperty(codigo, out _).Should().BeTrue();
        }

        VerificarRespuestasConEsquema(
            rutas.GetProperty("/api/v1/asignaciones-evaluacion/mis-asignaciones").GetProperty("get"),
            "200",
            ["200", "400", "401", "403"],
            "MiAsignacionDto");

        var rutaExcepcion = rutas.GetProperty(
            "/api/v1/asignaciones-evaluacion/postulaciones/{postulacionId}/excepcion-evaluador-unico");
        VerificarRespuestasConEsquema(
            rutaExcepcion.GetProperty("post"),
            "201",
            ["201", "400", "401", "403", "409", "422"],
            "ExcepcionEvaluadorUnicoDto");
        VerificarRespuestasConEsquema(
            rutaExcepcion.GetProperty("get"),
            "200",
            ["200", "401", "403", "404"],
            "ExcepcionEvaluadorUnicoDto");

        var esquemas = raiz.GetProperty("components").GetProperty("schemas");
        esquemas.TryGetProperty("AsignarEvaluadoresPostulacionRequest", out _).Should().BeTrue();
        esquemas.TryGetProperty("AutorizarExcepcionEvaluadorUnicoRequest", out _).Should().BeTrue();
        esquemas.TryGetProperty("AsignacionesPostulacionDto", out _).Should().BeTrue();
        esquemas.TryGetProperty("AsignacionEvaluacionDto", out _).Should().BeTrue();
        esquemas.TryGetProperty("CargaEvaluadorDto", out _).Should().BeTrue();
        esquemas.TryGetProperty("MiAsignacionDto", out _).Should().BeTrue();
        esquemas.TryGetProperty("ExcepcionEvaluadorUnicoDto", out _).Should().BeTrue();
    }

    [Fact]
    public async Task Debe_DocumentarEndpointsDeEvaluacionesYSusEsquemas_Cuando_EntornoEsDevelopment()
    {
        using var fabrica = _fabricaBase.WithWebHostBuilder(constructor =>
        {
            constructor.UseEnvironment("Development");
            constructor.ConfigureTestServices(servicios =>
            {
                servicios.AddSingleton(Substitute.For<IUsuarioActual>());
                servicios.AddSingleton(Substitute.For<IPostulanteRepository>());
                servicios.AddSingleton(Substitute.For<IRubricaRepository>());
                servicios.AddSingleton(Substitute.For<IComiteEvaluadorRepository>());
                servicios.AddSingleton(Substitute.For<IAsignacionEvaluacionRepository>());
                servicios.AddSingleton(Substitute.For<IExcepcionEvaluadorUnicoRepository>());
                servicios.AddSingleton(Substitute.For<IEvaluacionRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaAsignacionParaEvaluacionRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaRubricaParaEvaluacionRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaEvaluacionesCoevaluadoresRepository>());
                servicios.AddSingleton(Substitute.For<IResultadoConsolidadoRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaDatosConsolidacionRepository>());
                servicios.AddSingleton(Substitute.For<IProveedorParametrosConsolidacion>());
                servicios.AddSingleton(Substitute.For<IRankingConvocatoriaRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaEstadoEvaluacionesConvocatoriaRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaJefaturaComiteRepository>());
                servicios.AddSingleton(Substitute.For<IVerificadorConflictoInteresDecisor>());
                servicios.AddSingleton(Substitute.For<IEntradaListaEsperaRepository>());
                servicios.AddSingleton(Substitute.For<IGestorConcurrenciaListaEspera>());
                servicios.AddSingleton(Substitute.For<IConflictoInteresRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaContextoConflictoInteresRepository>());
                servicios.AddSingleton(Substitute.For<IPublicadorAuditoria>());
                servicios.AddSingleton(Substitute.For<IRegistradorFalloAuditoria>());
                servicios.AddSingleton(Substitute.For<IDisponibilidadRankingClient>());
                servicios.AddSingleton(Substitute.For<IProveedorMontoEstimadoBeca>());
                servicios.AddSingleton(Substitute.For<IPeriodoAcademicoClient>());
                servicios.AddSingleton(Substitute.For<ICatalogoAcademicoClient>());
                servicios.AddSingleton(Substitute.For<IConvocatoriasClient>());
                servicios.AddSingleton(Substitute.For<IAlmacenamientoArchivosBorrador>());
                servicios.AddSingleton(Substitute.For<IPostulacionRepository>());
                servicios.AddSingleton(Substitute.For<IPublicadorEventosPostulacion>());
                servicios.AddSingleton(Substitute.For<IConsultaCodigoExpedientePostulacion>());
                servicios.AddSingleton(Substitute.For<IPublicadorEventosComite>());
                servicios.AddSingleton(Substitute.For<IBorradorPostulacionRepository>());
                servicios.AddSingleton(Substitute.For<IProgramasClient>());
                servicios.AddSingleton(Substitute.For<IBecasActivasClient>());
                servicios.AddSingleton(Substitute.For<IConvocatoriaEvaluacionClient>());
                servicios.AddSingleton(Substitute.For<IUnitOfWork>());
                servicios.AddSingleton(TimeProvider.System);
            });
        });
        using var cliente = fabrica.CreateClient();

        var respuesta = await cliente.GetAsync("/swagger/v1/swagger.json");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);

        using var documento = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        var raiz = documento.RootElement;
        var rutas = raiz.GetProperty("paths");

        VerificarRespuestasConEsquema(
            rutas.GetProperty("/api/v1/evaluaciones/asignaciones/{asignacionEvaluacionId}/borrador").GetProperty("put"),
            "200",
            ["200", "201", "400", "401", "403", "404", "409", "422", "503"],
            "EvaluacionDto");
        VerificarRespuestasConEsquema(
            rutas.GetProperty("/api/v1/evaluaciones/asignaciones/{asignacionEvaluacionId}/enviar").GetProperty("post"),
            "200",
            ["200", "400", "401", "403", "404", "409", "422", "503"],
            "EvaluacionDto");
        VerificarRespuestasConEsquema(
            rutas.GetProperty("/api/v1/evaluaciones/asignaciones/{asignacionEvaluacionId}").GetProperty("get"),
            "200",
            ["200", "400", "401", "403", "404"],
            "EvaluacionDto");
        VerificarRespuestasConEsquema(
            rutas.GetProperty("/api/v1/evaluaciones/mis-evaluaciones").GetProperty("get"),
            "200",
            ["200", "400", "401", "403"],
            "ResumenMiEvaluacionDto");
        VerificarRespuestasConEsquema(
            rutas.GetProperty("/api/v1/evaluaciones/postulaciones/{postulacionId}").GetProperty("get"),
            "200",
            ["200", "400", "401", "403"],
            "EvaluacionesPostulacionDto");
        VerificarRespuestasConEsquema(
            rutas.GetProperty("/api/v1/evaluaciones/postulaciones/{postulacionId}/coevaluadores").GetProperty("get"),
            "200",
            ["200", "400", "401", "403", "404", "409", "503"],
            "EvaluacionesCoevaluadoresPostulacionDto");

        var esquemas = raiz.GetProperty("components").GetProperty("schemas");
        esquemas.TryGetProperty("GuardarBorradorEvaluacionRequest", out _).Should().BeTrue();
        esquemas.TryGetProperty("CalificacionCriterioRequest", out _).Should().BeTrue();
        esquemas.TryGetProperty("EvaluacionDto", out _).Should().BeTrue();
        esquemas.TryGetProperty("CalificacionCriterioDto", out _).Should().BeTrue();
        esquemas.TryGetProperty("ResumenMiEvaluacionDto", out _).Should().BeTrue();
        esquemas.TryGetProperty("EvaluacionSupervisionDto", out _).Should().BeTrue();
        esquemas.TryGetProperty("EvaluacionesPostulacionDto", out _).Should().BeTrue();
        esquemas.TryGetProperty("EvaluacionCoevaluadorDto", out _).Should().BeTrue();
        esquemas.TryGetProperty("EvaluacionesCoevaluadoresPostulacionDto", out _).Should().BeTrue();
    }

    [Fact]
    public async Task Debe_DocumentarEndpointsDeResultadosConsolidadosYSusEsquemas_Cuando_EntornoEsDevelopment()
    {
        using var fabrica = _fabricaBase.WithWebHostBuilder(constructor =>
        {
            constructor.UseEnvironment("Development");
            constructor.ConfigureTestServices(servicios =>
            {
                servicios.AddSingleton(Substitute.For<IUsuarioActual>());
                servicios.AddSingleton(Substitute.For<IPostulanteRepository>());
                servicios.AddSingleton(Substitute.For<IRubricaRepository>());
                servicios.AddSingleton(Substitute.For<IComiteEvaluadorRepository>());
                servicios.AddSingleton(Substitute.For<IAsignacionEvaluacionRepository>());
                servicios.AddSingleton(Substitute.For<IExcepcionEvaluadorUnicoRepository>());
                servicios.AddSingleton(Substitute.For<IEvaluacionRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaAsignacionParaEvaluacionRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaRubricaParaEvaluacionRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaEvaluacionesCoevaluadoresRepository>());
                servicios.AddSingleton(Substitute.For<IResultadoConsolidadoRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaDatosConsolidacionRepository>());
                servicios.AddSingleton(Substitute.For<IProveedorParametrosConsolidacion>());
                servicios.AddSingleton(Substitute.For<IRankingConvocatoriaRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaEstadoEvaluacionesConvocatoriaRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaJefaturaComiteRepository>());
                servicios.AddSingleton(Substitute.For<IVerificadorConflictoInteresDecisor>());
                servicios.AddSingleton(Substitute.For<IEntradaListaEsperaRepository>());
                servicios.AddSingleton(Substitute.For<IGestorConcurrenciaListaEspera>());
                servicios.AddSingleton(Substitute.For<IConflictoInteresRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaContextoConflictoInteresRepository>());
                servicios.AddSingleton(Substitute.For<IPublicadorAuditoria>());
                servicios.AddSingleton(Substitute.For<IRegistradorFalloAuditoria>());
                servicios.AddSingleton(Substitute.For<IDisponibilidadRankingClient>());
                servicios.AddSingleton(Substitute.For<IProveedorMontoEstimadoBeca>());
                servicios.AddSingleton(Substitute.For<IPeriodoAcademicoClient>());
                servicios.AddSingleton(Substitute.For<ICatalogoAcademicoClient>());
                servicios.AddSingleton(Substitute.For<IConvocatoriasClient>());
                servicios.AddSingleton(Substitute.For<IAlmacenamientoArchivosBorrador>());
                servicios.AddSingleton(Substitute.For<IPostulacionRepository>());
                servicios.AddSingleton(Substitute.For<IPublicadorEventosPostulacion>());
                servicios.AddSingleton(Substitute.For<IConsultaCodigoExpedientePostulacion>());
                servicios.AddSingleton(Substitute.For<IPublicadorEventosComite>());
                servicios.AddSingleton(Substitute.For<IBorradorPostulacionRepository>());
                servicios.AddSingleton(Substitute.For<IProgramasClient>());
                servicios.AddSingleton(Substitute.For<IBecasActivasClient>());
                servicios.AddSingleton(Substitute.For<IConvocatoriaEvaluacionClient>());
                servicios.AddSingleton(Substitute.For<IUnitOfWork>());
                servicios.AddSingleton(TimeProvider.System);
            });
        });
        using var cliente = fabrica.CreateClient();

        var respuesta = await cliente.GetAsync("/swagger/v1/swagger.json");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);

        using var documento = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        var raiz = documento.RootElement;
        var rutas = raiz.GetProperty("paths");

        var rutaPostulacion = rutas.GetProperty("/api/v1/resultados-consolidados/postulaciones/{postulacionId}");
        VerificarRespuestasConEsquema(
            rutaPostulacion.GetProperty("post"),
            "200",
            ["200", "201", "400", "401", "403", "409", "422"],
            "ResultadoConsolidadoDto");
        VerificarRespuestasConEsquema(
            rutaPostulacion.GetProperty("get"),
            "200",
            ["200", "400", "401", "403", "404"],
            "DetalleResultadoConsolidadoDto");

        VerificarRespuestasConEsquema(
            rutas.GetProperty("/api/v1/resultados-consolidados/postulaciones/{postulacionId}/discrepancia/revisar").GetProperty("post"),
            "200",
            ["200", "400", "401", "403", "404", "409", "422"],
            "ResultadoConsolidadoDto");

        VerificarRespuestasConEsquema(
            rutas.GetProperty("/api/v1/resultados-consolidados/convocatorias/{convocatoriaId}").GetProperty("get"),
            "200",
            ["200", "400", "401", "403"],
            "ResultadoConsolidadoDto");

        var esquemas = raiz.GetProperty("components").GetProperty("schemas");
        esquemas.TryGetProperty("RevisarDiscrepanciaConsolidacionRequest", out _).Should().BeTrue();
        esquemas.TryGetProperty("ResultadoConsolidadoDto", out _).Should().BeTrue();
        esquemas.TryGetProperty("DetalleResultadoConsolidadoDto", out _).Should().BeTrue();
        esquemas.TryGetProperty("NotaEvaluacionIndividualDto", out _).Should().BeTrue();
    }

    [Fact]
    public async Task Debe_DocumentarEndpointsDeRankingsYAdjudicabilidadInternaYSusEsquemas_Cuando_EntornoEsDevelopment()
    {
        using var fabrica = _fabricaBase.WithWebHostBuilder(constructor =>
        {
            constructor.UseEnvironment("Development");
            constructor.ConfigureTestServices(servicios =>
            {
                servicios.AddSingleton(Substitute.For<IUsuarioActual>());
                servicios.AddSingleton(Substitute.For<IPostulanteRepository>());
                servicios.AddSingleton(Substitute.For<IRubricaRepository>());
                servicios.AddSingleton(Substitute.For<IComiteEvaluadorRepository>());
                servicios.AddSingleton(Substitute.For<IAsignacionEvaluacionRepository>());
                servicios.AddSingleton(Substitute.For<IExcepcionEvaluadorUnicoRepository>());
                servicios.AddSingleton(Substitute.For<IEvaluacionRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaAsignacionParaEvaluacionRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaRubricaParaEvaluacionRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaEvaluacionesCoevaluadoresRepository>());
                servicios.AddSingleton(Substitute.For<IResultadoConsolidadoRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaDatosConsolidacionRepository>());
                servicios.AddSingleton(Substitute.For<IProveedorParametrosConsolidacion>());
                servicios.AddSingleton(Substitute.For<IRankingConvocatoriaRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaEstadoEvaluacionesConvocatoriaRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaJefaturaComiteRepository>());
                servicios.AddSingleton(Substitute.For<IVerificadorConflictoInteresDecisor>());
                servicios.AddSingleton(Substitute.For<IEntradaListaEsperaRepository>());
                servicios.AddSingleton(Substitute.For<IGestorConcurrenciaListaEspera>());
                servicios.AddSingleton(Substitute.For<IConflictoInteresRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaContextoConflictoInteresRepository>());
                servicios.AddSingleton(Substitute.For<IPublicadorAuditoria>());
                servicios.AddSingleton(Substitute.For<IRegistradorFalloAuditoria>());
                servicios.AddSingleton(Substitute.For<IDisponibilidadRankingClient>());
                servicios.AddSingleton(Substitute.For<IProveedorMontoEstimadoBeca>());
                servicios.AddSingleton(Substitute.For<IPeriodoAcademicoClient>());
                servicios.AddSingleton(Substitute.For<ICatalogoAcademicoClient>());
                servicios.AddSingleton(Substitute.For<IConvocatoriasClient>());
                servicios.AddSingleton(Substitute.For<IAlmacenamientoArchivosBorrador>());
                servicios.AddSingleton(Substitute.For<IPostulacionRepository>());
                servicios.AddSingleton(Substitute.For<IPublicadorEventosPostulacion>());
                servicios.AddSingleton(Substitute.For<IConsultaCodigoExpedientePostulacion>());
                servicios.AddSingleton(Substitute.For<IPublicadorEventosComite>());
                servicios.AddSingleton(Substitute.For<IBorradorPostulacionRepository>());
                servicios.AddSingleton(Substitute.For<IProgramasClient>());
                servicios.AddSingleton(Substitute.For<IBecasActivasClient>());
                servicios.AddSingleton(Substitute.For<IConvocatoriaEvaluacionClient>());
                servicios.AddSingleton(Substitute.For<IUnitOfWork>());
                servicios.AddSingleton(TimeProvider.System);
            });
        });
        using var cliente = fabrica.CreateClient();

        var respuesta = await cliente.GetAsync("/swagger/v1/swagger.json");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);

        using var documento = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        var raiz = documento.RootElement;
        var rutas = raiz.GetProperty("paths");

        VerificarRespuestasConEsquema(
            rutas.GetProperty("/api/v1/rankings/convocatorias/{convocatoriaId}").GetProperty("get"),
            "200",
            ["200", "400", "401", "403", "404", "503"],
            "RankingConvocatoriaDto");

        VerificarRespuestasConEsquema(
            rutas.GetProperty("/api/v1/rankings/convocatorias/{convocatoriaId}/confirmar").GetProperty("post"),
            "200",
            ["200", "400", "401", "403", "404", "409", "422", "503"],
            "RankingConvocatoriaDto");

        VerificarRespuestasConEsquema(
            rutas.GetProperty("/api/v1/rankings/convocatorias/{convocatoriaId}/casos-limite/resolver").GetProperty("post"),
            "200",
            ["200", "400", "401", "403", "404", "409", "422", "503"],
            "RankingConvocatoriaDto");

        VerificarRespuestasConEsquema(
            rutas.GetProperty("/internal/v1/postulaciones/{postulacionId}/adjudicable").GetProperty("get"),
            "200",
            ["200", "400", "401", "403", "404"],
            "AdjudicabilidadPostulacionDto");

        var respuestasOtorgarInterno = rutas
            .GetProperty("/internal/v1/postulaciones/{postulacionId}/otorgar")
            .GetProperty("post")
            .GetProperty("responses");
        foreach (var codigo in new[] { "204", "400", "401", "403", "404", "409", "422" })
        {
            respuestasOtorgarInterno.TryGetProperty(codigo, out _).Should().BeTrue();
        }

        var esquemas = raiz.GetProperty("components").GetProperty("schemas");
        esquemas.TryGetProperty("ConfirmarRankingConvocatoriaRequest", out _).Should().BeTrue();
        esquemas.TryGetProperty("ResolverCasoLimiteRankingRequest", out _).Should().BeTrue();
        esquemas.TryGetProperty("RankingConvocatoriaDto", out _).Should().BeTrue();
        esquemas.TryGetProperty("ElementoRankingDto", out _).Should().BeTrue();
        esquemas.TryGetProperty("DisponibilidadRankingDto", out _).Should().BeTrue();
        esquemas.TryGetProperty("AdjudicabilidadPostulacionDto", out _).Should().BeTrue();
    }

    [Fact]
    public async Task Debe_DocumentarEndpointsDeListaEsperaPublicosEInternosYSusEsquemas_Cuando_EntornoEsDevelopment()
    {
        using var fabrica = _fabricaBase.WithWebHostBuilder(constructor =>
        {
            constructor.UseEnvironment("Development");
            constructor.ConfigureTestServices(servicios =>
            {
                servicios.AddSingleton(Substitute.For<IUsuarioActual>());
                servicios.AddSingleton(Substitute.For<IPostulanteRepository>());
                servicios.AddSingleton(Substitute.For<IRubricaRepository>());
                servicios.AddSingleton(Substitute.For<IComiteEvaluadorRepository>());
                servicios.AddSingleton(Substitute.For<IAsignacionEvaluacionRepository>());
                servicios.AddSingleton(Substitute.For<IExcepcionEvaluadorUnicoRepository>());
                servicios.AddSingleton(Substitute.For<IEvaluacionRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaAsignacionParaEvaluacionRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaRubricaParaEvaluacionRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaEvaluacionesCoevaluadoresRepository>());
                servicios.AddSingleton(Substitute.For<IResultadoConsolidadoRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaDatosConsolidacionRepository>());
                servicios.AddSingleton(Substitute.For<IProveedorParametrosConsolidacion>());
                servicios.AddSingleton(Substitute.For<IRankingConvocatoriaRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaEstadoEvaluacionesConvocatoriaRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaJefaturaComiteRepository>());
                servicios.AddSingleton(Substitute.For<IVerificadorConflictoInteresDecisor>());
                servicios.AddSingleton(Substitute.For<IEntradaListaEsperaRepository>());
                servicios.AddSingleton(Substitute.For<IGestorConcurrenciaListaEspera>());
                servicios.AddSingleton(Substitute.For<IConflictoInteresRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaContextoConflictoInteresRepository>());
                servicios.AddSingleton(Substitute.For<IPublicadorAuditoria>());
                servicios.AddSingleton(Substitute.For<IRegistradorFalloAuditoria>());
                servicios.AddSingleton(Substitute.For<IDisponibilidadRankingClient>());
                servicios.AddSingleton(Substitute.For<IProveedorMontoEstimadoBeca>());
                servicios.AddSingleton(Substitute.For<IPeriodoAcademicoClient>());
                servicios.AddSingleton(Substitute.For<ICatalogoAcademicoClient>());
                servicios.AddSingleton(Substitute.For<IConvocatoriasClient>());
                servicios.AddSingleton(Substitute.For<IAlmacenamientoArchivosBorrador>());
                servicios.AddSingleton(Substitute.For<IPostulacionRepository>());
                servicios.AddSingleton(Substitute.For<IPublicadorEventosPostulacion>());
                servicios.AddSingleton(Substitute.For<IConsultaCodigoExpedientePostulacion>());
                servicios.AddSingleton(Substitute.For<IPublicadorEventosComite>());
                servicios.AddSingleton(Substitute.For<IBorradorPostulacionRepository>());
                servicios.AddSingleton(Substitute.For<IProgramasClient>());
                servicios.AddSingleton(Substitute.For<IBecasActivasClient>());
                servicios.AddSingleton(Substitute.For<IConvocatoriaEvaluacionClient>());
                servicios.AddSingleton(Substitute.For<IUnitOfWork>());
                servicios.AddSingleton(TimeProvider.System);
            });
        });
        using var cliente = fabrica.CreateClient();

        var respuesta = await cliente.GetAsync("/swagger/v1/swagger.json");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);

        using var documento = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        var raiz = documento.RootElement;
        var rutas = raiz.GetProperty("paths");

        VerificarRespuestasConEsquema(
            rutas.GetProperty("/api/v1/lista-espera/convocatorias/{convocatoriaId}").GetProperty("get"),
            "200",
            ["200", "400", "401", "403"],
            "ListaEsperaConvocatoriaDto");

        VerificarRespuestasConEsquema(
            rutas.GetProperty("/api/v1/lista-espera/convocatorias/{convocatoriaId}/siguiente").GetProperty("get"),
            "200",
            ["200", "400", "401", "403", "404"],
            "EntradaListaEsperaDto");

        VerificarRespuestasConEsquema(
            rutas.GetProperty("/api/v1/lista-espera/convocatorias/{convocatoriaId}/vacantes-liberadas").GetProperty("post"),
            "200",
            ["200", "400", "401", "403", "404", "409"],
            "EntradaListaEsperaDto");

        VerificarRespuestasConEsquema(
            rutas.GetProperty("/api/v1/lista-espera/convocatorias/{convocatoriaId}/entradas/{entradaListaEsperaId}/promover").GetProperty("post"),
            "200",
            ["200", "400", "401", "403", "404", "409", "422", "503"],
            "PromocionListaEsperaDto");

        VerificarRespuestasConEsquema(
            rutas.GetProperty("/api/v1/lista-espera/convocatorias/{convocatoriaId}/promover-siguiente").GetProperty("post"),
            "200",
            ["200", "400", "401", "403", "404", "409", "422", "503"],
            "PromocionListaEsperaDto");

        VerificarRespuestasConEsquema(
            rutas.GetProperty("/internal/v1/lista-espera/convocatorias/{convocatoriaId}/vacantes-liberadas").GetProperty("post"),
            "200",
            ["200", "400", "401", "403", "404", "409"],
            "EntradaListaEsperaDto");

        var esquemas = raiz.GetProperty("components").GetProperty("schemas");
        esquemas.TryGetProperty("RegistrarVacanteLiberadaRequest", out _).Should().BeTrue();
        esquemas.TryGetProperty("PromoverCandidatoListaEsperaRequest", out _).Should().BeTrue();
        esquemas.TryGetProperty("ListaEsperaConvocatoriaDto", out _).Should().BeTrue();
        esquemas.TryGetProperty("EntradaListaEsperaDto", out _).Should().BeTrue();
        esquemas.TryGetProperty("PromocionListaEsperaDto", out _).Should().BeTrue();
    }

    [Fact]
    public async Task Debe_DocumentarEndpointsDeConflictosInteresYSusEsquemasSinIpOrigen_Cuando_EntornoEsDevelopment()
    {
        using var fabrica = _fabricaBase.WithWebHostBuilder(constructor =>
        {
            constructor.UseEnvironment("Development");
            constructor.ConfigureTestServices(servicios =>
            {
                servicios.AddSingleton(Substitute.For<IUsuarioActual>());
                servicios.AddSingleton(Substitute.For<IPostulanteRepository>());
                servicios.AddSingleton(Substitute.For<IRubricaRepository>());
                servicios.AddSingleton(Substitute.For<IComiteEvaluadorRepository>());
                servicios.AddSingleton(Substitute.For<IAsignacionEvaluacionRepository>());
                servicios.AddSingleton(Substitute.For<IExcepcionEvaluadorUnicoRepository>());
                servicios.AddSingleton(Substitute.For<IEvaluacionRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaAsignacionParaEvaluacionRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaRubricaParaEvaluacionRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaEvaluacionesCoevaluadoresRepository>());
                servicios.AddSingleton(Substitute.For<IResultadoConsolidadoRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaDatosConsolidacionRepository>());
                servicios.AddSingleton(Substitute.For<IProveedorParametrosConsolidacion>());
                servicios.AddSingleton(Substitute.For<IRankingConvocatoriaRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaEstadoEvaluacionesConvocatoriaRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaJefaturaComiteRepository>());
                servicios.AddSingleton(Substitute.For<IVerificadorConflictoInteresDecisor>());
                servicios.AddSingleton(Substitute.For<IEntradaListaEsperaRepository>());
                servicios.AddSingleton(Substitute.For<IGestorConcurrenciaListaEspera>());
                servicios.AddSingleton(Substitute.For<IConflictoInteresRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaContextoConflictoInteresRepository>());
                servicios.AddSingleton(Substitute.For<IPublicadorAuditoria>());
                servicios.AddSingleton(Substitute.For<IRegistradorFalloAuditoria>());
                servicios.AddSingleton(Substitute.For<IDisponibilidadRankingClient>());
                servicios.AddSingleton(Substitute.For<IProveedorMontoEstimadoBeca>());
                servicios.AddSingleton(Substitute.For<IPeriodoAcademicoClient>());
                servicios.AddSingleton(Substitute.For<ICatalogoAcademicoClient>());
                servicios.AddSingleton(Substitute.For<IConvocatoriasClient>());
                servicios.AddSingleton(Substitute.For<IAlmacenamientoArchivosBorrador>());
                servicios.AddSingleton(Substitute.For<IPostulacionRepository>());
                servicios.AddSingleton(Substitute.For<IPublicadorEventosPostulacion>());
                servicios.AddSingleton(Substitute.For<IConsultaCodigoExpedientePostulacion>());
                servicios.AddSingleton(Substitute.For<IPublicadorEventosComite>());
                servicios.AddSingleton(Substitute.For<IBorradorPostulacionRepository>());
                servicios.AddSingleton(Substitute.For<IProgramasClient>());
                servicios.AddSingleton(Substitute.For<IBecasActivasClient>());
                servicios.AddSingleton(Substitute.For<IConvocatoriaEvaluacionClient>());
                servicios.AddSingleton(Substitute.For<IUnitOfWork>());
                servicios.AddSingleton(TimeProvider.System);
            });
        });
        using var cliente = fabrica.CreateClient();

        var respuesta = await cliente.GetAsync("/swagger/v1/swagger.json");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);

        using var documento = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        var raiz = documento.RootElement;
        var rutas = raiz.GetProperty("paths");

        var rutaPostulacion = rutas.GetProperty("/api/v1/postulaciones/{postulacionId}/conflictos-interes");
        VerificarRespuestasConEsquema(
            rutaPostulacion.GetProperty("post"),
            "201",
            ["201", "400", "401", "403", "404", "409", "422"],
            "ConflictoInteresDto");

        var respuestasPorPostulacion = rutaPostulacion.GetProperty("get").GetProperty("responses");
        foreach (var codigo in new[] { "200", "401", "403" })
        {
            respuestasPorPostulacion.TryGetProperty(codigo, out _).Should().BeTrue();
        }

        VerificarRespuestasConEsquema(
            rutas.GetProperty("/api/v1/conflictos-interes").GetProperty("get"),
            "200",
            ["200", "400", "401", "403"],
            "ConflictoInteresDto");

        VerificarRespuestasConEsquema(
            rutas.GetProperty("/api/v1/postulaciones/{postulacionId}/conflictos-interes/{conflictoId}/delegacion").GetProperty("post"),
            "200",
            ["200", "400", "401", "403", "404", "409", "422"],
            "ConflictoInteresDto");

        var esquemas = raiz.GetProperty("components").GetProperty("schemas");
        esquemas.TryGetProperty("RegistrarConflictoInteresRequest", out var esquemaRegistro).Should().BeTrue();
        esquemas.TryGetProperty("AsignarDelegadoConflictoInteresRequest", out _).Should().BeTrue();
        esquemas.TryGetProperty("ConflictoInteresDto", out var esquemaDto).Should().BeTrue();

        esquemaRegistro.GetProperty("properties").TryGetProperty("ipOrigen", out _).Should().BeFalse();
        esquemaDto.GetProperty("properties").TryGetProperty("ipOrigen", out _).Should().BeFalse();
    }

    [Fact]
    public async Task Debe_DocumentarEndpointsDeConvocatorias_Cuando_EntornoEsDevelopment()
    {
        using var fabrica = _fabricaBase.WithWebHostBuilder(constructor =>
        {
            constructor.UseEnvironment("Development");
            constructor.ConfigureTestServices(servicios =>
            {
                servicios.AddSingleton(Substitute.For<IUsuarioActual>());
                servicios.AddSingleton(Substitute.For<IPermisosUsuarioActual>());
                servicios.AddSingleton(Substitute.For<IPostulanteRepository>());
                servicios.AddSingleton(Substitute.For<IRubricaRepository>());
                servicios.AddSingleton(Substitute.For<IComiteEvaluadorRepository>());
                servicios.AddSingleton(Substitute.For<IAsignacionEvaluacionRepository>());
                servicios.AddSingleton(Substitute.For<IExcepcionEvaluadorUnicoRepository>());
                servicios.AddSingleton(Substitute.For<IEvaluacionRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaAsignacionParaEvaluacionRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaRubricaParaEvaluacionRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaEvaluacionesCoevaluadoresRepository>());
                servicios.AddSingleton(Substitute.For<IResultadoConsolidadoRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaDatosConsolidacionRepository>());
                servicios.AddSingleton(Substitute.For<IProveedorParametrosConsolidacion>());
                servicios.AddSingleton(Substitute.For<IRankingConvocatoriaRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaEstadoEvaluacionesConvocatoriaRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaJefaturaComiteRepository>());
                servicios.AddSingleton(Substitute.For<IVerificadorConflictoInteresDecisor>());
                servicios.AddSingleton(Substitute.For<IEntradaListaEsperaRepository>());
                servicios.AddSingleton(Substitute.For<IGestorConcurrenciaListaEspera>());
                servicios.AddSingleton(Substitute.For<IConflictoInteresRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaContextoConflictoInteresRepository>());
                servicios.AddSingleton(Substitute.For<IPublicadorAuditoria>());
                servicios.AddSingleton(Substitute.For<IRegistradorFalloAuditoria>());
                servicios.AddSingleton(Substitute.For<IDisponibilidadRankingClient>());
                servicios.AddSingleton(Substitute.For<IProveedorMontoEstimadoBeca>());
                servicios.AddSingleton(Substitute.For<IPeriodoAcademicoClient>());
                servicios.AddSingleton(Substitute.For<ICatalogoAcademicoClient>());
                servicios.AddSingleton(Substitute.For<IConvocatoriasClient>());
                servicios.AddSingleton(Substitute.For<IAlmacenamientoArchivosBorrador>());
                servicios.AddSingleton(Substitute.For<IPostulacionRepository>());
                servicios.AddSingleton(Substitute.For<IPublicadorEventosPostulacion>());
                servicios.AddSingleton(Substitute.For<IConsultaCodigoExpedientePostulacion>());
                servicios.AddSingleton(Substitute.For<IPublicadorEventosComite>());
                servicios.AddSingleton(Substitute.For<IBorradorPostulacionRepository>());
                servicios.AddSingleton(Substitute.For<IProgramasClient>());
                servicios.AddSingleton(Substitute.For<IBecasActivasClient>());
                servicios.AddSingleton(Substitute.For<IConvocatoriaEvaluacionClient>());
                servicios.AddSingleton(Substitute.For<IUnitOfWork>());
                servicios.AddSingleton(TimeProvider.System);
            });
        });
        using var cliente = fabrica.CreateClient();

        var respuesta = await cliente.GetAsync("/swagger/v1/swagger.json");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);

        using var documento = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        var raiz = documento.RootElement;
        var rutas = raiz.GetProperty("paths");

        var respuestasAbiertas = rutas
            .GetProperty("/api/v1/convocatorias/abiertas")
            .GetProperty("get")
            .GetProperty("responses");
        foreach (var codigo in new[] { "200", "401", "503" })
        {
            respuestasAbiertas.TryGetProperty(codigo, out _).Should().BeTrue();
        }

        VerificarRespuestasConEsquema(
            rutas.GetProperty("/api/v1/convocatorias/{convocatoriaId}").GetProperty("get"),
            "200",
            ["200", "400", "401", "404", "503"],
            "ConvocatoriaPublicaDto");

        var esquemas = raiz.GetProperty("components").GetProperty("schemas");
        esquemas.TryGetProperty("ConvocatoriaAbiertaDto", out _).Should().BeTrue();
        esquemas.TryGetProperty("ConvocatoriaPublicaDto", out _).Should().BeTrue();
    }

    [Fact]
    public async Task Debe_DocumentarEndpointsDeBorradoresPostulacion_Cuando_EntornoEsDevelopment()
    {
        using var fabrica = _fabricaBase.WithWebHostBuilder(constructor =>
        {
            constructor.UseEnvironment("Development");
            constructor.ConfigureTestServices(servicios =>
            {
                servicios.AddSingleton(Substitute.For<IUsuarioActual>());
                servicios.AddSingleton(Substitute.For<IPermisosUsuarioActual>());
                servicios.AddSingleton(Substitute.For<IPostulanteRepository>());
                servicios.AddSingleton(Substitute.For<IRubricaRepository>());
                servicios.AddSingleton(Substitute.For<IComiteEvaluadorRepository>());
                servicios.AddSingleton(Substitute.For<IAsignacionEvaluacionRepository>());
                servicios.AddSingleton(Substitute.For<IExcepcionEvaluadorUnicoRepository>());
                servicios.AddSingleton(Substitute.For<IEvaluacionRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaAsignacionParaEvaluacionRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaRubricaParaEvaluacionRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaEvaluacionesCoevaluadoresRepository>());
                servicios.AddSingleton(Substitute.For<IResultadoConsolidadoRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaDatosConsolidacionRepository>());
                servicios.AddSingleton(Substitute.For<IProveedorParametrosConsolidacion>());
                servicios.AddSingleton(Substitute.For<IRankingConvocatoriaRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaEstadoEvaluacionesConvocatoriaRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaJefaturaComiteRepository>());
                servicios.AddSingleton(Substitute.For<IVerificadorConflictoInteresDecisor>());
                servicios.AddSingleton(Substitute.For<IEntradaListaEsperaRepository>());
                servicios.AddSingleton(Substitute.For<IGestorConcurrenciaListaEspera>());
                servicios.AddSingleton(Substitute.For<IConflictoInteresRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaContextoConflictoInteresRepository>());
                servicios.AddSingleton(Substitute.For<IPublicadorAuditoria>());
                servicios.AddSingleton(Substitute.For<IRegistradorFalloAuditoria>());
                servicios.AddSingleton(Substitute.For<IDisponibilidadRankingClient>());
                servicios.AddSingleton(Substitute.For<IProveedorMontoEstimadoBeca>());
                servicios.AddSingleton(Substitute.For<IPeriodoAcademicoClient>());
                servicios.AddSingleton(Substitute.For<ICatalogoAcademicoClient>());
                servicios.AddSingleton(Substitute.For<IConvocatoriasClient>());
                servicios.AddSingleton(Substitute.For<IAlmacenamientoArchivosBorrador>());
                servicios.AddSingleton(Substitute.For<IPostulacionRepository>());
                servicios.AddSingleton(Substitute.For<IPublicadorEventosPostulacion>());
                servicios.AddSingleton(Substitute.For<IConsultaCodigoExpedientePostulacion>());
                servicios.AddSingleton(Substitute.For<IPublicadorEventosComite>());
                servicios.AddSingleton(Substitute.For<IBorradorPostulacionRepository>());
                servicios.AddSingleton(Substitute.For<IProgramasClient>());
                servicios.AddSingleton(Substitute.For<IBecasActivasClient>());
                servicios.AddSingleton(Substitute.For<IConvocatoriaEvaluacionClient>());
                servicios.AddSingleton(Substitute.For<IUnitOfWork>());
                servicios.AddSingleton(TimeProvider.System);
            });
        });
        using var cliente = fabrica.CreateClient();

        var respuesta = await cliente.GetAsync("/swagger/v1/swagger.json");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);

        using var documento = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        var raiz = documento.RootElement;
        var rutas = raiz.GetProperty("paths");

        VerificarRespuestasConEsquema(
            rutas.GetProperty("/api/v1/borradores-postulacion").GetProperty("post"),
            "201",
            ["200", "201", "400", "401", "404", "409", "422", "503"],
            "BorradorPostulacionDto");

        var respuestasMios = rutas
            .GetProperty("/api/v1/borradores-postulacion/mios")
            .GetProperty("get")
            .GetProperty("responses");
        foreach (var codigo in new[] { "200", "401" })
        {
            respuestasMios.TryGetProperty(codigo, out _).Should().BeTrue();
        }

        VerificarRespuestasConEsquema(
            rutas.GetProperty("/api/v1/borradores-postulacion/{borradorId}").GetProperty("get"),
            "200",
            ["200", "400", "401", "404", "503"],
            "BorradorPostulacionDto");

        var rutaDocumentos = rutas.GetProperty("/api/v1/borradores-postulacion/{borradorId}/documentos/{documentoRequeridoId}");
        VerificarRespuestasConEsquema(
            rutaDocumentos.GetProperty("put"),
            "200",
            ["200", "400", "401", "404", "409", "422", "503"],
            "DocumentoSoporteBorradorDto");

        var respuestasEliminarDocumento = rutaDocumentos.GetProperty("delete").GetProperty("responses");
        foreach (var codigo in new[] { "204", "400", "401", "404", "409", "422", "503" })
        {
            respuestasEliminarDocumento.TryGetProperty(codigo, out _).Should().BeTrue();
        }

        VerificarRespuestasConEsquema(
            rutas.GetProperty("/api/v1/borradores-postulacion/{borradorId}/documentos/{documentoRequeridoId}/previsualizacion").GetProperty("get"),
            "200",
            ["200", "400", "401", "404", "503"],
            "UrlPrevisualizacionDocumentoDto");

        VerificarRespuestasConEsquema(
            rutas.GetProperty("/api/v1/borradores-postulacion/{borradorId}/resumen-envio").GetProperty("get"),
            "200",
            ["200", "400", "401", "404", "503"],
            "ResumenPrevioEnvioBorradorDto");

        VerificarRespuestasConEsquema(
            rutas.GetProperty("/api/v1/borradores-postulacion/{borradorId}/enviar").GetProperty("post"),
            "201",
            ["201", "400", "401", "404", "409", "422", "503"],
            "PostulacionDto");

        var respuestasPostulacionesMias = rutas
            .GetProperty("/api/v1/postulaciones/mias")
            .GetProperty("get")
            .GetProperty("responses");
        foreach (var codigo in new[] { "200", "401" })
        {
            respuestasPostulacionesMias.TryGetProperty(codigo, out _).Should().BeTrue();
        }

        VerificarRespuestasConEsquema(
            rutas.GetProperty("/api/v1/postulaciones/{postulacionId}").GetProperty("get"),
            "200",
            ["200", "400", "401", "404"],
            "PostulacionDto");

        VerificarRespuestasConEsquema(
            rutas.GetProperty("/api/v1/postulaciones/{postulacionId}/verificacion-elegibilidad").GetProperty("get"),
            "200",
            ["200", "400", "401", "403", "404"],
            "VerificacionElegibilidadDto");

        VerificarRespuestasConEsquema(
            rutas.GetProperty("/api/v1/postulaciones/{postulacionId}/anular-elegibilidad").GetProperty("post"),
            "200",
            ["200", "400", "401", "403", "404", "409", "503"],
            "PostulacionDto");

        VerificarRespuestasConEsquema(
            rutas.GetProperty("/api/v1/postulaciones/{postulacionId}/documentos/{documentoRequeridoId}/aprobar").GetProperty("post"),
            "200",
            ["200", "400", "401", "403", "404", "409", "503"],
            "PostulacionDto");

        VerificarRespuestasConEsquema(
            rutas.GetProperty("/api/v1/postulaciones/{postulacionId}/documentos/{documentoRequeridoId}/rechazar").GetProperty("post"),
            "200",
            ["200", "400", "401", "403", "404", "409", "422", "503"],
            "DocumentoPostulacionDto");

        VerificarRespuestasConEsquema(
            rutas.GetProperty("/api/v1/postulaciones/{postulacionId}/documentos/{documentoRequeridoId}/subsanar").GetProperty("put"),
            "200",
            ["200", "400", "401", "404", "409", "422", "503"],
            "DocumentoPostulacionDto");

        VerificarRespuestasConEsquema(
            rutas.GetProperty("/api/v1/postulaciones/{postulacionId}/reabrir-subsanacion").GetProperty("post"),
            "200",
            ["200", "400", "401", "403", "404", "409", "422"],
            "PostulacionDto");

        VerificarRespuestasConEsquema(
            rutas.GetProperty("/api/v1/postulaciones/{postulacionId}/retirar").GetProperty("post"),
            "200",
            ["200", "400", "401", "403", "404", "409"],
            "PostulacionDto");

        var esquemas = raiz.GetProperty("components").GetProperty("schemas");
        esquemas.TryGetProperty("IniciarORetomarBorradorRequest", out _).Should().BeTrue();
        esquemas.TryGetProperty("BorradorPostulacionDto", out _).Should().BeTrue();
        esquemas.TryGetProperty("BorradorPostulacionResumenDto", out _).Should().BeTrue();
        esquemas.TryGetProperty("DocumentoSoporteBorradorDto", out _).Should().BeTrue();
        esquemas.TryGetProperty("UrlPrevisualizacionDocumentoDto", out _).Should().BeTrue();
        esquemas.TryGetProperty("ResumenPrevioEnvioBorradorDto", out _).Should().BeTrue();
        esquemas.TryGetProperty("PostulacionDto", out _).Should().BeTrue();
        esquemas.TryGetProperty("PostulacionResumenDto", out _).Should().BeTrue();
        esquemas.TryGetProperty("DocumentoPostulacionDto", out _).Should().BeTrue();
        esquemas.TryGetProperty("HistorialDocumentoPostulacionDto", out _).Should().BeTrue();
        esquemas.TryGetProperty("RechazarDocumentoPostulacionRequest", out _).Should().BeTrue();
        esquemas.TryGetProperty("ReabrirSubsanacionDocumentalRequest", out _).Should().BeTrue();
        esquemas.TryGetProperty("VerificacionElegibilidadDto", out _).Should().BeTrue();
        esquemas.TryGetProperty("DetalleReglaEvaluadaDto", out _).Should().BeTrue();
        esquemas.TryGetProperty("AnularElegibilidadRequest", out _).Should().BeTrue();
        esquemas.TryGetProperty("RetirarPostulacionRequest", out _).Should().BeTrue();
        esquemas.TryGetProperty("HistorialEstadoPostulacionDto", out _).Should().BeTrue();
    }

    private static void VerificarRespuestas(
        JsonElement operacion,
        string codigoExito,
        string[] codigosEsperados)
        => VerificarRespuestasConEsquema(operacion, codigoExito, codigosEsperados, "RubricaDto");

    private static void VerificarRespuestasConEsquema(
        JsonElement operacion,
        string codigoExito,
        string[] codigosEsperados,
        string nombreEsquema)
    {
        var respuestas = operacion.GetProperty("responses");
        foreach (var codigo in codigosEsperados)
        {
            respuestas.TryGetProperty(codigo, out _).Should().BeTrue();
        }

        var esquemaRespuesta = respuestas.GetProperty(codigoExito)
            .GetProperty("content")
            .GetProperty("application/json")
            .GetProperty("schema")
            .GetProperty("$ref")
            .GetString();
        esquemaRespuesta.Should().Contain(nombreEsquema);
    }
}
