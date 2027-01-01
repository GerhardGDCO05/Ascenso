using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Plataforma.Api.Controllers.Internal.v1;
using Ascenso.Plataforma.Api.Controllers.v1;
using Ascenso.Plataforma.Api.Seguridad;
using Ascenso.Plataforma.Application.Comunicaciones.Interfaces;
using Ascenso.Plataforma.Application.SeguridadOtp.DTOs;
using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Identidad.Agregados;
using Ascenso.Plataforma.Domain.Identidad.Entidades;
using Ascenso.Plataforma.Domain.Identidad.Enums;
using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Domain.Rbac.Servicios;
using Ascenso.Plataforma.Domain.SeguridadOtp.Enums;
using Ascenso.Plataforma.Domain.SeguridadOtp.Eventos;
using Ascenso.Plataforma.Infrastructure.Persistence.Repositorios;
using Ascenso.Plataforma.Infrastructure.Persistence.Semilla;
using Ascenso.Plataforma.IntegrationTests.Compartido;
using Ascenso.Plataforma.IntegrationTests.Persistencia;
using Ascenso.Plataforma.IntegrationTests.RF_SeguridadOtp.ObjectMothers;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Ascenso.Plataforma.IntegrationTests.RF_SeguridadOtp;

// RN-PLT-03: Contratos HTTP E2E de emisión pública (/api/v1/otp/solicitar), consumo interno S2S
// (/internal/v1/otp/consumir) y conciliación (/internal/v1/otp/consumos/{claveIdempotencia}) sobre PostgreSQL real.
[Collection(ColeccionPostgreSql.Nombre)]
public sealed class OtpEndpointsPostgreSqlTests
{
    private readonly PostgreSqlFixture _fixture;

    public OtpEndpointsPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    private PlataformaWebApplicationFactory CrearFabrica(
        FakeTimeProvider reloj,
        IServicioCorreoElectronico? correo = null,
        IPublicadorEventosPlataforma? publicador = null,
        OpcionesSeguridadPlataforma? opcionesSeguridad = null)
        => PlataformaWebApplicationFactory.Crear(
            cadenaConexionPostgreSql: _fixture.CadenaConexion,
            reloj: reloj,
            configurarServicios: servicios =>
            {
                if (correo is not null)
                {
                    PlataformaWebApplicationFactory.ReemplazarServicio(servicios, correo);
                }

                if (publicador is not null)
                {
                    PlataformaWebApplicationFactory.ReemplazarServicio(servicios, publicador);
                }

                PlataformaWebApplicationFactory.ReemplazarServicio(
                    servicios,
                    opcionesSeguridad ?? new OpcionesSeguridadPlataforma
                    {
                        ExigirAutenticacionContratosInternos = true,
                        ClientesInternosPermitidos = ["ms-bec-internal"]
                    });
            });

