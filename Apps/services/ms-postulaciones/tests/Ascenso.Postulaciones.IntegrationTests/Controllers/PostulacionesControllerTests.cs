using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Postulaciones.Api.Controllers.v1;
using Ascenso.Postulaciones.Api.Seguridad;
using Ascenso.Postulaciones.Application.Auditoria.Eventos;
using Ascenso.Postulaciones.Application.Auditoria.Interfaces;
using Ascenso.Postulaciones.Application.Postulaciones.DTOs;
using Ascenso.Postulaciones.Domain.Borradores.Agregados;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using Ascenso.Postulaciones.Domain.Postulaciones.Agregados;
using Ascenso.Postulaciones.Domain.Postulaciones.Eventos;
using Ascenso.Postulaciones.Domain.Postulantes.Agregados;
using Ascenso.Postulaciones.Domain.Postulantes.ObjetosValor;
using Ascenso.Postulaciones.IntegrationTests.Compartido;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Ascenso.Postulaciones.IntegrationTests.Controllers;

public sealed class PostulacionesControllerTests : IClassFixture<PostulacionesWebApplicationFactory>
{
    private static readonly DateTimeOffset _ahora = new(2026, 12, 7, 18, 0, 0, TimeSpan.Zero);
    private readonly PostulacionesWebApplicationFactory _fabricaBase;

    public PostulacionesControllerTests(PostulacionesWebApplicationFactory fabricaBase)
    {
        _fabricaBase = fabricaBase;
    }

    [Fact]
    public async Task GetResumenEnvio_ConObligatorioFaltante_Retorna200ConPuedeEnviarFalseYFaltantes()
    {
        var usuarioId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(usuarioId);
        var convocatoria = CrearConvocatoria();
        var borrador = CrearBorrador(postulante.Id, convocatoria, usuarioId, incluirObligatorios: false);

        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        var borradorRepo = Substitute.For<IBorradorPostulacionRepository>();
        var convocatoriasClient = Substitute.For<IConvocatoriasClient>();
        postulanteRepo.ObtenerPorUsuarioIdAsync(usuarioId, Arg.Any<CancellationToken>()).Returns(postulante);
        borradorRepo.ObtenerPorIdAsync(borrador.Id, Arg.Any<CancellationToken>()).Returns(borrador);
        convocatoriasClient.ObtenerPorIdAsync(convocatoria.Id, Arg.Any<CancellationToken>()).Returns(convocatoria);

        using var fabrica = CrearFabrica(postulanteRepo, borradorRepo, convocatoriasClient: convocatoriasClient);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, usuarioId);

