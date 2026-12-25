using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Auditoria.Api.Hubs;
using Ascenso.Auditoria.Api.Seguridad;
using Ascenso.Auditoria.Application.Indicadores.Consultas.ObtenerIndicadoresDireccion;
using Ascenso.Auditoria.Application.Indicadores.Puertos;
using Ascenso.Auditoria.Domain.Reportes.Enums;
using Ascenso.Auditoria.IntegrationTests.Persistencia;
using FluentAssertions;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Ascenso.Auditoria.IntegrationTests.RF40_IndicadoresDireccion;

// RF-40 (HU 40.1 / RN-PLT-01 / RN-AUD-02): API REST, PBAC + 2FA, SignalR Negotiate, CORS y difusión.
[Collection(Rf40PostgreSqlCollection.Nombre)]
public sealed class IndicadoresDireccionApiYSignalRTests
{
    private static readonly DateTimeOffset _fechaBase = IndicadoresDireccionIntegrationMother.FechaBase;
    private readonly PostgreSqlAuditoriaFixture _fixture;

    public IndicadoresDireccionApiYSignalRTests(PostgreSqlAuditoriaFixture fixture)
    {
        _fixture = fixture;
    }

    // HU 40.1 (RF-40 / RN-AUD-02): Consulta REST global y filtrada devuelve contrato exacto sin PII.
    [Fact]
    public async Task ObtenerIndicadoresDireccion_ConFiltrosValidos_RetornaContratoExactoSinPii()
    {
        // Arrange
        using var api = new IndicadoresDireccionTestApi(_fixture.CadenaConexion);
        var periodoA = Guid.NewGuid();
        var periodoB = Guid.NewGuid();
        var programaA = Guid.NewGuid();
        var programaB = Guid.NewGuid();

        await api.ProyectarAsync(
            IndicadoresDireccionIntegrationMother.ComandoPostulacion(programaA, periodoA, Guid.NewGuid()),
            IndicadoresDireccionIntegrationMother.ComandoPostulacion(programaA, periodoA, Guid.NewGuid()),
            IndicadoresDireccionIntegrationMother.ComandoBecaActivada(programaA, periodoA, Guid.NewGuid()),
            IndicadoresDireccionIntegrationMother.ComandoPresupuesto(TipoHechoReporte.PresupuestoAsignado, programaA, periodoA, 2000m, "USD"),
            IndicadoresDireccionIntegrationMother.ComandoPresupuesto(TipoHechoReporte.DesembolsoConfirmado, programaA, periodoA, 500m, "USD"),
            IndicadoresDireccionIntegrationMother.ComandoPresupuesto(TipoHechoReporte.PresupuestoAsignado, programaA, periodoA, 10000m, "VES"),
            IndicadoresDireccionIntegrationMother.ComandoPostulacion(programaB, periodoB, Guid.NewGuid()));

        using var cliente = api.CrearClienteDireccionCon2FA();

        // Act
        var respuesta = await cliente.GetAsync(new Uri(
            $"{IndicadoresDireccionTestApi.RutaIndicadores}?periodoAcademicoId={periodoA}&programaBecaId={programaA}&moneda=usd",
            UriKind.Relative));
        var cuerpoTexto = await respuesta.Content.ReadAsStringAsync();
        var panel = JsonSerializer.Deserialize<PanelIndicadoresDireccionDto>(
            cuerpoTexto,
            JsonSerializerOptions.Web);

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        panel.Should().NotBeNull();
        panel!.FiltrosAplicados.Should().Be(new FiltrosIndicadoresDireccionDto(periodoA, programaA, "USD"));
        panel.ResumenGlobal.PostulantesRecibidos.Should().Be(2);
        panel.ResumenGlobal.BecasActivadas.Should().Be(1);
        panel.ResumenGlobal.TasaAprobacionPorcentaje.Should().Be(50.00m);
        panel.ResumenGlobal.TotalesFinancierosPorMoneda.Should().ContainSingle(p => p.Moneda == "USD" && p.PresupuestoDisponible == 1500m);
        panel.Indicadores.Should().ContainSingle(i => i.ProgramaBecaId == programaA && i.PeriodoAcademicoId == periodoA);
        cuerpoTexto.Should().NotContain("postulanteEstudianteId");
        cuerpoTexto.Should().NotContain("ingresoFamiliar");
        cuerpoTexto.Should().NotContain("cedula");
    }

