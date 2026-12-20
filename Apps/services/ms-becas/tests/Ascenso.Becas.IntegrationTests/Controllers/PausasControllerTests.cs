using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using Ascenso.Becas.Application.Despacho;
using Ascenso.Becas.Application.Excepciones;
using Ascenso.Becas.Application.Otorgamiento.Dtos;
using Ascenso.Becas.Application.Otorgamiento.Puertos;
using Ascenso.Becas.Application.Pausas.Comandos;
using Ascenso.Becas.Domain.Enums;
using Ascenso.Becas.Domain.Otorgamiento.ValueObjects;
using Ascenso.Becas.Domain.Pausas.Agregados;
using Ascenso.Becas.Domain.Pausas.Datos;
using Ascenso.Becas.Domain.Ports;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;

namespace Ascenso.Becas.IntegrationTests.Controllers;

public sealed class PausasControllerTests : IClassFixture<OfertasBecaApiFactory>
{
    private static readonly byte[] _pdf = Encoding.UTF8.GetBytes("%PDF-1.7\nsoporte");
    private readonly OfertasBecaApiFactory _base;

    public PausasControllerTests(OfertasBecaApiFactory fabrica) => _base = fabrica;

    [Fact]
    public async Task BecarioPropietarioSolicitaConSoporteYRecibe201()
    {
        var escenario = new Escenario(_base);
        var pausaId = Guid.CreateVersion7();
        escenario.Comandos.EnviarAsync<SolicitarPausaCommand, Guid>(
            Arg.Any<SolicitarPausaCommand>(), Arg.Any<CancellationToken>())
            .Returns(pausaId);
        using var fabrica = escenario.CrearFabrica();
        using var cliente = fabrica.CreateClient();
        Autenticar(cliente, "BECARIO", postulanteId: escenario.PostulanteId);
        using var formulario = CrearFormulario();

        var respuesta = await cliente.PostAsync(
            $"/api/v1/becas/{escenario.BecaId}/pausas", formulario);

        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        await escenario.Comandos.Received(1).EnviarAsync<SolicitarPausaCommand, Guid>(
            Arg.Is<SolicitarPausaCommand>(comando =>
                comando.Datos.BecaId == escenario.BecaId
                && comando.Datos.TipoPausa == TipoPausa.Pausa
                && comando.Datos.HashDocumentoSoporteSha256 == HashPdf()),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SoporteInvalidoResponde400SinGuardarArchivo()
    {
        var escenario = new Escenario(_base);
        using var fabrica = escenario.CrearFabrica();
        using var cliente = fabrica.CreateClient();
        Autenticar(cliente, "BECARIO", postulanteId: escenario.PostulanteId);
        using var formulario = CrearFormulario(hash: new string('0', 64));

        var respuesta = await cliente.PostAsync(
            $"/api/v1/becas/{escenario.BecaId}/pausas", formulario);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        await escenario.Archivos.DidNotReceive().SubirAsync(Arg.Any<Stream>(),
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task BecarioAjenoResponde403SinSubirArchivo()
    {
        var escenario = new Escenario(_base);
        using var fabrica = escenario.CrearFabrica();
        using var cliente = fabrica.CreateClient();
        Autenticar(cliente, "BECARIO", postulanteId: Guid.CreateVersion7());
        using var formulario = CrearFormulario();

        var respuesta = await cliente.PostAsync(
            $"/api/v1/becas/{escenario.BecaId}/pausas", formulario);

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
        await escenario.Archivos.DidNotReceive().SubirAsync(Arg.Any<Stream>(),
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PausaDuplicadaResponde409YCompensaElArchivo()
    {
        var escenario = new Escenario(_base);
        escenario.Comandos.EnviarAsync<SolicitarPausaCommand, Guid>(
            Arg.Any<SolicitarPausaCommand>(), Arg.Any<CancellationToken>())
            .Returns<Guid>(_ => throw new ConflictoOperacionException("Pausa abierta."));
        using var fabrica = escenario.CrearFabrica();
        using var cliente = fabrica.CreateClient();
        Autenticar(cliente, "BECARIO", postulanteId: escenario.PostulanteId);
        using var formulario = CrearFormulario();

        var respuesta = await cliente.PostAsync(
            $"/api/v1/becas/{escenario.BecaId}/pausas", formulario);

        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
        await escenario.Archivos.Received(1).EliminarAsync(
            "gs://becas/pausas/soporte.pdf", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CoordinadorConAlcanceEvaluaYReactivaCon200()
    {
        var escenario = new Escenario(_base);
        escenario.Comandos.EnviarAsync<EvaluarPausaCommand, Guid>(
            Arg.Any<EvaluarPausaCommand>(), Arg.Any<CancellationToken>())
            .Returns(Guid.CreateVersion7());
        escenario.Comandos.EnviarAsync<ReactivarPausaCommand, Guid>(
            Arg.Any<ReactivarPausaCommand>(), Arg.Any<CancellationToken>())
            .Returns(Guid.CreateVersion7());
        using var fabrica = escenario.CrearFabrica();
        using var cliente = fabrica.CreateClient();
        Autenticar(cliente, "COORDINADOR_PROGRAMA", programaId: escenario.ProgramaId,
            con2Fa: true);

        var evaluacion = await cliente.PostAsJsonAsync(
            $"/api/v1/pausas/{escenario.Pausa.Id}/evaluacion",
            new
            {
                aprobar = true,
                justificacionDictamen = "Licencia médica aprobada",
                fechaRevisionObligatoria = "2026-12-01"
            });
        var reactivacion = await cliente.PostAsJsonAsync(
            $"/api/v1/pausas/{escenario.Pausa.Id}/reactivacion",
            new
            {
                reporteAcademicoId = Guid.CreateVersion7(),
                justificacion = "Reporte aprobado y evaluación favorable"
            });

        Assert.Equal(HttpStatusCode.OK, evaluacion.StatusCode);
        Assert.Equal(HttpStatusCode.OK, reactivacion.StatusCode);
        await escenario.Comandos.Received(1).EnviarAsync<EvaluarPausaCommand, Guid>(
            Arg.Any<EvaluarPausaCommand>(), Arg.Any<CancellationToken>());
        await escenario.Comandos.Received(1).EnviarAsync<ReactivarPausaCommand, Guid>(
            Arg.Any<ReactivarPausaCommand>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CoordinadorSinAlcanceNoPuedeEvaluar()
    {
        var escenario = new Escenario(_base);
        using var fabrica = escenario.CrearFabrica();
        using var cliente = fabrica.CreateClient();
        Autenticar(cliente, "COORDINADOR_PROGRAMA",
            programaId: Guid.CreateVersion7(), con2Fa: true);

        var respuesta = await cliente.PostAsJsonAsync(
            $"/api/v1/pausas/{escenario.Pausa.Id}/evaluacion",
            new { aprobar = false, justificacionDictamen = "Documentación insuficiente" });

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
        await escenario.Comandos.DidNotReceive().EnviarAsync<EvaluarPausaCommand, Guid>(
            Arg.Any<EvaluarPausaCommand>(), Arg.Any<CancellationToken>());
    }

    private static string HashPdf() => Convert.ToHexString(SHA256.HashData(_pdf));

    private static MultipartFormDataContent CrearFormulario(string? hash = null)
    {
        var formulario = new MultipartFormDataContent();
        formulario.Add(new StringContent("PAUSA"), "tipoPausa");
        formulario.Add(new StringContent("Licencia médica temporal"), "motivo");
        formulario.Add(new StringContent("2026-11-15"), "fechaInicio");
        formulario.Add(new StringContent("2026-12-15"), "fechaFinEstimada");
        formulario.Add(new StringContent("1"), "duracionPeriodosSolicitada");
        formulario.Add(new StringContent(hash ?? HashPdf()), "hashSha256");
        var archivo = new ByteArrayContent(_pdf);
        archivo.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        formulario.Add(archivo, "archivo", "soporte.pdf");
        return formulario;
    }

    private static void Autenticar(HttpClient cliente, string rol,
        Guid? postulanteId = null, Guid? programaId = null, bool con2Fa = false)
    {
        cliente.DefaultRequestHeaders.Add("X-Test-Roles", rol);
        if (postulanteId.HasValue)
            cliente.DefaultRequestHeaders.Add("X-Test-Postulante", postulanteId.Value.ToString());
        if (programaId.HasValue)
            cliente.DefaultRequestHeaders.Add("X-Test-Programas", programaId.Value.ToString());
        if (con2Fa)
            cliente.DefaultRequestHeaders.Add("X-Test-Acr", "urn:ascenso:loa:2fa");
        cliente.DefaultRequestHeaders.Add("Idempotency-Key", Guid.CreateVersion7().ToString());
    }

    private sealed class Escenario
    {
        private readonly OfertasBecaApiFactory _base;
        public readonly Guid BecaId = Guid.CreateVersion7();
        public readonly Guid PostulanteId = Guid.CreateVersion7();
        public readonly Guid ProgramaId = Guid.CreateVersion7();
        public readonly ICommandDispatcher Comandos = Substitute.For<ICommandDispatcher>();
        public readonly IAlmacenamientoArchivos Archivos = Substitute.For<IAlmacenamientoArchivos>();
        public readonly PausaAplazamiento Pausa;

        public Escenario(OfertasBecaApiFactory fabrica)
        {
            _base = fabrica;
            Pausa = PausaAplazamiento.Solicitar(new DatosSolicitudPausa(
                "PAU-PRUEBA", BecaId, TipoPausa.Pausa, "Licencia médica temporal",
                new DateOnly(2026, 11, 15), new DateOnly(2026, 12, 15), 1,
                "gs://becas/pausas/soporte.pdf", HashPdf(), _pdf.Length,
                "application/pdf"), 2,
                new ContextoOperacion(Guid.CreateVersion7(), Guid.CreateVersion7(),
                    DateTimeOffset.UtcNow));
            Archivos.SubirAsync(Arg.Any<Stream>(), Arg.Any<string>(),
                Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(new ArchivoAlmacenado("gs://becas/pausas/soporte.pdf",
                    HashPdf(), _pdf.Length));
        }

        public WebApplicationFactory<Program> CrearFabrica()
            => _base.WithWebHostBuilder(builder => builder.ConfigureTestServices(servicios =>
            {
                var becas = Substitute.For<IConsultasBeca>();
                becas.ObtenerRecursoBecaAsync(BecaId, Arg.Any<CancellationToken>())
                    .Returns(new RecursoBecaDto(BecaId, ProgramaId, PostulanteId));
                var pausas = Substitute.For<IPausaAplazamientoRepository>();
                pausas.ObtenerParaConsultaAsync(Pausa.Id, Arg.Any<CancellationToken>())
                    .Returns(Pausa);
                servicios.RemoveAll<ICommandDispatcher>();
                servicios.AddSingleton(Comandos);
                servicios.RemoveAll<IConsultasBeca>();
                servicios.AddSingleton(becas);
                servicios.RemoveAll<IPausaAplazamientoRepository>();
                servicios.AddSingleton(pausas);
                servicios.RemoveAll<IAlmacenamientoArchivos>();
                servicios.AddSingleton(Archivos);
            }));
    }
}
