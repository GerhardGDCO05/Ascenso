using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Postulaciones.Api.Controllers.v1;
using Ascenso.Postulaciones.Application.Borradores.DTOs;
using Ascenso.Postulaciones.Domain.Borradores.Agregados;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using Ascenso.Postulaciones.Domain.Postulantes.Agregados;
using Ascenso.Postulaciones.Domain.Postulantes.ObjetosValor;
using Ascenso.Postulaciones.IntegrationTests.Compartido;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Ascenso.Postulaciones.IntegrationTests.Controllers;

public sealed class BorradoresPostulacionControllerTests : IClassFixture<PostulacionesWebApplicationFactory>
{
    private static readonly DateTimeOffset _ahora = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);
    private readonly PostulacionesWebApplicationFactory _fabricaBase;

    public BorradoresPostulacionControllerTests(PostulacionesWebApplicationFactory fabricaBase)
    {
        _fabricaBase = fabricaBase;
    }

    [Fact]
    public async Task Post_Debe_Retornar201CreatedConDocumentos_Cuando_CumpleTodasLasValidaciones()
    {
        var usuarioId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(usuarioId);
        var convocatoria = CrearConvocatoria();

        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        var borradorRepo = Substitute.For<IBorradorPostulacionRepository>();
        var convocatoriasClient = Substitute.For<IConvocatoriasClient>();
        var programasClient = Substitute.For<IProgramasClient>();
        var becasClient = Substitute.For<IBecasActivasClient>();

        ConfigurarExito(
            postulante,
            convocatoria,
            postulanteRepo,
            borradorRepo,
            convocatoriasClient,
            programasClient,
            becasClient);

        using var fabrica = CrearFabrica(postulanteRepo, borradorRepo, convocatoriasClient, programasClient, becasClient);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, usuarioId);

        var respuesta = await cliente.PostAsJsonAsync(
            "/api/v1/borradores-postulacion",
            new IniciarORetomarBorradorRequest(convocatoria.Id));

        respuesta.StatusCode.Should().Be(HttpStatusCode.Created);
        var dto = await respuesta.Content.ReadFromJsonAsync<BorradorPostulacionDto>();
        dto.Should().NotBeNull();
        dto!.PostulanteId.Should().Be(postulante.Id);
        dto.ConvocatoriaId.Should().Be(convocatoria.Id);
        dto.Estado.Should().Be("EN_PROGRESO");
        dto.DocumentosRequeridos.Should().ContainSingle();
    }

    [Fact]
    public async Task Post_Debe_Retornar200Ok_Cuando_RetomaBorradorEnProgresoExistente()
    {
        var usuarioId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(usuarioId);
        var convocatoria = CrearConvocatoria();
        var existente = BorradorPostulacion.Crear(
            postulante.Id,
            convocatoria.Id,
            convocatoria.ProgramaBecaId,
            convocatoria.PeriodoAcademicoId,
            usuarioId,
            _ahora.AddHours(-1));

        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        var borradorRepo = Substitute.For<IBorradorPostulacionRepository>();
        var convocatoriasClient = Substitute.For<IConvocatoriasClient>();
        var programasClient = Substitute.For<IProgramasClient>();
        var becasClient = Substitute.For<IBecasActivasClient>();

        ConfigurarExito(
            postulante,
            convocatoria,
            postulanteRepo,
            borradorRepo,
            convocatoriasClient,
            programasClient,
            becasClient,
            borradorExistente: existente);

        using var fabrica = CrearFabrica(postulanteRepo, borradorRepo, convocatoriasClient, programasClient, becasClient);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, usuarioId);

        var respuesta = await cliente.PostAsJsonAsync(
            "/api/v1/borradores-postulacion",
            new IniciarORetomarBorradorRequest(convocatoria.Id));

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var dto = await respuesta.Content.ReadFromJsonAsync<BorradorPostulacionDto>();
        dto.Should().NotBeNull();
        dto!.Id.Should().Be(existente.Id);
    }

    [Fact]
    public async Task Post_Debe_Retornar400_Cuando_ConvocatoriaIdEsVacio()
    {
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(_fabricaBase, Guid.NewGuid());

        var respuesta = await cliente.PostAsJsonAsync(
            "/api/v1/borradores-postulacion",
            new IniciarORetomarBorradorRequest(Guid.Empty));

        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        await VerificarCodigoErrorAsync(respuesta, "CONVOCATORIA_ID_REQUERIDO");
    }

    [Fact]
    public async Task Endpoints_Debe_Retornar401_Cuando_NoHayToken()
    {
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAnonimo(_fabricaBase);

        var post = await cliente.PostAsJsonAsync(
            "/api/v1/borradores-postulacion",
            new IniciarORetomarBorradorRequest(Guid.NewGuid()));
        var mios = await cliente.GetAsync("/api/v1/borradores-postulacion/mios");
        var detalle = await cliente.GetAsync($"/api/v1/borradores-postulacion/{Guid.NewGuid():D}");

        post.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        mios.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        detalle.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Post_Debe_Retornar422PerfilIncompleto_Cuando_PerfilEstaIncompleto()
    {
        var usuarioId = Guid.NewGuid();
        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        postulanteRepo.ObtenerPorUsuarioIdAsync(usuarioId, Arg.Any<CancellationToken>())
            .Returns(CrearPostulanteIncompleto(usuarioId));

        using var fabrica = CrearFabrica(postulanteRepo: postulanteRepo);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, usuarioId);

        var respuesta = await cliente.PostAsJsonAsync(
            "/api/v1/borradores-postulacion",
            new IniciarORetomarBorradorRequest(Guid.NewGuid()));

        respuesta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await VerificarCodigoErrorAsync(respuesta, "PERFIL_INCOMPLETO");
    }

    [Fact]
    public async Task Post_Debe_Retornar404ConvocatoriaNoEncontrada_Cuando_NoExisteEnMsPrg()
    {
        var usuarioId = Guid.NewGuid();
        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        var convocatoriasClient = Substitute.For<IConvocatoriasClient>();
        postulanteRepo.ObtenerPorUsuarioIdAsync(usuarioId, Arg.Any<CancellationToken>())
            .Returns(CrearPostulanteCompleto(usuarioId));
        convocatoriasClient.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns((ConvocatoriaInformacion?)null);

        using var fabrica = CrearFabrica(postulanteRepo: postulanteRepo, convocatoriasClient: convocatoriasClient);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, usuarioId);

        var respuesta = await cliente.PostAsJsonAsync(
            "/api/v1/borradores-postulacion",
            new IniciarORetomarBorradorRequest(Guid.NewGuid()));

        respuesta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await VerificarCodigoErrorAsync(respuesta, "CONVOCATORIA_NO_ENCONTRADA");
    }

    [Fact]
    public async Task Post_Debe_Retornar422ConvocatoriaCerrada_Cuando_SuperoFechaCierre235959UtcMenos4()
    {
        var usuarioId = Guid.NewGuid();
        var cierre = new DateTimeOffset(2026, 12, 20, 23, 59, 59, TimeSpan.FromHours(-4));
        var convocatoria = CrearConvocatoria(
            apertura: new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.FromHours(-4)),
            cierre: cierre);

        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        var convocatoriasClient = Substitute.For<IConvocatoriasClient>();
        postulanteRepo.ObtenerPorUsuarioIdAsync(usuarioId, Arg.Any<CancellationToken>())
            .Returns(CrearPostulanteCompleto(usuarioId));
        convocatoriasClient.ObtenerPorIdAsync(convocatoria.Id, Arg.Any<CancellationToken>())
            .Returns(convocatoria);

        using var fabrica = CrearFabrica(
            postulanteRepo: postulanteRepo,
            convocatoriasClient: convocatoriasClient,
            reloj: new FakeTimeProvider(cierre.AddSeconds(1)));
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, usuarioId);

        var respuesta = await cliente.PostAsJsonAsync(
            "/api/v1/borradores-postulacion",
            new IniciarORetomarBorradorRequest(convocatoria.Id));

        respuesta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await VerificarCodigoErrorAsync(respuesta, "CONVOCATORIA_CERRADA");
    }

    [Fact]
    public async Task Post_Debe_Retornar422DobleBeneficio_Cuando_TieneBecaTotalActiva()
    {
        var usuarioId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(usuarioId);
        var convocatoria = CrearConvocatoria();

        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        var borradorRepo = Substitute.For<IBorradorPostulacionRepository>();
        var convocatoriasClient = Substitute.For<IConvocatoriasClient>();
        var programasClient = Substitute.For<IProgramasClient>();
        var becasClient = Substitute.For<IBecasActivasClient>();

        ConfigurarExito(
            postulante,
            convocatoria,
            postulanteRepo,
            borradorRepo,
            convocatoriasClient,
            programasClient,
            becasClient,
            politica: new ProgramaBecaPolitica(convocatoria.ProgramaBecaId, ModalidadCobertura.Total, false),
            becasActivas:
            [
                new BecaActivaInformacion(
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    "ACTIVA",
                    ModalidadCobertura.Total,
                    false)
            ]);

        using var fabrica = CrearFabrica(postulanteRepo, borradorRepo, convocatoriasClient, programasClient, becasClient);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, usuarioId);

        var respuesta = await cliente.PostAsJsonAsync(
            "/api/v1/borradores-postulacion",
            new IniciarORetomarBorradorRequest(convocatoria.Id));

        respuesta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await VerificarCodigoErrorAsync(respuesta, "DOBLE_BENEFICIO");
    }

    [Fact]
    public async Task Post_Debe_Retornar409PostulacionDuplicada_Cuando_BorradorYaFueEnviado()
    {
        var usuarioId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(usuarioId);
        var convocatoria = CrearConvocatoria();
        var enviado = BorradorPostulacion.Crear(
            postulante.Id,
            convocatoria.Id,
            convocatoria.ProgramaBecaId,
            convocatoria.PeriodoAcademicoId,
            usuarioId,
            _ahora.AddDays(-1));
        enviado.MarcarComoEnviado(usuarioId, _ahora.AddHours(-2));

        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        var borradorRepo = Substitute.For<IBorradorPostulacionRepository>();
        var convocatoriasClient = Substitute.For<IConvocatoriasClient>();
        var programasClient = Substitute.For<IProgramasClient>();
        var becasClient = Substitute.For<IBecasActivasClient>();

        ConfigurarExito(
            postulante,
            convocatoria,
            postulanteRepo,
            borradorRepo,
            convocatoriasClient,
            programasClient,
            becasClient,
            borradorExistente: enviado);

        using var fabrica = CrearFabrica(postulanteRepo, borradorRepo, convocatoriasClient, programasClient, becasClient);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, usuarioId);

        var respuesta = await cliente.PostAsJsonAsync(
            "/api/v1/borradores-postulacion",
            new IniciarORetomarBorradorRequest(convocatoria.Id));

        respuesta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await VerificarCodigoErrorAsync(respuesta, "POSTULACION_DUPLICADA");
    }

    [Fact]
    public async Task Post_Debe_Retornar503_Cuando_MsBecNoEstaDisponible()
    {
        var usuarioId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(usuarioId);
        var convocatoria = CrearConvocatoria();

        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        var borradorRepo = Substitute.For<IBorradorPostulacionRepository>();
        var convocatoriasClient = Substitute.For<IConvocatoriasClient>();
        var programasClient = Substitute.For<IProgramasClient>();
        var becasClient = Substitute.For<IBecasActivasClient>();

        ConfigurarExito(
            postulante,
            convocatoria,
            postulanteRepo,
            borradorRepo,
            convocatoriasClient,
            programasClient,
            becasClient);
        becasClient.ConsultarActivasAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new DependenciaNoDisponibleException());

        using var fabrica = CrearFabrica(postulanteRepo, borradorRepo, convocatoriasClient, programasClient, becasClient);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, usuarioId);

        var respuesta = await cliente.PostAsJsonAsync(
            "/api/v1/borradores-postulacion",
            new IniciarORetomarBorradorRequest(convocatoria.Id));

        respuesta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        await VerificarCodigoErrorAsync(respuesta, "DEPENDENCIA_NO_DISPONIBLE");
    }

    [Fact]
    public async Task GetMios_Debe_Retornar200ConBorradoresPropios()
    {
        var usuarioId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(usuarioId);
        var borrador = BorradorPostulacion.Crear(
            postulante.Id,
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            usuarioId,
            _ahora);

        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        var borradorRepo = Substitute.For<IBorradorPostulacionRepository>();
        postulanteRepo.ObtenerPorUsuarioIdAsync(usuarioId, Arg.Any<CancellationToken>())
            .Returns(postulante);
        borradorRepo.ListarPorPostulanteAsync(postulante.Id, Arg.Any<CancellationToken>())
            .Returns([borrador]);

        using var fabrica = CrearFabrica(postulanteRepo: postulanteRepo, borradorRepo: borradorRepo);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, usuarioId);

        var respuesta = await cliente.GetAsync("/api/v1/borradores-postulacion/mios");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var lista = await respuesta.Content.ReadFromJsonAsync<IReadOnlyList<BorradorPostulacionResumenDto>>();
        lista.Should().ContainSingle(b => b.Id == borrador.Id);
    }

    [Fact]
    public async Task GetPorId_Debe_Retornar200ParaPropioY404ParaAjeno()
    {
        var usuarioId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(usuarioId);
        var convocatoria = CrearConvocatoria();

        var borradorPropio = BorradorPostulacion.Crear(
            postulante.Id,
            convocatoria.Id,
            convocatoria.ProgramaBecaId,
            convocatoria.PeriodoAcademicoId,
            usuarioId,
            _ahora);

        var borradorAjeno = BorradorPostulacion.Crear(
            Guid.NewGuid(),
            convocatoria.Id,
            convocatoria.ProgramaBecaId,
            convocatoria.PeriodoAcademicoId,
            Guid.NewGuid(),
            _ahora);

        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        var borradorRepo = Substitute.For<IBorradorPostulacionRepository>();
        var convocatoriasClient = Substitute.For<IConvocatoriasClient>();
        postulanteRepo.ObtenerPorUsuarioIdAsync(usuarioId, Arg.Any<CancellationToken>())
            .Returns(postulante);
        borradorRepo.ObtenerPorIdAsync(borradorPropio.Id, Arg.Any<CancellationToken>())
            .Returns(borradorPropio);
        borradorRepo.ObtenerPorIdAsync(borradorAjeno.Id, Arg.Any<CancellationToken>())
            .Returns(borradorAjeno);
        convocatoriasClient.ObtenerPorIdAsync(convocatoria.Id, Arg.Any<CancellationToken>())
            .Returns(convocatoria);

        using var fabrica = CrearFabrica(
            postulanteRepo: postulanteRepo,
            borradorRepo: borradorRepo,
            convocatoriasClient: convocatoriasClient);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, usuarioId);

        var respuestaPropio = await cliente.GetAsync($"/api/v1/borradores-postulacion/{borradorPropio.Id:D}");
        respuestaPropio.StatusCode.Should().Be(HttpStatusCode.OK);
        var dto = await respuestaPropio.Content.ReadFromJsonAsync<BorradorPostulacionDto>();
        dto.Should().NotBeNull();
        dto!.Id.Should().Be(borradorPropio.Id);

        var respuestaAjeno = await cliente.GetAsync($"/api/v1/borradores-postulacion/{borradorAjeno.Id:D}");
        respuestaAjeno.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await VerificarCodigoErrorAsync(respuestaAjeno, "BORRADOR_NO_ENCONTRADO");
    }

    private WebApplicationFactory<Program> CrearFabrica(
        IPostulanteRepository? postulanteRepo = null,
        IBorradorPostulacionRepository? borradorRepo = null,
        IConvocatoriasClient? convocatoriasClient = null,
        IProgramasClient? programasClient = null,
        IBecasActivasClient? becasClient = null,
        FakeTimeProvider? reloj = null,
        IAlmacenamientoArchivosBorrador? almacenamiento = null)
        => _fabricaBase.ConConfiguracion(
            servicios =>
            {
                if (postulanteRepo is not null)
                {
                    PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, postulanteRepo);
                }

                if (borradorRepo is not null)
                {
                    PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, borradorRepo);
                }

                if (convocatoriasClient is not null)
                {
                    PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, convocatoriasClient);
                }

                if (programasClient is not null)
                {
                    PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, programasClient);
                }

                if (becasClient is not null)
                {
                    PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, becasClient);
                }

                if (almacenamiento is not null)
                {
                    PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, almacenamiento);
                }
            },
            reloj ?? new FakeTimeProvider(_ahora));

    [Fact]
    public async Task PutDocumento_Debe_Retornar200OkYRegistrarDocumento_Cuando_ArchivoEsValido()
    {
        var usuarioId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(usuarioId);
        var convocatoria = CrearConvocatoria();
        var requisitoId = convocatoria.DocumentosRequeridos[0].Id;
        var borrador = BorradorPostulacion.Crear(
            postulante.Id,
            convocatoria.Id,
            convocatoria.ProgramaBecaId,
            convocatoria.PeriodoAcademicoId,
            usuarioId,
            _ahora.AddHours(-1));

        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        var borradorRepo = Substitute.For<IBorradorPostulacionRepository>();
        var convocatoriasClient = Substitute.For<IConvocatoriasClient>();
        var almacenamiento = Substitute.For<IAlmacenamientoArchivosBorrador>();

        postulanteRepo.ObtenerPorUsuarioIdAsync(usuarioId, Arg.Any<CancellationToken>()).Returns(postulante);
        borradorRepo.ObtenerParaActualizarPorIdAsync(borrador.Id, Arg.Any<CancellationToken>()).Returns(borrador);
        convocatoriasClient.ObtenerPorIdAsync(convocatoria.Id, Arg.Any<CancellationToken>()).Returns(convocatoria);
        almacenamiento.SubirAsync(
                Arg.Any<Stream>(),
                "application/pdf",
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns(new ResultadoArchivoAlmacenado("borradores/cedula.pdf", new string('a', 64), 9));

        using var fabrica = CrearFabrica(postulanteRepo, borradorRepo, convocatoriasClient, almacenamiento: almacenamiento);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, usuarioId);
        using var contenido = CrearMultipartPdf("cedula.pdf", "%PDF-1.7\n"u8.ToArray());

        var respuesta = await cliente.PutAsync(
            $"/api/v1/borradores-postulacion/{borrador.Id}/documentos/{requisitoId}",
            contenido);

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var dto = await respuesta.Content.ReadFromJsonAsync<DocumentoSoporteBorradorDto>();
        dto.Should().NotBeNull();
        dto!.DocumentoRequeridoId.Should().Be(requisitoId);
        dto.NombreArchivoOriginal.Should().Be("cedula.pdf");
        dto.TipoMime.Should().Be("application/pdf");
    }

    [Fact]
    public async Task PutDocumento_Debe_Retornar200OkYEliminarArchivoAnterior_Cuando_ReemplazaDocumentoExistente()
    {
        var usuarioId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(usuarioId);
        var convocatoria = CrearConvocatoria();
        var requisitoId = convocatoria.DocumentosRequeridos[0].Id;
        var borrador = BorradorPostulacion.Crear(
            postulante.Id,
            convocatoria.Id,
            convocatoria.ProgramaBecaId,
            convocatoria.PeriodoAcademicoId,
            usuarioId,
            _ahora.AddHours(-2));
        borrador.RegistrarOReemplazarDocumento(
            requisitoId,
            "anterior.pdf",
            "application/pdf",
            100,
            "borradores/anterior.pdf",
            new string('0', 64),
            usuarioId,
            _ahora.AddHours(-1));

        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        var borradorRepo = Substitute.For<IBorradorPostulacionRepository>();
        var convocatoriasClient = Substitute.For<IConvocatoriasClient>();
        var almacenamiento = Substitute.For<IAlmacenamientoArchivosBorrador>();

        postulanteRepo.ObtenerPorUsuarioIdAsync(usuarioId, Arg.Any<CancellationToken>()).Returns(postulante);
        borradorRepo.ObtenerParaActualizarPorIdAsync(borrador.Id, Arg.Any<CancellationToken>()).Returns(borrador);
        convocatoriasClient.ObtenerPorIdAsync(convocatoria.Id, Arg.Any<CancellationToken>()).Returns(convocatoria);
        almacenamiento.SubirAsync(
                Arg.Any<Stream>(),
                "application/pdf",
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns(new ResultadoArchivoAlmacenado("borradores/nuevo.pdf", new string('b', 64), 9));

        using var fabrica = CrearFabrica(postulanteRepo, borradorRepo, convocatoriasClient, almacenamiento: almacenamiento);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, usuarioId);
        using var contenido = CrearMultipartPdf("nuevo.pdf", "%PDF-1.7\n"u8.ToArray());

        var respuesta = await cliente.PutAsync(
            $"/api/v1/borradores-postulacion/{borrador.Id}/documentos/{requisitoId}",
            contenido);

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        await almacenamiento.Received(1).EliminarAsync("borradores/anterior.pdf", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PutDocumento_Debe_Retornar401Unauthorized_Cuando_NoEstaAutenticado()
    {
        using var cliente = _fabricaBase.CreateClient();
        using var contenido = CrearMultipartPdf("cedula.pdf", "%PDF-1.7\n"u8.ToArray());

        var respuesta = await cliente.PutAsync(
            $"/api/v1/borradores-postulacion/{Guid.NewGuid()}/documentos/{Guid.NewGuid()}",
            contenido);

        respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task PutDocumento_Debe_Retornar404NotFound_Cuando_BorradorPerteneceAOtroPostulante()
    {
        var usuarioId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(usuarioId);
        var convocatoria = CrearConvocatoria();
        var borradorAjeno = BorradorPostulacion.Crear(
            Guid.NewGuid(),
            convocatoria.Id,
            convocatoria.ProgramaBecaId,
            convocatoria.PeriodoAcademicoId,
            Guid.NewGuid(),
            _ahora.AddHours(-1));

        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        var borradorRepo = Substitute.For<IBorradorPostulacionRepository>();
        postulanteRepo.ObtenerPorUsuarioIdAsync(usuarioId, Arg.Any<CancellationToken>()).Returns(postulante);
        borradorRepo.ObtenerParaActualizarPorIdAsync(borradorAjeno.Id, Arg.Any<CancellationToken>()).Returns(borradorAjeno);

        using var fabrica = CrearFabrica(postulanteRepo, borradorRepo);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, usuarioId);
        using var contenido = CrearMultipartPdf("cedula.pdf", "%PDF-1.7\n"u8.ToArray());

        var respuesta = await cliente.PutAsync(
            $"/api/v1/borradores-postulacion/{borradorAjeno.Id}/documentos/{convocatoria.DocumentosRequeridos[0].Id}",
            contenido);

        respuesta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await VerificarCodigoErrorAsync(respuesta, "BORRADOR_NO_ENCONTRADO");
    }

    [Fact]
    public async Task PutDocumento_Debe_Retornar409Conflict_Cuando_BorradorFueEnviado()
    {
        var usuarioId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(usuarioId);
        var convocatoria = CrearConvocatoria();
        var borradorEnviado = BorradorPostulacion.Crear(
            postulante.Id,
            convocatoria.Id,
            convocatoria.ProgramaBecaId,
            convocatoria.PeriodoAcademicoId,
            usuarioId,
            _ahora.AddHours(-2));
        borradorEnviado.MarcarComoEnviado(usuarioId, _ahora.AddHours(-1));

        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        var borradorRepo = Substitute.For<IBorradorPostulacionRepository>();
        postulanteRepo.ObtenerPorUsuarioIdAsync(usuarioId, Arg.Any<CancellationToken>()).Returns(postulante);
        borradorRepo.ObtenerParaActualizarPorIdAsync(borradorEnviado.Id, Arg.Any<CancellationToken>()).Returns(borradorEnviado);

        using var fabrica = CrearFabrica(postulanteRepo, borradorRepo);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, usuarioId);
        using var contenido = CrearMultipartPdf("cedula.pdf", "%PDF-1.7\n"u8.ToArray());

        var respuesta = await cliente.PutAsync(
            $"/api/v1/borradores-postulacion/{borradorEnviado.Id}/documentos/{convocatoria.DocumentosRequeridos[0].Id}",
            contenido);

        respuesta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await VerificarCodigoErrorAsync(respuesta, "BORRADOR_NO_EDITABLE");
    }

    [Fact]
    public async Task PutDocumento_Debe_Retornar422UnprocessableEntity_Cuando_ArchivoExcede5Mb()
    {
        var usuarioId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(usuarioId);
        var convocatoria = CrearConvocatoria();
        var borrador = BorradorPostulacion.Crear(
            postulante.Id,
            convocatoria.Id,
            convocatoria.ProgramaBecaId,
            convocatoria.PeriodoAcademicoId,
            usuarioId,
            _ahora.AddHours(-1));

        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        var borradorRepo = Substitute.For<IBorradorPostulacionRepository>();
        var convocatoriasClient = Substitute.For<IConvocatoriasClient>();
        postulanteRepo.ObtenerPorUsuarioIdAsync(usuarioId, Arg.Any<CancellationToken>()).Returns(postulante);
        borradorRepo.ObtenerParaActualizarPorIdAsync(borrador.Id, Arg.Any<CancellationToken>()).Returns(borrador);
        convocatoriasClient.ObtenerPorIdAsync(convocatoria.Id, Arg.Any<CancellationToken>()).Returns(convocatoria);

        var bytesExcedidos = new byte[(5 * 1024 * 1024) + 1];
        "%PDF-1.7\n"u8.ToArray().CopyTo(bytesExcedidos, 0);

        using var fabrica = CrearFabrica(postulanteRepo, borradorRepo, convocatoriasClient);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, usuarioId);
        using var contenido = CrearMultipartPdf("grande.pdf", bytesExcedidos);

        var respuesta = await cliente.PutAsync(
            $"/api/v1/borradores-postulacion/{borrador.Id}/documentos/{convocatoria.DocumentosRequeridos[0].Id}",
            contenido);

        respuesta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await VerificarCodigoErrorAsync(respuesta, "DOCUMENTO_SOPORTE_INVALIDO");
    }

    [Fact]
    public async Task PutDocumento_Debe_Retornar422UnprocessableEntity_Cuando_ArchivoEsCorrupto()
    {
        var usuarioId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(usuarioId);
        var convocatoria = CrearConvocatoria();
        var borrador = BorradorPostulacion.Crear(
            postulante.Id,
            convocatoria.Id,
            convocatoria.ProgramaBecaId,
            convocatoria.PeriodoAcademicoId,
            usuarioId,
            _ahora.AddHours(-1));

        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        var borradorRepo = Substitute.For<IBorradorPostulacionRepository>();
        var convocatoriasClient = Substitute.For<IConvocatoriasClient>();
        postulanteRepo.ObtenerPorUsuarioIdAsync(usuarioId, Arg.Any<CancellationToken>()).Returns(postulante);
        borradorRepo.ObtenerParaActualizarPorIdAsync(borrador.Id, Arg.Any<CancellationToken>()).Returns(borrador);
        convocatoriasClient.ObtenerPorIdAsync(convocatoria.Id, Arg.Any<CancellationToken>()).Returns(convocatoria);

        using var fabrica = CrearFabrica(postulanteRepo, borradorRepo, convocatoriasClient);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, usuarioId);
        using var contenido = CrearMultipartPdf("falso.pdf", "NO_ES_PDF"u8.ToArray());

        var respuesta = await cliente.PutAsync(
            $"/api/v1/borradores-postulacion/{borrador.Id}/documentos/{convocatoria.DocumentosRequeridos[0].Id}",
            contenido);

        respuesta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await VerificarCodigoErrorAsync(respuesta, "DOCUMENTO_SOPORTE_INVALIDO");
    }

    [Fact]
    public async Task PutDocumento_Debe_Retornar422UnprocessableEntity_Cuando_ConvocatoriaCerro()
    {
        var usuarioId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(usuarioId);
        var convocatoriaCerrada = CrearConvocatoria(
            apertura: _ahora.AddDays(-10),
            cierre: _ahora.AddDays(-1));
        var borrador = BorradorPostulacion.Crear(
            postulante.Id,
            convocatoriaCerrada.Id,
            convocatoriaCerrada.ProgramaBecaId,
            convocatoriaCerrada.PeriodoAcademicoId,
            usuarioId,
            _ahora.AddDays(-5));

        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        var borradorRepo = Substitute.For<IBorradorPostulacionRepository>();
        var convocatoriasClient = Substitute.For<IConvocatoriasClient>();
        postulanteRepo.ObtenerPorUsuarioIdAsync(usuarioId, Arg.Any<CancellationToken>()).Returns(postulante);
        borradorRepo.ObtenerParaActualizarPorIdAsync(borrador.Id, Arg.Any<CancellationToken>()).Returns(borrador);
        convocatoriasClient.ObtenerPorIdAsync(convocatoriaCerrada.Id, Arg.Any<CancellationToken>()).Returns(convocatoriaCerrada);

        using var fabrica = CrearFabrica(postulanteRepo, borradorRepo, convocatoriasClient);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, usuarioId);
        using var contenido = CrearMultipartPdf("cedula.pdf", "%PDF-1.7\n"u8.ToArray());

        var respuesta = await cliente.PutAsync(
            $"/api/v1/borradores-postulacion/{borrador.Id}/documentos/{convocatoriaCerrada.DocumentosRequeridos[0].Id}",
            contenido);

        respuesta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await VerificarCodigoErrorAsync(respuesta, "CONVOCATORIA_CERRADA");
    }

    [Fact]
    public async Task DeleteDocumento_Debe_Retornar204NoContent_Cuando_DocumentoExiste()
    {
        var usuarioId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(usuarioId);
        var convocatoria = CrearConvocatoria();
        var requisitoId = convocatoria.DocumentosRequeridos[0].Id;
        var borrador = BorradorPostulacion.Crear(
            postulante.Id,
            convocatoria.Id,
            convocatoria.ProgramaBecaId,
            convocatoria.PeriodoAcademicoId,
            usuarioId,
            _ahora.AddHours(-2));
        borrador.RegistrarOReemplazarDocumento(
            requisitoId,
            "cedula.pdf",
            "application/pdf",
            100,
            "borradores/cedula.pdf",
            new string('a', 64),
            usuarioId,
            _ahora.AddHours(-1));

        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        var borradorRepo = Substitute.For<IBorradorPostulacionRepository>();
        var convocatoriasClient = Substitute.For<IConvocatoriasClient>();
        var almacenamiento = Substitute.For<IAlmacenamientoArchivosBorrador>();

        postulanteRepo.ObtenerPorUsuarioIdAsync(usuarioId, Arg.Any<CancellationToken>()).Returns(postulante);
        borradorRepo.ObtenerParaActualizarPorIdAsync(borrador.Id, Arg.Any<CancellationToken>()).Returns(borrador);
        convocatoriasClient.ObtenerPorIdAsync(convocatoria.Id, Arg.Any<CancellationToken>()).Returns(convocatoria);

        using var fabrica = CrearFabrica(postulanteRepo, borradorRepo, convocatoriasClient, almacenamiento: almacenamiento);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, usuarioId);

        var respuesta = await cliente.DeleteAsync(
            $"/api/v1/borradores-postulacion/{borrador.Id}/documentos/{requisitoId}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        await almacenamiento.Received(1).EliminarAsync("borradores/cedula.pdf", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeleteBorrador_Debe_Retornar204NoContent_YLimpiarArchivos_Cuando_EstaEnProgreso()
    {
        var usuarioId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(usuarioId);
        var convocatoria = CrearConvocatoria();
        var borrador = BorradorPostulacion.Crear(
            postulante.Id,
            convocatoria.Id,
            convocatoria.ProgramaBecaId,
            convocatoria.PeriodoAcademicoId,
            usuarioId,
            _ahora.AddHours(-2));
        borrador.RegistrarOReemplazarDocumento(
            convocatoria.DocumentosRequeridos[0].Id,
            "cedula.pdf",
            "application/pdf",
            100,
            "borradores/descartar-cedula.pdf",
            new string('b', 64),
            usuarioId,
            _ahora.AddHours(-1));

        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        var borradorRepo = Substitute.For<IBorradorPostulacionRepository>();
        var almacenamiento = Substitute.For<IAlmacenamientoArchivosBorrador>();

        postulanteRepo.ObtenerPorUsuarioIdAsync(usuarioId, Arg.Any<CancellationToken>()).Returns(postulante);
        borradorRepo.ObtenerParaActualizarPorIdAsync(borrador.Id, Arg.Any<CancellationToken>()).Returns(borrador);

        using var fabrica = CrearFabrica(postulanteRepo, borradorRepo, almacenamiento: almacenamiento);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, usuarioId);

        var respuesta = await cliente.DeleteAsync($"/api/v1/borradores-postulacion/{borrador.Id}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        borrador.Estado.Should().Be(EstadoBorrador.Descartado);
        borrador.Documentos.Should().BeEmpty();
        await almacenamiento.Received(1).EliminarAsync("borradores/descartar-cedula.pdf", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeleteBorrador_Debe_Retornar409Conflict_Cuando_YaFueEnviado()
    {
        var usuarioId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(usuarioId);
        var convocatoria = CrearConvocatoria();
        var borradorEnviado = BorradorPostulacion.Crear(
            postulante.Id,
            convocatoria.Id,
            convocatoria.ProgramaBecaId,
            convocatoria.PeriodoAcademicoId,
            usuarioId,
            _ahora.AddHours(-2));
        borradorEnviado.MarcarComoEnviado(usuarioId, _ahora.AddHours(-1));

        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        var borradorRepo = Substitute.For<IBorradorPostulacionRepository>();
        postulanteRepo.ObtenerPorUsuarioIdAsync(usuarioId, Arg.Any<CancellationToken>()).Returns(postulante);
        borradorRepo.ObtenerParaActualizarPorIdAsync(borradorEnviado.Id, Arg.Any<CancellationToken>()).Returns(borradorEnviado);

        using var fabrica = CrearFabrica(postulanteRepo, borradorRepo);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, usuarioId);

        var respuesta = await cliente.DeleteAsync($"/api/v1/borradores-postulacion/{borradorEnviado.Id}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await VerificarCodigoErrorAsync(respuesta, "BORRADOR_NO_EDITABLE");
    }

    [Fact]
    public async Task DeleteBorrador_Debe_Retornar404NotFound_Cuando_NoPerteneceAlPostulante()
    {
        var usuarioId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(usuarioId);
        var borradorAjeno = BorradorPostulacion.Crear(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            _ahora.AddHours(-1));

        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        var borradorRepo = Substitute.For<IBorradorPostulacionRepository>();
        postulanteRepo.ObtenerPorUsuarioIdAsync(usuarioId, Arg.Any<CancellationToken>()).Returns(postulante);
        borradorRepo.ObtenerParaActualizarPorIdAsync(borradorAjeno.Id, Arg.Any<CancellationToken>()).Returns(borradorAjeno);

        using var fabrica = CrearFabrica(postulanteRepo, borradorRepo);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, usuarioId);

        var respuesta = await cliente.DeleteAsync($"/api/v1/borradores-postulacion/{borradorAjeno.Id}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await VerificarCodigoErrorAsync(respuesta, "BORRADOR_NO_ENCONTRADO");
    }

    [Fact]
    public async Task GetPrevisualizacionDocumento_Debe_Retornar200OkConUrlFirmada_Cuando_DocumentoExiste()
    {
        var usuarioId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(usuarioId);
        var convocatoria = CrearConvocatoria();
        var requisitoId = convocatoria.DocumentosRequeridos[0].Id;
        var borrador = BorradorPostulacion.Crear(
            postulante.Id,
            convocatoria.Id,
            convocatoria.ProgramaBecaId,
            convocatoria.PeriodoAcademicoId,
            usuarioId,
            _ahora.AddHours(-2));
        borrador.RegistrarOReemplazarDocumento(
            requisitoId,
            "cedula.pdf",
            "application/pdf",
            100,
            "borradores/cedula.pdf",
            new string('a', 64),
            usuarioId,
            _ahora.AddHours(-1));

        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        var borradorRepo = Substitute.For<IBorradorPostulacionRepository>();
        var almacenamiento = Substitute.For<IAlmacenamientoArchivosBorrador>();
        var expira = _ahora.AddMinutes(15);

        postulanteRepo.ObtenerPorUsuarioIdAsync(usuarioId, Arg.Any<CancellationToken>()).Returns(postulante);
        borradorRepo.ObtenerPorIdAsync(borrador.Id, Arg.Any<CancellationToken>()).Returns(borrador);
        almacenamiento.GenerarUrlFirmadaLecturaAsync(
                "borradores/cedula.pdf",
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>())
            .Returns(new UrlPrevisualizacionDocumento("https://storage.example.test/signed", expira));

        using var fabrica = CrearFabrica(postulanteRepo, borradorRepo, almacenamiento: almacenamiento);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, usuarioId);

        var respuesta = await cliente.GetAsync(
            $"/api/v1/borradores-postulacion/{borrador.Id}/documentos/{requisitoId}/previsualizacion");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var dto = await respuesta.Content.ReadFromJsonAsync<UrlPrevisualizacionDocumentoDto>();
        dto.Should().NotBeNull();
        dto!.Url.Should().Be("https://storage.example.test/signed");
        dto.ExpiraEn.Should().Be(expira);
    }

    private static MultipartFormDataContent CrearMultipartPdf(string nombreArchivo, byte[] contenido)
    {
        var form = new MultipartFormDataContent();
        var archivo = new ByteArrayContent(contenido);
        archivo.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        form.Add(archivo, "archivo", nombreArchivo);
        return form;
    }

    private static void ConfigurarExito(
        Postulante postulante,
        ConvocatoriaInformacion convocatoria,
        IPostulanteRepository postulanteRepo,
        IBorradorPostulacionRepository borradorRepo,
        IConvocatoriasClient convocatoriasClient,
        IProgramasClient programasClient,
        IBecasActivasClient becasClient,
        BorradorPostulacion? borradorExistente = null,
        ProgramaBecaPolitica? politica = null,
        IReadOnlyList<BecaActivaInformacion>? becasActivas = null)
    {
        postulanteRepo.ObtenerPorUsuarioIdAsync(postulante.UsuarioId, Arg.Any<CancellationToken>())
            .Returns(postulante);
        convocatoriasClient.ObtenerPorIdAsync(convocatoria.Id, Arg.Any<CancellationToken>())
            .Returns(convocatoria);
        borradorRepo.ObtenerPorPostulanteYConvocatoriaAsync(postulante.Id, convocatoria.Id, Arg.Any<CancellationToken>())
            .Returns(borradorExistente);
        programasClient.ObtenerPoliticaPorIdAsync(convocatoria.ProgramaBecaId, Arg.Any<CancellationToken>())
            .Returns(politica ?? new ProgramaBecaPolitica(convocatoria.ProgramaBecaId, ModalidadCobertura.Parcial, false));
        becasClient.ConsultarActivasAsync(postulante.Id, convocatoria.PeriodoAcademicoId, Arg.Any<CancellationToken>())
            .Returns(becasActivas ?? Array.Empty<BecaActivaInformacion>());
    }

    private static async Task VerificarCodigoErrorAsync(HttpResponseMessage respuesta, string codigoEsperado)
    {
        using var documento = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        documento.RootElement.GetProperty("codigo").GetString().Should().Be(codigoEsperado);
    }

    private static Postulante CrearPostulanteIncompleto(Guid usuarioId)
        => Postulante.Crear(
            personaId: null,
            usuarioId,
            "12345678",
            "Ana",
            "Pérez",
            new DatosContacto("ana@example.com", "+59170000000"),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            CondicionAcademicaIngreso.Admitido,
            aceptaTratamientoDatos: true,
            _ahora.AddDays(-5));

    private static Postulante CrearPostulanteCompleto(Guid usuarioId)
    {
        var postulante = CrearPostulanteIncompleto(usuarioId);
        postulante.RegistrarPerfilSocioeconomico(
            EstadoCivil.Soltero,
            17.5m,
            false,
            Ocupacion.Estudiante,
            0m,
            [],
            usuarioId,
            _ahora.AddDays(-4));
        return postulante;
    }

    private static ConvocatoriaInformacion CrearConvocatoria(
        DateTimeOffset? apertura = null,
        DateTimeOffset? cierre = null)
    {
        var fechaApertura = apertura ?? _ahora.AddDays(-5);
        var fechaCierre = cierre ?? _ahora.AddDays(5);

        return new ConvocatoriaInformacion(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "CONV-2026",
            "Convocatoria Nacional",
            Guid.NewGuid(),
            EstadoConvocatoria.Publicada,
            fechaApertura,
            fechaCierre,
            fechaCierre.AddDays(1),
            fechaCierre.AddDays(2),
            fechaCierre.AddDays(8),
            true,
            15,
            new CriteriosElegibilidadConvocatoria(15m, 18, 30, 1000m, [], []),
            [
                new DocumentoRequeridoConvocatoria(
                    Guid.NewGuid(),
                    "CEDULA",
                    "Cédula de Identidad",
                    null,
                    true,
                    ["application/pdf"],
                    5)
            ],
            fechaApertura.AddDays(-1),
            fechaApertura.AddDays(-2),
            fechaApertura.AddDays(-1));
    }
}