    // RN-PLT-03: Flujo completo emitir (201) -> conciliar PENDIENTE -> consumir (200) -> reintento idempotente (200 mismo recibo) -> conflictos 409 -> conciliar CONSUMIDO.
    [Fact]
    public async Task FlujoOtpCompleto_EmitirConsumirIdempotenteYConciliar_CumpleContratoHttpYPersistencia()
    {
        // Arrange
        var reloj = new FakeTimeProvider(OtpIntegracionMother.FechaBaseUtc);
        var correoEspia = new ServicioCorreoOtpEspia();
        await using var fabrica = CrearFabrica(reloj, correo: correoEspia);

        var usuarioId = Guid.NewGuid();
        var recursoId = Guid.NewGuid();
        using var clienteUsuario = PlataformaWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            usuarioId,
            claimsAdicionales: [new KeyValuePair<string, string>("email", "tesoreria@ascenso.edu")]);
        using var clienteServicio = PlataformaWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            Guid.NewGuid(),
            claimsAdicionales: [new KeyValuePair<string, string>("client_id", "ms-bec-internal")]);

        // Act 1: POST /api/v1/otp/solicitar -> 201 Created
        var respSolicitar = await clienteUsuario.PostAsJsonAsync(
            "/api/v1/otp/solicitar",
            new SolicitarOtpRequest(
                OtpIntegracionMother.OperacionDefecto,
                OtpIntegracionMother.RecursoTipoDefecto,
                recursoId,
                OtpIntegracionMother.HuellaPayloadDefecto));

        // Assert 1
        respSolicitar.StatusCode.Should().Be(HttpStatusCode.Created);
        var emision = await respSolicitar.Content.ReadFromJsonAsync<SolicitarOtpResponse>();
        emision.Should().NotBeNull();
        emision!.FechaExpiracionUtc.Should().Be(OtpIntegracionMother.FechaBaseUtc.AddMinutes(5));
        correoEspia.Enviados.Should().ContainSingle(c => c.Destinatario == "tesoreria@ascenso.edu");
        var codigoPlano = OtpIntegracionMother.ExtraerCodigoDeSeisDigitos(correoEspia.Enviados[0].Cuerpo);

        await using (var ctxVerificacion = _fixture.CrearContexto())
        {
            var enBd = await ctxVerificacion.AutorizacionesOtp.AsNoTracking().SingleAsync(a => a.Id == emision.AutorizacionOtpId);
            enBd.CodigoHash.Should().NotContain(codigoPlano);
            enBd.Estado.Should().Be(EstadoOtp.Pendiente);
        }

        // Act 2: GET /internal/v1/otp/consumos/{otp-guid} antes de consumir -> 200 PENDIENTE sin secretos
        var claveCanonica = $"otp-{emision.AutorizacionOtpId:N}";
        var respPendiente = await clienteServicio.GetAsync($"/internal/v1/otp/consumos/{claveCanonica}");
        respPendiente.StatusCode.Should().Be(HttpStatusCode.OK);
        var jsonPendiente = await respPendiente.Content.ReadAsStringAsync();
        jsonPendiente.Should().NotContain(codigoPlano);
        jsonPendiente.Should().NotContain("codigoHash");
        var estadoPendiente = JsonSerializer.Deserialize<EstadoConsumoOtpResponse>(jsonPendiente);
        estadoPendiente!.Estado.Should().Be("PENDIENTE");
        estadoPendiente.ReciboConsumoId.Should().BeNull();
        estadoPendiente.FechaConsumoUtc.Should().BeNull();

        // Act 3: POST /internal/v1/otp/consumir -> 200 OK con recibo verificable
        reloj.Avanzar(TimeSpan.FromMinutes(1));
        var solicitudConsumo = new ConsumirOtpRequest(
            emision.AutorizacionOtpId,
            usuarioId,
            OtpIntegracionMother.OperacionDefecto,
            " desembolso ",
            recursoId,
            " f1e2d3c4b5a60708090a0b0c0d0e0f10 ",
            codigoPlano);

        var respConsumir1 = await EnviarConsumoAsync(clienteServicio, claveCanonica, Guid.NewGuid().ToString("D"), solicitudConsumo);
        respConsumir1.StatusCode.Should().Be(HttpStatusCode.OK);
        var recibo1 = await respConsumir1.Content.ReadFromJsonAsync<ConsumoOtpResponse>();
        recibo1.Should().NotBeNull();
        recibo1!.Consumido.Should().BeTrue();
        recibo1.ReciboConsumoId.Should().NotBeEmpty();
        recibo1.AutorizacionOtpId.Should().Be(emision.AutorizacionOtpId);
        recibo1.ClaveIdempotencia.Should().Be(claveCanonica);

        // Act 4: Reintento idempotente con misma clave y misma huella -> 200 OK con idéntico reciboConsumoId
        reloj.Avanzar(TimeSpan.FromSeconds(15));
        var respConsumir2 = await EnviarConsumoAsync(clienteServicio, claveCanonica, Guid.NewGuid().ToString("D"), solicitudConsumo);
        respConsumir2.StatusCode.Should().Be(HttpStatusCode.OK);
        var recibo2 = await respConsumir2.Content.ReadFromJsonAsync<ConsumoOtpResponse>();
        recibo2!.ReciboConsumoId.Should().Be(recibo1.ReciboConsumoId);
        recibo2.FechaConsumoUtc.Should().Be(recibo1.FechaConsumoUtc);

        // Act 5: Misma clave con distinta huella -> 409 OTP_IDEMPOTENCIA_CONFLICTO
        var respConflictoHuella = await EnviarConsumoAsync(
            clienteServicio,
            claveCanonica,
            Guid.NewGuid().ToString("D"),
            solicitudConsumo with { HuellaPayload = "OTRA_HUELLA_CONFLICTO" });
        respConflictoHuella.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await LeerCodigoProblemaAsync(respConflictoHuella)).Should().Be("OTP_IDEMPOTENCIA_CONFLICTO");

        // Act 6: Mismo OTP ya consumido con otra clave -> 409 OTP_YA_CONSUMIDO
        var respYaConsumido = await EnviarConsumoAsync(
            clienteServicio,
            $"otra-clave-{emision.AutorizacionOtpId:N}",
            Guid.NewGuid().ToString("D"),
            solicitudConsumo);
        respYaConsumido.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await LeerCodigoProblemaAsync(respYaConsumido)).Should().Be("OTP_YA_CONSUMIDO");

        // Act 7: GET /internal/v1/otp/consumos/{claveCanonica} -> 200 CONSUMIDO con recibo original
        var respConciliarConsumido = await clienteServicio.GetAsync($"/internal/v1/otp/consumos/{claveCanonica}");
        respConciliarConsumido.StatusCode.Should().Be(HttpStatusCode.OK);
        var estadoConsumido = await respConciliarConsumido.Content.ReadFromJsonAsync<EstadoConsumoOtpResponse>();
        estadoConsumido!.Estado.Should().Be("CONSUMIDO");
        estadoConsumido.ReciboConsumoId.Should().Be(recibo1.ReciboConsumoId);
        estadoConsumido.FechaConsumoUtc.Should().Be(recibo1.FechaConsumoUtc);
        estadoConsumido.ClaveIdempotencia.Should().Be(claveCanonica);
    }

    // RN-PLT-03: 422 OTP_INVALIDO (nunca 401) en intentos 1-2, 403 OTP_BLOQUEADO al 3.° con persistencia real + EventoSeguridadOTP,
    // bloqueo preventivo de emisión durante 15 min y desbloqueo posterior al vencer la ventana.
    [Fact]
    public async Task FallosConsecutivosYBloqueo_PersisteEnPostgreSqlPublicaEventoYBloqueaEmisionQuinceMinutos()
    {
        // Arrange
        var reloj = new FakeTimeProvider(OtpIntegracionMother.FechaBaseUtc);
        var correoEspia = new ServicioCorreoOtpEspia();
        var publicadorEspia = Substitute.For<IPublicadorEventosPlataforma>();
        EventoSeguridadOtpRegistrado? eventoSeguridad = null;
        publicadorEspia.PublicarEventoSeguridadOtpAsync(
                Arg.Do<EventoSeguridadOtpRegistrado>(e => eventoSeguridad = e),
                Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        await using var fabrica = CrearFabrica(reloj, correo: correoEspia, publicador: publicadorEspia);
        var usuarioId = Guid.NewGuid();
        var recursoId = Guid.NewGuid();
        using var clienteUsuario = PlataformaWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            usuarioId,
            claimsAdicionales: [new KeyValuePair<string, string>("email", "director@ascenso.edu")]);
        using var clienteServicio = PlataformaWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            Guid.NewGuid(),
            claimsAdicionales: [new KeyValuePair<string, string>("client_id", "ms-bec-internal")]);

        var respEmitir = await clienteUsuario.PostAsJsonAsync(
            "/api/v1/otp/solicitar",
            new SolicitarOtpRequest("REVOCAR_BECA", "BECA", recursoId, OtpIntegracionMother.HuellaPayloadDefecto));
        var emision = (await respEmitir.Content.ReadFromJsonAsync<SolicitarOtpResponse>())!;

        var solicitudInvalida = new ConsumirOtpRequest(
            emision.AutorizacionOtpId,
            usuarioId,
            "REVOCAR_BECA",
            "BECA",
            recursoId,
            OtpIntegracionMother.HuellaPayloadDefecto,
            "000000");

        // Act: 2 intentos fallidos -> 422 OTP_INVALIDO (jamás 401)
        var respFallo1 = await EnviarConsumoAsync(clienteServicio, $"f1-{emision.AutorizacionOtpId:N}", Guid.NewGuid().ToString("D"), solicitudInvalida);
        var respFallo2 = await EnviarConsumoAsync(clienteServicio, $"f2-{emision.AutorizacionOtpId:N}", Guid.NewGuid().ToString("D"), solicitudInvalida);

        // Assert intentos 1-2
        respFallo1.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        respFallo1.StatusCode.Should().NotBe(HttpStatusCode.Unauthorized);
        (await LeerCodigoProblemaAsync(respFallo1)).Should().Be("OTP_INVALIDO");
        respFallo2.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await LeerCodigoProblemaAsync(respFallo2)).Should().Be("OTP_INVALIDO");

        // Act: 3.er intento fallido -> 403 OTP_BLOQUEADO + EventoSeguridadOTP
        reloj.Avanzar(TimeSpan.FromMinutes(1));
        var respFallo3 = await EnviarConsumoAsync(clienteServicio, $"f3-{emision.AutorizacionOtpId:N}", Guid.NewGuid().ToString("D"), solicitudInvalida);

        // Assert 3.er fallo
        respFallo3.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await LeerCodigoProblemaAsync(respFallo3)).Should().Be("OTP_BLOQUEADO");
        eventoSeguridad.Should().NotBeNull();
        eventoSeguridad!.MotivoEvento.Should().Be(EventoSeguridadOtpRegistrado.MotivoBloqueadoIntentosFallidos);
        eventoSeguridad.IntentosFallidos.Should().Be(3);

        // Assert conciliación GET reporta BLOQUEADO
        var respConciliarBloqueado = await clienteServicio.GetAsync($"/internal/v1/otp/consumos/otp-{emision.AutorizacionOtpId:N}");
        respConciliarBloqueado.StatusCode.Should().Be(HttpStatusCode.OK);
        (await respConciliarBloqueado.Content.ReadFromJsonAsync<EstadoConsumoOtpResponse>())!.Estado.Should().Be("BLOQUEADO");

        // Assert nueva emisión durante los 15 minutos es rechazada con 403 OTP_BLOQUEADO
        reloj.Avanzar(TimeSpan.FromMinutes(10));
        var respBloqueoEmision = await clienteUsuario.PostAsJsonAsync(
            "/api/v1/otp/solicitar",
            new SolicitarOtpRequest("REVOCAR_BECA", "BECA", recursoId, OtpIntegracionMother.HuellaPayloadDefecto));
        respBloqueoEmision.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await LeerCodigoProblemaAsync(respBloqueoEmision)).Should().Be("OTP_BLOQUEADO");

        // Assert una vez vencidos los 15 minutos se permite nueva emisión (201 Created)
        reloj.Avanzar(TimeSpan.FromMinutes(6));
        var respDesbloqueado = await clienteUsuario.PostAsJsonAsync(
            "/api/v1/otp/solicitar",
            new SolicitarOtpRequest("REVOCAR_BECA", "BECA", recursoId, OtpIntegracionMother.HuellaPayloadDefecto));
        respDesbloqueado.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    // RN-PLT-03: Fallo del broker al publicar EventoSeguridadOTP sigue devolviendo 403 OTP_BLOQUEADO sin 500.
    [Fact]
    public async Task ConsumirOtp_CuandoBrokerFallaAlPublicarEventoSeguridad_Responde403SinError500()
    {
        // Arrange
        var reloj = new FakeTimeProvider(OtpIntegracionMother.FechaBaseUtc);
        var correoEspia = new ServicioCorreoOtpEspia();
        var publicadorConFallo = Substitute.For<IPublicadorEventosPlataforma>();
        publicadorConFallo.PublicarEventoSeguridadOtpAsync(Arg.Any<EventoSeguridadOtpRegistrado>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("Broker caído"));

        await using var fabrica = CrearFabrica(reloj, correo: correoEspia, publicador: publicadorConFallo);
        var usuarioId = Guid.NewGuid();
        var recursoId = Guid.NewGuid();
        using var clienteUsuario = PlataformaWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            usuarioId,
            claimsAdicionales: [new KeyValuePair<string, string>("email", "broker.test@ascenso.edu")]);
        using var clienteServicio = PlataformaWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            Guid.NewGuid(),
            claimsAdicionales: [new KeyValuePair<string, string>("client_id", "ms-bec-internal")]);

        var respEmitir = await clienteUsuario.PostAsJsonAsync(
            "/api/v1/otp/solicitar",
            new SolicitarOtpRequest("MODIFICAR_DATOS_PAGO", "BECA", recursoId, OtpIntegracionMother.HuellaPayloadDefecto));
        var emision = (await respEmitir.Content.ReadFromJsonAsync<SolicitarOtpResponse>())!;
        var invalida = new ConsumirOtpRequest(
            emision.AutorizacionOtpId,
            usuarioId,
            "MODIFICAR_DATOS_PAGO",
            "BECA",
            recursoId,
            OtpIntegracionMother.HuellaPayloadDefecto,
            "111111");

        // Act
        await EnviarConsumoAsync(clienteServicio, $"b1-{emision.AutorizacionOtpId:N}", Guid.NewGuid().ToString("D"), invalida);
        await EnviarConsumoAsync(clienteServicio, $"b2-{emision.AutorizacionOtpId:N}", Guid.NewGuid().ToString("D"), invalida);
        var resp3 = await EnviarConsumoAsync(clienteServicio, $"b3-{emision.AutorizacionOtpId:N}", Guid.NewGuid().ToString("D"), invalida);

        // Assert
        resp3.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await LeerCodigoProblemaAsync(resp3)).Should().Be("OTP_BLOQUEADO");
    }

    // RN-PLT-03: Verifica 410 OTP_EXPIRADO (> 5 min), conciliación EXPIRADO, 404 OTP_NO_ENCONTRADO, 404 OTP_CONSUMO_NO_ENCONTRADO,
    // 400 encabezados faltantes, 401 anónimo, 403 política S2S endurecida y resolución de correo de respaldo en plataforma.usuarios.
    [Fact]
    public async Task EndpointsOtp_BordesDeExpiracionSeguridadS2SRespaldoCorreoY404_CumplenSpec()
    {
        // Arrange: Sembrar usuario activo en plataforma.usuarios para probar respaldo de correo sin claim email
        var usuarioRespaldoId = Guid.NewGuid();
        await using (var ctx = _fixture.CrearContexto())
        {
            await InicializadorSemillaRbac.SembrarAsync(ctx);
            var rolAdminFinanciero = await ctx.Roles
                .Include(r => r.Permisos)
                .FirstAsync(r => r.Codigo == CatalogoRbacSistema.RolAdminFinanciero);

            var persona = Persona.Crear(
                UuidV7.Nuevo(OtpIntegracionMother.FechaBaseUtc),
                "María",
                "Pérez",
                $"respaldo.{usuarioRespaldoId:N}@ascenso.edu",
                null,
                null,
                null,
                OtpIntegracionMother.FechaBaseUtc,
                UsuarioSistema.Id);
            var usuario = Usuario.RegistrarInterno(
                UuidV7.Nuevo(OtpIntegracionMother.FechaBaseUtc),
                persona,
                TipoUsuario.Interno,
                false,
                [new SolicitudAsignacionRol(rolAdminFinanciero)],
                [],
                UsuarioSistema.Id,
                OtpIntegracionMother.FechaBaseUtc);
            usuario.VincularKeycloakSubject(usuarioRespaldoId.ToString("D"));
            usuario.Activar(UsuarioSistema.Id, OtpIntegracionMother.FechaBaseUtc);

            var usuarioRepo = new UsuarioRepository(ctx);
            await usuarioRepo.AgregarAsync(usuario);
            await ctx.GuardarCambiosAsync();
        }

        var reloj = new FakeTimeProvider(OtpIntegracionMother.FechaBaseUtc);
        var correoEspia = new ServicioCorreoOtpEspia();
        var opcionesEndurecidas = new OpcionesSeguridadPlataforma
        {
            ExigirAutenticacionContratosInternos = true,
            ClientesInternosPermitidos = ["ms-bec-internal"]
        };

        await using var fabrica = CrearFabrica(reloj, correo: correoEspia, opcionesSeguridad: opcionesEndurecidas);
        using var clienteAnonimo = fabrica.CreateClient();
        using var clienteUsuarioSinEmail = PlataformaWebApplicationFactory.CrearClienteConClaims(fabrica, usuarioRespaldoId);
        using var clienteUsuarioSinCorreoEnBd = PlataformaWebApplicationFactory.CrearClienteConClaims(fabrica, Guid.NewGuid());
        using var clienteServicioAjeno = PlataformaWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            Guid.NewGuid(),
            claimsAdicionales: [new KeyValuePair<string, string>("client_id", "otro-servicio")]);
        using var clienteServicioBecas = PlataformaWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            Guid.NewGuid(),
            claimsAdicionales: [new KeyValuePair<string, string>("client_id", "ms-bec-internal")]);

        // Assert 401 anónimo en los 3 endpoints
        var respAnonSolicitar = await clienteAnonimo.PostAsJsonAsync(
            "/api/v1/otp/solicitar",
            new SolicitarOtpRequest(OtpIntegracionMother.OperacionDefecto, "BECA", Guid.NewGuid(), "H1"));
        respAnonSolicitar.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var respAnonConsumir = await clienteAnonimo.PostAsJsonAsync(
            "/internal/v1/otp/consumir",
            new ConsumirOtpRequest(Guid.NewGuid(), usuarioRespaldoId, OtpIntegracionMother.OperacionDefecto, "BECA", Guid.NewGuid(), "H1", "123456"));
        respAnonConsumir.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var respAnonConciliar = await clienteAnonimo.GetAsync("/internal/v1/otp/consumos/inexistente");
        respAnonConciliar.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // Assert 403 con política S2S endurecida y client_id distinto
        var respAjeno = await clienteServicioAjeno.GetAsync("/internal/v1/otp/consumos/inexistente");
        respAjeno.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Assert 422 OTP_CORREO_NO_DISPONIBLE si no hay claim email ni usuario en BD
        var respSinCorreo = await clienteUsuarioSinCorreoEnBd.PostAsJsonAsync(
            "/api/v1/otp/solicitar",
            new SolicitarOtpRequest(OtpIntegracionMother.OperacionDefecto, "BECA", Guid.NewGuid(), "H1"));
        respSinCorreo.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await LeerCodigoProblemaAsync(respSinCorreo)).Should().Be("OTP_CORREO_NO_DISPONIBLE");

        // Assert 201 con correo de respaldo desde plataforma.usuarios
        var recursoId = Guid.NewGuid();
        var respRespaldo = await clienteUsuarioSinEmail.PostAsJsonAsync(
            "/api/v1/otp/solicitar",
            new SolicitarOtpRequest("REVOCAR_BECA", "BECA", recursoId, OtpIntegracionMother.HuellaPayloadDefecto));
        respRespaldo.StatusCode.Should().Be(HttpStatusCode.Created);
        var emision = (await respRespaldo.Content.ReadFromJsonAsync<SolicitarOtpResponse>())!;
        correoEspia.Enviados.Should().ContainSingle(c => c.Destinatario == $"respaldo.{usuarioRespaldoId:N}@ascenso.edu");
        var codigoValido = OtpIntegracionMother.ExtraerCodigoDeSeisDigitos(correoEspia.Enviados[0].Cuerpo);

        // Assert 400 cuando faltan headers obligatorios en POST /internal/v1/otp/consumir
        var respSinHeaders = await clienteServicioBecas.PostAsJsonAsync(
            "/internal/v1/otp/consumir",
            new ConsumirOtpRequest(emision.AutorizacionOtpId, usuarioRespaldoId, "REVOCAR_BECA", "BECA", recursoId, OtpIntegracionMother.HuellaPayloadDefecto, codigoValido));
        respSinHeaders.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // Assert 404 OTP_NO_ENCONTRADO y 404 OTP_CONSUMO_NO_ENCONTRADO
        var respNoEncontrado = await EnviarConsumoAsync(
            clienteServicioBecas,
            $"missing-{Guid.NewGuid():N}",
            Guid.NewGuid().ToString("D"),
            new ConsumirOtpRequest(Guid.NewGuid(), usuarioRespaldoId, "REVOCAR_BECA", "BECA", recursoId, OtpIntegracionMother.HuellaPayloadDefecto, codigoValido));
        respNoEncontrado.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await LeerCodigoProblemaAsync(respNoEncontrado)).Should().Be("OTP_NO_ENCONTRADO");

        var respConsumoNoEncontrado = await clienteServicioBecas.GetAsync($"/internal/v1/otp/consumos/inexistente-{Guid.NewGuid():N}");
        respConsumoNoEncontrado.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await LeerCodigoProblemaAsync(respConsumoNoEncontrado)).Should().Be("OTP_CONSUMO_NO_ENCONTRADO");

        // Assert 410 OTP_EXPIRADO tras superar los 5 min UTC y conciliación EXPIRADO
        reloj.Avanzar(TimeSpan.FromMinutes(6));
        var respExpirado = await EnviarConsumoAsync(
            clienteServicioBecas,
            $"exp-{emision.AutorizacionOtpId:N}",
            Guid.NewGuid().ToString("D"),
            new ConsumirOtpRequest(emision.AutorizacionOtpId, usuarioRespaldoId, "REVOCAR_BECA", "BECA", recursoId, OtpIntegracionMother.HuellaPayloadDefecto, codigoValido));
        respExpirado.StatusCode.Should().Be(HttpStatusCode.Gone);
        (await LeerCodigoProblemaAsync(respExpirado)).Should().Be("OTP_EXPIRADO");

        var respConciliarExp = await clienteServicioBecas.GetAsync($"/internal/v1/otp/consumos/otp-{emision.AutorizacionOtpId:N}");
        respConciliarExp.StatusCode.Should().Be(HttpStatusCode.OK);
        (await respConciliarExp.Content.ReadFromJsonAsync<EstadoConsumoOtpResponse>())!.Estado.Should().Be("EXPIRADO");
    }

    private static async Task<HttpResponseMessage> EnviarConsumoAsync(
        HttpClient cliente,
        string claveIdempotencia,
        string correlationId,
        ConsumirOtpRequest solicitud)
    {
        using var peticion = new HttpRequestMessage(HttpMethod.Post, "/internal/v1/otp/consumir")
        {
            Content = JsonContent.Create(solicitud)
        };
        peticion.Headers.Add(OtpInternoController.EncabezadoIdempotencia, claveIdempotencia);
        peticion.Headers.Add(OtpInternoController.EncabezadoCorrelacion, correlationId);
        return await cliente.SendAsync(peticion);
    }

    private static async Task<string?> LeerCodigoProblemaAsync(HttpResponseMessage respuesta)
    {
        var cuerpo = await respuesta.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(cuerpo);
        return doc.RootElement.TryGetProperty("codigo", out var prop) ? prop.GetString() : null;
    }
}
