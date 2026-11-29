using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Ascenso.Postulaciones.Api.Seguridad;
using Ascenso.Postulaciones.Application.Auditoria.Interfaces;
using Ascenso.Postulaciones.Application.Rubricas.Comandos.ClonarRubrica;
using Ascenso.Postulaciones.Application.Rubricas.DTOs;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Rubricas.Agregados;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Ascenso.Postulaciones.IntegrationTests.Controllers;

public sealed class RubricasControllerTests : IClassFixture<WebApplicationFactory<Program>>
{
    private const string EsquemaPrueba = "TestJwt";
    private const string HeaderSub = "X-Test-Sub";
    private const string HeaderRol = "X-Test-Rol";
    private const string RolCoordinador = "COORDINADOR_PROGRAMA";
    private const string RolAdminFinanciero = "ADMIN_FINANCIERO";
    private const string RolMiembroComite = "MIEMBRO_COMITE";

    private readonly WebApplicationFactory<Program> _fabricaBase;

    public RubricasControllerTests(WebApplicationFactory<Program> fabricaBase)
    {
        _fabricaBase = fabricaBase;
    }

    [Fact]
    public async Task Debe_Retornar201CreatedYLocation_Cuando_CrearRubricaEsValida()
    {
        var usuarioId = Guid.NewGuid();
        var programaId = Guid.NewGuid();
        var convocatoriaId = Guid.NewGuid();
        var repo = Substitute.For<IRubricaRepository>();
        var uow = Substitute.For<IUnitOfWork>();

        repo.ExistePorProgramaYConvocatoriaAsync(programaId, convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(false);

        using var fabrica = CrearFabrica(repo, uow);
        using var cliente = CrearClienteAutenticado(fabrica, usuarioId, RolCoordinador);

        var respuesta = await cliente.PostAsJsonAsync(
            "/api/v1/rubricas",
            new
            {
                programaBecaId = programaId,
                convocatoriaId,
                nombre = "Rúbrica Beca Excelencia 2026-II"
            });

        respuesta.StatusCode.Should().Be(HttpStatusCode.Created);
        respuesta.Headers.Location.Should().NotBeNull();

        var dto = await respuesta.Content.ReadFromJsonAsync<RubricaDto>();
        dto.Should().NotBeNull();
        dto!.ProgramaBecaId.Should().Be(programaId);
        dto.ConvocatoriaId.Should().Be(convocatoriaId);
        dto.Nombre.Should().Be("Rúbrica Beca Excelencia 2026-II");
        dto.Estado.Should().Be("BORRADOR");
        dto.Criterios.Should().BeEmpty();
        dto.SumaPesos.Should().Be(0.00m);
        dto.DiferenciaPara100.Should().Be(100.00m);
        respuesta.Headers.Location!.ToString().Should().Contain($"/api/v1/rubricas/{dto.Id}");
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Debe_Retornar400BadRequest_Cuando_CrearRubricaEsInvalida()
    {
        using var fabrica = CrearFabrica();
        using var cliente = CrearClienteAutenticado(fabrica, Guid.NewGuid(), RolCoordinador);

        var respuesta = await cliente.PostAsJsonAsync(
            "/api/v1/rubricas",
            new
            {
                programaBecaId = Guid.Empty,
                convocatoriaId = Guid.Empty,
                nombre = ""
            });

        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Debe_Retornar401Unauthorized_Cuando_CrearRubricaNoTieneToken()
    {
        using var fabrica = CrearFabrica();
        using var cliente = fabrica.CreateClient();

        var respuesta = await cliente.PostAsJsonAsync(
            "/api/v1/rubricas",
            new
            {
                programaBecaId = Guid.NewGuid(),
                convocatoriaId = Guid.NewGuid(),
                nombre = "Rúbrica"
            });

        respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData(RolAdminFinanciero)]
    [InlineData(RolMiembroComite)]
    public async Task Debe_Retornar403ConPermisoDenegado_Cuando_CrearRubricaConRolNoAutorizado(string rol)
    {
        using var fabrica = CrearFabrica();
        using var cliente = CrearClienteAutenticado(fabrica, Guid.NewGuid(), rol);

        var respuesta = await cliente.PostAsJsonAsync(
            "/api/v1/rubricas",
            new
            {
                programaBecaId = Guid.NewGuid(),
                convocatoriaId = Guid.NewGuid(),
                nombre = "Rúbrica"
            });

        await VerificarPermisoDenegadoAsync(respuesta);
    }

    [Fact]
    public async Task Debe_Retornar409ConflictConRubricaDuplicada_Cuando_YaExisteRubricaParaProgramaYConvocatoria()
    {
        var programaId = Guid.NewGuid();
        var convocatoriaId = Guid.NewGuid();
        var repo = Substitute.For<IRubricaRepository>();
        repo.ExistePorProgramaYConvocatoriaAsync(programaId, convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(true);

        using var fabrica = CrearFabrica(repo);
        using var cliente = CrearClienteAutenticado(fabrica, Guid.NewGuid(), RolCoordinador);

        var respuesta = await cliente.PostAsJsonAsync(
            "/api/v1/rubricas",
            new
            {
                programaBecaId = programaId,
                convocatoriaId,
                nombre = "Rúbrica Duplicada"
            });

        respuesta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await VerificarCodigoErrorAsync(respuesta, RubricaDuplicadaException.CodigoError);
    }

    [Fact]
    public async Task Debe_Retornar200Ok_Cuando_ObtenerRubricaExiste()
    {
        var usuarioId = Guid.NewGuid();
        var rubrica = CrearRubricaConCriterios(usuarioId, ("Mérito académico", 60.00m), ("Situación socioeconómica", 30.50m));
        var repo = Substitute.For<IRubricaRepository>();
        repo.ObtenerPorIdAsync(rubrica.Id, Arg.Any<CancellationToken>())
            .Returns(rubrica);

        using var fabrica = CrearFabrica(repo);
        using var cliente = CrearClienteAutenticado(fabrica, usuarioId, RolCoordinador);

        var respuesta = await cliente.GetAsync($"/api/v1/rubricas/{rubrica.Id}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var dto = await respuesta.Content.ReadFromJsonAsync<RubricaDto>();
        dto.Should().NotBeNull();
        dto!.Id.Should().Be(rubrica.Id);
        dto.Estado.Should().Be("BORRADOR");
        dto.SoloLectura.Should().BeFalse();
        dto.MotivoBloqueo.Should().BeNull();
        dto.FechaBloqueo.Should().BeNull();
        dto.Criterios.Should().HaveCount(2);
        dto.SumaPesos.Should().Be(90.50m);
        dto.DiferenciaPara100.Should().Be(9.50m);
    }

    [Fact]
    public async Task Debe_RetornarSoloLecturaMotivoYFechaBloqueo_Cuando_ObtenerRubricaEnBorradorPublicadaYBloqueada()
    {
        var usuarioId = Guid.NewGuid();
        var rubricaBorrador = CrearRubricaConCriterios(usuarioId, ("Criterio 1", 50.00m));
        var rubricaPublicada = CrearRubricaPublicada(usuarioId);
        var fechaBloqueo = new DateTimeOffset(2026, 11, 22, 16, 30, 0, TimeSpan.Zero);
        var rubricaBloqueada = CrearRubricaBloqueada(
            usuarioId,
            MotivoBloqueoRubrica.PrimeraCalificacion,
            fechaBloqueo);

        var repo = Substitute.For<IRubricaRepository>();
        repo.ObtenerPorIdAsync(rubricaBorrador.Id, Arg.Any<CancellationToken>()).Returns(rubricaBorrador);
        repo.ObtenerPorIdAsync(rubricaPublicada.Id, Arg.Any<CancellationToken>()).Returns(rubricaPublicada);
        repo.ObtenerPorIdAsync(rubricaBloqueada.Id, Arg.Any<CancellationToken>()).Returns(rubricaBloqueada);

        using var fabrica = CrearFabrica(repo);
        using var cliente = CrearClienteAutenticado(fabrica, usuarioId, RolCoordinador);

        var respBorrador = await cliente.GetAsync($"/api/v1/rubricas/{rubricaBorrador.Id}");
        respBorrador.StatusCode.Should().Be(HttpStatusCode.OK);
        var dtoBorrador = await respBorrador.Content.ReadFromJsonAsync<RubricaDto>();
        dtoBorrador!.Estado.Should().Be("BORRADOR");
        dtoBorrador.SoloLectura.Should().BeFalse();
        dtoBorrador.MotivoBloqueo.Should().BeNull();
        dtoBorrador.FechaBloqueo.Should().BeNull();

        var respPublicada = await cliente.GetAsync($"/api/v1/rubricas/{rubricaPublicada.Id}");
        respPublicada.StatusCode.Should().Be(HttpStatusCode.OK);
        var dtoPublicada = await respPublicada.Content.ReadFromJsonAsync<RubricaDto>();
        dtoPublicada!.Estado.Should().Be("PUBLICADA");
        dtoPublicada.SoloLectura.Should().BeTrue();
        dtoPublicada.MotivoBloqueo.Should().BeNull();
        dtoPublicada.FechaBloqueo.Should().BeNull();

        var respBloqueada = await cliente.GetAsync($"/api/v1/rubricas/{rubricaBloqueada.Id}");
        respBloqueada.StatusCode.Should().Be(HttpStatusCode.OK);
        var dtoBloqueada = await respBloqueada.Content.ReadFromJsonAsync<RubricaDto>();
        dtoBloqueada!.Estado.Should().Be("BLOQUEADA");
        dtoBloqueada.SoloLectura.Should().BeTrue();
        dtoBloqueada.MotivoBloqueo.Should().Be("PRIMERA_CALIFICACION");
        dtoBloqueada.FechaBloqueo.Should().Be(fechaBloqueo);
    }

    [Fact]
    public async Task Debe_PermitirLectura200AMiembroComiteDeRubricaBloqueadaYRechazar403EnEscritura()
    {
        var usuarioId = Guid.NewGuid();
        var fechaBloqueo = new DateTimeOffset(2026, 11, 22, 17, 0, 0, TimeSpan.Zero);
        var rubrica = CrearRubricaBloqueada(
            usuarioId,
            MotivoBloqueoRubrica.InicioEvaluacion,
            fechaBloqueo);
        var criterioId = rubrica.Criterios.First().Id;

        var repo = Substitute.For<IRubricaRepository>();
        repo.ObtenerPorIdAsync(rubrica.Id, Arg.Any<CancellationToken>()).Returns(rubrica);

        using var fabrica = CrearFabrica(repo);
        using var cliente = CrearClienteAutenticado(fabrica, usuarioId, RolMiembroComite);

        var respLectura = await cliente.GetAsync($"/api/v1/rubricas/{rubrica.Id}");
        respLectura.StatusCode.Should().Be(HttpStatusCode.OK);
        var dto = await respLectura.Content.ReadFromJsonAsync<RubricaDto>();
        dto!.Estado.Should().Be("BLOQUEADA");
        dto.SoloLectura.Should().BeTrue();
        dto.MotivoBloqueo.Should().Be("INICIO_EVALUACION");
        dto.FechaBloqueo.Should().Be(fechaBloqueo);

        await VerificarPermisoDenegadoAsync(await cliente.PostAsJsonAsync(
            "/api/v1/rubricas",
            new { programaBecaId = Guid.NewGuid(), convocatoriaId = Guid.NewGuid(), nombre = "Nueva" }));
        await VerificarPermisoDenegadoAsync(await cliente.PostAsJsonAsync(
            $"/api/v1/rubricas/{rubrica.Id}/criterios",
            CrearPayloadCriterioValido()));
        await VerificarPermisoDenegadoAsync(await cliente.PutAsJsonAsync(
            $"/api/v1/rubricas/{rubrica.Id}/criterios/{criterioId}",
            CrearPayloadCriterioValido()));
        await VerificarPermisoDenegadoAsync(await cliente.DeleteAsync(
            $"/api/v1/rubricas/{rubrica.Id}/criterios/{criterioId}"));
        await VerificarPermisoDenegadoAsync(await cliente.PostAsync(
            $"/api/v1/rubricas/{rubrica.Id}/publicar",
            content: null));
    }

    [Fact]
    public async Task Debe_Retornar409RubricaBloqueadaConFechaYMotivo_Cuando_SeModificaRubricaBloqueada()
    {
        var usuarioId = Guid.NewGuid();
        var fechaBloqueo = new DateTimeOffset(2026, 11, 22, 18, 15, 30, TimeSpan.Zero);
        var rubrica = CrearRubricaBloqueada(
            usuarioId,
            MotivoBloqueoRubrica.InicioEvaluacion,
            fechaBloqueo);
        var criterioId = rubrica.Criterios.First().Id;

        var repo = Substitute.For<IRubricaRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        repo.ObtenerParaActualizarPorIdAsync(rubrica.Id, Arg.Any<CancellationToken>()).Returns(rubrica);

        using var fabrica = CrearFabrica(repo, uow);
        using var cliente = CrearClienteAutenticado(fabrica, usuarioId, RolCoordinador);

        var respuestas = new[]
        {
            await cliente.PostAsJsonAsync($"/api/v1/rubricas/{rubrica.Id}/criterios", CrearPayloadCriterioValido()),
            await cliente.PutAsJsonAsync($"/api/v1/rubricas/{rubrica.Id}/criterios/{criterioId}", CrearPayloadCriterioValido()),
            await cliente.DeleteAsync($"/api/v1/rubricas/{rubrica.Id}/criterios/{criterioId}"),
            await cliente.PostAsync($"/api/v1/rubricas/{rubrica.Id}/publicar", content: null)
        };

        foreach (var respuesta in respuestas)
        {
            respuesta.StatusCode.Should().Be(HttpStatusCode.Conflict);
            using var documento = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
            documento.RootElement.GetProperty("codigo").GetString()
                .Should().Be(RubricaBloqueadaException.CodigoError);
            var detalle = documento.RootElement.GetProperty("detail").GetString();
            detalle.Should().Contain("2026-11-22 18:15:30 UTC");
            detalle.Should().Contain("inicio de la etapa de evaluación");
        }

        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Debe_NoExistirRutaHttpDeBloqueo_Cuando_SeIntentaBloquearPorLaApi()
    {
        using var fabrica = CrearFabrica();
        using var cliente = CrearClienteAutenticado(fabrica, Guid.NewGuid(), RolCoordinador);
        var id = Guid.NewGuid();

        var postBloquear = await cliente.PostAsync($"/api/v1/rubricas/{id}/bloquear", content: null);
        var putBloquear = await cliente.PutAsync($"/api/v1/rubricas/{id}/bloquear", content: null);

        postBloquear.StatusCode.Should().Be(HttpStatusCode.NotFound);
        putBloquear.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Debe_Retornar401Unauthorized_Cuando_ObtenerRubricaNoTieneToken()
    {
        using var fabrica = CrearFabrica();
        using var cliente = fabrica.CreateClient();

        var respuesta = await cliente.GetAsync($"/api/v1/rubricas/{Guid.NewGuid()}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData(RolAdminFinanciero)]
    public async Task Debe_Retornar403ConPermisoDenegado_Cuando_ObtenerRubricaConRolNoAutorizado(string rol)
    {
        using var fabrica = CrearFabrica();
        using var cliente = CrearClienteAutenticado(fabrica, Guid.NewGuid(), rol);

        var respuesta = await cliente.GetAsync($"/api/v1/rubricas/{Guid.NewGuid()}");

        await VerificarPermisoDenegadoAsync(respuesta);
    }

    [Fact]
    public async Task Debe_Retornar404NotFound_Cuando_ObtenerRubricaNoExiste()
    {
        var repo = Substitute.For<IRubricaRepository>();
        repo.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns((RubricaEvaluacion?)null);

        using var fabrica = CrearFabrica(repo);
        using var cliente = CrearClienteAutenticado(fabrica, Guid.NewGuid(), RolCoordinador);

        var respuesta = await cliente.GetAsync($"/api/v1/rubricas/{Guid.NewGuid()}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await VerificarCodigoErrorAsync(respuesta, RubricaNoEncontradaException.CodigoError);
    }

    [Fact]
    public async Task Debe_Retornar201Created_Cuando_AgregarCriterioEsValido()
    {
        var usuarioId = Guid.NewGuid();
        var rubrica = CrearRubricaConCriterios(usuarioId);
        var repo = Substitute.For<IRubricaRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        repo.ObtenerParaActualizarPorIdAsync(rubrica.Id, Arg.Any<CancellationToken>())
            .Returns(rubrica);

        using var fabrica = CrearFabrica(repo, uow);
        using var cliente = CrearClienteAutenticado(fabrica, usuarioId, RolCoordinador);

        var respuesta = await cliente.PostAsJsonAsync(
            $"/api/v1/rubricas/{rubrica.Id}/criterios",
            new
            {
                nombre = "Mérito académico",
                descripcion = "Promedio ponderado histórico",
                pesoPorcentual = 30.50m,
                puntajeMinimo = 0.00m,
                puntajeMaximo = 10.00m
            });

        respuesta.StatusCode.Should().Be(HttpStatusCode.Created);
        var dto = await respuesta.Content.ReadFromJsonAsync<RubricaDto>();
        dto.Should().NotBeNull();
        dto!.Criterios.Should().ContainSingle();
        dto.Criterios[0].Nombre.Should().Be("Mérito académico");
        dto.Criterios[0].Orden.Should().Be(1);
        dto.SumaPesos.Should().Be(30.50m);
        dto.DiferenciaPara100.Should().Be(69.50m);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Debe_Retornar400BadRequest_Cuando_AgregarCriterioEsInvalido()
    {
        using var fabrica = CrearFabrica();
        using var cliente = CrearClienteAutenticado(fabrica, Guid.NewGuid(), RolCoordinador);

        var respuesta = await cliente.PostAsJsonAsync(
            $"/api/v1/rubricas/{Guid.NewGuid()}/criterios",
            new
            {
                nombre = "",
                descripcion = "",
                pesoPorcentual = 0m,
                puntajeMinimo = 10m,
                puntajeMaximo = 5m
            });

        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Debe_Retornar401Unauthorized_Cuando_AgregarCriterioNoTieneToken()
    {
        using var fabrica = CrearFabrica();
        using var cliente = fabrica.CreateClient();

        var respuesta = await cliente.PostAsJsonAsync(
            $"/api/v1/rubricas/{Guid.NewGuid()}/criterios",
            CrearPayloadCriterioValido());

        respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData(RolAdminFinanciero)]
    [InlineData(RolMiembroComite)]
    public async Task Debe_Retornar403ConPermisoDenegado_Cuando_AgregarCriterioConRolNoAutorizado(string rol)
    {
        using var fabrica = CrearFabrica();
        using var cliente = CrearClienteAutenticado(fabrica, Guid.NewGuid(), rol);

        var respuesta = await cliente.PostAsJsonAsync(
            $"/api/v1/rubricas/{Guid.NewGuid()}/criterios",
            CrearPayloadCriterioValido());

        await VerificarPermisoDenegadoAsync(respuesta);
    }

    [Fact]
    public async Task Debe_Retornar404NotFound_Cuando_AgregarCriterioARubricaInexistente()
    {
        var repo = Substitute.For<IRubricaRepository>();
        repo.ObtenerParaActualizarPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns((RubricaEvaluacion?)null);

        using var fabrica = CrearFabrica(repo);
        using var cliente = CrearClienteAutenticado(fabrica, Guid.NewGuid(), RolCoordinador);

        var respuesta = await cliente.PostAsJsonAsync(
            $"/api/v1/rubricas/{Guid.NewGuid()}/criterios",
            CrearPayloadCriterioValido());

        respuesta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await VerificarCodigoErrorAsync(respuesta, RubricaNoEncontradaException.CodigoError);
    }

    [Fact]
    public async Task Debe_Retornar409ConflictConRubricaBloqueada_Cuando_AgregarCriterioARubricaPublicada()
    {
        var usuarioId = Guid.NewGuid();
        var rubrica = CrearRubricaPublicada(usuarioId);
        var repo = Substitute.For<IRubricaRepository>();
        repo.ObtenerParaActualizarPorIdAsync(rubrica.Id, Arg.Any<CancellationToken>())
            .Returns(rubrica);

        using var fabrica = CrearFabrica(repo);
        using var cliente = CrearClienteAutenticado(fabrica, usuarioId, RolCoordinador);

        var respuesta = await cliente.PostAsJsonAsync(
            $"/api/v1/rubricas/{rubrica.Id}/criterios",
            CrearPayloadCriterioValido());

        respuesta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await VerificarCodigoErrorAsync(respuesta, RubricaBloqueadaException.CodigoError);
    }

    [Fact]
    public async Task Debe_Retornar200Ok_Cuando_EditarCriterioEsValido()
    {
        var usuarioId = Guid.NewGuid();
        var rubrica = CrearRubricaConCriterios(usuarioId, ("Criterio inicial", 30.00m));
        var criterioId = rubrica.Criterios.Single().Id;
        var repo = Substitute.For<IRubricaRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        repo.ObtenerParaActualizarPorIdAsync(rubrica.Id, Arg.Any<CancellationToken>())
            .Returns(rubrica);

        using var fabrica = CrearFabrica(repo, uow);
        using var cliente = CrearClienteAutenticado(fabrica, usuarioId, RolCoordinador);

        var respuesta = await cliente.PutAsJsonAsync(
            $"/api/v1/rubricas/{rubrica.Id}/criterios/{criterioId}",
            new
            {
                nombre = "Criterio editado",
                descripcion = "Descripción editada",
                pesoPorcentual = 45.25m,
                puntajeMinimo = 1.00m,
                puntajeMaximo = 15.00m
            });

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var dto = await respuesta.Content.ReadFromJsonAsync<RubricaDto>();
        dto.Should().NotBeNull();
        dto!.Criterios.Should().ContainSingle();
        dto.Criterios[0].Nombre.Should().Be("Criterio editado");
        dto.Criterios[0].PesoPorcentual.Should().Be(45.25m);
        dto.SumaPesos.Should().Be(45.25m);
        dto.DiferenciaPara100.Should().Be(54.75m);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Debe_Retornar400BadRequest_Cuando_EditarCriterioEsInvalido()
    {
        using var fabrica = CrearFabrica();
        using var cliente = CrearClienteAutenticado(fabrica, Guid.NewGuid(), RolCoordinador);

        var respuesta = await cliente.PutAsJsonAsync(
            $"/api/v1/rubricas/{Guid.NewGuid()}/criterios/{Guid.NewGuid()}",
            new
            {
                nombre = "",
                descripcion = "",
                pesoPorcentual = 150m,
                puntajeMinimo = -1m,
                puntajeMaximo = 10m
            });

        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Debe_Retornar401Unauthorized_Cuando_EditarCriterioNoTieneToken()
    {
        using var fabrica = CrearFabrica();
        using var cliente = fabrica.CreateClient();

        var respuesta = await cliente.PutAsJsonAsync(
            $"/api/v1/rubricas/{Guid.NewGuid()}/criterios/{Guid.NewGuid()}",
            CrearPayloadCriterioValido());

        respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData(RolAdminFinanciero)]
    [InlineData(RolMiembroComite)]
    public async Task Debe_Retornar403ConPermisoDenegado_Cuando_EditarCriterioConRolNoAutorizado(string rol)
    {
        using var fabrica = CrearFabrica();
        using var cliente = CrearClienteAutenticado(fabrica, Guid.NewGuid(), rol);

        var respuesta = await cliente.PutAsJsonAsync(
            $"/api/v1/rubricas/{Guid.NewGuid()}/criterios/{Guid.NewGuid()}",
            CrearPayloadCriterioValido());

        await VerificarPermisoDenegadoAsync(respuesta);
    }

    [Fact]
    public async Task Debe_Retornar404NotFound_Cuando_EditarCriterioInexistente()
    {
        var usuarioId = Guid.NewGuid();
        var rubrica = CrearRubricaConCriterios(usuarioId, ("Criterio inicial", 30.00m));
        var repo = Substitute.For<IRubricaRepository>();
        repo.ObtenerParaActualizarPorIdAsync(rubrica.Id, Arg.Any<CancellationToken>())
            .Returns(rubrica);

        using var fabrica = CrearFabrica(repo);
        using var cliente = CrearClienteAutenticado(fabrica, usuarioId, RolCoordinador);

        var respuesta = await cliente.PutAsJsonAsync(
            $"/api/v1/rubricas/{rubrica.Id}/criterios/{Guid.NewGuid()}",
            CrearPayloadCriterioValido());

        respuesta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await VerificarCodigoErrorAsync(respuesta, CriterioNoEncontradoException.CodigoError);
    }

    [Fact]
    public async Task Debe_Retornar409ConflictConRubricaBloqueada_Cuando_EditarCriterioEnRubricaPublicada()
    {
        var usuarioId = Guid.NewGuid();
        var rubrica = CrearRubricaPublicada(usuarioId);
        var criterioId = rubrica.Criterios.First().Id;
        var repo = Substitute.For<IRubricaRepository>();
        repo.ObtenerParaActualizarPorIdAsync(rubrica.Id, Arg.Any<CancellationToken>())
            .Returns(rubrica);

        using var fabrica = CrearFabrica(repo);
        using var cliente = CrearClienteAutenticado(fabrica, usuarioId, RolCoordinador);

        var respuesta = await cliente.PutAsJsonAsync(
            $"/api/v1/rubricas/{rubrica.Id}/criterios/{criterioId}",
            CrearPayloadCriterioValido());

        respuesta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await VerificarCodigoErrorAsync(respuesta, RubricaBloqueadaException.CodigoError);
    }

    [Fact]
    public async Task Debe_Retornar200Ok_Cuando_EliminarCriterioEsValido()
    {
        var usuarioId = Guid.NewGuid();
        var rubrica = CrearRubricaConCriterios(usuarioId, ("Criterio 1", 60.00m), ("Criterio 2", 30.00m));
        var criterioId = rubrica.Criterios.First().Id;
        var repo = Substitute.For<IRubricaRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        repo.ObtenerParaActualizarPorIdAsync(rubrica.Id, Arg.Any<CancellationToken>())
            .Returns(rubrica);

        using var fabrica = CrearFabrica(repo, uow);
        using var cliente = CrearClienteAutenticado(fabrica, usuarioId, RolCoordinador);

        var respuesta = await cliente.DeleteAsync($"/api/v1/rubricas/{rubrica.Id}/criterios/{criterioId}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var dto = await respuesta.Content.ReadFromJsonAsync<RubricaDto>();
        dto.Should().NotBeNull();
        dto!.Criterios.Should().ContainSingle();
        dto.SumaPesos.Should().Be(30.00m);
        dto.DiferenciaPara100.Should().Be(70.00m);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Debe_Retornar401Unauthorized_Cuando_EliminarCriterioNoTieneToken()
    {
        using var fabrica = CrearFabrica();
        using var cliente = fabrica.CreateClient();

        var respuesta = await cliente.DeleteAsync($"/api/v1/rubricas/{Guid.NewGuid()}/criterios/{Guid.NewGuid()}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData(RolAdminFinanciero)]
    [InlineData(RolMiembroComite)]
    public async Task Debe_Retornar403ConPermisoDenegado_Cuando_EliminarCriterioConRolNoAutorizado(string rol)
    {
        using var fabrica = CrearFabrica();
        using var cliente = CrearClienteAutenticado(fabrica, Guid.NewGuid(), rol);

        var respuesta = await cliente.DeleteAsync($"/api/v1/rubricas/{Guid.NewGuid()}/criterios/{Guid.NewGuid()}");

        await VerificarPermisoDenegadoAsync(respuesta);
    }

    [Fact]
    public async Task Debe_Retornar404NotFound_Cuando_EliminarCriterioInexistente()
    {
        var usuarioId = Guid.NewGuid();
        var rubrica = CrearRubricaConCriterios(usuarioId, ("Criterio 1", 60.00m));
        var repo = Substitute.For<IRubricaRepository>();
        repo.ObtenerParaActualizarPorIdAsync(rubrica.Id, Arg.Any<CancellationToken>())
            .Returns(rubrica);

        using var fabrica = CrearFabrica(repo);
        using var cliente = CrearClienteAutenticado(fabrica, usuarioId, RolCoordinador);

        var respuesta = await cliente.DeleteAsync($"/api/v1/rubricas/{rubrica.Id}/criterios/{Guid.NewGuid()}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await VerificarCodigoErrorAsync(respuesta, CriterioNoEncontradoException.CodigoError);
    }

    [Fact]
    public async Task Debe_Retornar409ConflictConRubricaBloqueada_Cuando_EliminarCriterioEnRubricaPublicada()
    {
        var usuarioId = Guid.NewGuid();
        var rubrica = CrearRubricaPublicada(usuarioId);
        var criterioId = rubrica.Criterios.First().Id;
        var repo = Substitute.For<IRubricaRepository>();
        repo.ObtenerParaActualizarPorIdAsync(rubrica.Id, Arg.Any<CancellationToken>())
            .Returns(rubrica);

        using var fabrica = CrearFabrica(repo);
        using var cliente = CrearClienteAutenticado(fabrica, usuarioId, RolCoordinador);

        var respuesta = await cliente.DeleteAsync($"/api/v1/rubricas/{rubrica.Id}/criterios/{criterioId}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await VerificarCodigoErrorAsync(respuesta, RubricaBloqueadaException.CodigoError);
    }

    [Fact]
    public async Task Debe_Retornar200Ok_Cuando_PublicarRubricaEsValido()
    {
        var usuarioId = Guid.NewGuid();
        var rubrica = CrearRubricaConCriterios(
            usuarioId,
            ("Criterio 1", 33.33m),
            ("Criterio 2", 33.33m),
            ("Criterio 3", 33.34m));
        var repo = Substitute.For<IRubricaRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        repo.ObtenerParaActualizarPorIdAsync(rubrica.Id, Arg.Any<CancellationToken>())
            .Returns(rubrica);

        using var fabrica = CrearFabrica(repo, uow);
        using var cliente = CrearClienteAutenticado(fabrica, usuarioId, RolCoordinador);

        var respuesta = await cliente.PostAsync($"/api/v1/rubricas/{rubrica.Id}/publicar", content: null);

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var dto = await respuesta.Content.ReadFromJsonAsync<RubricaDto>();
        dto.Should().NotBeNull();
        dto!.Estado.Should().Be("PUBLICADA");
        dto.FechaPublicacion.Should().NotBeNull();
        dto.SumaPesos.Should().Be(100.00m);
        dto.DiferenciaPara100.Should().Be(0.00m);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Debe_Retornar401Unauthorized_Cuando_PublicarRubricaNoTieneToken()
    {
        using var fabrica = CrearFabrica();
        using var cliente = fabrica.CreateClient();

        var respuesta = await cliente.PostAsync($"/api/v1/rubricas/{Guid.NewGuid()}/publicar", content: null);

        respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData(RolAdminFinanciero)]
    [InlineData(RolMiembroComite)]
    public async Task Debe_Retornar403ConPermisoDenegado_Cuando_PublicarRubricaConRolNoAutorizado(string rol)
    {
        using var fabrica = CrearFabrica();
        using var cliente = CrearClienteAutenticado(fabrica, Guid.NewGuid(), rol);

        var respuesta = await cliente.PostAsync($"/api/v1/rubricas/{Guid.NewGuid()}/publicar", content: null);

        await VerificarPermisoDenegadoAsync(respuesta);
    }

    [Fact]
    public async Task Debe_Retornar404NotFound_Cuando_PublicarRubricaInexistente()
    {
        var repo = Substitute.For<IRubricaRepository>();
        repo.ObtenerParaActualizarPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns((RubricaEvaluacion?)null);

        using var fabrica = CrearFabrica(repo);
        using var cliente = CrearClienteAutenticado(fabrica, Guid.NewGuid(), RolCoordinador);

        var respuesta = await cliente.PostAsync($"/api/v1/rubricas/{Guid.NewGuid()}/publicar", content: null);

        respuesta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await VerificarCodigoErrorAsync(respuesta, RubricaNoEncontradaException.CodigoError);
    }

    [Fact]
    public async Task Debe_Retornar409ConflictConRubricaBloqueada_Cuando_PublicarRubricaYaPublicada()
    {
        var usuarioId = Guid.NewGuid();
        var rubrica = CrearRubricaPublicada(usuarioId);
        var repo = Substitute.For<IRubricaRepository>();
        repo.ObtenerParaActualizarPorIdAsync(rubrica.Id, Arg.Any<CancellationToken>())
            .Returns(rubrica);

        using var fabrica = CrearFabrica(repo);
        using var cliente = CrearClienteAutenticado(fabrica, usuarioId, RolCoordinador);

        var respuesta = await cliente.PostAsync($"/api/v1/rubricas/{rubrica.Id}/publicar", content: null);

        respuesta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await VerificarCodigoErrorAsync(respuesta, RubricaBloqueadaException.CodigoError);
    }

    [Fact]
    public async Task Debe_Retornar422UnprocessableEntityConPesosInvalidos_Cuando_PublicarRubricaNoSuma100()
    {
        var usuarioId = Guid.NewGuid();
        var rubrica = CrearRubricaConCriterios(usuarioId, ("Criterio 1", 99.99m));
        var repo = Substitute.For<IRubricaRepository>();
        repo.ObtenerParaActualizarPorIdAsync(rubrica.Id, Arg.Any<CancellationToken>())
            .Returns(rubrica);

        using var fabrica = CrearFabrica(repo);
        using var cliente = CrearClienteAutenticado(fabrica, usuarioId, RolCoordinador);

        var respuesta = await cliente.PostAsync($"/api/v1/rubricas/{rubrica.Id}/publicar", content: null);

        respuesta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using var documento = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        documento.RootElement.GetProperty("codigo").GetString()
            .Should().Be(PesosInvalidosException.CodigoError);
        documento.RootElement.GetProperty("detail").GetString()
            .Should().Contain("faltan 0.01");
    }

    [Fact]
    public async Task Debe_Retornar201CreatedYLocation_Cuando_SeClonaRubricaPublicadaEnElMismoPrograma()
    {
        var usuarioId = Guid.NewGuid();
        var convocatoriaDestinoId = Guid.NewGuid();
        var rubricaOrigen = CrearRubricaConCriterios(
            usuarioId,
            ("Mérito académico", 60.00m),
            ("Situación socioeconómica", 40.00m));
        rubricaOrigen.Publicar(new DateTimeOffset(2026, 11, 22, 14, 0, 0, TimeSpan.Zero), usuarioId);

        var repo = Substitute.For<IRubricaRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        repo.ObtenerPorIdAsync(rubricaOrigen.Id, Arg.Any<CancellationToken>())
            .Returns(rubricaOrigen);
        repo.ExistePorProgramaYConvocatoriaAsync(rubricaOrigen.ProgramaBecaId, convocatoriaDestinoId, Arg.Any<CancellationToken>())
            .Returns(false);

        using var fabrica = CrearFabrica(repo, uow);
        using var cliente = CrearClienteAutenticado(fabrica, usuarioId, RolCoordinador);

        var respuesta = await cliente.PostAsJsonAsync(
            $"/api/v1/rubricas/{rubricaOrigen.Id}/clonar",
            new { convocatoriaDestinoId });

        respuesta.StatusCode.Should().Be(HttpStatusCode.Created);
        respuesta.Headers.Location.Should().NotBeNull();

        var dto = await respuesta.Content.ReadFromJsonAsync<RubricaDto>();
        dto.Should().NotBeNull();
        dto!.Id.Should().NotBe(rubricaOrigen.Id);
        dto.ProgramaBecaId.Should().Be(rubricaOrigen.ProgramaBecaId);
        dto.ConvocatoriaId.Should().Be(convocatoriaDestinoId);
        dto.Nombre.Should().Be(rubricaOrigen.Nombre);
        dto.Estado.Should().Be("BORRADOR");
        dto.SoloLectura.Should().BeFalse();
        dto.RubricaOrigenClonadaId.Should().Be(rubricaOrigen.Id);
        dto.FechaPublicacion.Should().BeNull();
        dto.MotivoBloqueo.Should().BeNull();
        dto.FechaBloqueo.Should().BeNull();
        dto.SumaPesos.Should().Be(100.00m);
        dto.DiferenciaPara100.Should().Be(0.00m);
        dto.Criterios.Should().HaveCount(2);
        dto.Criterios.Select(c => c.Id).Should().NotIntersectWith(rubricaOrigen.Criterios.Select(c => c.Id));
        dto.Criterios.Select(c => (c.Nombre, c.PesoPorcentual, c.Orden))
            .Should().Equal(rubricaOrigen.Criterios.OrderBy(c => c.Orden).Select(c => (c.Nombre, c.PesoPorcentual, c.Orden)));
        respuesta.Headers.Location!.ToString().Should().Contain($"/api/v1/rubricas/{dto.Id}");
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Debe_Retornar201CreatedConDestinoYNombrePersonalizado_Cuando_SeClonaRubricaBloqueada()
    {
        var usuarioId = Guid.NewGuid();
        var programaDestinoId = Guid.NewGuid();
        var convocatoriaDestinoId = Guid.NewGuid();
        var fechaBloqueo = new DateTimeOffset(2026, 11, 22, 16, 0, 0, TimeSpan.Zero);
        var rubricaOrigen = CrearRubricaBloqueada(usuarioId, MotivoBloqueoRubrica.PrimeraCalificacion, fechaBloqueo);

        var repo = Substitute.For<IRubricaRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        repo.ObtenerPorIdAsync(rubricaOrigen.Id, Arg.Any<CancellationToken>())
            .Returns(rubricaOrigen);
        repo.ExistePorProgramaYConvocatoriaAsync(programaDestinoId, convocatoriaDestinoId, Arg.Any<CancellationToken>())
            .Returns(false);

        using var fabrica = CrearFabrica(repo, uow);
        using var cliente = CrearClienteAutenticado(fabrica, usuarioId, RolCoordinador);

        var respuesta = await cliente.PostAsJsonAsync(
            $"/api/v1/rubricas/{rubricaOrigen.Id}/clonar",
            new
            {
                convocatoriaDestinoId,
                programaBecaDestinoId = programaDestinoId,
                nombre = "  Rúbrica Excelencia 2027-I  "
            });

        respuesta.StatusCode.Should().Be(HttpStatusCode.Created);
        var dto = await respuesta.Content.ReadFromJsonAsync<RubricaDto>();
        dto.Should().NotBeNull();
        dto!.ProgramaBecaId.Should().Be(programaDestinoId);
        dto.ConvocatoriaId.Should().Be(convocatoriaDestinoId);
        dto.Nombre.Should().Be("Rúbrica Excelencia 2027-I");
        dto.Estado.Should().Be("BORRADOR");
        dto.SoloLectura.Should().BeFalse();
        dto.RubricaOrigenClonadaId.Should().Be(rubricaOrigen.Id);
        dto.FechaPublicacion.Should().BeNull();
        dto.MotivoBloqueo.Should().BeNull();
        dto.FechaBloqueo.Should().BeNull();
    }

    [Theory]
    [MemberData(nameof(PayloadsInvalidosClonacion))]
    public async Task Debe_Retornar400ConValidacionFallida_Cuando_ClonarRubricaRecibeDatosInvalidos(string jsonPayload)
    {
        var uow = Substitute.For<IUnitOfWork>();
        using var fabrica = CrearFabrica(uow: uow);
        using var cliente = CrearClienteAutenticado(fabrica, Guid.NewGuid(), RolCoordinador);
        using var contenido = new StringContent(jsonPayload, System.Text.Encoding.UTF8, "application/json");

        var respuesta = await cliente.PostAsync($"/api/v1/rubricas/{Guid.NewGuid()}/clonar", contenido);

        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        await VerificarCodigoErrorAsync(respuesta, ClonarRubricaCommandValidator.CodigoErrorValidacion);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    public static TheoryData<string> PayloadsInvalidosClonacion()
        => new()
        {
            "{}",
            """{"convocatoriaDestinoId":"00000000-0000-0000-0000-000000000000"}""",
            $$"""{"convocatoriaDestinoId":"{{Guid.NewGuid()}}","programaBecaDestinoId":"00000000-0000-0000-0000-000000000000"}""",
            $$"""{"convocatoriaDestinoId":"{{Guid.NewGuid()}}","nombre":""}""",
            $$"""{"convocatoriaDestinoId":"{{Guid.NewGuid()}}","nombre":"   "}""",
            $$"""{"convocatoriaDestinoId":"{{Guid.NewGuid()}}","nombre":"{{new string('A', 201)}}"}"""
        };

    [Fact]
    public async Task Debe_Retornar401Unauthorized_Cuando_ClonarRubricaNoTieneToken()
    {
        using var fabrica = CrearFabrica();
        using var cliente = fabrica.CreateClient();

        var respuesta = await cliente.PostAsJsonAsync(
            $"/api/v1/rubricas/{Guid.NewGuid()}/clonar",
            new { convocatoriaDestinoId = Guid.NewGuid() });

        respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData(RolAdminFinanciero)]
    [InlineData(RolMiembroComite)]
    public async Task Debe_Retornar403ConPermisoDenegado_Cuando_ClonarRubricaConRolNoAutorizado(string rol)
    {
        using var fabrica = CrearFabrica();
        using var cliente = CrearClienteAutenticado(fabrica, Guid.NewGuid(), rol);

        var respuesta = await cliente.PostAsJsonAsync(
            $"/api/v1/rubricas/{Guid.NewGuid()}/clonar",
            new { convocatoriaDestinoId = Guid.NewGuid() });

        await VerificarPermisoDenegadoAsync(respuesta);
    }

    [Fact]
    public async Task Debe_Retornar404ConRubricaNoEncontrada_Cuando_RubricaOrigenAClonarNoExiste()
    {
        var repo = Substitute.For<IRubricaRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        repo.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns((RubricaEvaluacion?)null);

        using var fabrica = CrearFabrica(repo, uow);
        using var cliente = CrearClienteAutenticado(fabrica, Guid.NewGuid(), RolCoordinador);

        var respuesta = await cliente.PostAsJsonAsync(
            $"/api/v1/rubricas/{Guid.NewGuid()}/clonar",
            new { convocatoriaDestinoId = Guid.NewGuid() });

        respuesta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await VerificarCodigoErrorAsync(respuesta, RubricaNoEncontradaException.CodigoError);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Debe_Retornar409ConRubricaDuplicada_Cuando_YaExisteRubricaEnElDestinoDeClonacion()
    {
        var usuarioId = Guid.NewGuid();
        var convocatoriaDestinoId = Guid.NewGuid();
        var rubricaOrigen = CrearRubricaPublicada(usuarioId);

        var repo = Substitute.For<IRubricaRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        repo.ObtenerPorIdAsync(rubricaOrigen.Id, Arg.Any<CancellationToken>())
            .Returns(rubricaOrigen);
        repo.ExistePorProgramaYConvocatoriaAsync(rubricaOrigen.ProgramaBecaId, convocatoriaDestinoId, Arg.Any<CancellationToken>())
            .Returns(true);

        using var fabrica = CrearFabrica(repo, uow);
        using var cliente = CrearClienteAutenticado(fabrica, usuarioId, RolCoordinador);

        var respuesta = await cliente.PostAsJsonAsync(
            $"/api/v1/rubricas/{rubricaOrigen.Id}/clonar",
            new { convocatoriaDestinoId });

        respuesta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await VerificarCodigoErrorAsync(respuesta, RubricaDuplicadaException.CodigoError);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Debe_Retornar422ConRubricaOrigenNoClonable_Cuando_RubricaOrigenEstaEnBorrador()
    {
        var usuarioId = Guid.NewGuid();
        var rubricaBorrador = CrearRubricaConCriterios(usuarioId, ("Criterio único", 100.00m));

        var repo = Substitute.For<IRubricaRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        repo.ObtenerPorIdAsync(rubricaBorrador.Id, Arg.Any<CancellationToken>())
            .Returns(rubricaBorrador);

        using var fabrica = CrearFabrica(repo, uow);
        using var cliente = CrearClienteAutenticado(fabrica, usuarioId, RolCoordinador);

        var respuesta = await cliente.PostAsJsonAsync(
            $"/api/v1/rubricas/{rubricaBorrador.Id}/clonar",
            new { convocatoriaDestinoId = Guid.NewGuid() });

        respuesta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await VerificarCodigoErrorAsync(respuesta, RubricaOrigenNoClonableException.CodigoError);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Debe_PermitirEditarRechazarPublicacionInvalidaYPublicarClonSinAlterarOriginal_Cuando_SeEjecutaFlujoCompletoHttp()
    {
        var usuarioId = Guid.NewGuid();
        var convocatoriaDestinoId = Guid.NewGuid();
        var rubricaOrigen = CrearRubricaConCriterios(
            usuarioId,
            ("Mérito académico", 60.00m),
            ("Entrevista", 40.00m));
        rubricaOrigen.Publicar(new DateTimeOffset(2026, 11, 20, 12, 0, 0, TimeSpan.Zero), usuarioId);

        var almacen = new Dictionary<Guid, RubricaEvaluacion> { [rubricaOrigen.Id] = rubricaOrigen };
        var repo = Substitute.For<IRubricaRepository>();
        var uow = Substitute.For<IUnitOfWork>();

        repo.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call => almacen.GetValueOrDefault(call.Arg<Guid>()));
        repo.ObtenerParaActualizarPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call => almacen.GetValueOrDefault(call.Arg<Guid>()));
        repo.ExistePorProgramaYConvocatoriaAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call => almacen.Values.Any(r =>
                r.ProgramaBecaId == call.ArgAt<Guid>(0) && r.ConvocatoriaId == call.ArgAt<Guid>(1)));
        repo.AgregarAsync(Arg.Any<RubricaEvaluacion>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var nueva = call.Arg<RubricaEvaluacion>();
                almacen[nueva.Id] = nueva;
                return Task.CompletedTask;
            });

        using var fabrica = CrearFabrica(repo, uow);
        using var cliente = CrearClienteAutenticado(fabrica, usuarioId, RolCoordinador);

        // 1. Clonar la rúbrica publicada
        var respClonar = await cliente.PostAsJsonAsync(
            $"/api/v1/rubricas/{rubricaOrigen.Id}/clonar",
            new { convocatoriaDestinoId });
        respClonar.StatusCode.Should().Be(HttpStatusCode.Created);
        var clonDto = (await respClonar.Content.ReadFromJsonAsync<RubricaDto>())!;
        var criterioAEditarId = clonDto.Criterios[0].Id;

        // 2. Editar criterio del clon dejándolo con suma != 100 (50 + 40 = 90)
        var respEditarInvalido = await cliente.PutAsJsonAsync(
            $"/api/v1/rubricas/{clonDto.Id}/criterios/{criterioAEditarId}",
            new
            {
                nombre = "Mérito académico ajustado",
                descripcion = "Nuevo peso temporal",
                pesoPorcentual = 50.00m,
                puntajeMinimo = 0.00m,
                puntajeMaximo = 20.00m
            });
        respEditarInvalido.StatusCode.Should().Be(HttpStatusCode.OK);

        // 3. Intentar publicar con suma != 100 -> 422 PESOS_INVALIDOS
        var respPublicarInvalido = await cliente.PostAsync($"/api/v1/rubricas/{clonDto.Id}/publicar", content: null);
        respPublicarInvalido.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await VerificarCodigoErrorAsync(respPublicarInvalido, PesosInvalidosException.CodigoError);

        // 4. Ajustar criterio para volver a sumar exactamente 100.00 (60 + 40 = 100)
        var respEditarValido = await cliente.PutAsJsonAsync(
            $"/api/v1/rubricas/{clonDto.Id}/criterios/{criterioAEditarId}",
            new
            {
                nombre = "Mérito académico 2027",
                descripcion = "Peso ajustado a 60%",
                pesoPorcentual = 60.00m,
                puntajeMinimo = 0.00m,
                puntajeMaximo = 20.00m
            });
        respEditarValido.StatusCode.Should().Be(HttpStatusCode.OK);

        // 5. Publicar clon -> 200 OK
        var respPublicarValido = await cliente.PostAsync($"/api/v1/rubricas/{clonDto.Id}/publicar", content: null);
        respPublicarValido.StatusCode.Should().Be(HttpStatusCode.OK);
        var clonPublicado = (await respPublicarValido.Content.ReadFromJsonAsync<RubricaDto>())!;
        clonPublicado.Estado.Should().Be("PUBLICADA");
        clonPublicado.RubricaOrigenClonadaId.Should().Be(rubricaOrigen.Id);
        clonPublicado.SumaPesos.Should().Be(100.00m);

        // 6. Verificar que la rúbrica original permanece completamente intacta
        var respOriginal = await cliente.GetAsync($"/api/v1/rubricas/{rubricaOrigen.Id}");
        respOriginal.StatusCode.Should().Be(HttpStatusCode.OK);
        var originalDto = (await respOriginal.Content.ReadFromJsonAsync<RubricaDto>())!;
        originalDto.Estado.Should().Be("PUBLICADA");
        originalDto.RubricaOrigenClonadaId.Should().BeNull();
        originalDto.Criterios.Should().HaveCount(2);
        originalDto.Criterios[0].Nombre.Should().Be("Mérito académico");
        originalDto.Criterios[0].PesoPorcentual.Should().Be(60.00m);
        originalDto.Criterios[1].Nombre.Should().Be("Entrevista");
        originalDto.Criterios[1].PesoPorcentual.Should().Be(40.00m);
    }

    private WebApplicationFactory<Program> CrearFabrica(
        IRubricaRepository? repo = null,
        IUnitOfWork? uow = null)
    {
        return _fabricaBase.WithWebHostBuilder(constructor =>
        {
            constructor.ConfigureTestServices(servicios =>
            {
                servicios.RemoveAll<IPostulanteRepository>();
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
                servicios.RemoveAll<IConvocatoriaEvaluacionClient>();
                servicios.RemoveAll<IUnitOfWork>();

                servicios.AddSingleton(Substitute.For<IPostulanteRepository>());
                servicios.AddSingleton(repo ?? Substitute.For<IRubricaRepository>());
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
                servicios.AddSingleton(Substitute.For<IConvocatoriaEvaluacionClient>());
                servicios.AddSingleton(uow ?? Substitute.For<IUnitOfWork>());
                servicios.AddSingleton(TimeProvider.System);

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

    private static HttpClient CrearClienteAutenticado(
        WebApplicationFactory<Program> fabrica,
        Guid usuarioId,
        string rol)
    {
        var cliente = fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Add(HeaderSub, usuarioId.ToString());
        cliente.DefaultRequestHeaders.Add(HeaderRol, rol);
        return cliente;
    }

    private static RubricaEvaluacion CrearRubricaConCriterios(
        Guid usuarioId,
        params (string Nombre, decimal Peso)[] criterios)
    {
        var ahora = DateTimeOffset.UtcNow;
        var rubrica = RubricaEvaluacion.Crear(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Rúbrica de Evaluación",
            ahora,
            usuarioId);

        foreach (var (nombre, peso) in criterios)
        {
            rubrica.AgregarCriterio(
                nombre,
                $"Descripción de {nombre}",
                peso,
                0.00m,
                20.00m,
                ahora,
                usuarioId);
        }

        return rubrica;
    }

    private static RubricaEvaluacion CrearRubricaPublicada(Guid usuarioId)
    {
        var rubrica = CrearRubricaConCriterios(usuarioId, ("Criterio único", 100.00m));
        rubrica.Publicar(DateTimeOffset.UtcNow, usuarioId);
        return rubrica;
    }

    private static RubricaEvaluacion CrearRubricaBloqueada(
        Guid usuarioId,
        MotivoBloqueoRubrica motivo,
        DateTimeOffset fechaBloqueo)
    {
        var rubrica = CrearRubricaPublicada(usuarioId);
        rubrica.Bloquear(motivo, fechaBloqueo, UsuarioSistema.Id);
        return rubrica;
    }

    private static object CrearPayloadCriterioValido()
        => new
        {
            nombre = "Mérito académico",
            descripcion = "Promedio ponderado histórico",
            pesoPorcentual = 30.50m,
            puntajeMinimo = 0.00m,
            puntajeMaximo = 10.00m
        };

    private static async Task VerificarPermisoDenegadoAsync(HttpResponseMessage respuesta)
    {
        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await VerificarCodigoErrorAsync(respuesta, ManejadorResultadoAutorizacionRubricas.CodigoPermisoDenegado);
    }

    private static async Task VerificarCodigoErrorAsync(HttpResponseMessage respuesta, string codigoEsperado)
    {
        using var documento = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        documento.RootElement.GetProperty("codigo").GetString().Should().Be(codigoEsperado);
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
            if (!Request.Headers.TryGetValue(HeaderSub, out var valoresSub))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var claims = new List<Claim>
            {
                new("sub", valoresSub.FirstOrDefault() ?? string.Empty)
            };

            if (Request.Headers.TryGetValue(HeaderRol, out var valoresRol))
            {
                foreach (var rol in valoresRol.Where(valor => !string.IsNullOrWhiteSpace(valor)))
                {
                    claims.Add(new Claim("roles", rol!));
                }
            }

            var identidad = new ClaimsIdentity(claims, EsquemaPrueba, "sub", "roles");
            return Task.FromResult(AuthenticateResult.Success(
                new AuthenticationTicket(new ClaimsPrincipal(identidad), EsquemaPrueba)));
        }
    }
}
