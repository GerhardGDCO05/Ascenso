using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Ascenso.Postulaciones.Application.Auditoria.Interfaces;
using Ascenso.Postulaciones.Application.Consolidacion.DTOs;
using Ascenso.Postulaciones.Application.IntegracionEventos;
using Ascenso.Postulaciones.Application.Postulaciones.Consultas.VerificarTitularidadPostulacion;
using Ascenso.Postulaciones.Domain.Borradores.Agregados;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Consolidacion.Agregados;
using Ascenso.Postulaciones.Domain.Consolidacion.ObjetosValor;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using Ascenso.Postulaciones.Domain.ListaEspera.Agregados;
using Ascenso.Postulaciones.Domain.Postulaciones.Agregados;
using Ascenso.Postulaciones.Domain.Postulantes.Agregados;
using Ascenso.Postulaciones.Domain.Postulantes.ObjetosValor;
using Ascenso.Postulaciones.IntegrationTests.Compartido;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Ascenso.Postulaciones.IntegrationTests.Controllers;

public sealed class PostulacionesInternasControllerTests : IClassFixture<WebApplicationFactory<Program>>
{
    private const string EsquemaPrueba = "TestJwt";
    private const string HeaderSub = "X-Test-Sub";
    private const string HeaderRol = "X-Test-Rol";
    private const string HeaderScope = "X-Test-Scope";
    private const string HeaderScp = "X-Test-Scp";
    private const string HeaderPermiso = "X-Test-Permission";
    private const string RolCoordinador = "COORDINADOR_PROGRAMA";
    private static readonly DateTimeOffset _fechaFija = new(2026, 12, 22, 18, 0, 0, TimeSpan.Zero);
    private static readonly JsonSerializerOptions _opcionesJsonWeb = new(JsonSerializerDefaults.Web);

    private readonly WebApplicationFactory<Program> _fabricaBase;

    public PostulacionesInternasControllerTests(WebApplicationFactory<Program> fabricaBase)
    {
        _fabricaBase = fabricaBase;
    }

    private static ResultadoConsolidadoRanking CrearResultado(Guid postulacionId, decimal puntaje = 90.00m)
    {
        var calculo = new ResultadoCalculoConsolidacion(
            convocatoriaId: Guid.NewGuid(),
            postulacionId: postulacionId,
            excepcionEvaluadorUnico: false,
            justificacionEvaluadorUnico: null,
            autorizadorExcepcionId: null,
            cantidadEvaluacionesValidas: 2,
            puntajeConsolidado: puntaje,
            diferenciaEntreEvaluadores: 5.00m,
            umbralDiscrepanciaAplicado: 20.00m,
            alertaDiscrepancia: false);

        return ResultadoConsolidadoRanking.Crear(
            calculo,
            _fechaFija.AddMinutes(-20),
            UuidV7.Nuevo(_fechaFija));
    }

