using System.Net;
using System.Net.Http.Json;
using Ascenso.Becas.Application.Desembolsos.Consultas.ListarDatosPago;
using Ascenso.Becas.Application.Desembolsos.Consultas.ListarDesembolsos;
using Ascenso.Becas.Application.Desembolsos.Dtos;
using Ascenso.Becas.Application.Despacho;
using Ascenso.Becas.Application.Otorgamiento.Dtos;
using Ascenso.Becas.Application.Otorgamiento.Puertos;
using Ascenso.Becas.Application.Pausas.Consultas.ListarPausas;
using Ascenso.Becas.Application.Pausas.Dtos;
using Ascenso.Becas.Application.Renovacion.Consultas.ListarRenovaciones;
using Ascenso.Becas.Application.Renovacion.Dtos;
using Ascenso.Becas.Application.SeguimientoAcademico.Consultas.ListarReportesAcademicos;
using Ascenso.Becas.Application.SeguimientoAcademico.Dtos;
using Ascenso.Becas.Domain.Ports;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;

namespace Ascenso.Becas.IntegrationTests.Controllers;

public sealed class ListadosBloqueBControllerTests : IClassFixture<OfertasBecaApiFactory>
{
    private readonly OfertasBecaApiFactory _base;

    public ListadosBloqueBControllerTests(OfertasBecaApiFactory fabrica)
    {
        _base = fabrica;
    }

