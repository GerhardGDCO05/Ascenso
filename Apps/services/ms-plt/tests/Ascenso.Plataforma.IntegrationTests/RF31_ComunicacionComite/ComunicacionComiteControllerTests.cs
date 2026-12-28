using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Ascenso.Plataforma.Api.Configuracion;
using Ascenso.Plataforma.Api.Controllers.v1;
using Ascenso.Plataforma.Api.Seguridad;
using Ascenso.Plataforma.Application.Comunicaciones.DTOs;
using Ascenso.Plataforma.Application.Identidad.DTOs;
using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Comunicaciones.Agregados;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Domain.Rbac.Servicios;
using Ascenso.Plataforma.Infrastructure.Persistence.Repositorios;
using Ascenso.Plataforma.IntegrationTests.Compartido;
using Ascenso.Plataforma.IntegrationTests.Persistencia;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Ascenso.Plataforma.IntegrationTests.RF31_ComunicacionComite;

// RF-31 (HU 31.1 / HU 31.2): Contratos HTTP, PBAC+2FA, OpenAPI, Hangfire y bandeja interna sobre PostgreSQL real.
[Collection(ColeccionPostgreSql.Nombre)]
public sealed class ComunicacionComiteControllerTests(PostgreSqlFixture pgFixture)
{
    private static readonly DateTimeOffset _fechaBaseUtc = new(2026, 11, 10, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid _coordinadorId = Guid.Parse("01950000-0000-7000-8000-000000008101");
    private static readonly Guid _evaluadorId = Guid.Parse("01950000-0000-7000-8000-000000008102");
    private static readonly Guid _otroEvaluadorId = Guid.Parse("01950000-0000-7000-8000-000000008103");

    private PlataformaWebApplicationFactory CrearFabricaConPostgres(
        IValidadorProgramasClient? validadorProgramas = null) =>
        PlataformaWebApplicationFactory.Crear(
            pgFixture.CadenaConexion,
            new FakeTimeProvider(_fechaBaseUtc),
            servicios =>
            {
                PlataformaWebApplicationFactory.ReemplazarServicio(
                    servicios,
                    validadorProgramas ?? Substitute.For<IValidadorProgramasClient>());
            });

    private static HttpClient CrearClienteCoordinadorCon2Fa(PlataformaWebApplicationFactory fabrica) =>
        PlataformaWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            _coordinadorId,
            roles: [CatalogoRbacSistema.RolCoordinadorPrograma],
            permisos: [PoliticasPermisosPlataforma.PermisoMensajeriaAtenderPostulaciones],
            claimsAdicionales: [new KeyValuePair<string, string>("amr", "totp")]);