    // HU 40.1 (RF-40): Filtro de moneda inválido retorna 400 Bad Request RFC 7807 con código CONSULTA_INVALIDA.
    [Fact]
    public async Task ObtenerIndicadoresDireccion_ConMonedaInvalida_Retorna400Rfc7807()
    {
        // Arrange
        using var api = new IndicadoresDireccionTestApi(_fixture.CadenaConexion);
        using var cliente = api.CrearClienteDireccionCon2FA();

        // Act
        var respuesta = await cliente.GetAsync(new Uri($"{IndicadoresDireccionTestApi.RutaIndicadores}?moneda=US", UriKind.Relative));
        var cuerpo = await respuesta.Content.ReadAsStringAsync();

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        respuesta.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
        cuerpo.Should().Contain("CONSULTA_INVALIDA");
    }

    // HU 40.1 (RF-40): Consulta sin resultados devuelve 200 OK con ceros y última actualización nula.
    [Fact]
    public async Task ObtenerIndicadoresDireccion_SinDatosCoincidentes_RetornaResumenVacioCoherente()
    {
        // Arrange
        using var api = new IndicadoresDireccionTestApi(_fixture.CadenaConexion);
        using var cliente = api.CrearClienteDireccionCon2FA();
        var periodoInexistente = Guid.NewGuid();

        // Act
        var respuesta = await cliente.GetAsync(new Uri($"{IndicadoresDireccionTestApi.RutaIndicadores}?periodoAcademicoId={periodoInexistente}", UriKind.Relative));
        var panel = await respuesta.Content.ReadFromJsonAsync<PanelIndicadoresDireccionDto>();

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        panel.Should().NotBeNull();
        panel!.Indicadores.Should().BeEmpty();
        panel.ResumenGlobal.PostulantesRecibidos.Should().Be(0);
        panel.ResumenGlobal.TasaAprobacionPorcentaje.Should().Be(0.00m);
        panel.ResumenGlobal.UltimaActualizacionTiempoRealUtc.Should().BeNull();
    }

    // HU 40.1 (RF-40 / RN-PLT-01): REST exige autenticación, permiso reportes:leer_institucional y 2FA (401 SEGUNDO_FACTOR_REQUERIDO / 403).
    [Fact]
    public async Task ObtenerIndicadoresDireccion_ValidacionSeguridadPbacY2FA_Responde401Y403Exactos()
    {
        // Arrange
        using var api = new IndicadoresDireccionTestApi(_fixture.CadenaConexion);
        using var anonimo = api.CrearClienteAnonimo();
        using var sinPermiso = api.CrearClienteSinPermisoCon2FA();
        using var sin2fa = api.CrearClienteDireccionSin2FA();

        // Act
        var respAnonimo = await anonimo.GetAsync(new Uri(IndicadoresDireccionTestApi.RutaIndicadores, UriKind.Relative));
        var respSinPermiso = await sinPermiso.GetAsync(new Uri(IndicadoresDireccionTestApi.RutaIndicadores, UriKind.Relative));
        var respSin2fa = await sin2fa.GetAsync(new Uri(IndicadoresDireccionTestApi.RutaIndicadores, UriKind.Relative));
        var cuerpoSin2fa = await respSin2fa.Content.ReadAsStringAsync();

        // Assert
        respAnonimo.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        respSinPermiso.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        respSin2fa.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        respSin2fa.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
        cuerpoSin2fa.Should().Contain(Requiere2FARequirement.CodigoError);
    }

