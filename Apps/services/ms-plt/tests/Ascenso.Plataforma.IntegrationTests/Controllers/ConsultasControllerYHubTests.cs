using System.Net;
using System.Net.Http.Json;
using Ascenso.Plataforma.Api.Controllers.v1;
using Ascenso.Plataforma.Api.Hubs;
using Ascenso.Plataforma.Application.Identidad.DTOs;
using Ascenso.Plataforma.Application.Mensajeria.DTOs;
using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Domain.Mensajeria.Enums;
using Ascenso.Plataforma.Infrastructure.Persistence.Repositorios;
using Ascenso.Plataforma.IntegrationTests.Compartido;
using Ascenso.Plataforma.IntegrationTests.Persistencia;
using FluentAssertions;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using NSubstitute;

namespace Ascenso.Plataforma.IntegrationTests.Controllers;

[Collection(ColeccionPostgreSql.Nombre)]
public sealed class ConsultasControllerYHubTests
{
    private static readonly DateTimeOffset _instanteBaseUtc = new(2026, 12, 18, 18, 0, 0, TimeSpan.Zero);
    private static readonly Guid _programaId = Guid.Parse("77777777-1111-7000-8000-000000000001");
    private static readonly Guid _equipoId = Guid.Parse("77777777-2222-7000-8000-000000000001");

    private readonly PostgreSqlFixture _fixture;

    public ConsultasControllerYHubTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task PostConsultas_SinToken_Retorna401Unauthorized()
    {
        // Arrange
        using var fabrica = CrearFabricaConPostgres();
        using var cliente = fabrica.CreateClient();

        // Act
        var respuesta = await cliente.PostAsJsonAsync(
            "/api/v1/consultas",
            new CrearConsultaSolicitud("POSTULACION", Guid.CreateVersion7(), _programaId, "Asunto", "Mensaje"));

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task PostConsultas_CuandoVerificadorNiegaTitularidad_Retorna403Forbidden()
    {
        // Arrange
        var titularId = Guid.CreateVersion7();
        var verificador = Substitute.For<IVerificadorTitularidadReferenciaClient>();
        verificador
            .VerificarTitularidadAsync(
                Arg.Any<TipoReferenciaConsulta>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>())
            .Returns(new ResultadoVerificacionTitularidad(Existe: true, EsTitular: false, ProgramaId: _programaId));

        using var fabrica = CrearFabricaConPostgres(verificador: verificador);
        using var cliente = CrearClienteSolicitante(fabrica, titularId, "POSTULANTE");

        // Act
        var respuesta = await cliente.PostAsJsonAsync(
            "/api/v1/consultas",
            new CrearConsultaSolicitud("POSTULACION", Guid.CreateVersion7(), _programaId, "Asunto", "Mensaje válido"));

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var cuerpo = await respuesta.Content.ReadAsStringAsync();
        cuerpo.Should().Contain("ACCESO_CONSULTA_DENEGADO");
    }

    [Fact]
    public async Task PostConsultasYMensajes_ValidaContenidoAislamientoYCerrada()
    {
        // Arrange
        var titularId = Guid.CreateVersion7();
        var terceroId = Guid.CreateVersion7();
        var reloj = new FakeTimeProvider(_instanteBaseUtc);
        var publicador = Substitute.For<IPublicadorEventosPlataforma>();

        using var fabrica = CrearFabricaConPostgres(reloj: reloj, publicador: publicador);
        using var clienteTitular = CrearClienteSolicitante(fabrica, titularId, "POSTULANTE");
        using var clienteTercero = CrearClienteSolicitante(fabrica, terceroId, "POSTULANTE");

        // Validación 400 (mensaje vacío y excedido)
        var respVacio = await clienteTitular.PostAsJsonAsync(
            "/api/v1/consultas",
            new CrearConsultaSolicitud("POSTULACION", Guid.CreateVersion7(), _programaId, "Asunto", "   "));
        respVacio.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var respLargo = await clienteTitular.PostAsJsonAsync(
            "/api/v1/consultas",
            new CrearConsultaSolicitud("POSTULACION", Guid.CreateVersion7(), _programaId, "Asunto", new string('a', 2001)));
        respLargo.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // Creación válida (201)
        var respCrear = await clienteTitular.PostAsJsonAsync(
            "/api/v1/consultas",
            new CrearConsultaSolicitud("BECA", Guid.CreateVersion7(), _programaId, "Pago enero", "¿Fecha estimada?"));
        respCrear.StatusCode.Should().Be(HttpStatusCode.Created);
        var consulta = (await respCrear.Content.ReadFromJsonAsync<ConsultaDetalleDto>())!;
        consulta.Estado.Should().Be("ABIERTA");
        consulta.BecaId.Should().Be(consulta.ReferenciaId);
        consulta.PostulacionId.Should().BeNull();
        consulta.Mensajes.Should().ContainSingle();

        // Listado propio
        var respMias = await clienteTitular.GetAsync("/api/v1/consultas/mias?pagina=1&tamanoPagina=10&tipoReferencia=BECA");
        respMias.StatusCode.Should().Be(HttpStatusCode.OK);
        var listado = (await respMias.Content.ReadFromJsonAsync<ListaPaginadaDto<ConsultaResumenDto>>())!;
        listado.Elementos.Should().Contain(c => c.Id == consulta.Id);

        // Tercero recibe 403 en GET detalle, GET mensajes y POST mensajes
        (await clienteTercero.GetAsync($"/api/v1/consultas/{consulta.Id}")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await clienteTercero.GetAsync($"/api/v1/consultas/{consulta.Id}/mensajes")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await clienteTercero.PostAsJsonAsync(
            $"/api/v1/consultas/{consulta.Id}/mensajes",
            new EnviarMensajeSolicitud("Intento tercero"))).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Cerrar consulta en BD y confirmar 409 CONSULTA_CERRADA
        await using (var ctx = _fixture.CrearContexto())
        {
            var repo = new ConsultaRepository(ctx);
            var entidad = (await repo.ObtenerPorIdAsync(consulta.Id))!;
            entidad.Cerrar(_equipoId, _instanteBaseUtc.AddMinutes(5));
            await ctx.GuardarCambiosAsync();
        }

        var respCerrada = await clienteTitular.PostAsJsonAsync(
            $"/api/v1/consultas/{consulta.Id}/mensajes",
            new EnviarMensajeSolicitud("Intento en cerrada"));
        respCerrada.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await respCerrada.Content.ReadAsStringAsync()).Should().Contain("CONSULTA_CERRADA");
    }