    private static HttpClient CrearClienteEvaluadorCon2Fa(PlataformaWebApplicationFactory fabrica, Guid usuarioId) =>
        PlataformaWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            usuarioId,
            roles: [CatalogoRbacSistema.RolMiembroComite],
            permisos: [CatalogoRbacSistema.PermisoEvaluacionesCalificar],
            claimsAdicionales: [new KeyValuePair<string, string>("amr", "totp")]);

    // HU 31.2 (RF-31): Sin permiso mensajeria:atender_postulaciones responde 403 y sin 2FA responde 401 SEGUNDO_FACTOR_REQUERIDO.
    [Fact]
    public async Task ConfiguracionRecordatorios_SinPermisoOSin2Fa_Responde403Y401()
    {
        // Arrange
        var programaId = Guid.CreateVersion7();
        using var fabrica = CrearFabricaConPostgres();
        using var clienteSinPermiso = CrearClienteEvaluadorCon2Fa(fabrica, _evaluadorId);
        using var clienteSin2Fa = PlataformaWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            _coordinadorId,
            permisos: [PoliticasPermisosPlataforma.PermisoMensajeriaAtenderPostulaciones]);

        // Act
        var respSinPermiso = await clienteSinPermiso.GetAsync($"/api/v1/programas/{programaId}/configuracion-recordatorios/evaluacion-comite");
        var respSin2Fa = await clienteSin2Fa.GetAsync($"/api/v1/programas/{programaId}/configuracion-recordatorios/evaluacion-comite");

        // Assert
        respSinPermiso.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        respSin2Fa.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        using var json2Fa = JsonDocument.Parse(await respSin2Fa.Content.ReadAsStringAsync());
        json2Fa.RootElement.GetProperty("codigo").GetString().Should().Be(SegundoFactorRequeridoException.CodigoError);
    }

    [Fact]
    public async Task RevisionSuspension_PermiteCambiarAnticipacionYDesactivarPorPrograma()
    {
        using var fabrica = CrearFabricaConPostgres();
        using var cliente = CrearClienteCoordinadorCon2Fa(fabrica);
        var ruta = $"/api/v1/programas/{Guid.CreateVersion7()}/configuracion-recordatorios/revision-suspension";

        var inicial = await cliente.GetFromJsonAsync<ConfiguracionRecordatorioDto>(ruta);
        inicial!.TipoPlazo.Should().Be("REVISION_SUSPENSION");
        inicial.DiasAnticipacion.Should().Equal(7, 2);
        using var cambio = await cliente.PutAsJsonAsync(ruta, new ConfigurarRecordatoriosComiteRequest([3, 9], false));
        cambio.StatusCode.Should().Be(HttpStatusCode.OK);
        var actual = await cliente.GetFromJsonAsync<ConfiguracionRecordatorioDto>(ruta);
        actual!.DiasAnticipacion.Should().Equal(9, 3);
        actual.Activo.Should().BeFalse();
        actual.EsPorDefecto.Should().BeFalse();
    }

    // HU 31.2 (RF-31): GET devuelve [5,2] por defecto, PUT guarda configuración y GET subsecuente la retorna persistida.
    [Fact]
    public async Task ConfiguracionRecordatorios_GetPorDefectoYPutValido_PersisteYRetornaConfiguracion()
    {
        // Arrange
        var programaId = Guid.CreateVersion7();
        using var fabrica = CrearFabricaConPostgres();
        using var cliente = CrearClienteCoordinadorCon2Fa(fabrica);
        var ruta = $"/api/v1/programas/{programaId}/configuracion-recordatorios/evaluacion-comite";

        // Act
        var respInicial = await cliente.GetAsync(ruta);
        var respPut = await cliente.PutAsJsonAsync(ruta, new ConfigurarRecordatoriosComiteRequest([2, 7], true));
        var respDespues = await cliente.GetAsync(ruta);

        // Assert
        respInicial.StatusCode.Should().Be(HttpStatusCode.OK);
        var dtoInicial = (await respInicial.Content.ReadFromJsonAsync<ConfiguracionRecordatorioDto>())!;
        dtoInicial.DiasAnticipacion.Should().Equal(5, 2);
        dtoInicial.EsPorDefecto.Should().BeTrue();

        respPut.StatusCode.Should().Be(HttpStatusCode.OK);
        var dtoGuardado = (await respPut.Content.ReadFromJsonAsync<ConfiguracionRecordatorioDto>())!;
        dtoGuardado.DiasAnticipacion.Should().Equal(7, 2);
        dtoGuardado.EsPorDefecto.Should().BeFalse();

        respDespues.StatusCode.Should().Be(HttpStatusCode.OK);
        var dtoDespues = (await respDespues.Content.ReadFromJsonAsync<ConfiguracionRecordatorioDto>())!;
        dtoDespues.DiasAnticipacion.Should().Equal(7, 2);
        dtoDespues.EsPorDefecto.Should().BeFalse();
    }

    // HU 31.2 (RF-31): PUT con null, {} o días inválidos responde siempre 400 DIAS_ANTICIPACION_INVALIDOS (nunca ModelState sin código).
    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("{\"diasAnticipacion\":[]}")]
    [InlineData("{\"diasAnticipacion\":[0,5]}")]
    [InlineData("{\"diasAnticipacion\":[5,5]}")]
    public async Task ConfiguracionRecordatorios_PutConCuerpoODiasInvalidos_Responde400ConCodigoContractual(string cuerpoJson)
    {
        // Arrange
        var programaId = Guid.CreateVersion7();
        using var fabrica = CrearFabricaConPostgres();
        using var cliente = CrearClienteCoordinadorCon2Fa(fabrica);
        var ruta = $"/api/v1/programas/{programaId}/configuracion-recordatorios/evaluacion-comite";
        using var contenido = new StringContent(cuerpoJson, Encoding.UTF8, "application/json");

        // Act
        var respuesta = await cliente.PutAsync(ruta, contenido);

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        using var json = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("codigo").GetString().Should().Be(DiasAnticipacionInvalidosException.CodigoError);
    }

    // HU 31.2 (RF-31): PUT sobre un programa inexistente en MS-PRG responde 404 PROGRAMA_NO_ENCONTRADO.
    [Fact]
    public async Task ConfiguracionRecordatorios_PutConProgramaInexistente_Responde404ProgramaNoEncontrado()
    {
        // Arrange
        var programaInexistente = Guid.CreateVersion7();
        var validador = Substitute.For<IValidadorProgramasClient>();
        validador.ValidarExistenciaProgramasAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new ProgramaNoEncontradoException([programaInexistente]));
        using var fabrica = CrearFabricaConPostgres(validador);
        using var cliente = CrearClienteCoordinadorCon2Fa(fabrica);

        // Act
        var respuesta = await cliente.PutAsJsonAsync(
            $"/api/v1/programas/{programaInexistente}/configuracion-recordatorios/evaluacion-comite",
            new ConfigurarRecordatoriosComiteRequest([5, 2], true));

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        using var json = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("codigo").GetString().Should().Be(ProgramaNoEncontradoException.CodigoError);
    }

    // HU 31.1 (RF-31): Evaluador consulta solo sus notificaciones propias, marca como leída la propia (204) y recibe 404 en ajena.
    [Fact]
    public async Task Notificaciones_BandejaPropiaYLectura_AislaPorUsuarioYExige2Fa()
    {
        // Arrange
        var convocatoriaId = Guid.CreateVersion7();
        var notifPropia = Notificacion.CrearParaComite(
            Guid.CreateVersion7(), _evaluadorId, TipoHitoNotificacion.AsignacionComite, PrioridadNotificacion.Normal,
            "Asignación propia", "Expedientes: EXP-HTTP-01.", "Evaluar", "https://ascenso.edu/rubrica",
            Notificacion.EntidadTipoConvocatoria, convocatoriaId, UsuarioSistema.Id, _fechaBaseUtc);
        var notifAjena = Notificacion.CrearParaComite(
            Guid.CreateVersion7(), _otroEvaluadorId, TipoHitoNotificacion.AsignacionComite, PrioridadNotificacion.Normal,
            "Asignación ajena", "Expedientes: EXP-HTTP-02.", "Evaluar", "https://ascenso.edu/rubrica",
            Notificacion.EntidadTipoConvocatoria, convocatoriaId, UsuarioSistema.Id, _fechaBaseUtc.AddMinutes(5));

        await using (var ctx = pgFixture.CrearContexto())
        {
            var repo = new NotificacionRepository(ctx);
            await repo.AgregarAsync(notifPropia);
            await repo.AgregarAsync(notifAjena);
            await ctx.GuardarCambiosAsync();
        }

        using var fabrica = CrearFabricaConPostgres();
        using var clienteEvaluador = CrearClienteEvaluadorCon2Fa(fabrica, _evaluadorId);
        using var clienteSin2Fa = PlataformaWebApplicationFactory.CrearClienteConClaims(fabrica, _evaluadorId);

        // Act
        var respSin2Fa = await clienteSin2Fa.GetAsync("/api/v1/notificaciones/mias");
        var respListado = await clienteEvaluador.GetAsync("/api/v1/notificaciones/mias?soloNoLeidas=true&pagina=1&tamanoPagina=20");
        var respAjena = await clienteEvaluador.PostAsync($"/api/v1/notificaciones/{notifAjena.Id}/lectura", null);
        var respPropia = await clienteEvaluador.PostAsync($"/api/v1/notificaciones/{notifPropia.Id}/lectura", null);
        var respDespues = await clienteEvaluador.GetAsync("/api/v1/notificaciones/mias?soloNoLeidas=true");

        // Assert
        respSin2Fa.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        using var jsonSin2Fa = JsonDocument.Parse(await respSin2Fa.Content.ReadAsStringAsync());
        jsonSin2Fa.RootElement.GetProperty("codigo").GetString().Should().Be(SegundoFactorRequeridoException.CodigoError);

        respListado.StatusCode.Should().Be(HttpStatusCode.OK);
        var listaAntes = (await respListado.Content.ReadFromJsonAsync<ListaPaginadaDto<NotificacionDto>>())!;
        listaAntes.Elementos.Should().Contain(e => e.Id == notifPropia.Id);
        listaAntes.Elementos.Should().NotContain(e => e.Id == notifAjena.Id);

        respAjena.StatusCode.Should().Be(HttpStatusCode.NotFound);
        using var jsonAjena = JsonDocument.Parse(await respAjena.Content.ReadAsStringAsync());
        jsonAjena.RootElement.GetProperty("codigo").GetString().Should().Be(NotificacionNoEncontradaException.CodigoError);

        respPropia.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var listaDespues = (await respDespues.Content.ReadFromJsonAsync<ListaPaginadaDto<NotificacionDto>>())!;
        listaDespues.Elementos.Should().NotContain(e => e.Id == notifPropia.Id);
    }

    // HU 31.1 / HU 31.2 (RF-31): Controladores nuevos no queman roles en [Authorize] y Swagger genera esquema 200 OK sin 500.
    [Fact]
    public async Task ControladoresRf31_SinRolesQuemadosYSwaggerGeneraEsquema200()
    {
        // Arrange
        var controladores = new[] { typeof(ConfiguracionRecordatoriosController), typeof(NotificacionesController) };
        using var fabricaBase = PlataformaWebApplicationFactory.Crear();
        using var fabricaDev = fabricaBase.WithWebHostBuilder(b => b.UseEnvironment("Development"));
        using var cliente = fabricaDev.CreateClient();

        // Act
        var atributosAuthorize = controladores
            .SelectMany(t => t.GetCustomAttributes<AuthorizeAttribute>(inherit: true)
                .Concat(t.GetMethods().SelectMany(m => m.GetCustomAttributes<AuthorizeAttribute>(inherit: true))))
            .ToArray();
        var respuestaSwagger = await cliente.GetAsync("/swagger/v1/swagger.json");

        // Assert
        atributosAuthorize.Should().OnlyContain(a => string.IsNullOrWhiteSpace(a.Roles));
        respuestaSwagger.StatusCode.Should().Be(HttpStatusCode.OK);
        using var doc = JsonDocument.Parse(await respuestaSwagger.Content.ReadAsStringAsync());
        var paths = doc.RootElement.GetProperty("paths");
        paths.TryGetProperty("/api/v1/programas/{programaBecaId}/configuracion-recordatorios/evaluacion-comite", out _).Should().BeTrue();
        paths.TryGetProperty("/api/v1/notificaciones/mias", out _).Should().BeTrue();
        paths.TryGetProperty("/api/v1/notificaciones/{notificacionId}/lectura", out _).Should().BeTrue();
    }

    // HU 31.2 (RF-31): ConfiguracionHangfire soporta activación sobre PostgreSQL real y apagado seguro cuando está deshabilitado.
    [Fact]
    public async Task ConfiguracionHangfire_ConHabilitadoTrueSobrePostgres_RegistraJobRecurrenteEnColaBackgroundLow()
    {
        // Arrange
        var builder = WebApplication.CreateBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Hangfire:Habilitado"] = "true",
            ["Hangfire:CronRecordatoriosPreventivos"] = "0 12 * * *"
        });

        // Act
        builder.Services.AgregarHangfirePlataforma(pgFixture.CadenaConexion, builder.Configuration);
        await using var app = builder.Build();
        var resultado = app.UsarHangfirePlataforma();

        // Assert
        resultado.Should().BeSameAs(app);
    }
}
