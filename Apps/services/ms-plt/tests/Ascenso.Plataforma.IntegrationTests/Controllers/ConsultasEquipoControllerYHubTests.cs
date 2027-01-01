using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Ascenso.Plataforma.Api.Controllers.v1;
using Ascenso.Plataforma.Api.Hubs;
using Ascenso.Plataforma.Api.Seguridad;
using Ascenso.Plataforma.Application.Comunicaciones.Interfaces;
using Ascenso.Plataforma.Application.Comunicaciones.Servicios;
using Ascenso.Plataforma.Application.Identidad.DTOs;
using Ascenso.Plataforma.Application.Mensajeria.DTOs;
using Ascenso.Plataforma.Domain.Identidad.Agregados;
using Ascenso.Plataforma.Domain.Identidad.Entidades;
using Ascenso.Plataforma.Domain.Identidad.Enums;
using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Domain.Mensajeria.Agregados;
using Ascenso.Plataforma.Domain.Mensajeria.Enums;
using Ascenso.Plataforma.Domain.Rbac.Servicios;
using Ascenso.Plataforma.Infrastructure.Adapters.Correo;
using Ascenso.Plataforma.Infrastructure.Persistence.Repositorios;
using Ascenso.Plataforma.Infrastructure.Persistence.Semilla;
using Ascenso.Plataforma.IntegrationTests.Compartido;
using Ascenso.Plataforma.IntegrationTests.Persistencia;
using FluentAssertions;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace Ascenso.Plataforma.IntegrationTests.Controllers;

[Collection(ColeccionPostgreSql.Nombre)]
public sealed class ConsultasEquipoControllerYHubTests
{
    private static readonly DateTimeOffset _instanteBaseUtc = new(2026, 12, 18, 19, 0, 0, TimeSpan.Zero);
    private static readonly string[] _permisosAmbos =
    [
        CatalogoRbacSistema.PermisoMensajeriaAtenderPostulaciones,
        CatalogoRbacSistema.PermisoMensajeriaAtenderBecas
    ];

    private static readonly string[] _permisoSoloBecas =
    [
        CatalogoRbacSistema.PermisoMensajeriaAtenderBecas
    ];

    private static readonly KeyValuePair<string, string>[] _claim2Fa =
    [
        new("amr", "otp")
    ];

    private readonly PostgreSqlFixture _fixture;

    public ConsultasEquipoControllerYHubTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task ListarBandejaEquipo_RespetaAlcanceCoordinadorPermisoFinanzasEvaluador403YSin2Fa401()
    {
        // Arrange
        var programaP1 = Guid.CreateVersion7();
        var programaP2 = Guid.CreateVersion7();
        var solicitanteId = Guid.CreateVersion7();

        var consultaPostP1 = Consulta.Crear(
            solicitanteId,
            "POSTULANTE",
            TipoReferenciaConsulta.Postulacion,
            Guid.CreateVersion7(),
            programaP1,
            "Duda postulación P1",
            "Mensaje P1",
            2000,
            new DateTimeOffset(2026, 12, 18, 19, 0, 0, TimeSpan.Zero));
        var consultaCerradaP1 = Consulta.Crear(
            solicitanteId,
            "POSTULANTE",
            TipoReferenciaConsulta.Postulacion,
            Guid.CreateVersion7(),
            programaP1,
            "Duda cerrada P1",
            "Mensaje cerrado P1",
            2000,
            new DateTimeOffset(2026, 12, 18, 19, 2, 0, TimeSpan.Zero));
        consultaCerradaP1.Cerrar(Guid.CreateVersion7(), new DateTimeOffset(2026, 12, 18, 19, 3, 0, TimeSpan.Zero));
        var consultaBecaP2 = Consulta.Crear(
            solicitanteId,
            "BECARIO",
            TipoReferenciaConsulta.Beca,
            Guid.CreateVersion7(),
            programaP2,
            "Duda beca P2",
            "Mensaje P2",
            2000,
            new DateTimeOffset(2026, 12, 18, 19, 5, 0, TimeSpan.Zero));

        await using (var ctx = _fixture.CrearContexto())
        {
            var repo = new ConsultaRepository(ctx);
            await repo.AgregarAsync(consultaPostP1);
            await repo.AgregarAsync(consultaCerradaP1);
            await repo.AgregarAsync(consultaBecaP2);
            await ctx.GuardarCambiosAsync();
        }

        using var fabrica = CrearFabricaConPostgres();
        using var clienteCoordinador = CrearClienteEquipo(
            fabrica,
            Guid.CreateVersion7(),
            [CatalogoRbacSistema.RolCoordinadorPrograma],
            _permisosAmbos,
            [programaP1],
            con2Fa: true);
        using var clienteFinanzas = CrearClienteEquipo(
            fabrica,
            Guid.CreateVersion7(),
            [CatalogoRbacSistema.RolAdminFinanciero],
            _permisoSoloBecas,
            [programaP2],
            con2Fa: true);
        using var clienteEvaluador = CrearClienteEquipo(
            fabrica,
            Guid.CreateVersion7(),
            [CatalogoRbacSistema.RolMiembroComite],
            [],
            [programaP1],
            con2Fa: true);
        using var clienteSin2Fa = CrearClienteEquipo(
            fabrica,
            Guid.CreateVersion7(),
            [CatalogoRbacSistema.RolDireccion],
            _permisosAmbos,
            [],
            con2Fa: false);

        // Act & Assert: Coordinador filtra por estado=ABIERTA y programaId=P1 (excluye cerrada de P1 y consulta de P2)
        var respCoord = await clienteCoordinador.GetAsync($"/api/v1/equipo/consultas?estado=ABIERTA&programaId={programaP1}");
        respCoord.StatusCode.Should().Be(HttpStatusCode.OK);
        var bandejaCoord = (await respCoord.Content.ReadFromJsonAsync<ListaPaginadaDto<ConsultaBandejaEquipoDto>>())!;
        bandejaCoord.Elementos.Should().ContainSingle(c => c.Id == consultaPostP1.Id);
        bandejaCoord.Elementos[0].UrlEntidadAsociada.Should().Contain($"/postulaciones/{consultaPostP1.ReferenciaId:D}");

        // Finanzas solo ve BECA y recibe 403 al abrir POSTULACION
        var respFin = await clienteFinanzas.GetAsync($"/api/v1/equipo/consultas?programaId={programaP2}");
        respFin.StatusCode.Should().Be(HttpStatusCode.OK);
        var bandejaFin = (await respFin.Content.ReadFromJsonAsync<ListaPaginadaDto<ConsultaBandejaEquipoDto>>())!;
        bandejaFin.Elementos.Should().ContainSingle(c => c.Id == consultaBecaP2.Id);

        var respFinPostulacion = await clienteFinanzas.GetAsync($"/api/v1/equipo/consultas/{consultaPostP1.Id}");
        respFinPostulacion.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Evaluador sin permisos recibe 403
        var respEvaluador = await clienteEvaluador.GetAsync("/api/v1/equipo/consultas");
        respEvaluador.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Operador autorizado sin 2FA recibe 401 SEGUNDO_FACTOR_REQUERIDO
        var respSin2Fa = await clienteSin2Fa.GetAsync("/api/v1/equipo/consultas");
        respSin2Fa.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await respSin2Fa.Content.ReadAsStringAsync()).Should().Contain("SEGUNDO_FACTOR_REQUERIDO");
    }

    [Fact]
    public async Task ResponderEnTiempoReal_SolicitanteConectado_DifundeASolicitanteYSegundoOperadorSinCorreoOffline()
    {
        // Arrange
        var programaId = Guid.CreateVersion7();
        var solicitanteId = Guid.CreateVersion7();
        var operadorAId = Guid.CreateVersion7();
        var operadorBId = Guid.CreateVersion7();
        var correo = Substitute.For<IServicioCorreoElectronico>();
        var reloj = new FakeTimeProvider(_instanteBaseUtc);

        var consulta = Consulta.Crear(
            solicitanteId,
            "POSTULANTE",
            TipoReferenciaConsulta.Postulacion,
            Guid.CreateVersion7(),
            programaId,
            "Consulta en tiempo real",
            "Pregunta inicial",
            2000,
            _instanteBaseUtc);

        await using (var ctx = _fixture.CrearContexto())
        {
            var repo = new ConsultaRepository(ctx);
            await repo.AgregarAsync(consulta);
            await ctx.GuardarCambiosAsync();
        }

        using var fabrica = CrearFabricaConPostgres(reloj: reloj, servicioCorreo: correo);

        await using var hubSolicitante = CrearConexionHub(fabrica, solicitanteId, [CatalogoRbacSistema.RolPostulante], [], [], con2Fa: false);
        await using var hubOperadorA = CrearConexionHub(fabrica, operadorAId, [CatalogoRbacSistema.RolCoordinadorPrograma], _permisosAmbos, [programaId], con2Fa: true);
        await using var hubOperadorB = CrearConexionHub(fabrica, operadorBId, [CatalogoRbacSistema.RolDireccion], _permisosAmbos, [], con2Fa: true);

        var msgSolicitante = new TaskCompletionSource<MensajeConsultaDto>(TaskCreationOptions.RunContinuationsAsynchronously);
        var estadoSolicitante = new TaskCompletionSource<EstadoConsultaActualizadoDto>(TaskCreationOptions.RunContinuationsAsynchronously);
        var msgOperadorB = new TaskCompletionSource<MensajeConsultaDto>(TaskCreationOptions.RunContinuationsAsynchronously);

        hubSolicitante.On<MensajeConsultaDto>(ConsultasHub.EventoMensajeRecibido, dto => msgSolicitante.TrySetResult(dto));
        hubSolicitante.On<EstadoConsultaActualizadoDto>(ConsultasHub.EventoEstadoConsultaActualizado, dto => estadoSolicitante.TrySetResult(dto));
        hubOperadorB.On<MensajeConsultaDto>(ConsultasHub.EventoMensajeRecibido, dto => msgOperadorB.TrySetResult(dto));

        await hubSolicitante.StartAsync();
        await hubOperadorA.StartAsync();
        await hubOperadorB.StartAsync();

        await hubSolicitante.InvokeAsync("UnirseAConsulta", consulta.Id);
        await hubOperadorA.InvokeAsync("UnirseAConsulta", consulta.Id);
        await hubOperadorB.InvokeAsync("UnirseAConsulta", consulta.Id);

        reloj.FijarUtcNow(new DateTimeOffset(2026, 12, 18, 19, 10, 0, TimeSpan.Zero));

        // Act: Operador A responde directamente vía SignalR
        var respuestaDto = await hubOperadorA.InvokeAsync<MensajeConsultaDto>(
            "ResponderComoEquipo",
            consulta.Id,
            "Tu expediente está completo.",
            1);

        // Assert
        var recibidoSolicitante = await msgSolicitante.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var estadoRecibido = await estadoSolicitante.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var recibidoOperadorB = await msgOperadorB.Task.WaitAsync(TimeSpan.FromSeconds(5));

        recibidoSolicitante.Id.Should().Be(respuestaDto.Id);
        recibidoOperadorB.Id.Should().Be(respuestaDto.Id);
        estadoRecibido.EstadoAnterior.Should().Be("ABIERTA");
        estadoRecibido.EstadoActual.Should().Be("RESPONDIDA");
        estadoRecibido.Version.Should().Be(2);

        await correo.DidNotReceiveWithAnyArgs().EnviarAsync(default!, default!, default!, default);
    }

    [Fact]
    public async Task ResponderConSolicitanteDesconectado_EnviaCorreoGenericoSinPiiNiTextoMensaje()
    {
        // Arrange
        var programaId = Guid.CreateVersion7();
        var solicitanteId = Guid.CreateVersion7();
        var emailSolicitante = $"postulante.{solicitanteId:N}@ascenso.org";
        var correo = Substitute.For<IServicioCorreoElectronico>();
        var reloj = new FakeTimeProvider(_instanteBaseUtc);
        var textoConfidencial = "Ingreso familiar reportado $150 y situación médica confidencial";

        var consulta = Consulta.Crear(
            solicitanteId,
            "POSTULANTE",
            TipoReferenciaConsulta.Postulacion,
            Guid.CreateVersion7(),
            programaId,
            "Consulta offline",
            "Necesito información sobre mi caso",
            2000,
            _instanteBaseUtc);

        await using (var ctx = _fixture.CrearContexto())
        {
            await InicializadorSemillaRbac.SembrarAsync(ctx);
            var rolPostulante = await ctx.Roles.SingleAsync(r => r.Codigo == CatalogoRbacSistema.RolPostulante);
            var persona = Persona.Crear(
                Guid.CreateVersion7(),
                "Ana",
                "Gómez",
                emailSolicitante,
                null,
                null,
                null,
                _instanteBaseUtc,
                Guid.CreateVersion7());
            var usuario = Usuario.RegistrarInterno(
                solicitanteId,
                persona,
                TipoUsuario.Interno,
                solicitar2FA: false,
                [new SolicitudAsignacionRol(rolPostulante)],
                [],
                Guid.CreateVersion7(),
                _instanteBaseUtc);
            usuario.VincularKeycloakSubject(solicitanteId.ToString("D"));
            usuario.Activar(Guid.CreateVersion7(), _instanteBaseUtc);

            await ctx.Usuarios.AddAsync(usuario);
            var repo = new ConsultaRepository(ctx);
            await repo.AgregarAsync(consulta);
            await ctx.GuardarCambiosAsync();
        }

        using var fabrica = CrearFabricaConPostgres(reloj: reloj, servicioCorreo: correo);
        using var clienteEquipo = CrearClienteEquipo(
            fabrica,
            Guid.CreateVersion7(),
            [CatalogoRbacSistema.RolCoordinadorPrograma],
            _permisosAmbos,
            [programaId],
            con2Fa: true);

        // Act
        var respuesta = await clienteEquipo.PostAsJsonAsync(
            $"/api/v1/equipo/consultas/{consulta.Id}/respuestas",
            new ResponderConsultaEquipoSolicitud(textoConfidencial, VersionEsperada: 1));

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.Created);

        var referenciaConsulta = FormateadorReferenciaCorreo.Formatear(
            FormateadorReferenciaCorreo.PrefijoConsulta,
            consulta.Id);

        await correo.Received(1).EnviarAsync(
            emailSolicitante,
            DespachadorAvisoRespuestaOffline.AsuntoAviso,
            Arg.Is<string>(cuerpo =>
                cuerpo.Contains("/consultas", StringComparison.Ordinal)
                && cuerpo.Contains(referenciaConsulta, StringComparison.Ordinal)
                && !cuerpo.Contains($"/consultas/{consulta.Id:D}", StringComparison.Ordinal)
                && !Regex.IsMatch(cuerpo, @"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}")
                && !Regex.IsMatch(cuerpo, @"(?<![0-9a-fA-F])[0-9a-fA-F]{32}(?![0-9a-fA-F])")
                && !cuerpo.Contains(textoConfidencial, StringComparison.Ordinal)
                && !cuerpo.Contains("$150", StringComparison.Ordinal)
                && !cuerpo.Contains("Ana Gómez", StringComparison.Ordinal)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CerrarConsultaYConcurrencia_RechazaOperadorBCon409YOcultaNotaInternaAlSolicitante()
    {
        // Arrange
        var programaId = Guid.CreateVersion7();
        var solicitanteId = Guid.CreateVersion7();
        var reloj = new FakeTimeProvider(_instanteBaseUtc);

        var consulta = Consulta.Crear(
            solicitanteId,
            "POSTULANTE",
            TipoReferenciaConsulta.Postulacion,
            Guid.CreateVersion7(),
            programaId,
            "Consulta para cierre",
            "Mensaje inicial",
            2000,
            _instanteBaseUtc);

        await using (var ctx = _fixture.CrearContexto())
        {
            var repo = new ConsultaRepository(ctx);
            await repo.AgregarAsync(consulta);
            await ctx.GuardarCambiosAsync();
        }

        using var fabrica = CrearFabricaConPostgres(reloj: reloj);
        using var clienteOperadorA = CrearClienteEquipo(
            fabrica,
            Guid.CreateVersion7(),
            [CatalogoRbacSistema.RolDireccion],
            _permisosAmbos,
            [],
            con2Fa: true);
        using var clienteOperadorB = CrearClienteEquipo(
            fabrica,
            Guid.CreateVersion7(),
            [CatalogoRbacSistema.RolCoordinadorPrograma],
            _permisosAmbos,
            [programaId],
            con2Fa: true);
        using var clienteSolicitante = PlataformaWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            solicitanteId,
            roles: [CatalogoRbacSistema.RolPostulante]);

        await using var hubSolicitante = CrearConexionHub(fabrica, solicitanteId, [CatalogoRbacSistema.RolPostulante], [], [], con2Fa: false);
        var cierreRecibido = new TaskCompletionSource<EstadoConsultaActualizadoDto>(TaskCreationOptions.RunContinuationsAsynchronously);
        hubSolicitante.On<EstadoConsultaActualizadoDto>(ConsultasHub.EventoEstadoConsultaActualizado, dto => cierreRecibido.TrySetResult(dto));
        await hubSolicitante.StartAsync();
        await hubSolicitante.InvokeAsync("UnirseAConsulta", consulta.Id);

        // Act: Operador A cierra con versionEsperada = 1
        var respCierreA = await clienteOperadorA.PostAsJsonAsync(
            $"/api/v1/equipo/consultas/{consulta.Id}/cerrar",
            new CerrarConsultaSolicitud(VersionEsperada: 1, NotaInterna: "Nota privada del comité de soporte."));

        // Operador B intenta cerrar y responder con versionEsperada = 1 desactualizada
        var respCierreB = await clienteOperadorB.PostAsJsonAsync(
            $"/api/v1/equipo/consultas/{consulta.Id}/cerrar",
            new CerrarConsultaSolicitud(VersionEsperada: 1));
        var respRespuestaB = await clienteOperadorB.PostAsJsonAsync(
            $"/api/v1/equipo/consultas/{consulta.Id}/respuestas",
            new ResponderConsultaEquipoSolicitud("Respuesta tardía", VersionEsperada: 1));

        // Assert
        respCierreA.StatusCode.Should().Be(HttpStatusCode.OK);
        var detalleEquipo = (await respCierreA.Content.ReadFromJsonAsync<ConsultaDetalleEquipoDto>())!;
        detalleEquipo.Estado.Should().Be("CERRADA");
        detalleEquipo.Version.Should().Be(2);
        detalleEquipo.NotaInternaCierre.Should().Be("Nota privada del comité de soporte.");

        var eventoCierre = await cierreRecibido.Task.WaitAsync(TimeSpan.FromSeconds(5));
        eventoCierre.EstadoAnterior.Should().Be("ABIERTA");
        eventoCierre.EstadoActual.Should().Be("CERRADA");
        eventoCierre.Version.Should().Be(2);

        respCierreB.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await respCierreB.Content.ReadAsStringAsync()).Should().Contain("CONCURRENCY_CONFLICT");

        respRespuestaB.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await respRespuestaB.Content.ReadAsStringAsync()).Should().Contain("CONCURRENCY_CONFLICT");

        // Vista del postulante no expone notaInternaCierre
        var respSolicitante = await clienteSolicitante.GetAsync($"/api/v1/consultas/{consulta.Id}");
        respSolicitante.StatusCode.Should().Be(HttpStatusCode.OK);
        var cuerpoSolicitante = await respSolicitante.Content.ReadAsStringAsync();
        cuerpoSolicitante.Should().NotContain("notaInternaCierre");
        cuerpoSolicitante.Should().NotContain("Nota privada del comité de soporte.");
    }

    [Fact]
    public async Task ConsultasHub_EvaluadorSinPermisoYOperadorSin2Fa_SonRechazados()
    {
        // Arrange
        var programaId = Guid.CreateVersion7();
        var consulta = Consulta.Crear(
            Guid.CreateVersion7(),
            "POSTULANTE",
            TipoReferenciaConsulta.Postulacion,
            Guid.CreateVersion7(),
            programaId,
            "Seguridad Hub",
            "Mensaje inicial",
            2000,
            _instanteBaseUtc);

        await using (var ctx = _fixture.CrearContexto())
        {
            var repo = new ConsultaRepository(ctx);
            await repo.AgregarAsync(consulta);
            await ctx.GuardarCambiosAsync();
        }

        using var fabrica = CrearFabricaConPostgres();
        await using var hubEvaluador = CrearConexionHub(
            fabrica,
            Guid.CreateVersion7(),
            [CatalogoRbacSistema.RolMiembroComite],
            [],
            [programaId],
            con2Fa: true);
        await using var hubSin2Fa = CrearConexionHub(
            fabrica,
            Guid.CreateVersion7(),
            [CatalogoRbacSistema.RolDireccion],
            _permisosAmbos,
            [],
            con2Fa: false);

        await hubEvaluador.StartAsync();
        await hubSin2Fa.StartAsync();

        // Act & Assert
        var exEvalUnirse = await Assert.ThrowsAsync<HubException>(
            () => hubEvaluador.InvokeAsync("UnirseAConsulta", consulta.Id));
        exEvalUnirse.Message.Should().Contain("ACCESO_CONSULTA_DENEGADO");

        var exEvalResponder = await Assert.ThrowsAsync<HubException>(
            () => hubEvaluador.InvokeAsync<MensajeConsultaDto>("ResponderComoEquipo", consulta.Id, "No permitido", 1));
        exEvalResponder.Message.Should().Contain("ACCESO_CONSULTA_DENEGADO");

        var exSin2FaUnirse = await Assert.ThrowsAsync<HubException>(
            () => hubSin2Fa.InvokeAsync("UnirseAConsulta", consulta.Id));
        exSin2FaUnirse.Message.Should().Contain("SEGUNDO_FACTOR_REQUERIDO");

        var exSin2FaCerrar = await Assert.ThrowsAsync<HubException>(
            () => hubSin2Fa.InvokeAsync<ConsultaDetalleEquipoDto>("CerrarConsultaComoEquipo", consulta.Id, 1, null));
        exSin2FaCerrar.Message.Should().Contain("SEGUNDO_FACTOR_REQUERIDO");
    }

    // Seguridad RF-32: BECARIO/ENLACE_UNIVERSIDAD (aun con TOTP o Validar2Fa=false) y COORDINADOR sin programa_ids no ven consultas globales de becas; DIRECCION y COORDINADOR con programa operan normal.
    [Fact]
    public async Task BandejaYHubEquipo_BecarioConTotpOCoordinadorSinProgramas_NoAccedeAConsultasGlobalesDeBecas()
    {
        // Arrange
        var programaId = Guid.CreateVersion7();
        var titularId = Guid.CreateVersion7();
        var consultaBeca = Consulta.Crear(
            titularId,
            CatalogoRbacSistema.RolBecario,
            TipoReferenciaConsulta.Beca,
            Guid.CreateVersion7(),
            programaId,
            "Consulta beca confidencial",
            "Necesito revisión de mi desembolso",
            2000,
            _instanteBaseUtc);

        await using (var ctx = _fixture.CrearContexto())
        {
            var repo = new ConsultaRepository(ctx);
            await repo.AgregarAsync(consultaBeca);
            await ctx.GuardarCambiosAsync();
        }

        using var fabrica = CrearFabricaConPostgres();
        using var fabricaSin2Fa = CrearFabricaConPostgres(validar2Fa: false);

        using var clienteBecarioConTotp = CrearClienteEquipo(
            fabrica,
            Guid.CreateVersion7(),
            [CatalogoRbacSistema.RolBecario],
            _permisoSoloBecas,
            [],
            con2Fa: true);
        using var clienteBecarioValidar2FaFalse = CrearClienteEquipo(
            fabricaSin2Fa,
            Guid.CreateVersion7(),
            [CatalogoRbacSistema.RolBecario],
            _permisoSoloBecas,
            [programaId],
            con2Fa: false);
        using var clienteEnlaceConTotp = CrearClienteEquipo(
            fabrica,
            Guid.CreateVersion7(),
            [CatalogoRbacSistema.RolEnlaceUniversidad],
            _permisoSoloBecas,
            [],
            con2Fa: true);
        using var clienteCoordSinProgramas = CrearClienteEquipo(
            fabrica,
            Guid.CreateVersion7(),
            [CatalogoRbacSistema.RolCoordinadorPrograma],
            _permisosAmbos,
            [],
            con2Fa: true);
        using var clienteCoordConPrograma = CrearClienteEquipo(
            fabrica,
            Guid.CreateVersion7(),
            [CatalogoRbacSistema.RolCoordinadorPrograma],
            _permisosAmbos,
            [programaId],
            con2Fa: true);
        using var clienteDireccion = CrearClienteEquipo(
            fabrica,
            Guid.CreateVersion7(),
            [CatalogoRbacSistema.RolDireccion],
            _permisosAmbos,
            [],
            con2Fa: true);

        await using var hubBecarioConTotp = CrearConexionHub(
            fabrica,
            Guid.CreateVersion7(),
            [CatalogoRbacSistema.RolBecario],
            _permisoSoloBecas,
            [],
            con2Fa: true);
        await hubBecarioConTotp.StartAsync();

        // Act
        var respBecarioLista = await clienteBecarioConTotp.GetAsync("/api/v1/equipo/consultas");
        var respBecarioDetalle = await clienteBecarioConTotp.GetAsync($"/api/v1/equipo/consultas/{consultaBeca.Id}");
        var respBecarioSin2Fa = await clienteBecarioValidar2FaFalse.GetAsync("/api/v1/equipo/consultas");
        var respEnlaceLista = await clienteEnlaceConTotp.GetAsync("/api/v1/equipo/consultas");
        var respCoordSinProgLista = await clienteCoordSinProgramas.GetAsync("/api/v1/equipo/consultas");
        var respCoordSinProgDetalle = await clienteCoordSinProgramas.GetAsync($"/api/v1/equipo/consultas/{consultaBeca.Id}");
        var respCoordConProgLista = await clienteCoordConPrograma.GetAsync($"/api/v1/equipo/consultas?programaId={programaId}");
        var respDireccionLista = await clienteDireccion.GetAsync($"/api/v1/equipo/consultas?programaId={programaId}");

        // Assert
        respBecarioLista.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        respBecarioDetalle.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        respBecarioSin2Fa.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        respEnlaceLista.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var exHubUnirse = await Assert.ThrowsAsync<HubException>(
            () => hubBecarioConTotp.InvokeAsync("UnirseAConsulta", consultaBeca.Id));
        exHubUnirse.Message.Should().Contain("ACCESO_CONSULTA_DENEGADO");
        var exHubResponder = await Assert.ThrowsAsync<HubException>(
            () => hubBecarioConTotp.InvokeAsync<MensajeConsultaDto>("ResponderComoEquipo", consultaBeca.Id, "Intento becario", 1));
        exHubResponder.Message.Should().Contain("ACCESO_CONSULTA_DENEGADO");

        respCoordSinProgLista.StatusCode.Should().Be(HttpStatusCode.OK);
        var bandejaCoordSinProg = (await respCoordSinProgLista.Content.ReadFromJsonAsync<ListaPaginadaDto<ConsultaBandejaEquipoDto>>())!;
        bandejaCoordSinProg.Elementos.Should().BeEmpty();
        respCoordSinProgDetalle.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        respCoordConProgLista.StatusCode.Should().Be(HttpStatusCode.OK);
        var bandejaCoordConProg = (await respCoordConProgLista.Content.ReadFromJsonAsync<ListaPaginadaDto<ConsultaBandejaEquipoDto>>())!;
        bandejaCoordConProg.Elementos.Should().ContainSingle(c => c.Id == consultaBeca.Id);
        bandejaCoordConProg.Elementos[0].UrlEntidadAsociada.Should().EndWith("/becas/otorgadas");

        respDireccionLista.StatusCode.Should().Be(HttpStatusCode.OK);
        var bandejaDireccion = (await respDireccionLista.Content.ReadFromJsonAsync<ListaPaginadaDto<ConsultaBandejaEquipoDto>>())!;
        bandejaDireccion.Elementos.Should().ContainSingle(c => c.Id == consultaBeca.Id);
    }

    private PlataformaWebApplicationFactory CrearFabricaConPostgres(
        FakeTimeProvider? reloj = null,
        IServicioCorreoElectronico? servicioCorreo = null,
        bool validar2Fa = true)
        => PlataformaWebApplicationFactory.Crear(
            _fixture.CadenaConexion,
            reloj,
            servicios =>
            {
                if (servicioCorreo is not null)
                {
                    PlataformaWebApplicationFactory.ReemplazarServicio(servicios, servicioCorreo);
                }

                if (!validar2Fa)
                {
                    PlataformaWebApplicationFactory.ReemplazarServicio(
                        servicios,
                        new OpcionesSeguridadPlataforma
                        {
                            Validar2Fa = false
                        });
                }

                PlataformaWebApplicationFactory.ReemplazarServicio(
                    servicios,
                    Substitute.For<IPublicadorEventosPlataforma>());
            });

    private static HttpClient CrearClienteEquipo(
        PlataformaWebApplicationFactory fabrica,
        Guid usuarioId,
        IEnumerable<string> roles,
        IEnumerable<string> permisos,
        IEnumerable<Guid> programaIds,
        bool con2Fa)
    {
        var claims = new List<KeyValuePair<string, string>>();
        if (con2Fa)
        {
            claims.AddRange(_claim2Fa);
        }

        foreach (var programaId in programaIds)
        {
            claims.Add(new KeyValuePair<string, string>("programa_ids", programaId.ToString("D")));
        }

        return PlataformaWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            usuarioId,
            roles: roles,
            permisos: permisos,
            claimsAdicionales: claims);
    }

    private static HubConnection CrearConexionHub(
        PlataformaWebApplicationFactory fabrica,
        Guid usuarioId,
        IEnumerable<string> roles,
        IEnumerable<string> permisos,
        IEnumerable<Guid> programaIds,
        bool con2Fa)
    {
        var encabezados = new List<(string Nombre, string Valor)>
        {
            (PlataformaWebApplicationFactory.HeaderSub, usuarioId.ToString("D"))
        };

        foreach (var rol in roles)
        {
            encabezados.Add((PlataformaWebApplicationFactory.HeaderRol, rol));
        }

        foreach (var permiso in permisos)
        {
            encabezados.Add((PlataformaWebApplicationFactory.HeaderPermiso, permiso));
        }

        if (con2Fa)
        {
            encabezados.Add((PlataformaWebApplicationFactory.HeaderClaim, "amr=otp"));
        }

        foreach (var programaId in programaIds)
        {
            encabezados.Add((PlataformaWebApplicationFactory.HeaderClaim, $"programa_ids={programaId:D}"));
        }

        var hubUrl = new Uri(fabrica.Server.BaseAddress, ConsultasHub.Ruta);
        return new HubConnectionBuilder()
            .WithUrl(hubUrl, opciones =>
            {
                opciones.Transports = HttpTransportType.LongPolling;
                opciones.HttpMessageHandlerFactory = _ =>
                    new EncabezadosPruebaHandler(fabrica.Server.CreateHandler(), encabezados);
            })
            .Build();
    }

    private sealed class EncabezadosPruebaHandler(
        HttpMessageHandler interno,
        IReadOnlyList<(string Nombre, string Valor)> encabezados) : DelegatingHandler(interno)
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            foreach (var (nombre, valor) in encabezados)
            {
                request.Headers.Add(nombre, valor);
            }

            return base.SendAsync(request, cancellationToken);
        }
    }
}