        var respuesta = await cliente.GetAsync($"/api/v1/borradores-postulacion/{borrador.Id}/resumen-envio");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var dto = await respuesta.Content.ReadFromJsonAsync<ResumenPrevioEnvioBorradorDto>();
        dto.Should().NotBeNull();
        dto!.PuedeEnviar.Should().BeFalse();
        dto.DocumentosObligatoriosFaltantes.Should().ContainSingle(f => f.Nombre == "Cédula de Identidad");
    }

    [Fact]
    public async Task GetResumenEnvio_ConObligatoriosCompletos_Retorna200ConPuedeEnviarTrue()
    {
        var usuarioId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(usuarioId);
        var convocatoria = CrearConvocatoria();
        var borrador = CrearBorrador(postulante.Id, convocatoria, usuarioId, incluirObligatorios: true);

        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        var borradorRepo = Substitute.For<IBorradorPostulacionRepository>();
        var convocatoriasClient = Substitute.For<IConvocatoriasClient>();
        postulanteRepo.ObtenerPorUsuarioIdAsync(usuarioId, Arg.Any<CancellationToken>()).Returns(postulante);
        borradorRepo.ObtenerPorIdAsync(borrador.Id, Arg.Any<CancellationToken>()).Returns(borrador);
        convocatoriasClient.ObtenerPorIdAsync(convocatoria.Id, Arg.Any<CancellationToken>()).Returns(convocatoria);

        using var fabrica = CrearFabrica(postulanteRepo, borradorRepo, convocatoriasClient: convocatoriasClient);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, usuarioId);

        var respuesta = await cliente.GetAsync($"/api/v1/borradores-postulacion/{borrador.Id}/resumen-envio");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var dto = await respuesta.Content.ReadFromJsonAsync<ResumenPrevioEnvioBorradorDto>();
        dto.Should().NotBeNull();
        dto!.PuedeEnviar.Should().BeTrue();
        dto.DocumentosObligatoriosFaltantes.Should().BeEmpty();
    }

    [Fact]
    public async Task PostEnviar_ConRequisitosCumplidos_Retorna201CreatedConComprobanteYDocumentosCongelados()
    {
        var usuarioId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(usuarioId);
        var convocatoria = CrearConvocatoria();
        var borrador = CrearBorrador(postulante.Id, convocatoria, usuarioId, incluirObligatorios: true);

        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        var borradorRepo = Substitute.For<IBorradorPostulacionRepository>();
        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        var convocatoriasClient = Substitute.For<IConvocatoriasClient>();
        var programasClient = Substitute.For<IProgramasClient>();
        var becasClient = Substitute.For<IBecasActivasClient>();
        var catalogoClient = Substitute.For<ICatalogoAcademicoClient>();
        var auditoria = Substitute.For<IPublicadorAuditoria>();
        var eventos = Substitute.For<IPublicadorEventosPostulacion>();

        ConfigurarEnvioExitoso(
            postulante,
            convocatoria,
            borrador,
            postulanteRepo,
            borradorRepo,
            postulacionRepo,
            convocatoriasClient,
            programasClient,
            becasClient,
            catalogoAcademicoClient: catalogoClient);

        using var fabrica = CrearFabrica(
            postulanteRepo,
            borradorRepo,
            postulacionRepo,
            convocatoriasClient,
            programasClient,
            becasClient,
            auditoria,
            eventos,
            catalogoAcademicoClient: catalogoClient);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, usuarioId);

        var respuesta = await cliente.PostAsync($"/api/v1/borradores-postulacion/{borrador.Id}/enviar", content: null);

        respuesta.StatusCode.Should().Be(HttpStatusCode.Created);
        var dto = await respuesta.Content.ReadFromJsonAsync<PostulacionDto>();
        dto.Should().NotBeNull();
        dto!.Estado.Should().Be("EN_VERIFICACION");
        dto.EstadoElegibilidadAutomatica.Should().Be("APROBADA");
        dto.VerificacionElegibilidad.Should().NotBeNull();
        dto.VerificacionElegibilidad!.EsElegible.Should().BeTrue();
        dto.CodigoPostulacion.Should().StartWith("POST-2026-");
        dto.FechaEnvio.Should().Be(_ahora);
        dto.Documentos.Should().ContainSingle(d => d.Congelado && d.Estado == "CARGADO" && d.VersionActual == 1);

        await auditoria.Received(1).PublicarPostulacionRecibidaAsync(
            Arg.Is<EventoAuditoriaPostulacionRecibida>(e => e.PostulacionId == dto.Id),
            Arg.Any<CancellationToken>());
        await eventos.Received(1).PublicarPostulacionRecibidaAsync(
            Arg.Is<PostulacionRecibidaEvento>(e => e.PostulacionId == dto.Id),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PostEnviar_SinAutenticacion_Retorna401Unauthorized()
    {
        using var cliente = _fabricaBase.CreateClient();

        var respuesta = await cliente.PostAsync($"/api/v1/borradores-postulacion/{Guid.NewGuid()}/enviar", content: null);

        respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task PostEnviar_ConBorradorDeOtroPostulante_Retorna404BorradorNoEncontrado()
    {
        var usuarioId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(usuarioId);
        var convocatoria = CrearConvocatoria();
        var borradorAjeno = CrearBorrador(Guid.NewGuid(), convocatoria, Guid.NewGuid(), incluirObligatorios: true);

        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        var borradorRepo = Substitute.For<IBorradorPostulacionRepository>();
        postulanteRepo.ObtenerPorUsuarioIdAsync(usuarioId, Arg.Any<CancellationToken>()).Returns(postulante);
        borradorRepo.ObtenerParaActualizarPorIdAsync(borradorAjeno.Id, Arg.Any<CancellationToken>()).Returns(borradorAjeno);

        using var fabrica = CrearFabrica(postulanteRepo, borradorRepo);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, usuarioId);

        var respuesta = await cliente.PostAsync($"/api/v1/borradores-postulacion/{borradorAjeno.Id}/enviar", content: null);

        respuesta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await VerificarCodigoErrorAsync(respuesta, "BORRADOR_NO_ENCONTRADO");
    }

    [Fact]
    public async Task PostEnviar_ConBorradorYaEnviado_Retorna409BorradorNoEditable()
    {
        var usuarioId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(usuarioId);
        var convocatoria = CrearConvocatoria();
        var borrador = CrearBorrador(postulante.Id, convocatoria, usuarioId, incluirObligatorios: true);
        borrador.MarcarComoEnviado(usuarioId, _ahora.AddMinutes(-5));

        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        var borradorRepo = Substitute.For<IBorradorPostulacionRepository>();
        postulanteRepo.ObtenerPorUsuarioIdAsync(usuarioId, Arg.Any<CancellationToken>()).Returns(postulante);
        borradorRepo.ObtenerParaActualizarPorIdAsync(borrador.Id, Arg.Any<CancellationToken>()).Returns(borrador);

        using var fabrica = CrearFabrica(postulanteRepo, borradorRepo);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, usuarioId);

        var respuesta = await cliente.PostAsync($"/api/v1/borradores-postulacion/{borrador.Id}/enviar", content: null);

        respuesta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await VerificarCodigoErrorAsync(respuesta, "BORRADOR_NO_EDITABLE");
    }

    [Fact]
    public async Task PostEnviar_ConDocumentoObligatorioFaltante_Retorna422DocumentosObligatoriosIncompletos()
    {
        var usuarioId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(usuarioId);
        var convocatoria = CrearConvocatoria();
        var borrador = CrearBorrador(postulante.Id, convocatoria, usuarioId, incluirObligatorios: false);

        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        var borradorRepo = Substitute.For<IBorradorPostulacionRepository>();
        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        var convocatoriasClient = Substitute.For<IConvocatoriasClient>();
        var programasClient = Substitute.For<IProgramasClient>();
        var becasClient = Substitute.For<IBecasActivasClient>();
        var catalogoClient = Substitute.For<ICatalogoAcademicoClient>();

        ConfigurarEnvioExitoso(
            postulante,
            convocatoria,
            borrador,
            postulanteRepo,
            borradorRepo,
            postulacionRepo,
            convocatoriasClient,
            programasClient,
            becasClient,
            catalogoAcademicoClient: catalogoClient);

        using var fabrica = CrearFabrica(
            postulanteRepo,
            borradorRepo,
            postulacionRepo,
            convocatoriasClient,
            programasClient,
            becasClient,
            catalogoAcademicoClient: catalogoClient);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, usuarioId);

        var respuesta = await cliente.PostAsync($"/api/v1/borradores-postulacion/{borrador.Id}/enviar", content: null);

        respuesta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await VerificarCodigoErrorAsync(respuesta, "DOCUMENTOS_OBLIGATORIOS_INCOMPLETOS");
    }

    [Fact]
    public async Task PostEnviar_ConConvocatoriaCerrada_Retorna422ConvocatoriaCerrada()
    {
        var usuarioId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(usuarioId);
        var convocatoria = CrearConvocatoria(apertura: _ahora.AddDays(-10), cierre: _ahora.AddDays(-1));
        var borrador = CrearBorrador(postulante.Id, convocatoria, usuarioId, incluirObligatorios: true);

        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        var borradorRepo = Substitute.For<IBorradorPostulacionRepository>();
        var convocatoriasClient = Substitute.For<IConvocatoriasClient>();
        postulanteRepo.ObtenerPorUsuarioIdAsync(usuarioId, Arg.Any<CancellationToken>()).Returns(postulante);
        borradorRepo.ObtenerParaActualizarPorIdAsync(borrador.Id, Arg.Any<CancellationToken>()).Returns(borrador);
        convocatoriasClient.ObtenerPorIdAsync(convocatoria.Id, Arg.Any<CancellationToken>()).Returns(convocatoria);

        using var fabrica = CrearFabrica(postulanteRepo, borradorRepo, convocatoriasClient: convocatoriasClient);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, usuarioId);

        var respuesta = await cliente.PostAsync($"/api/v1/borradores-postulacion/{borrador.Id}/enviar", content: null);

        respuesta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await VerificarCodigoErrorAsync(respuesta, "CONVOCATORIA_CERRADA");
    }

    [Fact]
    public async Task PostEnviar_ConPerfilIncompleto_Retorna422PerfilIncompleto()
    {
        var usuarioId = Guid.NewGuid();
        var postulante = CrearPostulanteIncompleto(usuarioId);
        var convocatoria = CrearConvocatoria();
        var borrador = CrearBorrador(postulante.Id, convocatoria, usuarioId, incluirObligatorios: true);

        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        var borradorRepo = Substitute.For<IBorradorPostulacionRepository>();
        postulanteRepo.ObtenerPorUsuarioIdAsync(usuarioId, Arg.Any<CancellationToken>()).Returns(postulante);
        borradorRepo.ObtenerParaActualizarPorIdAsync(borrador.Id, Arg.Any<CancellationToken>()).Returns(borrador);

        using var fabrica = CrearFabrica(postulanteRepo, borradorRepo);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, usuarioId);

        var respuesta = await cliente.PostAsync($"/api/v1/borradores-postulacion/{borrador.Id}/enviar", content: null);

        respuesta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await VerificarCodigoErrorAsync(respuesta, "PERFIL_INCOMPLETO");
    }

    [Fact]
    public async Task PostEnviar_ConBecaTotalActiva_Retorna422DobleBeneficio()
    {
        var usuarioId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(usuarioId);
        var convocatoria = CrearConvocatoria();
        var borrador = CrearBorrador(postulante.Id, convocatoria, usuarioId, incluirObligatorios: true);

        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        var borradorRepo = Substitute.For<IBorradorPostulacionRepository>();
        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        var convocatoriasClient = Substitute.For<IConvocatoriasClient>();
        var programasClient = Substitute.For<IProgramasClient>();
        var becasClient = Substitute.For<IBecasActivasClient>();

        ConfigurarEnvioExitoso(
            postulante,
            convocatoria,
            borrador,
            postulanteRepo,
            borradorRepo,
            postulacionRepo,
            convocatoriasClient,
            programasClient,
            becasClient,
            modalidadDestino: ModalidadCobertura.Total,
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

        using var fabrica = CrearFabrica(
            postulanteRepo,
            borradorRepo,
            postulacionRepo,
            convocatoriasClient,
            programasClient,
            becasClient);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, usuarioId);

        var respuesta = await cliente.PostAsync($"/api/v1/borradores-postulacion/{borrador.Id}/enviar", content: null);

        respuesta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await VerificarCodigoErrorAsync(respuesta, "DOBLE_BENEFICIO");
    }

    [Fact]
    public async Task GetMias_Autenticado_Retorna200ConPostulacionesPropias()
    {
        var usuarioId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(usuarioId);
        var convocatoria = CrearConvocatoria();
        var borrador = CrearBorrador(postulante.Id, convocatoria, usuarioId, incluirObligatorios: true);
        var postulacion = Postulacion.CrearDesdeBorrador(borrador, convocatoria.DocumentosRequeridos, usuarioId, _ahora);

        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        postulanteRepo.ObtenerPorUsuarioIdAsync(usuarioId, Arg.Any<CancellationToken>()).Returns(postulante);
        postulacionRepo.ListarPorPostulanteAsync(postulante.Id, Arg.Any<CancellationToken>())
            .Returns([postulacion]);

        using var fabrica = CrearFabrica(postulanteRepo, postulacionRepo: postulacionRepo);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, usuarioId);

        var respuesta = await cliente.GetAsync("/api/v1/postulaciones/mias");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var listado = await respuesta.Content.ReadFromJsonAsync<IReadOnlyList<PostulacionResumenDto>>();
        listado.Should().ContainSingle(p => p.Id == postulacion.Id && p.Estado == "RECIBIDA");
    }

    [Fact]
    public async Task GetPorId_ConPostulacionPropia_Retorna200ConDocumentosCongelados()
    {
        var usuarioId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(usuarioId);
        var convocatoria = CrearConvocatoria();
        var borrador = CrearBorrador(postulante.Id, convocatoria, usuarioId, incluirObligatorios: true);
        var postulacion = Postulacion.CrearDesdeBorrador(borrador, convocatoria.DocumentosRequeridos, usuarioId, _ahora);

        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        postulanteRepo.ObtenerPorUsuarioIdAsync(usuarioId, Arg.Any<CancellationToken>()).Returns(postulante);
        postulacionRepo.ObtenerPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(postulacion);

        using var fabrica = CrearFabrica(postulanteRepo, postulacionRepo: postulacionRepo);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, usuarioId);

        var respuesta = await cliente.GetAsync($"/api/v1/postulaciones/{postulacion.Id}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var dto = await respuesta.Content.ReadFromJsonAsync<PostulacionDto>();
        dto.Should().NotBeNull();
        dto!.Id.Should().Be(postulacion.Id);
        dto.Documentos.Should().ContainSingle(d => d.Congelado);
    }

    [Fact]
    public async Task GetPorId_ConPostulacionDeOtroPostulante_Retorna404PostulacionNoEncontrada()
    {
        var usuarioId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(usuarioId);
        var convocatoria = CrearConvocatoria();
        var borradorAjeno = CrearBorrador(Guid.NewGuid(), convocatoria, Guid.NewGuid(), incluirObligatorios: true);
        var postulacionAjena = Postulacion.CrearDesdeBorrador(borradorAjeno, convocatoria.DocumentosRequeridos, Guid.NewGuid(), _ahora);

        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        postulanteRepo.ObtenerPorUsuarioIdAsync(usuarioId, Arg.Any<CancellationToken>()).Returns(postulante);
        postulacionRepo.ObtenerPorIdAsync(postulacionAjena.Id, Arg.Any<CancellationToken>()).Returns(postulacionAjena);

        using var fabrica = CrearFabrica(postulanteRepo, postulacionRepo: postulacionRepo);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, usuarioId);

        var respuesta = await cliente.GetAsync($"/api/v1/postulaciones/{postulacionAjena.Id}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await VerificarCodigoErrorAsync(respuesta, "POSTULACION_NO_ENCONTRADA");
    }

    [Fact]
    public async Task PostAprobarDocumento_ComoCoordinadorSinConflictoSobreUltimoObligatorio_TransicionaAEnEvaluacion()
    {
        var postulanteUsuarioId = Guid.NewGuid();
        var coordinadorId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(postulanteUsuarioId);
        var convocatoria = CrearConvocatoria();
        var reqId = convocatoria.DocumentosRequeridos[0].Id;
        var postulacion = CrearPostulacionEnVerificacion(postulante.Id, convocatoria, postulanteUsuarioId);

        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        var convocatoriasClient = Substitute.For<IConvocatoriasClient>();
        var verificador = Substitute.For<IVerificadorConflictoInteresDecisor>();
        postulacionRepo.ObtenerParaActualizarPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(postulacion);
        convocatoriasClient.ObtenerPorIdAsync(convocatoria.Id, Arg.Any<CancellationToken>()).Returns(convocatoria);
        verificador.TieneConflictoEnPostulacionesAsync(
                convocatoria.Id,
                coordinadorId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>())
            .Returns(false);

        using var fabrica = CrearFabrica(
            postulacionRepo: postulacionRepo,
            convocatoriasClient: convocatoriasClient,
            verificadorConflicto: verificador);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            coordinadorId,
            roles: [PoliticasAutorizacionRubricas.RolCoordinadorPrograma],
            permisos: [PoliticasAutorizacionDocumentosPostulacion.PermisoRevisarDocumentos],
            claimsAdicionales: [new KeyValuePair<string, string>("programa_ids", convocatoria.ProgramaBecaId.ToString())]);

        var respuesta = await cliente.PostAsync(
            $"/api/v1/postulaciones/{postulacion.Id}/documentos/{reqId}/aprobar",
            content: null);

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var dto = await respuesta.Content.ReadFromJsonAsync<PostulacionDto>();
        dto.Should().NotBeNull();
        dto!.Estado.Should().Be("EN_EVALUACION");
        dto.Documentos.Single().Estado.Should().Be("APROBADO");
    }

    [Fact]
    public async Task PostRechazarDocumento_ComoMiembroComite_Retorna403Forbidden()
    {
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(
            _fabricaBase,
            Guid.NewGuid(),
            [PoliticasAutorizacionRubricas.RolMiembroComite]);

        var respuesta = await cliente.PostAsJsonAsync(
            $"/api/v1/postulaciones/{Guid.NewGuid()}/documentos/{Guid.NewGuid()}/rechazar",
            new RechazarDocumentoPostulacionRequest("Ilegible."));

        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await VerificarCodigoErrorAsync(respuesta, ManejadorResultadoAutorizacionRubricas.CodigoPermisoDenegado);
    }

    [Fact]
    public async Task PostAprobarDocumento_ConRolCoordinadorSinPermisoPbac_Retorna403PermisoDenegadoConRecursoDocumental()
    {
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(
            _fabricaBase,
            Guid.NewGuid(),
            [PoliticasAutorizacionRubricas.RolCoordinadorPrograma]);

        var respuesta = await cliente.PostAsync(
            $"/api/v1/postulaciones/{Guid.NewGuid()}/documentos/{Guid.NewGuid()}/aprobar",
            content: null);

        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        using var doc = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        doc.RootElement.GetProperty("codigo").GetString()
            .Should().Be(ManejadorResultadoAutorizacionRubricas.CodigoPermisoDenegado);
        doc.RootElement.GetProperty("detail").GetString()
            .Should().Contain("la revisión documental de postulaciones");
    }

    [Fact]
    public async Task PostRechazarDocumento_ConRolCoordinadorSinPermisoPbac_Retorna403PermisoDenegado()
    {
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(
            _fabricaBase,
            Guid.NewGuid(),
            [PoliticasAutorizacionRubricas.RolCoordinadorPrograma]);

        var respuesta = await cliente.PostAsJsonAsync(
            $"/api/v1/postulaciones/{Guid.NewGuid()}/documentos/{Guid.NewGuid()}/rechazar",
            new RechazarDocumentoPostulacionRequest("Ilegible."));

        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await VerificarCodigoErrorAsync(respuesta, ManejadorResultadoAutorizacionRubricas.CodigoPermisoDenegado);
    }

    [Fact]
    public async Task PostReabrirSubsanacion_ConRolCoordinadorSinPermisoPbac_Retorna403PermisoDenegado()
    {
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(
            _fabricaBase,
            Guid.NewGuid(),
            [PoliticasAutorizacionRubricas.RolCoordinadorPrograma]);

        var respuesta = await cliente.PostAsJsonAsync(
            $"/api/v1/postulaciones/{Guid.NewGuid()}/reabrir-subsanacion",
            new ReabrirSubsanacionDocumentalRequest(
                "Incidencia técnica verificada durante el cierre.",
                new DateTimeOffset(2026, 12, 10, 18, 0, 0, TimeSpan.Zero)));

        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await VerificarCodigoErrorAsync(respuesta, ManejadorResultadoAutorizacionRubricas.CodigoPermisoDenegado);
    }

    [Theory]
    [InlineData("/api/v1/postulaciones/11111111-1111-1111-1111-111111111111/documentos/22222222-2222-2222-2222-222222222222/aprobar")]
    [InlineData("/api/v1/postulaciones/11111111-1111-1111-1111-111111111111/documentos/22222222-2222-2222-2222-222222222222/rechazar")]
    [InlineData("/api/v1/postulaciones/11111111-1111-1111-1111-111111111111/reabrir-subsanacion")]
    public async Task EndpointsRevisionDocumental_SinAutenticacion_Priorizan401Unauthorized(string ruta)
    {
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAnonimo(_fabricaBase);

        var respuesta = await cliente.PostAsJsonAsync(ruta, new { });

        respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task PostAprobarDocumento_ConRolPersonalizadoYPermisoPbac_Retorna200EnEvaluacion()
    {
        var postulanteUsuarioId = Guid.NewGuid();
        var operadorId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(postulanteUsuarioId);
        var convocatoria = CrearConvocatoria();
        var reqId = convocatoria.DocumentosRequeridos[0].Id;
        var postulacion = CrearPostulacionEnVerificacion(postulante.Id, convocatoria, postulanteUsuarioId);

        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        var convocatoriasClient = Substitute.For<IConvocatoriasClient>();
        var verificador = Substitute.For<IVerificadorConflictoInteresDecisor>();
        postulacionRepo.ObtenerParaActualizarPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(postulacion);
        convocatoriasClient.ObtenerPorIdAsync(convocatoria.Id, Arg.Any<CancellationToken>()).Returns(convocatoria);
        verificador.TieneConflictoEnPostulacionesAsync(
                convocatoria.Id,
                operadorId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>())
            .Returns(false);

        using var fabrica = CrearFabrica(
            postulacionRepo: postulacionRepo,
            convocatoriasClient: convocatoriasClient,
            verificadorConflicto: verificador);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            operadorId,
            roles: ["ASISTENTE_DOCUMENTAL"],
            permisos: [PoliticasAutorizacionDocumentosPostulacion.PermisoRevisarDocumentos],
            claimsAdicionales: [new KeyValuePair<string, string>("programa_ids", convocatoria.ProgramaBecaId.ToString())]);

        var respuesta = await cliente.PostAsync(
            $"/api/v1/postulaciones/{postulacion.Id}/documentos/{reqId}/aprobar",
            content: null);

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var dto = await respuesta.Content.ReadFromJsonAsync<PostulacionDto>();
        dto!.Estado.Should().Be("EN_EVALUACION");
    }

    [Fact]
    public async Task PostRechazarDocumento_ConRolPersonalizadoYPermisoPbac_Retorna200Rechazado()
    {
        var postulanteUsuarioId = Guid.NewGuid();
        var operadorId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(postulanteUsuarioId);
        var convocatoria = CrearConvocatoria();
        var reqId = convocatoria.DocumentosRequeridos[0].Id;
        var postulacion = CrearPostulacionEnVerificacion(postulante.Id, convocatoria, postulanteUsuarioId);

        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        var convocatoriasClient = Substitute.For<IConvocatoriasClient>();
        var verificador = Substitute.For<IVerificadorConflictoInteresDecisor>();
        postulacionRepo.ObtenerParaActualizarPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(postulacion);
        convocatoriasClient.ObtenerPorIdAsync(convocatoria.Id, Arg.Any<CancellationToken>()).Returns(convocatoria);
        verificador.TieneConflictoEnPostulacionesAsync(
                convocatoria.Id,
                operadorId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>())
            .Returns(false);

        using var fabrica = CrearFabrica(
            postulacionRepo: postulacionRepo,
            convocatoriasClient: convocatoriasClient,
            verificadorConflicto: verificador);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            operadorId,
            roles: ["ASISTENTE_DOCUMENTAL"],
            permisos: [PoliticasAutorizacionDocumentosPostulacion.PermisoRevisarDocumentos],
            claimsAdicionales: [new KeyValuePair<string, string>("programa_ids", convocatoria.ProgramaBecaId.ToString())]);

        var respuesta = await cliente.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacion.Id}/documentos/{reqId}/rechazar",
            new RechazarDocumentoPostulacionRequest(
                "Documento ilegible.",
                new DateTimeOffset(2026, 12, 10, 18, 0, 0, TimeSpan.Zero)));

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var dto = await respuesta.Content.ReadFromJsonAsync<DocumentoPostulacionDto>();
        dto!.Estado.Should().Be("RECHAZADO");
    }

    [Fact]
    public async Task PostReabrirSubsanacion_ConRolPersonalizadoYPermisoPbac_Retorna200EnVerificacion()
    {
        var postulanteUsuarioId = Guid.NewGuid();
        var operadorId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(postulanteUsuarioId);
        var convocatoria = CrearConvocatoria();
        var reqId = convocatoria.DocumentosRequeridos[0].Id;
        var postulacion = CrearPostulacionEnVerificacion(postulante.Id, convocatoria, postulanteUsuarioId);
        postulacion.RechazarDocumento(
            reqId,
            "Ilegible.",
            new DateTimeOffset(2026, 12, 7, 18, 30, 0, TimeSpan.Zero),
            operadorId,
            new DateTimeOffset(2026, 12, 7, 18, 1, 0, TimeSpan.Zero));
        postulacion.VencerSubsanacion(
            new DateTimeOffset(2026, 12, 7, 18, 45, 0, TimeSpan.Zero),
            Guid.NewGuid());

        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        postulacionRepo.ObtenerParaActualizarPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(postulacion);
        var convocatoriasClient = Substitute.For<IConvocatoriasClient>();
        convocatoriasClient.ObtenerPorIdAsync(convocatoria.Id, Arg.Any<CancellationToken>()).Returns(convocatoria);

        using var fabrica = CrearFabrica(
            postulacionRepo: postulacionRepo,
            convocatoriasClient: convocatoriasClient,
            reloj: new FakeTimeProvider(new DateTimeOffset(2026, 12, 7, 19, 0, 0, TimeSpan.Zero)));
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            operadorId,
            roles: ["ASISTENTE_DOCUMENTAL"],
            permisos: [PoliticasAutorizacionDocumentosPostulacion.PermisoRevisarDocumentos],
            claimsAdicionales: [new KeyValuePair<string, string>("programa_ids", convocatoria.ProgramaBecaId.ToString())]);

        var respuesta = await cliente.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacion.Id}/reabrir-subsanacion",
            new ReabrirSubsanacionDocumentalRequest(
                "Incidencia técnica verificada durante el cierre del plazo.",
                new DateTimeOffset(2026, 12, 10, 18, 0, 0, TimeSpan.Zero)));

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var dto = await respuesta.Content.ReadFromJsonAsync<PostulacionDto>();
        dto!.Estado.Should().Be("EN_VERIFICACION");
    }

    [Fact]
    public async Task PostRechazarDocumento_CoordinadorConConflictoInteres_Retorna409Conflict()
    {
        var postulanteUsuarioId = Guid.NewGuid();
        var coordinadorId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(postulanteUsuarioId);
        var convocatoria = CrearConvocatoria();
        var reqId = convocatoria.DocumentosRequeridos[0].Id;
        var postulacion = CrearPostulacionEnVerificacion(postulante.Id, convocatoria, postulanteUsuarioId);

        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        var verificador = Substitute.For<IVerificadorConflictoInteresDecisor>();
        postulacionRepo.ObtenerParaActualizarPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(postulacion);
        verificador.TieneConflictoEnPostulacionesAsync(
                convocatoria.Id,
                coordinadorId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>())
            .Returns(true);

        using var fabrica = CrearFabrica(postulacionRepo: postulacionRepo, verificadorConflicto: verificador);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            coordinadorId,
            roles: [PoliticasAutorizacionRubricas.RolCoordinadorPrograma],
            permisos: [PoliticasAutorizacionDocumentosPostulacion.PermisoRevisarDocumentos],
            claimsAdicionales: [new KeyValuePair<string, string>("programa_ids", convocatoria.ProgramaBecaId.ToString())]);

        var respuesta = await cliente.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacion.Id}/documentos/{reqId}/rechazar",
            new RechazarDocumentoPostulacionRequest("Documento incompleto."));

        respuesta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await VerificarCodigoErrorAsync(respuesta, "COORDINADOR_CON_CONFLICTO_INTERES");
    }

    [Fact]
    public async Task PutSubsanarDocumento_DentroDelPlazoConConvocatoriaCerrada_Retorna200ConVersion2()
    {
        var postulanteUsuarioId = Guid.NewGuid();
        var coordinadorId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(postulanteUsuarioId);
        var convocatoria = CrearConvocatoria(apertura: _ahora.AddDays(-10), cierre: _ahora.AddDays(-1));
        var reqId = convocatoria.DocumentosRequeridos[0].Id;
        var postulacion = CrearPostulacionEnVerificacion(postulante.Id, convocatoria, postulanteUsuarioId);
        postulacion.RechazarDocumento(reqId, "Ilegible.", _ahora.AddDays(2), coordinadorId, _ahora.AddHours(-1));

        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        var convocatoriasClient = Substitute.For<IConvocatoriasClient>();
        var almacenamiento = Substitute.For<IAlmacenamientoArchivosBorrador>();

        postulanteRepo.ObtenerPorUsuarioIdAsync(postulanteUsuarioId, Arg.Any<CancellationToken>()).Returns(postulante);
        postulacionRepo.ObtenerParaActualizarPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(postulacion);
        convocatoriasClient.ObtenerPorIdAsync(convocatoria.Id, Arg.Any<CancellationToken>()).Returns(convocatoria);
        almacenamiento.SubirAsync(
                Arg.Any<Stream>(),
                "application/pdf",
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns(new ResultadoArchivoAlmacenado("gs://ascenso/v2/cedula.pdf", new string('b', 64), 10));

        using var fabrica = CrearFabrica(
            postulanteRepo: postulanteRepo,
            postulacionRepo: postulacionRepo,
            convocatoriasClient: convocatoriasClient,
            almacenamiento: almacenamiento);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, postulanteUsuarioId);
        using var contenido = CrearMultipartPdf("cedula_v2.pdf", "%PDF-1.7\n"u8.ToArray());

        var respuesta = await cliente.PutAsync(
            $"/api/v1/postulaciones/{postulacion.Id}/documentos/{reqId}/subsanar",
            contenido);

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var dto = await respuesta.Content.ReadFromJsonAsync<DocumentoPostulacionDto>();
        dto.Should().NotBeNull();
        dto!.Estado.Should().Be("CORREGIDO");
        dto.VersionActual.Should().Be(2);
        dto.Historial.Should().HaveCount(2);
    }

    [Fact]
    public async Task PutSubsanarDocumento_ConPlazoVencido_Retorna409PlazoSubsanacionVencido()
    {
        var postulanteUsuarioId = Guid.NewGuid();
        var coordinadorId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(postulanteUsuarioId);
        var convocatoria = CrearConvocatoria();
        var reqId = convocatoria.DocumentosRequeridos[0].Id;
        var postulacion = CrearPostulacionEnVerificacion(postulante.Id, convocatoria, postulanteUsuarioId);
        postulacion.RechazarDocumento(reqId, "Ilegible.", _ahora.AddMinutes(30), coordinadorId, _ahora.AddMinutes(1));

        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        postulanteRepo.ObtenerPorUsuarioIdAsync(postulanteUsuarioId, Arg.Any<CancellationToken>()).Returns(postulante);
        postulacionRepo.ObtenerParaActualizarPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(postulacion);

        using var fabrica = CrearFabrica(
            postulanteRepo: postulanteRepo,
            postulacionRepo: postulacionRepo,
            reloj: new FakeTimeProvider(_ahora.AddHours(1)));
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, postulanteUsuarioId);
        using var contenido = CrearMultipartPdf("cedula_tardia.pdf", "%PDF-1.7\n"u8.ToArray());

        var respuesta = await cliente.PutAsync(
            $"/api/v1/postulaciones/{postulacion.Id}/documentos/{reqId}/subsanar",
            contenido);

        respuesta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await VerificarCodigoErrorAsync(respuesta, "PLAZO_SUBSANACION_VENCIDO");
    }

    [Fact]
    public async Task PostReabrirSubsanacion_ComoCoordinadorSobreNoElegibleDocumental_Retorna200EnVerificacion()
    {
        var postulanteUsuarioId = Guid.NewGuid();
        var coordinadorId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(postulanteUsuarioId);
        var convocatoria = CrearConvocatoria();
        var reqId = convocatoria.DocumentosRequeridos[0].Id;
        var postulacion = CrearPostulacionEnVerificacion(postulante.Id, convocatoria, postulanteUsuarioId);
        postulacion.RechazarDocumento(reqId, "Ilegible.", _ahora.AddMinutes(30), coordinadorId, _ahora.AddMinutes(1));
        postulacion.VencerSubsanacion(_ahora.AddMinutes(45), Guid.NewGuid());

        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        postulacionRepo.ObtenerParaActualizarPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(postulacion);
        var convocatoriasClient = Substitute.For<IConvocatoriasClient>();
        convocatoriasClient.ObtenerPorIdAsync(convocatoria.Id, Arg.Any<CancellationToken>()).Returns(convocatoria);

        using var fabrica = CrearFabrica(
            postulacionRepo: postulacionRepo,
            convocatoriasClient: convocatoriasClient,
            reloj: new FakeTimeProvider(_ahora.AddHours(1)));
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            coordinadorId,
            roles: [PoliticasAutorizacionRubricas.RolCoordinadorPrograma],
            permisos: [PoliticasAutorizacionDocumentosPostulacion.PermisoRevisarDocumentos],
            claimsAdicionales: [new KeyValuePair<string, string>("programa_ids", convocatoria.ProgramaBecaId.ToString())]);

        var respuesta = await cliente.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacion.Id}/reabrir-subsanacion",
            new ReabrirSubsanacionDocumentalRequest(
                "Incidencia técnica verificada durante el cierre del plazo.",
                _ahora.AddDays(3)));

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var dto = await respuesta.Content.ReadFromJsonAsync<PostulacionDto>();
        dto.Should().NotBeNull();
        dto!.Estado.Should().Be("EN_VERIFICACION");
        dto.CausaNoElegibilidad.Should().BeNull();
        dto.Documentos.Single().PuedeSubsanar.Should().BeTrue();
    }

    [Fact]
    public async Task PostEnviar_ConIncumplimientoPromedio_Retorna201CreatedConEstadoNoElegible()
    {
        var usuarioId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(usuarioId, promedioActual: 13.5m);
        var convocatoria = CrearConvocatoria();
        var borrador = CrearBorrador(postulante.Id, convocatoria, usuarioId, incluirObligatorios: true);

        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        var borradorRepo = Substitute.For<IBorradorPostulacionRepository>();
        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        var convocatoriasClient = Substitute.For<IConvocatoriasClient>();
        var programasClient = Substitute.For<IProgramasClient>();
        var becasClient = Substitute.For<IBecasActivasClient>();
        var catalogoClient = Substitute.For<ICatalogoAcademicoClient>();

        ConfigurarEnvioExitoso(
            postulante,
            convocatoria,
            borrador,
            postulanteRepo,
            borradorRepo,
            postulacionRepo,
            convocatoriasClient,
            programasClient,
            becasClient,
            catalogoAcademicoClient: catalogoClient);

        using var fabrica = CrearFabrica(
            postulanteRepo,
            borradorRepo,
            postulacionRepo,
            convocatoriasClient,
            programasClient,
            becasClient,
            catalogoAcademicoClient: catalogoClient);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, usuarioId);

        var respuesta = await cliente.PostAsync($"/api/v1/borradores-postulacion/{borrador.Id}/enviar", content: null);

        respuesta.StatusCode.Should().Be(HttpStatusCode.Created);
        var dto = await respuesta.Content.ReadFromJsonAsync<PostulacionDto>();
        dto.Should().NotBeNull();
        dto!.Estado.Should().Be("NO_ELEGIBLE");
        dto.CausaNoElegibilidad.Should().Be("REGLA_ELEGIBILIDAD");
        dto.VerificacionElegibilidad.Should().NotBeNull();
        dto.VerificacionElegibilidad!.EsElegible.Should().BeFalse();
    }

    [Fact]
    public async Task PostEnviar_ElegibleSinRevisionDocumentalPrevia_Retorna201CreatedConEstadoEnEvaluacionYPublicaEvento()
    {
        var usuarioId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(usuarioId);
        var convocatoria = CrearConvocatoria(requiereRevisionDocumentalPrevia: false);
        var borrador = CrearBorrador(postulante.Id, convocatoria, usuarioId, incluirObligatorios: true);

        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        var borradorRepo = Substitute.For<IBorradorPostulacionRepository>();
        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        var convocatoriasClient = Substitute.For<IConvocatoriasClient>();
        var programasClient = Substitute.For<IProgramasClient>();
        var becasClient = Substitute.For<IBecasActivasClient>();
        var catalogoClient = Substitute.For<ICatalogoAcademicoClient>();
        var eventos = Substitute.For<IPublicadorEventosPostulacion>();

        ConfigurarEnvioExitoso(
            postulante,
            convocatoria,
            borrador,
            postulanteRepo,
            borradorRepo,
            postulacionRepo,
            convocatoriasClient,
            programasClient,
            becasClient,
            catalogoAcademicoClient: catalogoClient);

        using var fabrica = CrearFabrica(
            postulanteRepo,
            borradorRepo,
            postulacionRepo,
            convocatoriasClient,
            programasClient,
            becasClient,
            eventos: eventos,
            catalogoAcademicoClient: catalogoClient);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, usuarioId);

        var respuesta = await cliente.PostAsync($"/api/v1/borradores-postulacion/{borrador.Id}/enviar", content: null);

        respuesta.StatusCode.Should().Be(HttpStatusCode.Created);
        var dto = await respuesta.Content.ReadFromJsonAsync<PostulacionDto>();
        dto.Should().NotBeNull();
        dto!.Estado.Should().Be("EN_EVALUACION");
        await eventos.Received(1).PublicarPostulacionElegibleParaEvaluacionAsync(
            Arg.Is<PostulacionElegibleParaEvaluacionEvento>(e => e.PostulacionId == dto.Id),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PostEnviar_CuandoCatalogoAcademicoFalla_Retorna503ServiceUnavailable()
    {
        var usuarioId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(usuarioId);
        var convocatoria = CrearConvocatoria();
        var borrador = CrearBorrador(postulante.Id, convocatoria, usuarioId, incluirObligatorios: true);

        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        var borradorRepo = Substitute.For<IBorradorPostulacionRepository>();
        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        var convocatoriasClient = Substitute.For<IConvocatoriasClient>();
        var programasClient = Substitute.For<IProgramasClient>();
        var becasClient = Substitute.For<IBecasActivasClient>();
        var catalogoClient = Substitute.For<ICatalogoAcademicoClient>();

        ConfigurarEnvioExitoso(
            postulante,
            convocatoria,
            borrador,
            postulanteRepo,
            borradorRepo,
            postulacionRepo,
            convocatoriasClient,
            programasClient,
            becasClient,
            catalogoAcademicoClient: catalogoClient);

        catalogoClient.ObtenerUniversidadAsync(postulante.UniversidadAliadaId, Arg.Any<CancellationToken>())
            .ThrowsAsync(new DependenciaNoDisponibleException("MS-PRG no disponible"));

        using var fabrica = CrearFabrica(
            postulanteRepo,
            borradorRepo,
            postulacionRepo,
            convocatoriasClient,
            programasClient,
            becasClient,
            catalogoAcademicoClient: catalogoClient);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, usuarioId);

        var respuesta = await cliente.PostAsync($"/api/v1/borradores-postulacion/{borrador.Id}/enviar", content: null);

        respuesta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        await postulacionRepo.DidNotReceive().AgregarAsync(Arg.Any<Postulacion>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetVerificacionElegibilidad_ComoPropietarioYCoordinador_Retorna200Ok()
    {
        var propietarioId = Guid.NewGuid();
        var coordinadorId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(propietarioId, promedioActual: 14.0m);
        var convocatoria = CrearConvocatoria();
        var borrador = CrearBorrador(postulante.Id, convocatoria, propietarioId, incluirObligatorios: true);
        var postulacion = Postulacion.CrearDesdeBorrador(borrador, convocatoria.DocumentosRequeridos, propietarioId, _ahora);
        var universidad = new UniversidadAliadaCatalogo(
            postulante.UniversidadAliadaId,
            "Universidad Mayor",
            EstadoUniversidadAliada.Activa,
            TieneConvenioVigente: true,
            [new CarreraCatalogo(postulante.CarreraId, "Ingeniería", Activa: true)]);
        var verificacion = Domain.Postulaciones.Servicios.MotorElegibilidadBasica.Evaluar(
            postulacion.Id,
            postulante,
            convocatoria,
            universidad,
            new ProgramaBecaPolitica(convocatoria.ProgramaBecaId, ModalidadCobertura.Parcial, false),
            [],
            Domain.Comun.UsuarioSistema.Id,
            _ahora);
        postulacion.AplicarVerificacionElegibilidad(verificacion, true, Domain.Comun.UsuarioSistema.Id, _ahora);

        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        postulanteRepo.ObtenerPorUsuarioIdAsync(propietarioId, Arg.Any<CancellationToken>()).Returns(postulante);
        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        postulacionRepo.ObtenerPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(postulacion);

        using var fabrica = CrearFabrica(postulanteRepo: postulanteRepo, postulacionRepo: postulacionRepo);

        using var clientePropietario = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, propietarioId);
        var respPropietario = await clientePropietario.GetAsync($"/api/v1/postulaciones/{postulacion.Id}/verificacion-elegibilidad");
        respPropietario.StatusCode.Should().Be(HttpStatusCode.OK);
        var dtoPropietario = await respPropietario.Content.ReadFromJsonAsync<VerificacionElegibilidadDto>();
        dtoPropietario.Should().NotBeNull();
        dtoPropietario!.EsElegible.Should().BeFalse();
        dtoPropietario.EstadoPostulacion.Should().Be("NO_ELEGIBLE");
        dtoPropietario.CausaNoElegibilidad.Should().Be("REGLA_ELEGIBILIDAD");
        dtoPropietario.ReglasEvaluadas.Should().HaveCount(7);
        dtoPropietario.ReglasIncumplidas.Should().ContainSingle(r =>
            r.Codigo == "PROMEDIO_MINIMO"
            && r.ValorEsperado == ">= 15.00"
            && r.ValorObtenido == "14.00");
        dtoPropietario.PuedeConsultarFundacion.Should().BeTrue();
        dtoPropietario.UrlCanalConsultas.Should().Be($"/postulaciones/{postulacion.Id}/consultas");
        dtoPropietario.MensajeEstadoPostulante.Should().Contain("No elegible");

        using var clienteCoordinador = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            coordinadorId,
            roles: [PoliticasAutorizacionRubricas.RolCoordinadorPrograma],
            claimsAdicionales: [new KeyValuePair<string, string>("programa_ids", convocatoria.ProgramaBecaId.ToString())]);
        var respCoordinador = await clienteCoordinador.GetAsync($"/api/v1/postulaciones/{postulacion.Id}/verificacion-elegibilidad");
        respCoordinador.StatusCode.Should().Be(HttpStatusCode.OK);
        var dtoCoordinador = await respCoordinador.Content.ReadFromJsonAsync<VerificacionElegibilidadDto>();
        dtoCoordinador!.PuedeAnularElegibilidad.Should().BeTrue();
    }

    [Fact]
    public async Task GetVerificacionElegibilidad_FavorableEnVerificacion_RetornaVistaSinRechazos()
    {
        var propietarioId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(propietarioId, promedioActual: 17.5m);
        var convocatoria = CrearConvocatoria(requiereRevisionDocumentalPrevia: true);
        var borrador = CrearBorrador(postulante.Id, convocatoria, propietarioId, incluirObligatorios: true);
        var postulacion = Postulacion.CrearDesdeBorrador(borrador, convocatoria.DocumentosRequeridos, propietarioId, _ahora);
        var universidad = new UniversidadAliadaCatalogo(
            postulante.UniversidadAliadaId,
            "Universidad Mayor",
            EstadoUniversidadAliada.Activa,
            TieneConvenioVigente: true,
            [new CarreraCatalogo(postulante.CarreraId, "Ingeniería", Activa: true)]);
        var verificacion = Domain.Postulaciones.Servicios.MotorElegibilidadBasica.Evaluar(
            postulacion.Id,
            postulante,
            convocatoria,
            universidad,
            new ProgramaBecaPolitica(convocatoria.ProgramaBecaId, ModalidadCobertura.Parcial, false),
            [],
            Domain.Comun.UsuarioSistema.Id,
            _ahora);
        postulacion.AplicarVerificacionElegibilidad(verificacion, true, Domain.Comun.UsuarioSistema.Id, _ahora);

        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        postulanteRepo.ObtenerPorUsuarioIdAsync(propietarioId, Arg.Any<CancellationToken>()).Returns(postulante);
        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        postulacionRepo.ObtenerPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(postulacion);

        using var fabrica = CrearFabrica(postulanteRepo: postulanteRepo, postulacionRepo: postulacionRepo);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, propietarioId);

        var respuesta = await cliente.GetAsync($"/api/v1/postulaciones/{postulacion.Id}/verificacion-elegibilidad");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var dto = await respuesta.Content.ReadFromJsonAsync<VerificacionElegibilidadDto>();
        dto.Should().NotBeNull();
        dto!.EsElegible.Should().BeTrue();
        dto.EstadoPostulacion.Should().Be("EN_VERIFICACION");
        dto.MotivoNoElegibilidad.Should().BeNull();
        dto.ReglasIncumplidas.Should().BeEmpty();
        dto.PuedeConsultarFundacion.Should().BeFalse();
        dto.UrlCanalConsultas.Should().BeNull();
        dto.MensajeEstadoPostulante.Should().Contain("revisión documental");
    }

    [Fact]
    public async Task GetVerificacionElegibilidad_ComoOtroPostulante_Retorna403Forbidden()
    {
        var propietarioId = Guid.NewGuid();
        var otroUsuarioId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(propietarioId);
        var otroPostulante = CrearPostulanteCompleto(otroUsuarioId);
        var convocatoria = CrearConvocatoria();
        var borrador = CrearBorrador(postulante.Id, convocatoria, propietarioId, incluirObligatorios: true);
        var postulacion = Postulacion.CrearDesdeBorrador(borrador, convocatoria.DocumentosRequeridos, propietarioId, _ahora);

        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        postulanteRepo.ObtenerPorUsuarioIdAsync(otroUsuarioId, Arg.Any<CancellationToken>()).Returns(otroPostulante);
        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        postulacionRepo.ObtenerPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(postulacion);

        using var fabrica = CrearFabrica(postulanteRepo: postulanteRepo, postulacionRepo: postulacionRepo);
        using var clienteOtro = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, otroUsuarioId);

        var respuesta = await clienteOtro.GetAsync($"/api/v1/postulaciones/{postulacion.Id}/verificacion-elegibilidad");

        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await VerificarCodigoErrorAsync(respuesta, "ACCESO_VERIFICACION_ELEGIBILIDAD_DENEGADO");
    }

    [Fact]
    public async Task GetVerificacionElegibilidad_ComoMiembroComite_Retorna403Forbidden()
    {
        var propietarioId = Guid.NewGuid();
        var evaluadorId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(propietarioId);
        var convocatoria = CrearConvocatoria();
        var borrador = CrearBorrador(postulante.Id, convocatoria, propietarioId, incluirObligatorios: true);
        var postulacion = Postulacion.CrearDesdeBorrador(borrador, convocatoria.DocumentosRequeridos, propietarioId, _ahora);

        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        postulacionRepo.ObtenerPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(postulacion);

        using var fabrica = CrearFabrica(postulanteRepo: postulanteRepo, postulacionRepo: postulacionRepo);
        using var clienteEvaluador = PostulacionesWebApplicationFactory.CrearClienteAutenticado(
            fabrica,
            evaluadorId,
            [PoliticasAutorizacionRubricas.RolMiembroComite]);

        var respuesta = await clienteEvaluador.GetAsync($"/api/v1/postulaciones/{postulacion.Id}/verificacion-elegibilidad");

        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await VerificarCodigoErrorAsync(respuesta, "ACCESO_VERIFICACION_ELEGIBILIDAD_DENEGADO");
    }

    [Fact]
    public async Task GetVerificacionElegibilidad_ComoDireccion_Retorna200Ok()
    {
        var propietarioId = Guid.NewGuid();
        var direccionId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(propietarioId);
        var convocatoria = CrearConvocatoria();
        var borrador = CrearBorrador(postulante.Id, convocatoria, propietarioId, incluirObligatorios: true);
        var postulacion = Postulacion.CrearDesdeBorrador(borrador, convocatoria.DocumentosRequeridos, propietarioId, _ahora);
        var universidad = new UniversidadAliadaCatalogo(
            postulante.UniversidadAliadaId,
            "Universidad Mayor",
            EstadoUniversidadAliada.Activa,
            TieneConvenioVigente: true,
            [new CarreraCatalogo(postulante.CarreraId, "Ingeniería", Activa: true)]);
        var verificacion = Domain.Postulaciones.Servicios.MotorElegibilidadBasica.Evaluar(
            postulacion.Id,
            postulante,
            convocatoria,
            universidad,
            new ProgramaBecaPolitica(convocatoria.ProgramaBecaId, ModalidadCobertura.Parcial, false),
            [],
            Domain.Comun.UsuarioSistema.Id,
            _ahora);
        postulacion.AplicarVerificacionElegibilidad(verificacion, true, Domain.Comun.UsuarioSistema.Id, _ahora);

        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        postulacionRepo.ObtenerPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(postulacion);

        using var fabrica = CrearFabrica(postulacionRepo: postulacionRepo);
        using var clienteDireccion = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            direccionId,
            roles: ["DIRECCION"],
            claimsAdicionales: [new KeyValuePair<string, string>("amr", "otp")]);

        var respuesta = await clienteDireccion.GetAsync($"/api/v1/postulaciones/{postulacion.Id}/verificacion-elegibilidad");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task GetVerificacionElegibilidad_ComoCoordinadorConConflictoEnNoElegible_RetornaPuedeAnularFalse()
    {
        var propietarioId = Guid.NewGuid();
        var coordinadorId = Guid.NewGuid();
        var postulacion = CrearPostulacionNoElegiblePorRegla(propietarioId, out var convocatoria);

        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        postulacionRepo.ObtenerPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(postulacion);
        var verificadorConflicto = Substitute.For<IVerificadorConflictoInteresDecisor>();
        verificadorConflicto.TieneConflictoEnPostulacionesAsync(
                convocatoria.Id,
                coordinadorId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>())
            .Returns(true);

        using var fabrica = CrearFabrica(postulacionRepo: postulacionRepo, verificadorConflicto: verificadorConflicto);
        using var clienteCoordinador = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            coordinadorId,
            roles: [PoliticasAutorizacionRubricas.RolCoordinadorPrograma],
            claimsAdicionales: [new KeyValuePair<string, string>("programa_ids", convocatoria.ProgramaBecaId.ToString())]);

        var respuesta = await clienteCoordinador.GetAsync($"/api/v1/postulaciones/{postulacion.Id}/verificacion-elegibilidad");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var dto = await respuesta.Content.ReadFromJsonAsync<VerificacionElegibilidadDto>();
        dto!.PuedeAnularElegibilidad.Should().BeFalse();
    }

    [Fact]
    public async Task PostAnularElegibilidad_ConJustificacionInvalida_Retorna400JustificacionRequerida()
    {
        var coordinadorId = Guid.NewGuid();
        var postulacion = CrearPostulacionNoElegiblePorRegla(Guid.NewGuid(), out _);

        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        postulacionRepo.ObtenerParaActualizarPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(postulacion);

        using var fabrica = CrearFabrica(postulacionRepo: postulacionRepo);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            coordinadorId,
            roles: [PoliticasAutorizacionRubricas.RolCoordinadorPrograma],
            claimsAdicionales:
            [
                new KeyValuePair<string, string>("amr", "otp"),
                new KeyValuePair<string, string>("programa_ids", postulacion.ProgramaBecaId.ToString())
            ]);

        var respuesta = await cliente.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacion.Id}/anular-elegibilidad",
            new AnularElegibilidadRequest("Corta"));

        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        await VerificarCodigoErrorAsync(respuesta, "JUSTIFICACION_REQUERIDA");
    }

    [Fact]
    public async Task PostAnularElegibilidad_ConConflictoDeInteres_Retorna403()
    {
        var coordinadorId = Guid.NewGuid();
        var postulacion = CrearPostulacionNoElegiblePorRegla(Guid.NewGuid(), out var convocatoria);

        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        postulacionRepo.ObtenerParaActualizarPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(postulacion);
        var verificadorConflicto = Substitute.For<IVerificadorConflictoInteresDecisor>();
        verificadorConflicto.TieneConflictoEnPostulacionesAsync(
                convocatoria.Id,
                coordinadorId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>())
            .Returns(true);

        using var fabrica = CrearFabrica(postulacionRepo: postulacionRepo, verificadorConflicto: verificadorConflicto);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            coordinadorId,
            roles: [PoliticasAutorizacionRubricas.RolCoordinadorPrograma],
            claimsAdicionales:
            [
                new KeyValuePair<string, string>("amr", "otp"),
                new KeyValuePair<string, string>("programa_ids", convocatoria.ProgramaBecaId.ToString())
            ]);

        var respuesta = await cliente.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacion.Id}/anular-elegibilidad",
            new AnularElegibilidadRequest("Justificación válida de al menos diez caracteres."));

        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await VerificarCodigoErrorAsync(respuesta, "CONFLICTO_INTERES_ANULACION_ELEGIBILIDAD");
    }

    [Fact]
    public async Task PostAnularElegibilidad_SobreDocumentacionNoSubsanada_Retorna409TransicionInvalida()
    {
        var coordinadorId = Guid.NewGuid();
        var convocatoria = CrearConvocatoria();
        var postulacion = CrearPostulacionEnVerificacion(Guid.NewGuid(), convocatoria, Guid.NewGuid());
        var reqId = convocatoria.DocumentosRequeridos[0].Id;
        postulacion.RechazarDocumento(reqId, "Documento ilegible", _ahora.AddDays(1), coordinadorId, _ahora.AddMinutes(5));
        postulacion.VencerSubsanacion(_ahora.AddDays(2), Domain.Comun.UsuarioSistema.Id);

        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        postulacionRepo.ObtenerParaActualizarPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(postulacion);

        using var fabrica = CrearFabrica(postulacionRepo: postulacionRepo);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            coordinadorId,
            roles: [PoliticasAutorizacionRubricas.RolCoordinadorPrograma],
            claimsAdicionales:
            [
                new KeyValuePair<string, string>("amr", "otp"),
                new KeyValuePair<string, string>("programa_ids", convocatoria.ProgramaBecaId.ToString())
            ]);

        var respuesta = await cliente.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacion.Id}/anular-elegibilidad",
            new AnularElegibilidadRequest("Intento de anular una causa documental vencida."));

        respuesta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await VerificarCodigoErrorAsync(respuesta, "TRANSICION_INVALIDA");
    }

    [Fact]
    public async Task PostAnularElegibilidad_ConVersionDesactualizada_Retorna409ConcurrencyConflict()
    {
        var coordinadorId = Guid.NewGuid();
        var postulacion = CrearPostulacionNoElegiblePorRegla(Guid.NewGuid(), out _);

        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        postulacionRepo.ObtenerParaActualizarPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(postulacion);

        using var fabrica = CrearFabrica(postulacionRepo: postulacionRepo);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            coordinadorId,
            roles: [PoliticasAutorizacionRubricas.RolCoordinadorPrograma],
            claimsAdicionales:
            [
                new KeyValuePair<string, string>("amr", "otp"),
                new KeyValuePair<string, string>("programa_ids", postulacion.ProgramaBecaId.ToString())
            ]);

        var respuesta = await cliente.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacion.Id}/anular-elegibilidad",
            new AnularElegibilidadRequest(
                "Justificación válida con versión desactualizada.",
                VersionEsperada: postulacion.Version - 1));

        respuesta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await VerificarCodigoErrorAsync(respuesta, "CONCURRENCY_CONFLICT");
    }

    [Fact]
    public async Task PostAnularElegibilidad_CoordinadorConProgramaPermitido_Retorna200OkYRegistraHistorialYEvento()
    {
        var coordinadorId = Guid.NewGuid();
        var postulacion = CrearPostulacionNoElegiblePorRegla(Guid.NewGuid(), out var convocatoria);

        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        postulacionRepo.ObtenerParaActualizarPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(postulacion);
        var convocatoriasClient = Substitute.For<IConvocatoriasClient>();
        convocatoriasClient.ObtenerPorIdAsync(convocatoria.Id, Arg.Any<CancellationToken>()).Returns(convocatoria);
        var eventos = Substitute.For<IPublicadorEventosPostulacion>();

        using var fabrica = CrearFabrica(
            postulacionRepo: postulacionRepo,
            convocatoriasClient: convocatoriasClient,
            eventos: eventos);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            coordinadorId,
            roles: [PoliticasAutorizacionRubricas.RolCoordinadorPrograma],
            claimsAdicionales:
            [
                new KeyValuePair<string, string>("amr", "otp"),
                new KeyValuePair<string, string>("programa_ids", convocatoria.ProgramaBecaId.ToString())
            ]);

        var respuesta = await cliente.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacion.Id}/anular-elegibilidad",
            new AnularElegibilidadRequest(
                "Caso límite validado tras verificación de acta universitaria.",
                VersionEsperada: postulacion.Version));

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var dto = await respuesta.Content.ReadFromJsonAsync<PostulacionDto>();
        dto.Should().NotBeNull();
        dto!.Estado.Should().Be("EN_VERIFICACION");
        dto.VerificacionElegibilidad!.AnuladaPorCoordinador.Should().BeTrue();
        dto.HistorialEstados.Should().ContainSingle(h =>
            h.EstadoAnterior == "NO_ELEGIBLE"
            && h.EstadoNuevo == "EN_VERIFICACION");

        await eventos.Received(1).PublicarElegibilidadAnuladaPorExcepcionAsync(
            Arg.Is<ElegibilidadAnuladaPorExcepcionEvento>(e => e.PostulacionId == postulacion.Id),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PostAnularElegibilidad_CoordinadorSinAlcanceEnPrograma_Retorna403ProgramaNoAutorizado()
    {
        var coordinadorId = Guid.NewGuid();
        var postulacion = CrearPostulacionNoElegiblePorRegla(Guid.NewGuid(), out _);

        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        postulacionRepo.ObtenerParaActualizarPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(postulacion);

        using var fabrica = CrearFabrica(postulacionRepo: postulacionRepo);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            coordinadorId,
            roles: [PoliticasAutorizacionRubricas.RolCoordinadorPrograma],
            claimsAdicionales:
            [
                new KeyValuePair<string, string>("amr", "otp"),
                new KeyValuePair<string, string>("programa_ids", Guid.NewGuid().ToString())
            ]);

        var respuesta = await cliente.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacion.Id}/anular-elegibilidad",
            new AnularElegibilidadRequest("Intento de anulación sobre un programa no asignado."));

        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await VerificarCodigoErrorAsync(respuesta, "PROGRAMA_NO_AUTORIZADO");
    }

    [Fact]
    public async Task PostAnularElegibilidad_ComoDireccionDelegada_Retorna200Ok()
    {
        var direccionId = Guid.NewGuid();
        var postulacion = CrearPostulacionNoElegiblePorRegla(Guid.NewGuid(), out var convocatoria);

        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        postulacionRepo.ObtenerParaActualizarPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(postulacion);
        var convocatoriasClient = Substitute.For<IConvocatoriasClient>();
        convocatoriasClient.ObtenerPorIdAsync(convocatoria.Id, Arg.Any<CancellationToken>()).Returns(convocatoria);

        using var fabrica = CrearFabrica(postulacionRepo: postulacionRepo, convocatoriasClient: convocatoriasClient);
        using var clienteDireccion = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            direccionId,
            roles: ["DIRECCION"],
            claimsAdicionales: [new KeyValuePair<string, string>("amr", "otp")]);

        var respuesta = await clienteDireccion.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacion.Id}/anular-elegibilidad",
            new AnularElegibilidadRequest("Anulación delegada ejecutada por Dirección institucional."));

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var dto = await respuesta.Content.ReadFromJsonAsync<PostulacionDto>();
        dto!.Estado.Should().Be("EN_VERIFICACION");
    }

    [Fact]
    public async Task PostAnularElegibilidad_ConValidacion2FaActiva_ExigeClaimAmrYAutorizaConOtp()
    {
        var coordinadorId = Guid.NewGuid();
        var postulacion = CrearPostulacionNoElegiblePorRegla(Guid.NewGuid(), out var convocatoria);

        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        postulacionRepo.ObtenerParaActualizarPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(postulacion);
        var convocatoriasClient = Substitute.For<IConvocatoriasClient>();
        convocatoriasClient.ObtenerPorIdAsync(convocatoria.Id, Arg.Any<CancellationToken>()).Returns(convocatoria);

        using var fabrica = CrearFabrica(
            postulacionRepo: postulacionRepo,
            convocatoriasClient: convocatoriasClient,
            opcionesSeguridad: new OpcionesSeguridadElegibilidad { Validar2FaEnAnulacion = true });

        using var clienteSin2Fa = PostulacionesWebApplicationFactory.CrearClienteAutenticado(
            fabrica,
            coordinadorId,
            [PoliticasAutorizacionRubricas.RolCoordinadorPrograma]);
        var respSin2Fa = await clienteSin2Fa.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacion.Id}/anular-elegibilidad",
            new AnularElegibilidadRequest("Justificación válida sin segundo factor activo."));
        respSin2Fa.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        await VerificarCodigoErrorAsync(respSin2Fa, "SEGUNDO_FACTOR_REQUERIDO");

        using var clienteCon2Fa = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            coordinadorId,
            roles: [PoliticasAutorizacionRubricas.RolCoordinadorPrograma],
            claimsAdicionales:
            [
                new KeyValuePair<string, string>("amr", "otp"),
                new KeyValuePair<string, string>("programa_ids", convocatoria.ProgramaBecaId.ToString())
            ]);
        var respCon2Fa = await clienteCon2Fa.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacion.Id}/anular-elegibilidad",
            new AnularElegibilidadRequest("Justificación válida con segundo factor activo."));
        respCon2Fa.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task PostAnularElegibilidad_ConfiguracionPorDefectoSin2Fa_Retorna401FailClosed()
    {
        var coordinadorId = Guid.NewGuid();
        var postulacion = CrearPostulacionNoElegiblePorRegla(Guid.NewGuid(), out var convocatoria);

        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        postulacionRepo.ObtenerParaActualizarPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(postulacion);

        using var fabrica = CrearFabrica(postulacionRepo: postulacionRepo);
        using var clienteSin2Fa = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            coordinadorId,
            roles: [PoliticasAutorizacionRubricas.RolCoordinadorPrograma],
            claimsAdicionales: [new KeyValuePair<string, string>("programa_ids", convocatoria.ProgramaBecaId.ToString())]);

        var respuesta = await clienteSin2Fa.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacion.Id}/anular-elegibilidad",
            new AnularElegibilidadRequest("Justificación válida sin claim de segundo factor."));

        respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        await VerificarCodigoErrorAsync(respuesta, "SEGUNDO_FACTOR_REQUERIDO");
    }

    [Fact]
    public async Task GetMiPostulacion_EnVerificacionYTrasRetirar_ExponePuedeRetirarSegunEstado()
    {
        var usuarioId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(usuarioId);
        var convocatoria = CrearConvocatoria();
        var postulacion = CrearPostulacionEnVerificacion(postulante.Id, convocatoria, usuarioId);

        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        postulanteRepo.ObtenerPorUsuarioIdAsync(usuarioId, Arg.Any<CancellationToken>()).Returns(postulante);
        postulacionRepo.ObtenerPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(postulacion);
        postulacionRepo.ObtenerParaActualizarPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(postulacion);

        using var fabrica = CrearFabrica(postulanteRepo: postulanteRepo, postulacionRepo: postulacionRepo);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, usuarioId);

        var consultaAntes = await cliente.GetAsync($"/api/v1/postulaciones/{postulacion.Id}");
        consultaAntes.StatusCode.Should().Be(HttpStatusCode.OK);
        var dtoAntes = await consultaAntes.Content.ReadFromJsonAsync<PostulacionDto>();
        dtoAntes!.PuedeRetirar.Should().BeTrue();
        dtoAntes.Version.Should().Be(postulacion.Version);

        var retiro = await cliente.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacion.Id}/retirar",
            new { versionEsperada = dtoAntes.Version });
        retiro.StatusCode.Should().Be(HttpStatusCode.OK);

        var consultaDespues = await cliente.GetAsync($"/api/v1/postulaciones/{postulacion.Id}");
        consultaDespues.StatusCode.Should().Be(HttpStatusCode.OK);
        var dtoDespues = await consultaDespues.Content.ReadFromJsonAsync<PostulacionDto>();
        dtoDespues!.Estado.Should().Be("RETIRADA");
        dtoDespues.PuedeRetirar.Should().BeFalse();
        dtoDespues.Version.Should().Be(postulacion.Version);
    }

    [Fact]
    public async Task PostRetirar_SinAutenticacion_Retorna401Unauthorized()
    {
        using var cliente = _fabricaBase.CreateClient();

        var respuesta = await cliente.PostAsync($"/api/v1/postulaciones/{Guid.NewGuid()}/retirar", content: null);

        respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task PostRetirar_TitularEnVerificacionSinBodyNiOtp_Retorna200OkConservandoDocumentosYPublicandoEvento()
    {
        var usuarioId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(usuarioId);
        var convocatoria = CrearConvocatoria();
        var postulacion = CrearPostulacionEnVerificacion(postulante.Id, convocatoria, usuarioId);

        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        var auditoria = Substitute.For<IPublicadorAuditoria>();
        var eventos = Substitute.For<IPublicadorEventosPostulacion>();

        postulanteRepo.ObtenerPorUsuarioIdAsync(usuarioId, Arg.Any<CancellationToken>()).Returns(postulante);
        postulacionRepo.ObtenerParaActualizarPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(postulacion);

        using var fabrica = CrearFabrica(
            postulanteRepo: postulanteRepo,
            postulacionRepo: postulacionRepo,
            auditoria: auditoria,
            eventos: eventos);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, usuarioId);

        var respuesta = await cliente.PostAsync($"/api/v1/postulaciones/{postulacion.Id}/retirar", content: null);

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var dto = await respuesta.Content.ReadFromJsonAsync<PostulacionDto>();
        dto.Should().NotBeNull();
        dto!.Estado.Should().Be("RETIRADA");
        dto.PuedeRetirar.Should().BeFalse();
        dto.Documentos.Should().ContainSingle(d => d.Congelado);
        dto.HistorialEstados.Should().ContainSingle(h =>
            h.EstadoAnterior == "EN_VERIFICACION"
            && h.EstadoNuevo == "RETIRADA"
            && h.Motivo == "Retiro voluntario confirmado por el postulante.");

        await auditoria.Received(1).PublicarRevisionDocumentalAsync(
            Arg.Is<EventoAuditoriaRevisionDocumental>(e =>
                e.Accion == "POSTULACION_RETIRADA_VOLUNTARIAMENTE"
                && e.PostulacionId == postulacion.Id
                && e.EstadoPostulacionResultante == "RETIRADA"),
            Arg.Any<CancellationToken>());

        await eventos.Received(1).PublicarPostulacionRetiradaVoluntariamenteAsync(
            Arg.Is<PostulacionRetiradaVoluntariamenteEvento>(e =>
                e.PostulacionId == postulacion.Id
                && e.EstadoAnterior == EstadoPostulacion.EnVerificacion),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PostRetirar_EnEvaluacion_Retorna409TransicionInvalida()
    {
        var usuarioId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(usuarioId);
        var convocatoria = CrearConvocatoria();
        var postulacion = CrearPostulacionEnVerificacion(postulante.Id, convocatoria, usuarioId);
        var reqId = convocatoria.DocumentosRequeridos.Single().Id;
        postulacion.AprobarDocumento(reqId, Guid.NewGuid(), [reqId], _ahora.AddMinutes(-10));

        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        postulanteRepo.ObtenerPorUsuarioIdAsync(usuarioId, Arg.Any<CancellationToken>()).Returns(postulante);
        postulacionRepo.ObtenerParaActualizarPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(postulacion);

        using var fabrica = CrearFabrica(postulanteRepo: postulanteRepo, postulacionRepo: postulacionRepo);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, usuarioId);

        var respuesta = await cliente.PostAsync($"/api/v1/postulaciones/{postulacion.Id}/retirar", content: null);

        respuesta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await VerificarCodigoErrorAsync(respuesta, "TRANSICION_INVALIDA");
    }

    [Fact]
    public async Task PostRetirar_ConVersionEsperadaObsoleta_Retorna409ConcurrencyConflict()
    {
        var usuarioId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(usuarioId);
        var convocatoria = CrearConvocatoria();
        var postulacion = CrearPostulacionEnVerificacion(postulante.Id, convocatoria, usuarioId);

        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        postulanteRepo.ObtenerPorUsuarioIdAsync(usuarioId, Arg.Any<CancellationToken>()).Returns(postulante);
        postulacionRepo.ObtenerParaActualizarPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(postulacion);

        using var fabrica = CrearFabrica(postulanteRepo: postulanteRepo, postulacionRepo: postulacionRepo);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, usuarioId);

        var respuesta = await cliente.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacion.Id}/retirar",
            new RetirarPostulacionRequest(VersionEsperada: postulacion.Version - 1));

        respuesta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await VerificarCodigoErrorAsync(respuesta, "CONCURRENCY_CONFLICT");
    }

    [Fact]
    public async Task PostRetirar_PorOtroPostulanteOCoordinador_Retorna403AccesoDenegado()
    {
        var titularId = Guid.NewGuid();
        var otroPostulanteId = Guid.NewGuid();
        var coordinadorId = Guid.NewGuid();
        var postulanteTitular = CrearPostulanteCompleto(titularId);
        var otroPostulante = CrearPostulanteCompleto(otroPostulanteId);
        var convocatoria = CrearConvocatoria();
        var postulacion = CrearPostulacionEnVerificacion(postulanteTitular.Id, convocatoria, titularId);

        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        postulanteRepo.ObtenerPorUsuarioIdAsync(otroPostulanteId, Arg.Any<CancellationToken>()).Returns(otroPostulante);
        postulacionRepo.ObtenerParaActualizarPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(postulacion);

        using var fabrica = CrearFabrica(postulanteRepo: postulanteRepo, postulacionRepo: postulacionRepo);

        using var clienteOtroPostulante = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, otroPostulanteId);
        var respOtro = await clienteOtroPostulante.PostAsync($"/api/v1/postulaciones/{postulacion.Id}/retirar", content: null);
        respOtro.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await VerificarCodigoErrorAsync(respOtro, "ACCESO_RETIRO_POSTULACION_DENEGADO");

        using var clienteCoordinador = PostulacionesWebApplicationFactory.CrearClienteAutenticado(
            fabrica,
            coordinadorId,
            [PoliticasAutorizacionRubricas.RolCoordinadorPrograma]);
        var respCoord = await clienteCoordinador.PostAsync($"/api/v1/postulaciones/{postulacion.Id}/retirar", content: null);
        respCoord.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await VerificarCodigoErrorAsync(respCoord, "ACCESO_RETIRO_POSTULACION_DENEGADO");
    }

    private static Postulacion CrearPostulacionNoElegiblePorRegla(
        Guid usuarioPostulanteId,
        out ConvocatoriaInformacion convocatoria)
    {
        var postulante = CrearPostulanteCompleto(usuarioPostulanteId, promedioActual: 13.5m);
        convocatoria = CrearConvocatoria(requiereRevisionDocumentalPrevia: true);
        var borrador = CrearBorrador(postulante.Id, convocatoria, usuarioPostulanteId, incluirObligatorios: true);
        var postulacion = Postulacion.CrearDesdeBorrador(borrador, convocatoria.DocumentosRequeridos, usuarioPostulanteId, _ahora);
        var universidad = new UniversidadAliadaCatalogo(
            postulante.UniversidadAliadaId,
            "Universidad Mayor",
            EstadoUniversidadAliada.Activa,
            TieneConvenioVigente: true,
            [new CarreraCatalogo(postulante.CarreraId, "Ingeniería", Activa: true)]);
        var verificacion = Domain.Postulaciones.Servicios.MotorElegibilidadBasica.Evaluar(
            postulacion.Id,
            postulante,
            convocatoria,
            universidad,
            new ProgramaBecaPolitica(convocatoria.ProgramaBecaId, ModalidadCobertura.Parcial, false),
            [],
            Domain.Comun.UsuarioSistema.Id,
            _ahora);
        postulacion.AplicarVerificacionElegibilidad(verificacion, convocatoria.RequiereRevisionDocumentalPrevia, Domain.Comun.UsuarioSistema.Id, _ahora);
        return postulacion;
    }

    private WebApplicationFactory<Program> CrearFabrica(
        IPostulanteRepository? postulanteRepo = null,
        IBorradorPostulacionRepository? borradorRepo = null,
        IPostulacionRepository? postulacionRepo = null,
        IConvocatoriasClient? convocatoriasClient = null,
        IProgramasClient? programasClient = null,
        IBecasActivasClient? becasClient = null,
        IPublicadorAuditoria? auditoria = null,
        IPublicadorEventosPostulacion? eventos = null,
        IVerificadorConflictoInteresDecisor? verificadorConflicto = null,
        IAlmacenamientoArchivosBorrador? almacenamiento = null,
        ICatalogoAcademicoClient? catalogoAcademicoClient = null,
        OpcionesSeguridadElegibilidad? opcionesSeguridad = null,
        FakeTimeProvider? reloj = null)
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

                if (postulacionRepo is not null)
                {
                    PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, postulacionRepo);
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

                if (auditoria is not null)
                {
                    PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, auditoria);
                }

                if (eventos is not null)
                {
                    PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, eventos);
                }

                if (verificadorConflicto is not null)
                {
                    PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, verificadorConflicto);
                }

                if (almacenamiento is not null)
                {
                    PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, almacenamiento);
                }

                if (catalogoAcademicoClient is not null)
                {
                    PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, catalogoAcademicoClient);
                }

                if (opcionesSeguridad is not null)
                {
                    PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, opcionesSeguridad);
                }
            },
            reloj ?? new FakeTimeProvider(_ahora));

    private static Postulacion CrearPostulacionEnVerificacion(
        Guid postulanteId,
        ConvocatoriaInformacion convocatoria,
        Guid usuarioId)
    {
        var borrador = CrearBorrador(postulanteId, convocatoria, usuarioId, incluirObligatorios: true);
        var postulacion = Postulacion.CrearDesdeBorrador(borrador, convocatoria.DocumentosRequeridos, usuarioId, _ahora.AddMinutes(-30));
        postulacion.HabilitarVerificacionDocumental(
            EstadoElegibilidadAutomatica.Aprobada,
            Guid.NewGuid(),
            _ahora.AddMinutes(-20));
        return postulacion;
    }

    private static MultipartFormDataContent CrearMultipartPdf(string nombreArchivo, byte[] contenido)
    {
        var form = new MultipartFormDataContent();
        var archivo = new ByteArrayContent(contenido);
        archivo.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        form.Add(archivo, "archivo", nombreArchivo);
        return form;
    }

    private static void ConfigurarEnvioExitoso(
        Postulante postulante,
        ConvocatoriaInformacion convocatoria,
        BorradorPostulacion borrador,
        IPostulanteRepository postulanteRepo,
        IBorradorPostulacionRepository borradorRepo,
        IPostulacionRepository postulacionRepo,
        IConvocatoriasClient convocatoriasClient,
        IProgramasClient programasClient,
        IBecasActivasClient becasClient,
        ModalidadCobertura modalidadDestino = ModalidadCobertura.Parcial,
        IReadOnlyList<BecaActivaInformacion>? becasActivas = null,
        ICatalogoAcademicoClient? catalogoAcademicoClient = null)
    {
        postulanteRepo.ObtenerPorUsuarioIdAsync(postulante.UsuarioId, Arg.Any<CancellationToken>()).Returns(postulante);
        borradorRepo.ObtenerParaActualizarPorIdAsync(borrador.Id, Arg.Any<CancellationToken>()).Returns(borrador);
        postulacionRepo.ObtenerPorPostulanteYConvocatoriaAsync(postulante.Id, convocatoria.Id, Arg.Any<CancellationToken>())
            .Returns((Postulacion?)null);
        convocatoriasClient.ObtenerPorIdAsync(convocatoria.Id, Arg.Any<CancellationToken>()).Returns(convocatoria);
        programasClient.ObtenerPoliticaPorIdAsync(convocatoria.ProgramaBecaId, Arg.Any<CancellationToken>())
            .Returns(new ProgramaBecaPolitica(convocatoria.ProgramaBecaId, modalidadDestino, false));
        becasClient.ConsultarActivasAsync(postulante.Id, convocatoria.PeriodoAcademicoId, Arg.Any<CancellationToken>())
            .Returns(becasActivas ?? Array.Empty<BecaActivaInformacion>());
        catalogoAcademicoClient?.ObtenerUniversidadAsync(postulante.UniversidadAliadaId, Arg.Any<CancellationToken>())
            .Returns(new UniversidadAliadaCatalogo(
                postulante.UniversidadAliadaId,
                "Universidad Mayor",
                EstadoUniversidadAliada.Activa,
                TieneConvenioVigente: true,
                [new CarreraCatalogo(postulante.CarreraId, "Ingeniería", Activa: true)]));
    }

    private static async Task VerificarCodigoErrorAsync(HttpResponseMessage respuesta, string codigoEsperado)
    {
        using var documento = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        documento.RootElement.GetProperty("codigo").GetString().Should().Be(codigoEsperado);
    }

    private static BorradorPostulacion CrearBorrador(
        Guid postulanteId,
        ConvocatoriaInformacion convocatoria,
        Guid usuarioId,
        bool incluirObligatorios)
    {
        var borrador = BorradorPostulacion.Crear(
            postulanteId,
            convocatoria.Id,
            convocatoria.ProgramaBecaId,
            convocatoria.PeriodoAcademicoId,
            usuarioId,
            _ahora.AddHours(-2));

        if (incluirObligatorios)
        {
            foreach (var req in convocatoria.DocumentosRequeridos.Where(d => d.Obligatorio))
            {
                borrador.RegistrarOReemplazarDocumento(
                    req.Id,
                    "cedula.pdf",
                    "application/pdf",
                    2048,
                    $"gs://ascenso/borradores/{req.Id:N}.pdf",
                    new string('a', 64),
                    usuarioId,
                    _ahora.AddHours(-1));
            }
        }

        return borrador;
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
            _ahora.AddDays(-5),
            fechaNacimiento: new DateOnly(2005, 5, 10));

    private static Postulante CrearPostulanteCompleto(Guid usuarioId, decimal promedioActual = 17.5m)
    {
        var postulante = CrearPostulanteIncompleto(usuarioId);
        postulante.RegistrarPerfilSocioeconomico(
            EstadoCivil.Soltero,
            promedioActual,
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
        DateTimeOffset? cierre = null,
        bool requiereRevisionDocumentalPrevia = true)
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
            requiereRevisionDocumentalPrevia,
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

    [Fact]
    public async Task GetPostulacionesEquipo_SinPermiso_Retorna403Forbidden()
    {
        using var fabrica = CrearFabrica();
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            Guid.NewGuid(),
            roles: ["POSTULANTE"],
            permisos: ["postulaciones:leer_propias"]);

        var respuesta = await cliente.GetAsync("/api/v1/postulaciones");

        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task GetPostulacionesEquipo_ConPermisoRevisar_Retorna200Paginado()
    {
        var coordinadorId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(Guid.NewGuid());
        var convocatoria = CrearConvocatoria();
        var borrador = CrearBorrador(postulante.Id, convocatoria, postulante.UsuarioId, incluirObligatorios: true);
        var postulacion = Postulacion.CrearDesdeBorrador(borrador, convocatoria.DocumentosRequeridos, postulante.UsuarioId, _ahora.AddMinutes(-30));

        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        postulacionRepo.ListarPaginadoEquipoAsync(Arg.Any<FiltroListadoPostulacionesEquipo>(), Arg.Any<CancellationToken>())
            .Returns(new ResultadoListadoPostulacionesEquipo(
                [new ItemPostulacionEquipo(postulacion, postulante.Nombres, postulante.Apellidos, postulante.NumeroDocumentoIdentidad, postulante.DatosContacto.CorreoElectronico)],
                1));

        using var fabrica = CrearFabrica(postulacionRepo: postulacionRepo);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            coordinadorId,
            roles: [PoliticasAutorizacionElegibilidad.RolCoordinadorPrograma],
            permisos: [PoliticasAutorizacionDocumentosPostulacion.PermisoRevisarDocumentos],
            claimsAdicionales: [new KeyValuePair<string, string>("programa_ids", convocatoria.ProgramaBecaId.ToString())]);

        var respuesta = await cliente.GetAsync("/api/v1/postulaciones?pagina=1&tamanioPagina=20");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var dto = await respuesta.Content.ReadFromJsonAsync<ListaPaginadaPostulacionesDto>();
        dto.Should().NotBeNull();
        dto!.TotalElementos.Should().Be(1);
        dto.Elementos.Should().ContainSingle(e => e.CodigoPostulacion == postulacion.CodigoPostulacion);
    }

    [Fact]
    public async Task GetArchivoDocumento_ComoRevisorAutorizado_Retorna200InlineConBytesReales()
    {
        var coordinadorId = Guid.NewGuid();
        var postulante = CrearPostulanteCompleto(Guid.NewGuid());
        var convocatoria = CrearConvocatoria();
        var docReqId = convocatoria.DocumentosRequeridos[0].Id;
        var borrador = CrearBorrador(postulante.Id, convocatoria, postulante.UsuarioId, incluirObligatorios: true);
        var postulacion = Postulacion.CrearDesdeBorrador(borrador, convocatoria.DocumentosRequeridos, postulante.UsuarioId, _ahora.AddMinutes(-30));

        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        postulacionRepo.ObtenerPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(postulacion);

        var bytesEsperados = "%PDF-1.7 inline-preview"u8.ToArray();
        var almacenamiento = Substitute.For<IAlmacenamientoArchivosBorrador>();
        almacenamiento.AbrirLecturaAsync($"gs://ascenso/borradores/{docReqId:N}.pdf", Arg.Any<CancellationToken>())
            .Returns(new ResultadoLecturaArchivo(new MemoryStream(bytesEsperados), bytesEsperados.Length));

        using var fabrica = CrearFabrica(postulacionRepo: postulacionRepo, almacenamiento: almacenamiento);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            coordinadorId,
            roles: [PoliticasAutorizacionElegibilidad.RolCoordinadorPrograma],
            permisos: [PoliticasAutorizacionDocumentosPostulacion.PermisoRevisarDocumentos],
            claimsAdicionales: [new KeyValuePair<string, string>("programa_ids", convocatoria.ProgramaBecaId.ToString())]);

        var respuesta = await cliente.GetAsync($"/api/v1/postulaciones/{postulacion.Id}/documentos/{docReqId}/archivo?version=1");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        respuesta.Content.Headers.ContentType?.MediaType.Should().Be("application/pdf");
        respuesta.Content.Headers.ContentDisposition?.DispositionType.Should().Be("inline");
        var bytesRecibidos = await respuesta.Content.ReadAsByteArrayAsync();
        bytesRecibidos.Should().Equal(bytesEsperados);
    }

    [Fact]
    public async Task PostAprobarDocumento_CoordinadorFueraDeAlcancePrograma_Retorna403ProgramaNoAutorizado()
    {
        var postulante = CrearPostulanteCompleto(Guid.NewGuid());
        var convocatoria = CrearConvocatoria();
        var docReqId = convocatoria.DocumentosRequeridos[0].Id;
        var borrador = CrearBorrador(postulante.Id, convocatoria, postulante.UsuarioId, incluirObligatorios: true);
        var postulacion = Postulacion.CrearDesdeBorrador(borrador, convocatoria.DocumentosRequeridos, postulante.UsuarioId, _ahora.AddMinutes(-30));
        postulacion.HabilitarVerificacionDocumental(EstadoElegibilidadAutomatica.Aprobada, Guid.NewGuid(), _ahora.AddMinutes(-20));

        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        postulacionRepo.ObtenerParaActualizarPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(postulacion);

        using var fabrica = CrearFabrica(postulacionRepo: postulacionRepo);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            Guid.NewGuid(),
            roles: [PoliticasAutorizacionElegibilidad.RolCoordinadorPrograma],
            permisos: [PoliticasAutorizacionDocumentosPostulacion.PermisoRevisarDocumentos],
            claimsAdicionales: [new KeyValuePair<string, string>("programa_ids", Guid.NewGuid().ToString())]);

        var respuesta = await cliente.PostAsync($"/api/v1/postulaciones/{postulacion.Id}/documentos/{docReqId}/aprobar", null);

        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task PostRechazarDocumento_CoordinadorFueraDeAlcancePrograma_Retorna403ProgramaNoAutorizado()
    {
        var postulante = CrearPostulanteCompleto(Guid.NewGuid());
        var convocatoria = CrearConvocatoria();
        var docReqId = convocatoria.DocumentosRequeridos[0].Id;
        var borrador = CrearBorrador(postulante.Id, convocatoria, postulante.UsuarioId, incluirObligatorios: true);
        var postulacion = Postulacion.CrearDesdeBorrador(borrador, convocatoria.DocumentosRequeridos, postulante.UsuarioId, _ahora.AddMinutes(-30));
        postulacion.HabilitarVerificacionDocumental(EstadoElegibilidadAutomatica.Aprobada, Guid.NewGuid(), _ahora.AddMinutes(-20));

        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        postulacionRepo.ObtenerParaActualizarPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(postulacion);

        using var fabrica = CrearFabrica(postulacionRepo: postulacionRepo);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            Guid.NewGuid(),
            roles: [PoliticasAutorizacionElegibilidad.RolCoordinadorPrograma],
            permisos: [PoliticasAutorizacionDocumentosPostulacion.PermisoRevisarDocumentos],
            claimsAdicionales: [new KeyValuePair<string, string>("programa_ids", Guid.NewGuid().ToString())]);

        var respuesta = await cliente.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacion.Id}/documentos/{docReqId}/rechazar",
            new RechazarDocumentoPostulacionRequest("Documento ilegible.", _ahora.AddDays(3)));

        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task PostReabrirSubsanacion_CoordinadorFueraDeAlcancePrograma_Retorna403ProgramaNoAutorizado()
    {
        var postulante = CrearPostulanteCompleto(Guid.NewGuid());
        var convocatoria = CrearConvocatoria();
        var borrador = CrearBorrador(postulante.Id, convocatoria, postulante.UsuarioId, incluirObligatorios: true);
        var postulacion = Postulacion.CrearDesdeBorrador(borrador, convocatoria.DocumentosRequeridos, postulante.UsuarioId, _ahora.AddMinutes(-30));
        postulacion.HabilitarVerificacionDocumental(EstadoElegibilidadAutomatica.Aprobada, Guid.NewGuid(), _ahora.AddMinutes(-20));

        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        postulacionRepo.ObtenerParaActualizarPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(postulacion);

        using var fabrica = CrearFabrica(postulacionRepo: postulacionRepo);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            Guid.NewGuid(),
            roles: [PoliticasAutorizacionElegibilidad.RolCoordinadorPrograma],
            permisos: [PoliticasAutorizacionDocumentosPostulacion.PermisoRevisarDocumentos],
            claimsAdicionales: [new KeyValuePair<string, string>("programa_ids", Guid.NewGuid().ToString())]);

        var respuesta = await cliente.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacion.Id}/reabrir-subsanacion",
            new ReabrirSubsanacionDocumentalRequest("Prórroga excepcional justificada.", _ahora.AddDays(4)));

        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task GetVerificacionElegibilidad_CoordinadorFueraDeAlcancePrograma_Retorna403Forbidden()
    {
        var postulante = CrearPostulanteCompleto(Guid.NewGuid());
        var convocatoria = CrearConvocatoria();
        var borrador = CrearBorrador(postulante.Id, convocatoria, postulante.UsuarioId, incluirObligatorios: true);
        var postulacion = Postulacion.CrearDesdeBorrador(borrador, convocatoria.DocumentosRequeridos, postulante.UsuarioId, _ahora.AddMinutes(-30));

        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        postulacionRepo.ObtenerPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(postulacion);

        using var fabrica = CrearFabrica(postulacionRepo: postulacionRepo);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            Guid.NewGuid(),
            roles: [PoliticasAutorizacionElegibilidad.RolCoordinadorPrograma],
            permisos: [PoliticasAutorizacionDocumentosPostulacion.PermisoRevisarDocumentos],
            claimsAdicionales: [new KeyValuePair<string, string>("programa_ids", Guid.NewGuid().ToString())]);

        var respuesta = await cliente.GetAsync($"/api/v1/postulaciones/{postulacion.Id}/verificacion-elegibilidad");

        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}