    // HU 40.1 (RF-40 / RN-PLT-01): El endpoint SignalR negotiate aplica PoliticaIndicadoresDireccion (200/401/403).
    [Fact]
    public async Task NegociarHubSignalR_ValidacionSeguridadPbacY2FA_Responde200Y401Y403()
    {
        // Arrange
        using var api = new IndicadoresDireccionTestApi(_fixture.CadenaConexion);
        using var autorizado = api.CrearClienteDireccionCon2FA();
        using var sin2fa = api.CrearClienteDireccionSin2FA();
        using var sinPermiso = api.CrearClienteSinPermisoCon2FA();
        using var anonimo = api.CrearClienteAnonimo();

        // Act
        var respOk = await autorizado.PostAsync(new Uri(IndicadoresDireccionTestApi.RutaNegotiate, UriKind.Relative), null);
        var cuerpoOk = await respOk.Content.ReadAsStringAsync();
        var respSin2fa = await sin2fa.PostAsync(new Uri(IndicadoresDireccionTestApi.RutaNegotiate, UriKind.Relative), null);
        var cuerpoSin2fa = await respSin2fa.Content.ReadAsStringAsync();
        var respSinPermiso = await sinPermiso.PostAsync(new Uri(IndicadoresDireccionTestApi.RutaNegotiate, UriKind.Relative), null);
        var respAnonimo = await anonimo.PostAsync(new Uri(IndicadoresDireccionTestApi.RutaNegotiate, UriKind.Relative), null);

        // Assert
        respOk.StatusCode.Should().Be(HttpStatusCode.OK);
        cuerpoOk.Should().Contain("connectionId");
        cuerpoOk.Should().Contain("availableTransports");
        respSin2fa.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        cuerpoSin2fa.Should().Contain(Requiere2FARequirement.CodigoError);
        respSinPermiso.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        respAnonimo.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // HU 40.1 (RF-40): La política CORS "Frontend" autoriza el origen configurado con credenciales y rechaza orígenes externos.
    [Fact]
    public async Task PoliticaCorsFrontend_ConOrigenPermitidoYNoPermitido_EmiteCabecerasExactas()
    {
        // Arrange
        using var api = new IndicadoresDireccionTestApi(_fixture.CadenaConexion);
        using var cliente = api.CrearClienteDireccionCon2FA();

        using var peticionPermitida = new HttpRequestMessage(HttpMethod.Options, IndicadoresDireccionTestApi.RutaNegotiate);
        peticionPermitida.Headers.Add("Origin", IndicadoresDireccionTestApi.OrigenPermitido);
        peticionPermitida.Headers.Add("Access-Control-Request-Method", "POST");

        using var peticionRechazada = new HttpRequestMessage(HttpMethod.Options, IndicadoresDireccionTestApi.RutaNegotiate);
        peticionRechazada.Headers.Add("Origin", "https://externo-no-autorizado.example");
        peticionRechazada.Headers.Add("Access-Control-Request-Method", "POST");

        // Act
        var respPermitida = await cliente.SendAsync(peticionPermitida);
        var respRechazada = await cliente.SendAsync(peticionRechazada);

        // Assert
        respPermitida.Headers.GetValues("Access-Control-Allow-Origin").Should().ContainSingle(IndicadoresDireccionTestApi.OrigenPermitido);
        respPermitida.Headers.GetValues("Access-Control-Allow-Credentials").Should().ContainSingle("true");
        respRechazada.Headers.Contains("Access-Control-Allow-Origin").Should().BeFalse();
    }

    // HU 40.1 (RF-40): NotificadorIndicadoresDireccionSignalR difunde el evento ligero IndicadoresDireccionActualizados.
    [Fact]
    public async Task NotificadorSignalR_ConEventoValido_DifundeIndicadoresDireccionActualizados()
    {
        // Arrange
        var hubContext = Substitute.For<IHubContext<IndicadoresDireccionHub>>();
        var clients = Substitute.For<IHubClients>();
        var proxy = Substitute.For<IClientProxy>();
        clients.All.Returns(proxy);
        hubContext.Clients.Returns(clients);
        var logger = Substitute.For<ILogger<NotificadorIndicadoresDireccionSignalR>>();
        var sut = new NotificadorIndicadoresDireccionSignalR(hubContext, logger);
        var notificacion = new IndicadorDireccionActualizadoNotificacion(
            Guid.NewGuid(),
            Guid.NewGuid(),
            _fechaBase,
            "DESEMBOLSO_CONFIRMADO");

        // Act
        await sut.NotificarActualizacionAsync(notificacion, CancellationToken.None);

        // Assert
        await proxy.Received(1).SendCoreAsync(
            IndicadoresDireccionHub.EventoIndicadoresActualizados,
            Arg.Is<object?[]>(args => args.Length == 1 && Equals(args[0], notificacion)),
            Arg.Any<CancellationToken>());
    }

    // HU 40.1 (RF-40): NotificadorIndicadoresDireccionSignalR tolera fallos del hub en modo best-effort sin relanzar.
    [Fact]
    public async Task NotificadorSignalR_CuandoHubLanzaExcepcion_CompletaSinRelanzar()
    {
        // Arrange
        var hubContext = Substitute.For<IHubContext<IndicadoresDireccionHub>>();
        var clients = Substitute.For<IHubClients>();
        var proxy = Substitute.For<IClientProxy>();
        proxy.SendCoreAsync(Arg.Any<string>(), Arg.Any<object?[]>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("Error de transporte."));
        clients.All.Returns(proxy);
        hubContext.Clients.Returns(clients);
        var logger = Substitute.For<ILogger<NotificadorIndicadoresDireccionSignalR>>();
        var sut = new NotificadorIndicadoresDireccionSignalR(hubContext, logger);
        var notificacion = new IndicadorDireccionActualizadoNotificacion(
            Guid.NewGuid(),
            Guid.NewGuid(),
            _fechaBase,
            "DESEMBOLSO_CONFIRMADO");

        // Act
        var accion = () => sut.NotificarActualizacionAsync(notificacion, CancellationToken.None);

        // Assert
        await accion.Should().NotThrowAsync();
    }
}