    // Contrato MS-POS <-> MS-BEC: GET /adjudicable retorna adjudicable=true y serializa los 7 campos requeridos por MS-BEC para ganador directo en EN_EVALUACION.
    [Fact]
    public async Task Debe_Retornar200OkConAdjudicableTrue_Cuando_PostulacionEstaConfirmadaDentroDeCupo()
    {
        var usuarioPostulanteId = UuidV7.Nuevo(_fechaFija);
        var actorId = UuidV7.Nuevo(_fechaFija);
        var convocatoriaId = UuidV7.Nuevo(_fechaFija);
        var programaBecaId = UuidV7.Nuevo(_fechaFija);
        var periodoAcademicoId = UuidV7.Nuevo(_fechaFija);
        var universidadAliadaId = UuidV7.Nuevo(_fechaFija);
        var carreraId = UuidV7.Nuevo(_fechaFija);
        var docRequeridoId = UuidV7.Nuevo(_fechaFija);

        var postulante = Postulante.Crear(
            personaId: null,
            usuarioPostulanteId,
            "V-27334455",
            "Andrés",
            "Villalobos",
            new DatosContacto("andres.villalobos@ascenso.local", "+584141112233"),
            universidadAliadaId,
            carreraId,
            periodoAcademicoId,
            CondicionAcademicaIngreso.Matriculado,
            aceptaTratamientoDatos: true,
            _fechaFija.AddDays(-5),
            fechaNacimiento: new DateOnly(2003, 8, 20));

        var borrador = BorradorPostulacion.Crear(
            postulante.Id,
            convocatoriaId,
            programaBecaId,
            periodoAcademicoId,
            usuarioPostulanteId,
            _fechaFija.AddDays(-3));
        borrador.RegistrarOReemplazarDocumento(
            docRequeridoId,
            "notas.pdf",
            "application/pdf",
            1024,
            $"gs://ascenso/p/{borrador.Id}/{docRequeridoId}.pdf",
            new string('c', 64),
            usuarioPostulanteId,
            _fechaFija.AddDays(-3));
        IReadOnlyCollection<DocumentoRequeridoConvocatoria> requisitos =
        [
            new DocumentoRequeridoConvocatoria(docRequeridoId, "NOTAS", "Notas", "Desc", true, ["application/pdf"], 5)
        ];
        var postulacion = Postulacion.CrearDesdeBorrador(borrador, requisitos, usuarioPostulanteId, _fechaFija.AddDays(-2));
        postulacion.HabilitarVerificacionDocumental(EstadoElegibilidadAutomatica.Aprobada, actorId, _fechaFija.AddHours(-6));
        postulacion.AprobarDocumento(docRequeridoId, actorId, [docRequeridoId], _fechaFija.AddHours(-5));

        var resultado = ResultadoConsolidadoRanking.Crear(
            new ResultadoCalculoConsolidacion(
                convocatoriaId: convocatoriaId,
                postulacionId: postulacion.Id,
                excepcionEvaluadorUnico: false,
                justificacionEvaluadorUnico: null,
                autorizadorExcepcionId: null,
                cantidadEvaluacionesValidas: 2,
                puntajeConsolidado: 90.00m,
                diferenciaEntreEvaluadores: 5.00m,
                umbralDiscrepanciaAplicado: 20.00m,
                alertaDiscrepancia: false),
            _fechaFija.AddMinutes(-20),
            UsuarioSistema.Id);
        resultado.ConfirmarRanking(
            posicionRanking: 1,
            montoEstimadoBeca: 1500.00m,
            clasificacion: ClasificacionRanking.DentroDeCupo,
            fechaConfirmacion: _fechaFija.AddMinutes(-5),
            usuarioConfirmadorId: UsuarioSistema.Id);

        var repoResultados = Substitute.For<IResultadoConsolidadoRepository>();
        repoResultados.ObtenerPorPostulacionAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns(resultado);
        var repoPostulacion = Substitute.For<IPostulacionRepository>();
        repoPostulacion.ObtenerPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns(postulacion);
        var repoPostulante = Substitute.For<IPostulanteRepository>();
        repoPostulante.ObtenerPorIdAsync(postulante.Id, Arg.Any<CancellationToken>())
            .Returns(postulante);

        using var fabrica = CrearFabrica(
            repoResultados: repoResultados,
            repoPostulacion: repoPostulacion,
            repoPostulante: repoPostulante,
            timeProvider: new FakeTimeProvider(_fechaFija));
        using var cliente = fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Add(HeaderSub, UuidV7.Nuevo(_fechaFija).ToString());
        cliente.DefaultRequestHeaders.Add(HeaderScope, "postulaciones.internal.read");

        var respuesta = await cliente.GetAsync($"/internal/v1/postulaciones/{postulacion.Id}/adjudicable");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var jsonCrudo = await respuesta.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(jsonCrudo);
        var raiz = doc.RootElement;
        raiz.GetProperty("adjudicable").GetBoolean().Should().BeTrue();
        raiz.GetProperty("programaBecaId").GetGuid().Should().Be(programaBecaId);
        raiz.GetProperty("periodoAcademicoId").GetGuid().Should().Be(periodoAcademicoId);
        raiz.GetProperty("universidadAliadaId").GetGuid().Should().Be(universidadAliadaId);
        raiz.GetProperty("carreraId").GetGuid().Should().Be(carreraId);
        raiz.GetProperty("postulanteEstudianteId").GetGuid().Should().Be(postulante.Id);
        raiz.GetProperty("nombreEstudiante").GetString().Should().Be("Andrés Villalobos");
        raiz.GetProperty("numeroDocumentoEstudiante").GetString().Should().Be("V-27334455");

        var dto = JsonSerializer.Deserialize<AdjudicabilidadPostulacionDto>(
            jsonCrudo,
            _opcionesJsonWeb);
        dto.Should().NotBeNull();
        dto!.PostulacionId.Should().Be(postulacion.Id);
        dto.ConvocatoriaOrigenId.Should().Be(convocatoriaId);
        dto.Adjudicable.Should().BeTrue();
        dto.EstadoConfirmacionRanking.Should().Be("CONFIRMADO");
        dto.Clasificacion.Should().Be("DENTRO_DE_CUPO");
        dto.PosicionRanking.Should().Be(1);
        dto.MontoEstimadoBeca.Should().Be(1500.00m);
        dto.MotivoNoAdjudicable.Should().BeNull();
        dto.ProgramaBecaId.Should().Be(programaBecaId);
        dto.PeriodoAcademicoId.Should().Be(periodoAcademicoId);
        dto.UniversidadAliadaId.Should().Be(universidadAliadaId);
        dto.CarreraId.Should().Be(carreraId);
        dto.PostulanteEstudianteId.Should().Be(postulante.Id);
        dto.NombreEstudiante.Should().Be("Andrés Villalobos");
        dto.NumeroDocumentoEstudiante.Should().Be("V-27334455");
    }

    // Contrato MS-POS <-> MS-BEC: GET /adjudicable retorna adjudicable=false con POSTULACION_YA_OTORGADA cuando ya fue otorgada.
    [Fact]
    public async Task Debe_Retornar200OkConAdjudicableFalseYPostulacionYaOtorgada_Cuando_YaFueOtorgada()
    {
        var usuarioId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var convocatoriaId = Guid.NewGuid();
        var programaBecaId = Guid.NewGuid();
        var periodoAcademicoId = Guid.NewGuid();
        var docId = Guid.NewGuid();

        var postulante = Postulante.Crear(
            personaId: null,
            usuarioId,
            "V-25987654",
            "Mateo",
            "Silva",
            new DatosContacto("mateo.silva@ascenso.local", "+584141234567"),
            Guid.NewGuid(),
            Guid.NewGuid(),
            periodoAcademicoId,
            CondicionAcademicaIngreso.Matriculado,
            aceptaTratamientoDatos: true,
            _fechaFija.AddDays(-5),
            fechaNacimiento: new DateOnly(2003, 6, 12));

        var borrador = BorradorPostulacion.Crear(
            postulante.Id, convocatoriaId, programaBecaId, periodoAcademicoId, usuarioId, _fechaFija.AddDays(-2));
        borrador.RegistrarOReemplazarDocumento(
            docId, "notas.pdf", "application/pdf", 512, $"borradores/{borrador.Id}/notas.pdf", new string('e', 64), usuarioId, _fechaFija.AddDays(-2));
        var postulacion = Postulacion.CrearDesdeBorrador(
            borrador,
            [new DocumentoRequeridoConvocatoria(docId, "NOTAS", "Notas", "Desc", true, ["application/pdf"], 5)],
            usuarioId,
            _fechaFija.AddDays(-1));
        postulacion.HabilitarVerificacionDocumental(EstadoElegibilidadAutomatica.Aprobada, actorId, _fechaFija.AddHours(-6));
        postulacion.AprobarDocumento(docId, actorId, [docId], _fechaFija.AddHours(-5));
        postulacion.Otorgar(actorId, Guid.NewGuid(), "otorgar-oferta-http-1", _fechaFija.AddHours(-1));

        var resultado = CrearResultadoConfirmado(convocatoriaId, postulacion.Id, ClasificacionRanking.DentroDeCupo);

        var repoResultados = Substitute.For<IResultadoConsolidadoRepository>();
        var repoPostulacion = Substitute.For<IPostulacionRepository>();
        var repoPostulante = Substitute.For<IPostulanteRepository>();
        repoResultados.ObtenerPorPostulacionAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(resultado);
        repoPostulacion.ObtenerPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(postulacion);
        repoPostulante.ObtenerPorIdAsync(postulante.Id, Arg.Any<CancellationToken>()).Returns(postulante);

        using var fabrica = CrearFabrica(repoResultados, repoPostulacion, repoPostulante);
        using var cliente = fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Add(HeaderSub, usuarioId.ToString());
        cliente.DefaultRequestHeaders.Add(HeaderScope, "postulaciones.internal.read");

        var respuesta = await cliente.GetAsync($"/internal/v1/postulaciones/{postulacion.Id}/adjudicable");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        using var json = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        var root = json.RootElement;
        root.GetProperty("adjudicable").GetBoolean().Should().BeFalse();
        root.GetProperty("motivoNoAdjudicable").GetString().Should().Be(RankingMapeador.MotivoPostulacionYaOtorgada);
        root.GetProperty("programaBecaId").GetGuid().Should().Be(programaBecaId);
        root.GetProperty("periodoAcademicoId").GetGuid().Should().Be(periodoAcademicoId);
    }