    [Fact]
    public async Task ConsultasHub_EmiteEnTiempoRealBloqueaTercerosYSincronizaTrasReconexion()
    {
        // Arrange
        var titularId = Guid.CreateVersion7();
        var terceroId = Guid.CreateVersion7();
        var reloj = new FakeTimeProvider(_instanteBaseUtc);
        var publicador = Substitute.For<IPublicadorEventosPlataforma>();

        using var fabrica = CrearFabricaConPostgres(reloj: reloj, publicador: publicador);
        using var clienteTitular = CrearClienteSolicitante(fabrica, titularId, "POSTULANTE");

        var respCrear = await clienteTitular.PostAsJsonAsync(
            "/api/v1/consultas",
            new CrearConsultaSolicitud("POSTULACION", Guid.CreateVersion7(), _programaId, "Duda general", "Mensaje 1"));
        respCrear.StatusCode.Should().Be(HttpStatusCode.Created);
        var consulta = (await respCrear.Content.ReadFromJsonAsync<ConsultaDetalleDto>())!;
        var primerMensajeId = consulta.Mensajes.Single().Id;

        // Simular respuesta del equipo (ABIERTA -> RESPONDIDA)
        Guid mensajeEquipoId;
        await using (var ctx = _fixture.CrearContexto())
        {
            var repo = new ConsultaRepository(ctx);
            var entidad = (await repo.ObtenerPorIdAsync(consulta.Id))!;
            var msgEquipo = entidad.RegistrarRespuestaEquipo(
                _equipoId,
                "COORDINADOR_PROGRAMA",
                "Respuesta del equipo",
                2000,
                _instanteBaseUtc.AddMinutes(1));
            await repo.AgregarMensajeAsync(msgEquipo);
            await ctx.GuardarCambiosAsync();
            mensajeEquipoId = msgEquipo.Id;
        }

        await using var conexionTitular = CrearConexionHub(fabrica, titularId, "POSTULANTE");
        await using var conexionTercero = CrearConexionHub(fabrica, terceroId, "POSTULANTE");

        var mensajeRecibidoTcs = new TaskCompletionSource<MensajeConsultaDto>(TaskCreationOptions.RunContinuationsAsynchronously);
        var estadoActualizadoTcs = new TaskCompletionSource<EstadoConsultaActualizadoDto>(TaskCreationOptions.RunContinuationsAsynchronously);

        conexionTitular.On<MensajeConsultaDto>(ConsultasHub.EventoMensajeRecibido, dto => mensajeRecibidoTcs.TrySetResult(dto));
        conexionTitular.On<EstadoConsultaActualizadoDto>(
            ConsultasHub.EventoEstadoConsultaActualizado,
            dto => estadoActualizadoTcs.TrySetResult(dto));

        await conexionTitular.StartAsync();
        await conexionTercero.StartAsync();

        // Tercero bloqueado al intentar unirse y enviar por Hub
        var exUnirseTercero = await Assert.ThrowsAsync<HubException>(
            () => conexionTercero.InvokeAsync("UnirseAConsulta", consulta.Id));
        exUnirseTercero.Message.Should().Contain("ACCESO_CONSULTA_DENEGADO");

        var exEnviarTercero = await Assert.ThrowsAsync<HubException>(
            () => conexionTercero.InvokeAsync<MensajeConsultaDto>("EnviarMensaje", consulta.Id, "Intento ajeno"));
        exEnviarTercero.Message.Should().Contain("ACCESO_CONSULTA_DENEGADO");

        // Titular se une y envía mensaje vía REST -> recibe evento en tiempo real + transición RESPONDIDA -> ABIERTA
        await conexionTitular.InvokeAsync("UnirseAConsulta", consulta.Id);
        reloj.FijarUtcNow(_instanteBaseUtc.AddMinutes(2));

        var respMensajeRest = await clienteTitular.PostAsJsonAsync(
            $"/api/v1/consultas/{consulta.Id}/mensajes",
            new EnviarMensajeSolicitud("Mensaje por REST que reabre"));
        respMensajeRest.StatusCode.Should().Be(HttpStatusCode.Created);
        var msgRest = (await respMensajeRest.Content.ReadFromJsonAsync<MensajeConsultaDto>())!;

        var recibido = await mensajeRecibidoTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var estado = await estadoActualizadoTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));
        recibido.Id.Should().Be(msgRest.Id);
        estado.EstadoAnterior.Should().Be("RESPONDIDA");
        estado.EstadoActual.Should().Be("ABIERTA");

        // Desconexión temporal: se envían 2 mensajes adicionales mientras está desconectado
        await conexionTitular.StopAsync();

        reloj.FijarUtcNow(_instanteBaseUtc.AddMinutes(3));
        var msgPerdido1 = (await (await clienteTitular.PostAsJsonAsync(
            $"/api/v1/consultas/{consulta.Id}/mensajes",
            new EnviarMensajeSolicitud("Mensaje perdido 1"))).Content.ReadFromJsonAsync<MensajeConsultaDto>())!;

        reloj.FijarUtcNow(_instanteBaseUtc.AddMinutes(4));
        var msgPerdido2 = (await (await clienteTitular.PostAsJsonAsync(
            $"/api/v1/consultas/{consulta.Id}/mensajes",
            new EnviarMensajeSolicitud("Mensaje perdido 2"))).Content.ReadFromJsonAsync<MensajeConsultaDto>())!;

        // Reconexión: sincroniza exactamente los mensajes faltantes posteriores al último conocido
        var respSync = await clienteTitular.GetAsync(
            $"/api/v1/consultas/{consulta.Id}/mensajes?despuesDeMensajeId={msgRest.Id}");
        respSync.StatusCode.Should().Be(HttpStatusCode.OK);
        var sinc = (await respSync.Content.ReadFromJsonAsync<ResultadoSincronizacionMensajesDto>())!;

        sinc.ConsultaId.Should().Be(consulta.Id);
        sinc.EstadoActual.Should().Be("ABIERTA");
        sinc.Mensajes.Select(m => m.Id).Should().Equal(msgPerdido1.Id, msgPerdido2.Id);

        // Verificar que la historia completa desde el primer mensaje conserva el orden cronológico
        var respCompleto = await clienteTitular.GetAsync(
            $"/api/v1/consultas/{consulta.Id}/mensajes?despuesDeMensajeId={primerMensajeId}");
        var completo = (await respCompleto.Content.ReadFromJsonAsync<ResultadoSincronizacionMensajesDto>())!;
        completo.Mensajes.Select(m => m.Id).Should().Equal(mensajeEquipoId, msgRest.Id, msgPerdido1.Id, msgPerdido2.Id);
    }

    [Fact]
    public async Task ConsultasHub_EnviarMensajeDirectoPorHub_PersisteDifundeYRechazaVacioOCerradaYAnonimo()
    {
        // Arrange
        var titularId = Guid.CreateVersion7();
        var reloj = new FakeTimeProvider(_instanteBaseUtc);
        var publicador = Substitute.For<IPublicadorEventosPlataforma>();

        using var fabrica = CrearFabricaConPostgres(reloj: reloj, publicador: publicador);
        using var clienteTitular = CrearClienteSolicitante(fabrica, titularId, "POSTULANTE");

        // Conexión anónima al Hub rechazada con 401
        var hubUrl = new Uri(fabrica.Server.BaseAddress, ConsultasHub.Ruta);
        await using var conexionAnonima = new HubConnectionBuilder()
            .WithUrl(hubUrl, opciones =>
            {
                opciones.Transports = HttpTransportType.LongPolling;
                opciones.HttpMessageHandlerFactory = _ => fabrica.Server.CreateHandler();
            })
            .Build();

        var exAnonima = await Assert.ThrowsAsync<HttpRequestException>(() => conexionAnonima.StartAsync());
        exAnonima.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // Crear consulta válida
        var respCrear = await clienteTitular.PostAsJsonAsync(
            "/api/v1/consultas",
            new CrearConsultaSolicitud("POSTULACION", Guid.CreateVersion7(), _programaId, "Duda Hub", "Mensaje inicial"));
        respCrear.StatusCode.Should().Be(HttpStatusCode.Created);
        var consulta = (await respCrear.Content.ReadFromJsonAsync<ConsultaDetalleDto>())!;

        await using var conexionTitular = CrearConexionHub(fabrica, titularId, "POSTULANTE");
        var recibidoTcs = new TaskCompletionSource<MensajeConsultaDto>(TaskCreationOptions.RunContinuationsAsynchronously);
        conexionTitular.On<MensajeConsultaDto>(ConsultasHub.EventoMensajeRecibido, dto => recibidoTcs.TrySetResult(dto));

        await conexionTitular.StartAsync();
        await conexionTitular.InvokeAsync("UnirseAConsulta", consulta.Id);

        // Rechazo de mensaje vacío por Hub
        var exVacio = await Assert.ThrowsAsync<HubException>(
            () => conexionTitular.InvokeAsync<MensajeConsultaDto>("EnviarMensaje", consulta.Id, "   "));
        exVacio.Message.Should().Contain("MENSAJE_CONSULTA_INVALIDO");

        // Envío válido por Hub -> persiste en BD y difunde MensajeRecibido
        reloj.FijarUtcNow(new DateTimeOffset(2026, 12, 18, 18, 3, 0, TimeSpan.Zero));
        var msgHub = await conexionTitular.InvokeAsync<MensajeConsultaDto>(
            "EnviarMensaje",
            consulta.Id,
            "Mensaje directo por SignalR");
        msgHub.Contenido.Should().Be("Mensaje directo por SignalR");
        msgHub.FechaEnvioUtc.Should().Be(new DateTimeOffset(2026, 12, 18, 18, 3, 0, TimeSpan.Zero));

        var recibido = await recibidoTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));
        recibido.Id.Should().Be(msgHub.Id);

        // Cerrar consulta y verificar bloqueo CONSULTA_CERRADA por Hub
        await using (var ctx = _fixture.CrearContexto())
        {
            var repo = new ConsultaRepository(ctx);
            var entidad = (await repo.ObtenerPorIdAsync(consulta.Id))!;
            entidad.Cerrar(_equipoId, _instanteBaseUtc.AddMinutes(5));
            await ctx.GuardarCambiosAsync();
        }

        var exCerrada = await Assert.ThrowsAsync<HubException>(
            () => conexionTitular.InvokeAsync<MensajeConsultaDto>("EnviarMensaje", consulta.Id, "Tras cierre"));
        exCerrada.Message.Should().Contain("CONSULTA_CERRADA");
    }

    private PlataformaWebApplicationFactory CrearFabricaConPostgres(
        FakeTimeProvider? reloj = null,
        IVerificadorTitularidadReferenciaClient? verificador = null,
        IPublicadorEventosPlataforma? publicador = null)
        => PlataformaWebApplicationFactory.Crear(
            _fixture.CadenaConexion,
            reloj,
            servicios =>
            {
                if (verificador is not null)
                {
                    PlataformaWebApplicationFactory.ReemplazarServicio(servicios, verificador);
                }

                if (publicador is not null)
                {
                    PlataformaWebApplicationFactory.ReemplazarServicio(servicios, publicador);
                }
            });

    private static HttpClient CrearClienteSolicitante(
        PlataformaWebApplicationFactory fabrica,
        Guid usuarioId,
        string rol)
        => PlataformaWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            usuarioId,
            roles: [rol]);

    private static HubConnection CrearConexionHub(
        PlataformaWebApplicationFactory fabrica,
        Guid usuarioId,
        string rol)
    {
        var hubUrl = new Uri(fabrica.Server.BaseAddress, ConsultasHub.Ruta);
        return new HubConnectionBuilder()
            .WithUrl(hubUrl, opciones =>
            {
                opciones.Transports = HttpTransportType.LongPolling;
                opciones.HttpMessageHandlerFactory = _ => fabrica.Server.CreateHandler();
                opciones.Headers.Add(PlataformaWebApplicationFactory.HeaderSub, usuarioId.ToString("D"));
                opciones.Headers.Add(PlataformaWebApplicationFactory.HeaderRol, rol);
            })
            .Build();
    }
}