    [Fact]
    public async Task Desembolsos_DireccionPuedeLeerPeroNoEscribirYCoordinadorRespetaAlcance()
    {
        var programaId = Guid.CreateVersion7();
        var programaAjeno = Guid.CreateVersion7();
        var becaId = Guid.CreateVersion7();
        var consultas = Substitute.For<IQueryDispatcher>();
        consultas.ConsultarAsync<ListarDesembolsosQuery, PaginadoDto<DesembolsoListadoDto>>(
            Arg.Any<ListarDesembolsosQuery>(), Arg.Any<CancellationToken>())
            .Returns(new PaginadoDto<DesembolsoListadoDto>([], 1, 10, 0));
        consultas.ConsultarAsync<ListarDatosPagoQuery, IReadOnlyList<DatosPagoResumenDto>>(
            Arg.Any<ListarDatosPagoQuery>(), Arg.Any<CancellationToken>())
            .Returns([]);
        var becas = Substitute.For<IConsultasBeca>();
        becas.ObtenerRecursoBecaAsync(becaId, Arg.Any<CancellationToken>())
            .Returns(new RecursoBecaDto(becaId, programaId, Guid.CreateVersion7()));

        using var fabrica = CrearFabrica(consultas, becas);

        using var direccion = fabrica.CreateClient();
        Autenticar(direccion, "DIRECCION", con2Fa: true);
        Assert.Equal(HttpStatusCode.OK, (await direccion.GetAsync("/api/v1/becas/desembolsos?pagina=1&tamanoPagina=10")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await direccion.GetAsync($"/api/v1/becas/{becaId}/datos-pago")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await direccion.PostAsJsonAsync($"/api/v1/becas/{becaId}/calendarios-desembolso", new { })).StatusCode);

        using var coordSinAlcance = fabrica.CreateClient();
        Autenticar(coordSinAlcance, "COORDINADOR_PROGRAMA");
        Assert.Equal(HttpStatusCode.Forbidden, (await coordSinAlcance.GetAsync("/api/v1/becas/desembolsos")).StatusCode);

        using var coordAjeno = fabrica.CreateClient();
        Autenticar(coordAjeno, "COORDINADOR_PROGRAMA", programaId: programaAjeno);
        Assert.Equal(HttpStatusCode.Forbidden, (await coordAjeno.GetAsync($"/api/v1/becas/desembolsos?programaBecaId={programaId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await coordAjeno.GetAsync($"/api/v1/becas/{becaId}/datos-pago")).StatusCode);

        using var coordOk = fabrica.CreateClient();
        Autenticar(coordOk, "COORDINADOR_PROGRAMA", programaId: programaId);
        Assert.Equal(HttpStatusCode.OK, (await coordOk.GetAsync($"/api/v1/becas/{becaId}/datos-pago")).StatusCode);

        using var becario = fabrica.CreateClient();
        Autenticar(becario, "BECARIO", postulanteId: Guid.CreateVersion7());
        Assert.Equal(HttpStatusCode.Forbidden, (await becario.GetAsync("/api/v1/becas/desembolsos")).StatusCode);
    }

    [Fact]
    public async Task RenovacionesPausasYReportesAcademicos_AplicanAlcanceFailClosedYResuelvenUrls()
    {
        var programaId = Guid.CreateVersion7();
        var postulanteId = Guid.CreateVersion7();
        var becaId = Guid.CreateVersion7();
        var fecha = new DateTimeOffset(2026, 12, 15, 10, 0, 0, TimeSpan.Zero);

        var consultas = Substitute.For<IQueryDispatcher>();
        consultas.ConsultarAsync<ListarRenovacionesQuery, PaginadoDto<RenovacionResumenDto>>(
            Arg.Any<ListarRenovacionesQuery>(), Arg.Any<CancellationToken>())
            .Returns(new PaginadoDto<RenovacionResumenDto>([], 1, 10, 0));

        var pausa = new PausaResumenDto(
            Guid.CreateVersion7(), "PAU-001", becaId, "BECA-2026-0001", postulanteId, "V-25111222",
            programaId, "Beca STEM", "PAUSA", "Motivo válido", null,
            new DateOnly(2026, 12, 15), new DateOnly(2027, 2, 15), null, null, 1,
            "SOLICITADA", "gs://becas/pausas/1.pdf", 1024, null, null, null, fecha, null);
        consultas.ConsultarAsync<ListarPausasQuery, PaginadoDto<PausaResumenDto>>(
            Arg.Any<ListarPausasQuery>(), Arg.Any<CancellationToken>())
            .Returns(new PaginadoDto<PausaResumenDto>([pausa], 1, 10, 1));

        var reporte = new ReporteAcademicoResumenDto(
            Guid.CreateVersion7(), becaId, "BECA-2026-0001", postulanteId, "V-25111222",
            programaId, "Beca STEM", Guid.CreateVersion7(), 17.5m, 5, 0, 0, 18, null,
            "MATRICULADO", "gs://becas/reportes/1.pdf", new string('A', 64), 2048,
            "application/pdf", "BECARIO", Guid.CreateVersion7(), fecha,
            new DateOnly(2026, 12, 30), false, "ENTREGADO", null, null, null);
        consultas.ConsultarAsync<ListarReportesAcademicosQuery, PaginadoDto<ReporteAcademicoResumenDto>>(
            Arg.Any<ListarReportesAcademicosQuery>(), Arg.Any<CancellationToken>())
            .Returns(new PaginadoDto<ReporteAcademicoResumenDto>([reporte], 1, 10, 1));

        var archivos = Substitute.For<IAlmacenamientoArchivos>();
        archivos.ResolverUrlLecturaAsync("gs://becas/pausas/1.pdf", Arg.Any<CancellationToken>())
            .Returns("https://cdn.example/pausa-firmada.pdf");
        archivos.ResolverUrlLecturaAsync("gs://becas/reportes/1.pdf", Arg.Any<CancellationToken>())
            .Returns("https://cdn.example/reporte-firmado.pdf");

        using var fabrica = CrearFabrica(consultas, Substitute.For<IConsultasBeca>(), archivos);

        using var becarioSinClaim = fabrica.CreateClient();
        Autenticar(becarioSinClaim, "BECARIO");
        Assert.Equal(HttpStatusCode.Forbidden, (await becarioSinClaim.GetAsync("/api/v1/becas/renovaciones")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await becarioSinClaim.GetAsync("/api/v1/pausas")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await becarioSinClaim.GetAsync("/api/v1/becas/reportes-academicos")).StatusCode);

        using var enlace = fabrica.CreateClient();
        Autenticar(enlace, "ENLACE_UNIVERSIDAD");
        Assert.Equal(HttpStatusCode.Forbidden, (await enlace.GetAsync("/api/v1/becas/reportes-academicos")).StatusCode);

        using var direccion = fabrica.CreateClient();
        Autenticar(direccion, "DIRECCION");
        Assert.Equal(HttpStatusCode.OK, (await direccion.GetAsync("/api/v1/becas/renovaciones")).StatusCode);

        var respPausas = await direccion.GetFromJsonAsync<PaginadoDto<PausaResumenDto>>("/api/v1/pausas");
        Assert.NotNull(respPausas);
        Assert.Equal("https://cdn.example/pausa-firmada.pdf", respPausas!.Items[0].UrlSoportePdf);

        var respReportes = await direccion.GetFromJsonAsync<PaginadoDto<ReporteAcademicoResumenDto>>("/api/v1/becas/reportes-academicos");
        Assert.NotNull(respReportes);
        Assert.Equal("https://cdn.example/reporte-firmado.pdf", respReportes!.Items[0].UrlComprobanteNotasFirebase);
    }

    private WebApplicationFactory<Program> CrearFabrica(
        IQueryDispatcher consultas,
        IConsultasBeca becas,
        IAlmacenamientoArchivos? archivos = null)
        => _base.WithWebHostBuilder(builder => builder.ConfigureTestServices(servicios =>
        {
            servicios.RemoveAll<IQueryDispatcher>();
            servicios.AddSingleton(consultas);
            servicios.RemoveAll<IConsultasBeca>();
            servicios.AddSingleton(becas);
            if (archivos is not null)
            {
                servicios.RemoveAll<IAlmacenamientoArchivos>();
                servicios.AddSingleton(archivos);
            }
        }));

    private static void Autenticar(
        HttpClient cliente,
        string rol,
        Guid? postulanteId = null,
        Guid? programaId = null,
        bool con2Fa = false)
    {
        cliente.DefaultRequestHeaders.Add("X-Test-Roles", rol);
        if (postulanteId.HasValue)
        {
            cliente.DefaultRequestHeaders.Add("X-Test-Postulante", postulanteId.Value.ToString());
        }

        if (programaId.HasValue)
        {
            cliente.DefaultRequestHeaders.Add("X-Test-Programas", programaId.Value.ToString());
        }

        if (con2Fa)
        {
            cliente.DefaultRequestHeaders.Add("X-Test-Acr", "urn:ascenso:loa:2fa");
        }
    }
}