    [Fact]
    public async Task Debe_Retornar200OkConAdjudicableFalseYMotivo_Cuando_PostulacionEstaProvisionalOEnListaDeEspera()
    {
        var postulacionProvisionalId = Guid.NewGuid();
        var postulacionListaEsperaId = Guid.NewGuid();

        var resultadoProvisional = CrearResultado(postulacionProvisionalId);
        var resultadoListaEspera = CrearResultado(postulacionListaEsperaId, 78.00m);
        resultadoListaEspera.ConfirmarRanking(
            posicionRanking: 4,
            montoEstimadoBeca: 1200.00m,
            clasificacion: ClasificacionRanking.ListaDeEspera,
            fechaConfirmacion: _fechaFija.AddMinutes(-5),
            usuarioConfirmadorId: UuidV7.Nuevo(_fechaFija));

        var repoResultados = Substitute.For<IResultadoConsolidadoRepository>();
        repoResultados.ObtenerPorPostulacionAsync(postulacionProvisionalId, Arg.Any<CancellationToken>())
            .Returns(resultadoProvisional);
        repoResultados.ObtenerPorPostulacionAsync(postulacionListaEsperaId, Arg.Any<CancellationToken>())
            .Returns(resultadoListaEspera);

        using var fabrica = CrearFabrica(repoResultados);
        using var cliente = fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Add(HeaderSub, Guid.NewGuid().ToString());
        cliente.DefaultRequestHeaders.Add(HeaderRol, RolCoordinador);

        var respProvisional = await cliente.GetAsync(
            $"/internal/v1/postulaciones/{postulacionProvisionalId}/adjudicable");
        respProvisional.StatusCode.Should().Be(HttpStatusCode.OK);
        var dtoProvisional = await respProvisional.Content.ReadFromJsonAsync<AdjudicabilidadPostulacionDto>();
        dtoProvisional!.Adjudicable.Should().BeFalse();
        dtoProvisional.MotivoNoAdjudicable.Should().Be("RANKING_NO_CONFIRMADO");

        var respListaEspera = await cliente.GetAsync(
            $"/internal/v1/postulaciones/{postulacionListaEsperaId}/adjudicable");
        respListaEspera.StatusCode.Should().Be(HttpStatusCode.OK);
        var dtoListaEspera = await respListaEspera.Content.ReadFromJsonAsync<AdjudicabilidadPostulacionDto>();
        dtoListaEspera!.Adjudicable.Should().BeFalse();
        dtoListaEspera.MotivoNoAdjudicable.Should().Be("FUERA_DE_CUPO_EN_LISTA_DE_ESPERA");
    }

    [Fact]
    public async Task Debe_Retornar400Y404_Cuando_PostulacionIdEsVacioONoTieneResultadoConsolidado()
    {
        var repoResultados = Substitute.For<IResultadoConsolidadoRepository>();

        using var fabrica = CrearFabrica(repoResultados);
        using var cliente = fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Add(HeaderSub, Guid.NewGuid().ToString());
        cliente.DefaultRequestHeaders.Add(HeaderRol, RolCoordinador);

        var resp400 = await cliente.GetAsync($"/internal/v1/postulaciones/{Guid.Empty}/adjudicable");
        resp400.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var resp404 = await cliente.GetAsync($"/internal/v1/postulaciones/{Guid.NewGuid()}/adjudicable");
        resp404.StatusCode.Should().Be(HttpStatusCode.NotFound);
        using var doc = JsonDocument.Parse(await resp404.Content.ReadAsStringAsync());
        doc.RootElement.GetProperty("codigo").GetString()
            .Should().Be(ResultadoConsolidadoNoEncontradoException.CodigoError);
    }

