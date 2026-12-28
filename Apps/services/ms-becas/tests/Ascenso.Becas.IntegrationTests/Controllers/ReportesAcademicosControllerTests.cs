using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using Ascenso.Becas.Application.Despacho;
using Ascenso.Becas.Application.Excepciones;
using Ascenso.Becas.Application.Otorgamiento.Dtos;
using Ascenso.Becas.Application.Otorgamiento.Puertos;
using Ascenso.Becas.Application.SeguimientoAcademico.Comandos.AplicarConsecuenciaPermanencia;
using Ascenso.Becas.Application.SeguimientoAcademico.Comandos.EvaluarPermanencia;
using Ascenso.Becas.Application.SeguimientoAcademico.Comandos.RegistrarReporteAcademico;
using Ascenso.Becas.Application.SeguimientoAcademico.Dtos;
using Ascenso.Becas.Application.SeguimientoAcademico.Puertos;
using Ascenso.Becas.Domain.Enums;
using Ascenso.Becas.Domain.Otorgamiento.ValueObjects;
using Ascenso.Becas.Domain.Ports;
using Ascenso.Becas.Domain.SeguimientoAcademico.Agregados;
using Ascenso.Becas.Domain.SeguimientoAcademico.Datos;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;

namespace Ascenso.Becas.IntegrationTests.Controllers;

public sealed class ReportesAcademicosControllerTests : IClassFixture<OfertasBecaApiFactory>
{
    private static readonly byte[] _pdf = Encoding.UTF8.GetBytes("%PDF-1.7\nnotas");
    private readonly OfertasBecaApiFactory _base;

    public ReportesAcademicosControllerTests(OfertasBecaApiFactory fabrica)
        => _base = fabrica;