    [Fact]
    public async Task Debe_Retornar200OkConTitularidad_Cuando_TienePermisoLeerTodas()
    {
        var usuarioId = Guid.NewGuid();
        var programaId = Guid.NewGuid();
        var ahora = new DateTimeOffset(2026, 12, 21, 14, 0, 0, TimeSpan.Zero);
        var postulante = Postulante.Crear(
            personaId: null,
            usuarioId,
            "V-20999888",
            "Lucía",
            "Rojas",
            new DatosContacto("lucia@ascenso.local", "+584129998877"),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            CondicionAcademicaIngreso.Matriculado,
            aceptaTratamientoDatos: true,
            ahora.AddDays(-1),
            fechaNacimiento: new DateOnly(2004, 1, 15));

        var borrador = BorradorPostulacion.Crear(postulante.Id, Guid.NewGuid(), programaId, Guid.NewGuid(), usuarioId, ahora.AddHours(-2));
        var docId = Guid.NewGuid();
        borrador.RegistrarOReemplazarDocumento(docId, "notas.pdf", "application/pdf", 512, $"gs://ascenso/p/{borrador.Id}/{docId}.pdf", new string('b', 64), usuarioId, ahora.AddHours(-1));
        IReadOnlyCollection<DocumentoRequeridoConvocatoria> requisitos =
        [
            new DocumentoRequeridoConvocatoria(docId, "NOTAS", "Notas", "Desc", true, ["application/pdf"], 5)
        ];
        var postulacion = Postulacion.CrearDesdeBorrador(borrador, requisitos, usuarioId, ahora);

        var repoPostulacion = Substitute.For<IPostulacionRepository>();
        var repoPostulante = Substitute.For<IPostulanteRepository>();
        repoPostulacion.ObtenerPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(postulacion);
        repoPostulante.ObtenerPorIdAsync(postulante.Id, Arg.Any<CancellationToken>()).Returns(postulante);

        using var fabrica = CrearFabrica(repoPostulacion: repoPostulacion, repoPostulante: repoPostulante);
        using var cliente = fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Add(HeaderSub, Guid.NewGuid().ToString());
        cliente.DefaultRequestHeaders.Add(HeaderPermiso, "postulaciones:leer_todas");

        var respuesta = await cliente.GetAsync($"/internal/v1/postulaciones/{postulacion.Id}/titularidad?usuarioId={usuarioId}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var dto = await respuesta.Content.ReadFromJsonAsync<TitularidadPostulacionDto>();
        dto.Should().NotBeNull();
        dto!.Existe.Should().BeTrue();
        dto.EsTitular.Should().BeTrue();
        dto.ProgramaId.Should().Be(programaId);
    }

    [Fact]
    public async Task Debe_Retornar401Y403EnTitularidad_Cuando_FaltaTokenOSinPermiso()
    {
        var postulacionId = Guid.NewGuid();
        var usuarioId = Guid.NewGuid();
        using var fabrica = CrearFabrica();
        using var cliente = fabrica.CreateClient();

        var sinToken = await cliente.GetAsync($"/internal/v1/postulaciones/{postulacionId}/titularidad?usuarioId={usuarioId}");
        sinToken.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        cliente.DefaultRequestHeaders.Add(HeaderSub, Guid.NewGuid().ToString());
        cliente.DefaultRequestHeaders.Add(HeaderRol, "POSTULANTE");
        var sinPermiso = await cliente.GetAsync($"/internal/v1/postulaciones/{postulacionId}/titularidad?usuarioId={usuarioId}");
        sinPermiso.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    // RF-29 / RF-30: MS-PLT resuelve el usuario de identidad dueño del expediente para entregarle sus avisos.
    [Fact]
    public async Task UsuarioDePostulante_ConScopeLecturaInterna_Retorna200YElUsuarioOSino404()
    {
        // Arrange
        var usuarioId = Guid.NewGuid();
        var postulante = Postulante.Crear(
            personaId: null,
            usuarioId,
            "V-30111222",
            "Lucía",
            "Rojas",
            new DatosContacto("lucia@ascenso.local", "+584129998877"),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            CondicionAcademicaIngreso.Matriculado,
            aceptaTratamientoDatos: true,
            DateTimeOffset.UtcNow.AddDays(-1));
        var repoPostulante = Substitute.For<IPostulanteRepository>();
        repoPostulante.ObtenerPorIdAsync(postulante.Id, Arg.Any<CancellationToken>()).Returns(postulante);

        using var fabrica = CrearFabrica(repoPostulante: repoPostulante);
        using var cliente = fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Add(HeaderSub, Guid.NewGuid().ToString());
        cliente.DefaultRequestHeaders.Add(HeaderScope, "postulaciones.internal.read");

        // Act
        var respuesta = await cliente.GetAsync($"/internal/v1/postulantes/{postulante.Id}/usuario");
        var noExiste = await cliente.GetAsync($"/internal/v1/postulantes/{Guid.NewGuid()}/usuario");

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var json = await respuesta.Content.ReadAsStringAsync();
        json.Should().Contain(usuarioId.ToString()).And.Contain(postulante.Id.ToString());
        json.Should().NotContain("lucia@ascenso.local").And.NotContain("V-30111222");
        noExiste.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task UsuarioDePostulante_SinTokenOComoPostulante_Retorna401Y403()
    {
        // Arrange
        var postulanteId = Guid.NewGuid();
        using var fabrica = CrearFabrica();
        using var cliente = fabrica.CreateClient();

        // Act
        var sinToken = await cliente.GetAsync($"/internal/v1/postulantes/{postulanteId}/usuario");
        cliente.DefaultRequestHeaders.Add(HeaderSub, Guid.NewGuid().ToString());
        cliente.DefaultRequestHeaders.Add(HeaderRol, "POSTULANTE");
        var comoPostulante = await cliente.GetAsync($"/internal/v1/postulantes/{postulanteId}/usuario");

        // Assert
        sinToken.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        comoPostulante.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    // RF-15: POST /internal/v1/postulaciones/{id}/otorgar con scope postulaciones.internal.write retorna 204 y persiste historial.
    [Fact]
    public async Task Otorgar_ConScopeEscrituraYPostulacionDentroDeCupo_Retorna204YPersisteHistorial()
    {
        // Arrange
        var convocatoriaId = Guid.CreateVersion7();
        var actorId = Guid.CreateVersion7();
        var correlacionId = Guid.CreateVersion7();
        var postulacion = SemillaPostulacionEvaluacionHelper.CrearEnMemoria(
            convocatoriaId,
            estado: EstadoPostulacion.EnEvaluacion,
            fechaEnvio: _fechaFija.AddDays(-2));
        var resultado = CrearResultadoConfirmado(convocatoriaId, postulacion.Id, ClasificacionRanking.DentroDeCupo);

        var repoPostulacion = Substitute.For<IPostulacionRepository>();
        repoPostulacion.ObtenerParaActualizarPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns(postulacion);
        var repoResultados = Substitute.For<IResultadoConsolidadoRepository>();
        repoResultados.ObtenerPorPostulacionAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns(resultado);
        var uow = Substitute.For<IUnitOfWork>();

        using var fabrica = CrearFabrica(
            repoResultados: repoResultados,
            repoPostulacion: repoPostulacion,
            unitOfWork: uow,
            timeProvider: new FakeTimeProvider(_fechaFija));
        using var cliente = fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Add(HeaderSub, actorId.ToString());
        cliente.DefaultRequestHeaders.Add(HeaderScope, "postulaciones.internal.read postulaciones.internal.write");

        using var solicitud = new HttpRequestMessage(
            HttpMethod.Post,
            $"/internal/v1/postulaciones/{postulacion.Id}/otorgar");
        solicitud.Headers.Add("Idempotency-Key", "otorgar-oferta-http-1");
        solicitud.Headers.Add("X-Correlation-Id", correlacionId.ToString());

        // Act
        var respuesta = await cliente.SendAsync(solicitud);

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        postulacion.Estado.Should().Be(EstadoPostulacion.Otorgada);
        postulacion.HistorialEstados.Should().ContainSingle(h =>
            h.EstadoAnterior == EstadoPostulacion.EnEvaluacion
            && h.EstadoNuevo == EstadoPostulacion.Otorgada
            && h.Motivo == "Otorgamiento confirmado por MS-BEC [Idempotency-Key: otorgar-oferta-http-1]"
            && h.UsuarioAutorId == actorId
            && h.CorrelacionId == correlacionId
            && h.FechaCambio == _fechaFija);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // RF-15: Token M2M sin sub GUID y claim permissions en arreglo JSON sobre promovida de lista de espera usa UsuarioSistema.Id.
    [Fact]
    public async Task Otorgar_ConTokenServicioSinSubYPermisoJsonEnPromovida_Retorna204ConActorSistema()
    {
        // Arrange
        var convocatoriaId = Guid.CreateVersion7();
        var postulacion = SemillaPostulacionEvaluacionHelper.CrearEnMemoria(
            convocatoriaId,
            estado: EstadoPostulacion.EnEvaluacion,
            fechaEnvio: _fechaFija.AddDays(-2));
        var resultado = CrearResultadoConfirmado(convocatoriaId, postulacion.Id, ClasificacionRanking.ListaDeEspera);
        var entrada = EntradaListaEspera.Crear(
            convocatoriaId,
            postulacion.ProgramaBecaId,
            postulacion.Id,
            posicionOrden: 1,
            montoEstimadoBecaSnapshot: 1500.00m,
            fechaIngreso: _fechaFija.AddDays(-1),
            usuarioActorId: UsuarioSistema.Id);
        entrada.Promover(_fechaFija.AddHours(-2), UsuarioSistema.Id, "Vacante confirmada.");

        var repoPostulacion = Substitute.For<IPostulacionRepository>();
        repoPostulacion.ObtenerParaActualizarPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns(postulacion);
        var repoResultados = Substitute.For<IResultadoConsolidadoRepository>();
        repoResultados.ObtenerPorPostulacionAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns(resultado);
        var repoListaEspera = Substitute.For<IEntradaListaEsperaRepository>();
        repoListaEspera.ObtenerPorPostulacionAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns(entrada);
        var uow = Substitute.For<IUnitOfWork>();

        using var fabrica = CrearFabrica(
            repoResultados: repoResultados,
            repoPostulacion: repoPostulacion,
            repoListaEspera: repoListaEspera,
            unitOfWork: uow,
            timeProvider: new FakeTimeProvider(_fechaFija));
        using var cliente = fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Add(HeaderPermiso, "[\"postulaciones:escribir\"]");

        using var solicitud = new HttpRequestMessage(
            HttpMethod.Post,
            $"/internal/v1/postulaciones/{postulacion.Id}/otorgar");
        solicitud.Headers.Add("Idempotency-Key", "otorgar-oferta-m2m");
        solicitud.Headers.Add("X-Correlation-Id", "no-es-un-guid");

        // Act
        var respuesta = await cliente.SendAsync(solicitud);

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        postulacion.Estado.Should().Be(EstadoPostulacion.Otorgada);
        postulacion.HistorialEstados.Should().ContainSingle(h =>
            h.UsuarioAutorId == UsuarioSistema.Id
            && h.CorrelacionId == postulacion.Id);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // RF-15: Reintento idempotente con la misma Idempotency-Key retorna 204 sin guardar cambios ni incrementar Version.
    [Fact]
    public async Task Otorgar_ReintentoIdempotenteConMismaClave_Retorna204SinPersistir()
    {
        // Arrange
        var postulacion = SemillaPostulacionEvaluacionHelper.CrearEnMemoria(
            Guid.CreateVersion7(),
            estado: EstadoPostulacion.EnEvaluacion,
            fechaEnvio: _fechaFija.AddDays(-2));
        postulacion.Otorgar(UsuarioSistema.Id, postulacion.Id, "otorgar-oferta-idem", _fechaFija.AddMinutes(-10));
        var versionOriginal = postulacion.Version;

        var repoPostulacion = Substitute.For<IPostulacionRepository>();
        repoPostulacion.ObtenerParaActualizarPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns(postulacion);
        var uow = Substitute.For<IUnitOfWork>();

        using var fabrica = CrearFabrica(
            repoPostulacion: repoPostulacion,
            unitOfWork: uow,
            timeProvider: new FakeTimeProvider(_fechaFija));
        using var cliente = fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Add(HeaderScp, "postulaciones.internal.write");

        using var solicitud = new HttpRequestMessage(
            HttpMethod.Post,
            $"/internal/v1/postulaciones/{postulacion.Id}/otorgar");
        solicitud.Headers.Add("Idempotency-Key", "otorgar-oferta-idem");

        // Act
        var respuesta = await cliente.SendAsync(solicitud);

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        postulacion.Version.Should().Be(versionOriginal);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // RF-15: Encabezado Idempotency-Key ausente o mayor a 128 caracteres retorna 400 ProblemDetails.
    [Fact]
    public async Task Otorgar_ConIdempotencyKeyAusenteOExcesiva_Retorna400BadRequest()
    {
        // Arrange
        var postulacionId = Guid.CreateVersion7();
        using var fabrica = CrearFabrica(timeProvider: new FakeTimeProvider(_fechaFija));
        using var cliente = fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Add(HeaderScope, "postulaciones.internal.write");

        // Act
        var sinHeader = await cliente.PostAsync($"/internal/v1/postulaciones/{postulacionId}/otorgar", content: null);

        using var solicitudLarga = new HttpRequestMessage(
            HttpMethod.Post,
            $"/internal/v1/postulaciones/{postulacionId}/otorgar");
        solicitudLarga.Headers.Add("Idempotency-Key", new string('k', Postulacion.LongitudMaximaClaveIdempotencia + 1));
        var conClaveLarga = await cliente.SendAsync(solicitudLarga);

        // Assert
        sinHeader.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        using var docSinHeader = JsonDocument.Parse(await sinHeader.Content.ReadAsStringAsync());
        docSinHeader.RootElement.GetProperty("codigo").GetString().Should().Be("IDEMPOTENCY_KEY_REQUERIDA");

        conClaveLarga.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        using var docLarga = JsonDocument.Parse(await conClaveLarga.Content.ReadAsStringAsync());
        docLarga.RootElement.GetProperty("codigo").GetString().Should().Be("IDEMPOTENCY_KEY_INVALIDA");
    }

    // RF-15: Sin token retorna 401; con scope solo lectura o roles humanos sin permiso de escritura retorna 403 PERMISO_DENEGADO.
    [Fact]
    public async Task Otorgar_SinCredencialesOConPermisoInsuficiente_Retorna401Y403PermisoDenegado()
    {
        // Arrange
        var postulacionId = Guid.CreateVersion7();
        using var fabrica = CrearFabrica(timeProvider: new FakeTimeProvider(_fechaFija));

        using var clienteAnonimo = fabrica.CreateClient();
        using var reqAnonimo = new HttpRequestMessage(HttpMethod.Post, $"/internal/v1/postulaciones/{postulacionId}/otorgar");
        reqAnonimo.Headers.Add("Idempotency-Key", "otorgar-auth-1");

        using var clienteSoloLectura = fabrica.CreateClient();
        clienteSoloLectura.DefaultRequestHeaders.Add(HeaderScope, "postulaciones.internal.read");
        using var reqSoloLectura = new HttpRequestMessage(HttpMethod.Post, $"/internal/v1/postulaciones/{postulacionId}/otorgar");
        reqSoloLectura.Headers.Add("Idempotency-Key", "otorgar-auth-2");

        using var clienteCoordinador = fabrica.CreateClient();
        clienteCoordinador.DefaultRequestHeaders.Add(HeaderSub, Guid.CreateVersion7().ToString());
        clienteCoordinador.DefaultRequestHeaders.Add(HeaderRol, RolCoordinador);
        using var reqCoordinador = new HttpRequestMessage(HttpMethod.Post, $"/internal/v1/postulaciones/{postulacionId}/otorgar");
        reqCoordinador.Headers.Add("Idempotency-Key", "otorgar-auth-3");

        // Act
        var resp401 = await clienteAnonimo.SendAsync(reqAnonimo);
        var resp403Lectura = await clienteSoloLectura.SendAsync(reqSoloLectura);
        var resp403Rol = await clienteCoordinador.SendAsync(reqCoordinador);

        // Assert
        resp401.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        resp403Lectura.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        using var docLectura = JsonDocument.Parse(await resp403Lectura.Content.ReadAsStringAsync());
        docLectura.RootElement.GetProperty("codigo").GetString().Should().Be("PERMISO_DENEGADO");

        resp403Rol.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        using var docRol = JsonDocument.Parse(await resp403Rol.Content.ReadAsStringAsync());
        docRol.RootElement.GetProperty("codigo").GetString().Should().Be("PERMISO_DENEGADO");
    }

    // RF-15: Errores 404, 409 (POSTULACION_YA_OTORGADA, TRANSICION_INVALIDA, CONFLICTO_CONCURRENCIA) y 422 (POSTULACION_NO_OTORGABLE).
    [Fact]
    public async Task Otorgar_AnteErroresDeDominioYConcurrencia_Retorna404_409Y422ConCodigosContractuales()
    {
        // Arrange
        var idInexistente = Guid.CreateVersion7();

        var yaOtorgada = SemillaPostulacionEvaluacionHelper.CrearEnMemoria(
            Guid.CreateVersion7(),
            estado: EstadoPostulacion.EnEvaluacion,
            fechaEnvio: _fechaFija.AddDays(-2));
        yaOtorgada.Otorgar(UsuarioSistema.Id, yaOtorgada.Id, "otorgar-original", _fechaFija.AddMinutes(-10));

        var enVerificacion = SemillaPostulacionEvaluacionHelper.CrearEnMemoria(
            Guid.CreateVersion7(),
            estado: EstadoPostulacion.EnVerificacion,
            fechaEnvio: _fechaFija.AddDays(-2));

        var noAdjudicable = SemillaPostulacionEvaluacionHelper.CrearEnMemoria(
            Guid.CreateVersion7(),
            estado: EstadoPostulacion.EnEvaluacion,
            fechaEnvio: _fechaFija.AddDays(-2));

        var concurrente = SemillaPostulacionEvaluacionHelper.CrearEnMemoria(
            Guid.CreateVersion7(),
            estado: EstadoPostulacion.EnEvaluacion,
            fechaEnvio: _fechaFija.AddDays(-2));
        var resultadoConcurrente = CrearResultadoConfirmado(concurrente.ConvocatoriaId, concurrente.Id, ClasificacionRanking.DentroDeCupo);

        var repoPostulacion = Substitute.For<IPostulacionRepository>();
        repoPostulacion.ObtenerParaActualizarPorIdAsync(yaOtorgada.Id, Arg.Any<CancellationToken>()).Returns(yaOtorgada);
        repoPostulacion.ObtenerParaActualizarPorIdAsync(enVerificacion.Id, Arg.Any<CancellationToken>()).Returns(enVerificacion);
        repoPostulacion.ObtenerParaActualizarPorIdAsync(noAdjudicable.Id, Arg.Any<CancellationToken>()).Returns(noAdjudicable);
        repoPostulacion.ObtenerParaActualizarPorIdAsync(concurrente.Id, Arg.Any<CancellationToken>()).Returns(concurrente);

        var repoResultados = Substitute.For<IResultadoConsolidadoRepository>();
        repoResultados.ObtenerPorPostulacionAsync(concurrente.Id, Arg.Any<CancellationToken>()).Returns(resultadoConcurrente);

        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new ExcepcionConflictoConcurrencia());

        using var fabrica = CrearFabrica(
            repoResultados: repoResultados,
            repoPostulacion: repoPostulacion,
            unitOfWork: uow,
            timeProvider: new FakeTimeProvider(_fechaFija));
        using var cliente = fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Add(HeaderScope, "postulaciones.internal.write");

        // Act
        var resp404 = await EnviarOtorgarAsync(cliente, idInexistente, "clave-404");
        var resp409YaOtorgada = await EnviarOtorgarAsync(cliente, yaOtorgada.Id, "otorgar-otra-clave");
        var resp409Transicion = await EnviarOtorgarAsync(cliente, enVerificacion.Id, "clave-transicion");
        var resp422NoOtorgable = await EnviarOtorgarAsync(cliente, noAdjudicable.Id, "clave-422");
        var resp409Concurrencia = await EnviarOtorgarAsync(cliente, concurrente.Id, "clave-concurrencia");

        // Assert
        resp404.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await LeerCodigoErrorAsync(resp404)).Should().Be(PostulacionNoEncontradaException.CodigoError);

        resp409YaOtorgada.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await LeerCodigoErrorAsync(resp409YaOtorgada)).Should().Be(PostulacionYaOtorgadaException.CodigoError);

        resp409Transicion.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await LeerCodigoErrorAsync(resp409Transicion)).Should().Be(TransicionPostulacionInvalidaException.CodigoError);

        resp422NoOtorgable.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await LeerCodigoErrorAsync(resp422NoOtorgable)).Should().Be(PostulacionNoOtorgableException.CodigoError);

        resp409Concurrencia.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await LeerCodigoErrorAsync(resp409Concurrencia)).Should().Be(ExcepcionConflictoConcurrencia.CodigoError);
    }

    private static async Task<HttpResponseMessage> EnviarOtorgarAsync(
        HttpClient cliente,
        Guid postulacionId,
        string claveIdempotencia)
    {
        using var solicitud = new HttpRequestMessage(
            HttpMethod.Post,
            $"/internal/v1/postulaciones/{postulacionId}/otorgar");
        solicitud.Headers.Add("Idempotency-Key", claveIdempotencia);
        return await cliente.SendAsync(solicitud);
    }

    private static async Task<string?> LeerCodigoErrorAsync(HttpResponseMessage respuesta)
    {
        using var doc = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("codigo").GetString();
    }

    private static ResultadoConsolidadoRanking CrearResultadoConfirmado(
        Guid convocatoriaId,
        Guid postulacionId,
        ClasificacionRanking clasificacion)
    {
        var calculo = new ResultadoCalculoConsolidacion(
            convocatoriaId,
            postulacionId,
            excepcionEvaluadorUnico: false,
            justificacionEvaluadorUnico: null,
            autorizadorExcepcionId: null,
            cantidadEvaluacionesValidas: 2,
            puntajeConsolidado: 90.00m,
            diferenciaEntreEvaluadores: 5.00m,
            umbralDiscrepanciaAplicado: 20.00m,
            alertaDiscrepancia: false);

        var resultado = ResultadoConsolidadoRanking.Crear(calculo, _fechaFija.AddDays(-1), UsuarioSistema.Id);
        resultado.ConfirmarRanking(
            posicionRanking: 1,
            montoEstimadoBeca: 1500.00m,
            clasificacion,
            _fechaFija.AddHours(-4),
            UsuarioSistema.Id);

        return resultado;
    }

    private WebApplicationFactory<Program> CrearFabrica(
        IResultadoConsolidadoRepository? repoResultados = null,
        IPostulacionRepository? repoPostulacion = null,
        IPostulanteRepository? repoPostulante = null,
        IEntradaListaEsperaRepository? repoListaEspera = null,
        IUnitOfWork? unitOfWork = null,
        TimeProvider? timeProvider = null)
    {
        return _fabricaBase.WithWebHostBuilder(constructor =>
        {
            constructor.ConfigureTestServices(servicios =>
            {
                servicios.RemoveAll<IPostulanteRepository>();
                servicios.RemoveAll<IPostulacionRepository>();
                servicios.RemoveAll<IRubricaRepository>();
                servicios.RemoveAll<IComiteEvaluadorRepository>();
                servicios.RemoveAll<IAsignacionEvaluacionRepository>();
                servicios.RemoveAll<IExcepcionEvaluadorUnicoRepository>();
                servicios.RemoveAll<IEvaluacionRepository>();
                servicios.RemoveAll<IConsultaAsignacionParaEvaluacionRepository>();
                servicios.RemoveAll<IConsultaRubricaParaEvaluacionRepository>();
                servicios.RemoveAll<IConsultaEvaluacionesCoevaluadoresRepository>();
                servicios.RemoveAll<IResultadoConsolidadoRepository>();
                servicios.RemoveAll<IConsultaDatosConsolidacionRepository>();
                servicios.RemoveAll<IProveedorParametrosConsolidacion>();
                servicios.RemoveAll<IRankingConvocatoriaRepository>();
                servicios.RemoveAll<IConsultaEstadoEvaluacionesConvocatoriaRepository>();
                servicios.RemoveAll<IConsultaJefaturaComiteRepository>();
                servicios.RemoveAll<IVerificadorConflictoInteresDecisor>();
                servicios.RemoveAll<IEntradaListaEsperaRepository>();
                servicios.RemoveAll<IGestorConcurrenciaListaEspera>();
                servicios.RemoveAll<IConflictoInteresRepository>();
                servicios.RemoveAll<IConsultaContextoConflictoInteresRepository>();
                servicios.RemoveAll<IPublicadorAuditoria>();
                servicios.RemoveAll<IRegistradorFalloAuditoria>();
                servicios.RemoveAll<IDisponibilidadRankingClient>();
                servicios.RemoveAll<IProveedorMontoEstimadoBeca>();
                servicios.RemoveAll<IPeriodoAcademicoClient>();
                servicios.RemoveAll<ICatalogoAcademicoClient>();
                servicios.RemoveAll<IConvocatoriasClient>();
                servicios.RemoveAll<IConvocatoriaEvaluacionClient>();
                servicios.RemoveAll<IUnitOfWork>();
                servicios.RemoveAll<TimeProvider>();

                servicios.AddSingleton(repoPostulante ?? Substitute.For<IPostulanteRepository>());
                servicios.AddSingleton(Substitute.For<IRubricaRepository>());
                servicios.AddSingleton(Substitute.For<IComiteEvaluadorRepository>());
                servicios.AddSingleton(Substitute.For<IAsignacionEvaluacionRepository>());
                servicios.AddSingleton(Substitute.For<IExcepcionEvaluadorUnicoRepository>());
                servicios.AddSingleton(Substitute.For<IEvaluacionRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaAsignacionParaEvaluacionRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaRubricaParaEvaluacionRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaEvaluacionesCoevaluadoresRepository>());
                servicios.AddSingleton(repoResultados ?? Substitute.For<IResultadoConsolidadoRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaDatosConsolidacionRepository>());
                servicios.AddSingleton(Substitute.For<IProveedorParametrosConsolidacion>());
                servicios.AddSingleton(Substitute.For<IRankingConvocatoriaRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaEstadoEvaluacionesConvocatoriaRepository>());
                servicios.AddSingleton(Substitute.For<IConsultaJefaturaComiteRepository>());
                servicios.AddSingleton(Substitute.For<IVerificadorConflictoInteresDecisor>());
                servicios.AddSingleton(repoListaEspera ?? Substitute.For<IEntradaListaEsperaRepository>());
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
                servicios.AddSingleton(repoPostulacion ?? Substitute.For<IPostulacionRepository>());
                servicios.AddSingleton(Substitute.For<IPublicadorEventosPostulacion>());
                servicios.AddSingleton(Substitute.For<IConsultaCodigoExpedientePostulacion>());
                servicios.AddSingleton(Substitute.For<IPublicadorEventosComite>());
                servicios.AddSingleton(Substitute.For<IBorradorPostulacionRepository>());
                servicios.AddSingleton(Substitute.For<IProgramasClient>());
                servicios.AddSingleton(Substitute.For<IBecasActivasClient>());
                servicios.AddSingleton(Substitute.For<IConvocatoriaEvaluacionClient>());
                servicios.AddSingleton(unitOfWork ?? Substitute.For<IUnitOfWork>());
                servicios.AddSingleton(timeProvider ?? new FakeTimeProvider(_fechaFija));

                servicios.AddAuthentication(opciones =>
                    {
                        opciones.DefaultAuthenticateScheme = EsquemaPrueba;
                        opciones.DefaultChallengeScheme = EsquemaPrueba;
                        opciones.DefaultScheme = EsquemaPrueba;
                    })
                    .AddScheme<AuthenticationSchemeOptions, ManejadorAutenticacionPrueba>(
                        EsquemaPrueba,
                        _ => { });
            });
        });
    }

    private sealed class ManejadorAutenticacionPrueba : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        public ManejadorAutenticacionPrueba(
            IOptionsMonitor<AuthenticationSchemeOptions> options,
            ILoggerFactory logger,
            UrlEncoder encoder)
            : base(options, logger, encoder)
        {
        }

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var tieneSub = Request.Headers.TryGetValue(HeaderSub, out var valoresSub);
            var tieneRol = Request.Headers.ContainsKey(HeaderRol);
            var tieneScope = Request.Headers.ContainsKey(HeaderScope);
            var tieneScp = Request.Headers.ContainsKey(HeaderScp);
            var tienePermiso = Request.Headers.ContainsKey(HeaderPermiso);

            if (!tieneSub && !tieneRol && !tieneScope && !tieneScp && !tienePermiso)
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var claims = new List<Claim>();
            if (tieneSub)
            {
                claims.Add(new Claim("sub", valoresSub.FirstOrDefault() ?? string.Empty));
            }

            if (Request.Headers.TryGetValue(HeaderRol, out var valoresRol))
            {
                foreach (var rol in valoresRol.Where(valor => !string.IsNullOrWhiteSpace(valor)))
                {
                    claims.Add(new Claim("roles", rol!));
                }
            }

            if (Request.Headers.TryGetValue(HeaderScope, out var valoresScope))
            {
                foreach (var scope in valoresScope.Where(valor => !string.IsNullOrWhiteSpace(valor)))
                {
                    claims.Add(new Claim("scope", scope!));
                }
            }

            if (Request.Headers.TryGetValue(HeaderScp, out var valoresScp))
            {
                foreach (var scp in valoresScp.Where(valor => !string.IsNullOrWhiteSpace(valor)))
                {
                    claims.Add(new Claim("scp", scp!));
                }
            }

            if (Request.Headers.TryGetValue(HeaderPermiso, out var valoresPermiso))
            {
                foreach (var permiso in valoresPermiso.Where(valor => !string.IsNullOrWhiteSpace(valor)))
                {
                    claims.Add(new Claim("permissions", permiso!));
                }
            }

            var identidad = new ClaimsIdentity(claims, EsquemaPrueba, "sub", "roles");
            return Task.FromResult(AuthenticateResult.Success(
                new AuthenticationTicket(new ClaimsPrincipal(identidad), EsquemaPrueba)));
        }
    }
}