    [Theory]
    [InlineData("BECA-RF24", true, 200)]
    [InlineData("BECA-RF24", false, 403)]
    [InlineData("OTRA", true, 403)]
    public async Task DestinoUniversitarioExigeCodigoExactoYVinculo(string codigo, bool autorizado, int estado)
    {
        var universidad = Guid.CreateVersion7();
        var becaId = Guid.CreateVersion7();
        var vinculo = Substitute.For<IVinculoProgramaUniversidad>();
        vinculo.VerificarAsync(_programaId, universidad, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(autorizado);
        using var fabrica = CrearFabrica(becaId, Guid.CreateVersion7(), Substitute.For<ICommandDispatcher>(),
            CrearAlmacen(), universidadId: universidad, vinculo: vinculo);
        using var cliente = fabrica.CreateClient();
        Autenticar(cliente, "ENLACE_UNIVERSIDAD");
        cliente.DefaultRequestHeaders.Add("X-Test-Universidad", universidad.ToString());
        using var respuesta = await cliente.GetAsync($"/api/v1/becas/reportes-academicos/destino?codigoBeca={codigo}");
        Assert.Equal(estado, (int)respuesta.StatusCode);
        if (estado == 200)
        {
            var destino = await respuesta.Content.ReadFromJsonAsync<DestinoReporteAcademicoDto>();
            Assert.Equal(becaId, destino!.BecaId);
            Assert.Equal(universidad, destino.UniversidadAliadaId);
            Assert.DoesNotContain("postulante", await respuesta.Content.ReadAsStringAsync());
        }
    }

    [Theory]
    [InlineData("autorizado", 201)]
    [InlineData("sin-claim", 403)]
    [InlineData("claim-ajeno", 403)]
    [InlineData("beca-ajena", 403)]
    [InlineData("sin-origen", 403)]
    [InlineData("sin-convenio", 403)]
    [InlineData("formulario-ajeno", 403)]
    public async Task AutorizaAntesDeSubirElPdfSoloConVinculoVerificado(string caso, int estado)
    {
        var becaId = Guid.CreateVersion7();
        var universidad = Guid.CreateVersion7();
        var vinculo = Substitute.For<IVinculoProgramaUniversidad>();
        vinculo.VerificarAsync(_programaId, universidad, Arg.Is<Guid>(id => id != Guid.Empty),
            Arg.Any<CancellationToken>()).Returns(caso == "autorizado");
        var comandos = Substitute.For<ICommandDispatcher>();
        comandos.EnviarAsync<RegistrarReporteAcademicoCommand, ReporteAcademicoDto>(
            Arg.Any<RegistrarReporteAcademicoCommand>(), Arg.Any<CancellationToken>())
            .Returns(ReporteAcademicoDto.Desde(CrearReporte(becaId)));
        var archivos = CrearAlmacen();
        using var fabrica = CrearFabrica(becaId, Guid.CreateVersion7(), comandos, archivos,
            universidadId: caso switch
            {
                "sin-origen" => null,
                "beca-ajena" => Guid.CreateVersion7(),
                _ => universidad
            }, vinculo: vinculo);
        using var cliente = fabrica.CreateClient();
        Autenticar(cliente, "ENLACE_UNIVERSIDAD");
        if (caso != "sin-claim")
            cliente.DefaultRequestHeaders.Add("X-Test-Universidad",
                (caso == "claim-ajeno" ? Guid.CreateVersion7() : universidad).ToString());
        using var formulario = CrearFormulario(universidadId:
            caso == "formulario-ajeno" ? Guid.CreateVersion7() : universidad);
        using var respuesta = await cliente.PostAsync(Ruta(becaId), formulario);
        Assert.Equal(estado, (int)respuesta.StatusCode);
        await vinculo.Received(caso is "autorizado" or "sin-convenio" ? 1 : 0)
            .VerificarAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await archivos.Received(estado == 201 ? 1 : 0).SubirAsync(Arg.Any<Stream>(),
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        await comandos.Received(estado == 201 ? 1 : 0).EnviarAsync<RegistrarReporteAcademicoCommand, ReporteAcademicoDto>(
            Arg.Is<RegistrarReporteAcademicoCommand>(c => c.FuenteEntrega == FuenteReporte.Universidad
                && c.UniversidadAliadaId == universidad), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task BecarioPropietarioCargaPdfYRecibe201()
    {
        var becaId = Guid.CreateVersion7();
        var postulanteId = Guid.CreateVersion7();
        var resultado = CrearReporte(becaId);
        var comandos = Substitute.For<ICommandDispatcher>();
        comandos.EnviarAsync<RegistrarReporteAcademicoCommand, ReporteAcademicoDto>(
            Arg.Any<RegistrarReporteAcademicoCommand>(), Arg.Any<CancellationToken>())
            .Returns(ReporteAcademicoDto.Desde(resultado));
        var archivos = CrearAlmacen();
        using var fabrica = CrearFabrica(becaId, postulanteId, comandos, archivos);
        using var cliente = fabrica.CreateClient();
        Autenticar(cliente, "BECARIO", postulanteId: postulanteId);
        using var formulario = CrearFormulario();

        var respuesta = await cliente.PostAsync(Ruta(becaId), formulario);

        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        await comandos.Received(1).EnviarAsync<
            RegistrarReporteAcademicoCommand, ReporteAcademicoDto>(
            Arg.Is<RegistrarReporteAcademicoCommand>(comando =>
                comando.BecaId == becaId
                && comando.FuenteEntrega == FuenteReporte.Becario
                && comando.HashComprobanteSha256 == Convert.ToHexString(SHA256.HashData(_pdf))
                && comando.TamanioComprobanteBytes == _pdf.Length),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HashIncorrectoResponde400SinSubirArchivo()
    {
        var becaId = Guid.CreateVersion7();
        var postulanteId = Guid.CreateVersion7();
        var archivos = CrearAlmacen();
        using var fabrica = CrearFabrica(becaId, postulanteId,
            Substitute.For<ICommandDispatcher>(), archivos);
        using var cliente = fabrica.CreateClient();
        Autenticar(cliente, "BECARIO", postulanteId: postulanteId);
        using var formulario = CrearFormulario(hash: new string('0', 64));

        var respuesta = await cliente.PostAsync(Ruta(becaId), formulario);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        await archivos.DidNotReceive().SubirAsync(Arg.Any<Stream>(),
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RechazaArchivoMayorA5MbAntesDeSubirlo()
    {
        var becaId = Guid.CreateVersion7();
        var postulanteId = Guid.CreateVersion7();
        var archivos = CrearAlmacen();
        using var fabrica = CrearFabrica(becaId, postulanteId,
            Substitute.For<ICommandDispatcher>(), archivos);
        using var cliente = fabrica.CreateClient();
        Autenticar(cliente, "BECARIO", postulanteId: postulanteId);
        using var formulario = CrearFormulario(contenido: new byte[5 * 1024 * 1024 + 1]);

        var respuesta = await cliente.PostAsync(Ruta(becaId), formulario);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        await archivos.DidNotReceive().SubirAsync(Arg.Any<Stream>(),
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RechazaArchivoSinFirmaPdf()
    {
        var becaId = Guid.CreateVersion7();
        var postulanteId = Guid.CreateVersion7();
        var archivos = CrearAlmacen();
        using var fabrica = CrearFabrica(becaId, postulanteId,
            Substitute.For<ICommandDispatcher>(), archivos);
        using var cliente = fabrica.CreateClient();
        Autenticar(cliente, "BECARIO", postulanteId: postulanteId);
        using var formulario = CrearFormulario(contenido: Encoding.UTF8.GetBytes("no es pdf"));

        var respuesta = await cliente.PostAsync(Ruta(becaId), formulario);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        await archivos.DidNotReceive().SubirAsync(Arg.Any<Stream>(),
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task BecarioAjenoYUniversidadSinVinculoResponden403()
    {
        var becaId = Guid.CreateVersion7();
        using var fabrica = CrearFabrica(becaId, Guid.CreateVersion7(),
            Substitute.For<ICommandDispatcher>(), CrearAlmacen());
        using var becario = fabrica.CreateClient();
        Autenticar(becario, "BECARIO", postulanteId: Guid.CreateVersion7());
        using var formularioBecario = CrearFormulario();
        var respuestaBecario = await becario.PostAsync(Ruta(becaId), formularioBecario);

        using var universidad = fabrica.CreateClient();
        Autenticar(universidad, "ENLACE_UNIVERSIDAD");
        using var formularioUniversidad = CrearFormulario();
        var respuestaUniversidad = await universidad.PostAsync(
            Ruta(becaId), formularioUniversidad);

        Assert.Equal(HttpStatusCode.Forbidden, respuestaBecario.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, respuestaUniversidad.StatusCode);
    }

    [Fact]
    public async Task CoordinadorConAlcanceY2FaEvaluaCon200()
    {
        var becaId = Guid.CreateVersion7();
        var reporte = CrearReporte(becaId);
        var evaluacion = new EvaluacionPermanenciaDto(Guid.CreateVersion7(),
            reporte.Id, becaId, DateTimeOffset.UtcNow, true, [], null, null,
            EstadoConsecuencia.PendienteConfirmacion, null, null, null);
        var comandos = Substitute.For<ICommandDispatcher>();
        comandos.EnviarAsync<EvaluarPermanenciaCommand, EvaluacionPermanenciaDto>(
            Arg.Any<EvaluarPermanenciaCommand>(), Arg.Any<CancellationToken>())
            .Returns(evaluacion);
        using var fabrica = CrearFabrica(becaId, Guid.CreateVersion7(),
            comandos, CrearAlmacen(), reporte);
        using var cliente = fabrica.CreateClient();
        Autenticar(cliente, "COORDINADOR_PROGRAMA", programaId: _programaId,
            con2Fa: true);

        var respuesta = await cliente.PostAsync(
            $"{Ruta(becaId)}/{reporte.Id}/evaluaciones", null);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        await comandos.Received(1).EnviarAsync<
            EvaluarPermanenciaCommand, EvaluacionPermanenciaDto>(
            Arg.Is<EvaluarPermanenciaCommand>(comando =>
                comando.ReporteAcademicoId == reporte.Id), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CoordinadorConAlcanceY2FaPuedeEnviarOtpParaConsecuencia()
    {
        var becaId = Guid.CreateVersion7();
        var reporte = CrearReporte(becaId);
        var evaluacion = new EvaluacionPermanenciaDto(Guid.CreateVersion7(),
            reporte.Id, becaId, DateTimeOffset.UtcNow, false, [],
            ConsecuenciaPermanencia.Revocacion, ConsecuenciaPermanencia.Revocacion,
            EstadoConsecuencia.Confirmada, null, null, null);
        var comandos = Substitute.For<ICommandDispatcher>();
        comandos.EnviarAsync<AplicarConsecuenciaPermanenciaCommand, EvaluacionPermanenciaDto>(
            Arg.Any<AplicarConsecuenciaPermanenciaCommand>(), Arg.Any<CancellationToken>())
            .Returns(evaluacion);
        using var fabrica = CrearFabrica(becaId, Guid.CreateVersion7(),
            comandos, CrearAlmacen(), reporte);
        using var cliente = fabrica.CreateClient();
        Autenticar(cliente, "COORDINADOR_PROGRAMA", programaId: _programaId,
            con2Fa: true);
        cliente.DefaultRequestHeaders.Add("X-Autorizacion-OTP-Id",
            Guid.CreateVersion7().ToString());

        var respuesta = await cliente.PostAsJsonAsync(
            $"{Ruta(becaId)}/{reporte.Id}/consecuencia", new { CodigoOtp = "123456" });

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        await comandos.Received(1).EnviarAsync<
            AplicarConsecuenciaPermanenciaCommand, EvaluacionPermanenciaDto>(
            Arg.Is<AplicarConsecuenciaPermanenciaCommand>(comando =>
                comando.ReporteAcademicoId == reporte.Id
                && comando.CodigoOtp == "123456"), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EvaluacionRepetidaResponde409()
    {
        var becaId = Guid.CreateVersion7();
        var reporte = CrearReporte(becaId);
        var comandos = Substitute.For<ICommandDispatcher>();
        comandos.EnviarAsync<EvaluarPermanenciaCommand, EvaluacionPermanenciaDto>(
            Arg.Any<EvaluarPermanenciaCommand>(), Arg.Any<CancellationToken>())
            .Returns<EvaluacionPermanenciaDto>(_ =>
                throw new ConflictoOperacionException("El reporte ya fue evaluado."));
        using var fabrica = CrearFabrica(becaId, Guid.CreateVersion7(),
            comandos, CrearAlmacen(), reporte);
        using var cliente = fabrica.CreateClient();
        Autenticar(cliente, "COORDINADOR_PROGRAMA", programaId: _programaId,
            con2Fa: true);

        var respuesta = await cliente.PostAsync(
            $"{Ruta(becaId)}/{reporte.Id}/evaluaciones", null);

        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
    }

    [Fact]
    public async Task CoordinadorSinAlcanceNoPuedeEvaluar()
    {
        var becaId = Guid.CreateVersion7();
        var reporte = CrearReporte(becaId);
        var comandos = Substitute.For<ICommandDispatcher>();
        using var fabrica = CrearFabrica(becaId, Guid.CreateVersion7(),
            comandos, CrearAlmacen(), reporte);
        using var cliente = fabrica.CreateClient();
        Autenticar(cliente, "COORDINADOR_PROGRAMA",
            programaId: Guid.CreateVersion7(), con2Fa: true);

        var respuesta = await cliente.PostAsync(
            $"{Ruta(becaId)}/{reporte.Id}/evaluaciones", null);

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
        await comandos.DidNotReceive().EnviarAsync<
            EvaluarPermanenciaCommand, EvaluacionPermanenciaDto>(
            Arg.Any<EvaluarPermanenciaCommand>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("evaluaciones/confirmacion", "BECARIO", false, 403)]
    [InlineData("consecuencia", "BECARIO", false, 403)]
    [InlineData("evaluaciones/confirmacion", "COORDINADOR_PROGRAMA", false, 401)]
    [InlineData("consecuencia", "COORDINADOR_PROGRAMA", false, 401)]
    [InlineData("evaluaciones/confirmacion", "COORDINADOR_PROGRAMA", true, 403)]
    [InlineData("consecuencia", "COORDINADOR_PROGRAMA", true, 403)]
    public async Task DecisionYAplicacionExigenRolSegundoFactorYPrograma(
        string operacion, string rol, bool con2Fa, int estado)
    {
        var becaId = Guid.CreateVersion7();
        var reporte = CrearReporte(becaId);
        var comandos = Substitute.For<ICommandDispatcher>();
        using var fabrica = CrearFabrica(becaId, Guid.CreateVersion7(), comandos, CrearAlmacen(), reporte);
        using var cliente = fabrica.CreateClient();
        Autenticar(cliente, rol, programaId: con2Fa ? Guid.CreateVersion7() : _programaId, con2Fa: con2Fa);

        var respuesta = await cliente.PostAsJsonAsync($"{Ruta(becaId)}/{reporte.Id}/{operacion}",
            new { Confirmar = true, MotivoDecision = "Promedio insuficiente", SiguientePasoBecario = "Acudir a tutoría" });

        Assert.Equal(estado, (int)respuesta.StatusCode);
        Assert.Empty(comandos.ReceivedCalls());
    }

    [Theory]
    [InlineData("correcto", 201)]
    [InlineData("hash", 400)]
    [InlineData("fallo-registro", 409)]
    [InlineData("sin-constancia", 400)]
    public async Task ValidaAmbosPdfYCompensaSoloLosArchivosSubidos(string caso, int estado)
    {
        var becaId = Guid.CreateVersion7();
        var titular = Guid.CreateVersion7();
        var comandos = Substitute.For<ICommandDispatcher>();
        comandos.EnviarAsync<RegistrarReporteAcademicoCommand, ReporteAcademicoDto>(
                Arg.Any<RegistrarReporteAcademicoCommand>(), Arg.Any<CancellationToken>())
            .Returns(_ => caso == "fallo-registro" ? throw new ConflictoOperacionException("Duplicado")
                : ReporteAcademicoDto.Desde(CrearReporte(becaId)));
        var archivos = Substitute.For<IAlmacenamientoArchivos>();
        var hash = Convert.ToHexString(SHA256.HashData(_pdf));
        var notas = new ArchivoAlmacenado("gs://becas/notas.pdf", hash, _pdf.Length);
        var servicio = new ArchivoAlmacenado("gs://becas/horas.pdf", hash, _pdf.Length);
        archivos.SubirAsync(Arg.Any<Stream>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(notas, servicio);
        using var fabrica = CrearFabrica(becaId, titular, comandos, archivos);
        using var cliente = fabrica.CreateClient();
        Autenticar(cliente, "BECARIO", titular);
        using var formulario = CrearFormulario();
        formulario.Add(new StringContent("40"), "horasServicioCumplidas");
        if (caso != "sin-constancia")
        {
            var pdf = new ByteArrayContent(_pdf);
            pdf.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
            formulario.Add(pdf, "archivoServicio", "constancia.pdf");
            formulario.Add(new StringContent(caso == "hash" ? new string('0', 64) : hash),
                "hashComprobanteServicioSha256");
        }

        var respuesta = await cliente.PostAsync(Ruta(becaId), formulario);

        Assert.Equal(estado, (int)respuesta.StatusCode);
        await archivos.Received(estado == 400 ? 0 : 2).SubirAsync(
            Arg.Any<Stream>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        foreach (var archivo in new[] { notas, servicio })
            await archivos.Received(estado == 409 ? 1 : 0).EliminarAsync(archivo.Url, Arg.Any<CancellationToken>());
        await comandos.Received(estado == 400 ? 0 : 1).EnviarAsync<RegistrarReporteAcademicoCommand, ReporteAcademicoDto>(
            Arg.Is<RegistrarReporteAcademicoCommand>(c => c.UrlComprobanteServicio == servicio.Url
                && c.HashComprobanteServicioSha256 == hash), Arg.Any<CancellationToken>());
    }

    private static readonly Guid _programaId = Guid.CreateVersion7();

    private WebApplicationFactory<Program> CrearFabrica(
        Guid becaId, Guid postulanteId, ICommandDispatcher comandos,
        IAlmacenamientoArchivos archivos, ReporteAcademico? reporte = null,
        Guid? universidadId = null, IVinculoProgramaUniversidad? vinculo = null)
        => _base.WithWebHostBuilder(builder => builder.ConfigureTestServices(servicios =>
        {
            var becas = Substitute.For<IConsultasBeca>();
            becas.ObtenerRecursoBecaAsync(becaId, Arg.Any<CancellationToken>())
                .Returns(new RecursoBecaDto(becaId, _programaId, postulanteId, universidadId));
            if (universidadId is Guid universidad)
                becas.ObtenerDestinoReporteAsync("BECA-RF24", Arg.Any<CancellationToken>())
                    .Returns(new DestinoReporteAcademicoDto(becaId, _programaId, Guid.CreateVersion7(), universidad));
            if (vinculo is not null)
                servicios.AddSingleton(vinculo);
            var reportes = Substitute.For<IReporteAcademicoRepository>();
            if (reporte is not null)
                reportes.ObtenerParaConsultaAsync(reporte.Id, Arg.Any<CancellationToken>())
                    .Returns(reporte);
            servicios.RemoveAll<ICommandDispatcher>();
            servicios.AddSingleton(comandos);
            servicios.RemoveAll<IConsultasBeca>();
            servicios.AddSingleton(becas);
            servicios.RemoveAll<IReporteAcademicoRepository>();
            servicios.AddSingleton(reportes);
            servicios.RemoveAll<IAlmacenamientoArchivos>();
            servicios.AddSingleton(archivos);
        }));

    private static IAlmacenamientoArchivos CrearAlmacen()
    {
        var archivos = Substitute.For<IAlmacenamientoArchivos>();
        archivos.SubirAsync(Arg.Any<Stream>(), Arg.Any<string>(),
            Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new ArchivoAlmacenado("gs://becas/reportes/notas.pdf",
                Convert.ToHexString(SHA256.HashData(_pdf)), _pdf.Length));
        return archivos;
    }

    private static MultipartFormDataContent CrearFormulario(
        string? hash = null, byte[]? contenido = null, Guid? universidadId = null)
    {
        contenido ??= _pdf;
        var formulario = new MultipartFormDataContent();
        formulario.Add(new StringContent(Guid.CreateVersion7().ToString()), "periodoAcademicoId");
        formulario.Add(new StringContent("17"), "promedioPeriodo");
        formulario.Add(new StringContent("5"), "materiasAprobadas");
        formulario.Add(new StringContent("0"), "materiasReprobadas");
        formulario.Add(new StringContent("0"), "materiasCursando");
        formulario.Add(new StringContent("20"), "creditosAprobados");
        formulario.Add(new StringContent("MATRICULADO"), "estadoMatricula");
        formulario.Add(new StringContent((universidadId ?? Guid.CreateVersion7()).ToString()), "universidadAliadaId");
        formulario.Add(new StringContent(hash ?? Convert.ToHexString(SHA256.HashData(contenido))),
            "hashSha256");
        var archivo = new ByteArrayContent(contenido);
        archivo.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        formulario.Add(archivo, "archivo", "notas.pdf");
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

    private static string Ruta(Guid becaId)
        => $"/api/v1/becas/{becaId}/reportes-academicos";

    private static ReporteAcademico CrearReporte(Guid becaId)
        => ReporteAcademico.Registrar(new DatosReporteAcademico(
            becaId, Guid.CreateVersion7(), 17m, 5, 0, 0, 20,
            EstadoMatricula.Matriculado, "gs://becas/reportes/notas.pdf",
            new string('a', 64), 1024, "application/pdf", FuenteReporte.Becario,
            Guid.CreateVersion7(), new DateOnly(2026, 11, 25)),
            new ContextoOperacion(Guid.CreateVersion7(), Guid.CreateVersion7(),
                DateTimeOffset.UtcNow));
}
