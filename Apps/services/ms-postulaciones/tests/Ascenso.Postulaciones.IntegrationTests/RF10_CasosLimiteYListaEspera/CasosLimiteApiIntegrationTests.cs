using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Ascenso.Postulaciones.Api.Seguridad;
using Ascenso.Postulaciones.Application.Consolidacion.DTOs;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Consolidacion.Agregados;
using Ascenso.Postulaciones.Domain.Consolidacion.ObjetosValor;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Evaluaciones.ObjetosValor;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.IntegrationTests.Compartido;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Ascenso.Postulaciones.IntegrationTests.RF10_CasosLimiteYListaEspera;

// RF-10 (HU 10.1): Integración HTTP de resolución de casos límite en RankingsController — contratos 200/400/401/403/404/409/422/503, delegación RN-POS-06 a DIRECCION y matriz RBAC.
public sealed class CasosLimiteApiIntegrationTests : IClassFixture<PostulacionesWebApplicationFactory>
{
    private const string RolCoordinador = PoliticasAutorizacionConsolidacion.RolCoordinadorPrograma;
    private const string RolMiembroComite = PoliticasAutorizacionConsolidacion.RolMiembroComite;
    private const string RolDireccion = PoliticasAutorizacionConsolidacion.RolDireccion;
    private const string RolAdminFinanciero = "ADMIN_FINANCIERO";
    private const string RolPostulante = "POSTULANTE";

    private static readonly DateTimeOffset _fechaBaseUtc = new(2026, 11, 29, 15, 0, 0, TimeSpan.Zero);

    private readonly PostulacionesWebApplicationFactory _fabricaBase;

    public CasosLimiteApiIntegrationTests(PostulacionesWebApplicationFactory fabricaBase)
    {
        _fabricaBase = fabricaBase;
    }

    // HU 10.1 (RF-10 / RN-POS-08): Coordinador de programa resuelve empate por cupo, persiste y no consulta jefatura de comité.
    [Fact]
    public async Task ResolverCasoLimiteHttp_PorCoordinadorEnEmpatePorCupo_Retorna200YPersisteSinConsultarJefatura()
    {
        // Arrange (Stubs de lectura + Mock de UnitOfWork + Dummy verificado de jefatura)
        var convocatoriaId = UuidV7.Nuevo();
        var programaId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var r1 = CrearResultado(convocatoriaId, 95.00m, -30);
        var r2 = CrearResultado(convocatoriaId, 88.00m, -25);
        var r3 = CrearResultado(convocatoriaId, 88.00m, -20);

        var repoJefaturaDummy = Substitute.For<IConsultaJefaturaComiteRepository>();
        var uow = Substitute.For<IUnitOfWork>();

        using var fabrica = CrearFabricaEmpatePorCupo(
            convocatoriaId,
            programaId,
            [r1, r2, r3],
            cupos: 2,
            repoJefatura: repoJefaturaDummy,
            uow: uow);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, coordinadorId, RolCoordinador);

        // Act
        var respuesta = await cliente.PostAsJsonAsync(
            $"/api/v1/rankings/convocatorias/{convocatoriaId}/casos-limite/resolver",
            new
            {
                postulacionesSeleccionadasIds = new[] { r3.PostulacionId },
                justificacion = "Mayor puntaje en producción científica acreditada conforme al acta de comité."
            });
        var dto = await respuesta.Content.ReadFromJsonAsync<RankingConvocatoriaDto>();

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        dto.Should().NotBeNull();
        dto!.TieneEmpateEnLineaDeCorte.Should().BeFalse();
        dto.TieneCasoLimiteActivo.Should().BeFalse();
        dto.TieneCasoLimiteResuelto.Should().BeTrue();
        dto.TotalDentroDeCupo.Should().Be(2);
        dto.TotalListaDeEspera.Should().Be(1);

        var ganador = dto.Elementos.Items.Single(e => e.PostulacionId == r3.PostulacionId);
        ganador.PosicionRanking.Should().Be(2);
        ganador.Clasificacion.Should().Be("DENTRO_DE_CUPO");
        ganador.TipoCasoLimite.Should().Be("EMPATE_POR_CUPO");
        ganador.SeleccionadoEnCasoLimite.Should().BeTrue();
        ganador.DecididoPorUsuarioId.Should().Be(coordinadorId);
        ganador.CasoLimiteResuelto.Should().BeTrue();

        var noSeleccionado = dto.Elementos.Items.Single(e => e.PostulacionId == r2.PostulacionId);
        noSeleccionado.PosicionRanking.Should().Be(3);
        noSeleccionado.Clasificacion.Should().Be("LISTA_DE_ESPERA");
        noSeleccionado.TipoCasoLimite.Should().Be("EMPATE_POR_CUPO");
        noSeleccionado.SeleccionadoEnCasoLimite.Should().BeFalse();
        noSeleccionado.CasoLimiteResuelto.Should().BeTrue();

        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
        repoJefaturaDummy.ReceivedCalls().Should().BeEmpty();
    }

    // HU 10.1 (RF-10 / RN-POS-08): Jefatura activa del comité resuelve caso límite presupuestario y mantiene 403 en consulta/confirmación de ranking.
    [Fact]
    public async Task ResolverCasoLimiteHttp_PorJefaturaActivaEnCasoPresupuestario_Retorna200YDeniegaConsultaYConfirmacion()
    {
        // Arrange (Stubs de escenario presupuestario con jefatura activa de comité)
        var convocatoriaId = UuidV7.Nuevo();
        var programaId = UuidV7.Nuevo();
        var jefaturaId = UuidV7.Nuevo();
        var r1 = CrearResultado(convocatoriaId, 94.00m, -30);
        var r2 = CrearResultado(convocatoriaId, 89.00m, -25);
        var r3 = CrearResultado(convocatoriaId, 80.00m, -20);

        var repoJefatura = Substitute.For<IConsultaJefaturaComiteRepository>();
        repoJefatura.EsJefaturaActivaEnConvocatoriaAsync(convocatoriaId, jefaturaId, Arg.Any<CancellationToken>())
            .Returns(true);

        var repoRanking = Substitute.For<IRankingConvocatoriaRepository>();
        repoRanking.ListarParaConfirmarPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns([r1, r2, r3]);

        var repoEstado = Substitute.For<IConsultaEstadoEvaluacionesConvocatoriaRepository>();
        repoEstado.ExistenEvaluacionesPendientesOSinConsolidarAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(false);

        using var fabrica = CrearFabrica(
            repoJefatura: repoJefatura,
            repoRanking: repoRanking,
            repoEstadoEvaluaciones: repoEstado,
            convocatoriaClient: CrearStubVentanaCerrada(convocatoriaId),
            disponibilidadClient: CrearStubDisponibilidad(convocatoriaId, programaId, cupos: 5, presupuestoBruto: 2500.00m),
            proveedorMonto: CrearStubMontos(convocatoriaId, programaId, new Dictionary<Guid, decimal>
            {
                [r1.PostulacionId] = 2000.00m,
                [r2.PostulacionId] = 2000.00m,
                [r3.PostulacionId] = 400.00m
            }));
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, jefaturaId, RolMiembroComite);

        // Act
        var respResolver = await cliente.PostAsJsonAsync(
            $"/api/v1/rankings/convocatorias/{convocatoriaId}/casos-limite/resolver",
            new
            {
                postulacionesSeleccionadasIds = new[] { r3.PostulacionId },
                justificacion = "Se asigna saldo presupuestario de $500.00 al postulante cuyo monto cabe íntegramente."
            });
        var dto = await respResolver.Content.ReadFromJsonAsync<RankingConvocatoriaDto>();
        var respConsultarRanking = await cliente.GetAsync($"/api/v1/rankings/convocatorias/{convocatoriaId}");
        var respConfirmarRanking = await cliente.PostAsync($"/api/v1/rankings/convocatorias/{convocatoriaId}/confirmar", content: null);

        // Assert
        respResolver.StatusCode.Should().Be(HttpStatusCode.OK);
        dto.Should().NotBeNull();
        dto!.TieneCasoLimiteResuelto.Should().BeTrue();
        dto.TotalDentroDeCupo.Should().Be(2);
        dto.TotalListaDeEspera.Should().Be(1);

        var elem2 = dto.Elementos.Items.Single(e => e.PostulacionId == r2.PostulacionId);
        elem2.PosicionRanking.Should().Be(2);
        elem2.Clasificacion.Should().Be("LISTA_DE_ESPERA");

        var elem3 = dto.Elementos.Items.Single(e => e.PostulacionId == r3.PostulacionId);
        elem3.PosicionRanking.Should().Be(3);
        elem3.Clasificacion.Should().Be("DENTRO_DE_CUPO");
        elem3.TipoCasoLimite.Should().Be("CASO_LIMITE_PRESUPUESTARIO");
        elem3.DecididoPorUsuarioId.Should().Be(jefaturaId);

        await VerificarPermisoDenegadoAsync(respConsultarRanking);
        await VerificarPermisoDenegadoAsync(respConfirmarRanking);
    }

    // HU 10.1 (RF-10 / RN-POS-06): Delegación habilitada a DIRECCION permite resolver caso límite sin consultar jefatura de comité.
    [Fact]
    public async Task ResolverCasoLimiteHttp_PorDelegacionADireccionSinConflicto_Retorna200SinConsultarJefatura()
    {
        // Arrange (Stubs de empate activo + Dummy verificado de jefatura)
        var convocatoriaId = UuidV7.Nuevo();
        var programaId = UuidV7.Nuevo();
        var direccionId = UuidV7.Nuevo();
        var r1 = CrearResultado(convocatoriaId, 88.00m, -25);
        var r2 = CrearResultado(convocatoriaId, 88.00m, -20);
        var repoJefaturaDummy = Substitute.For<IConsultaJefaturaComiteRepository>();

        using var fabrica = CrearFabricaEmpatePorCupo(
            convocatoriaId,
            programaId,
            [r1, r2],
            cupos: 1,
            repoJefatura: repoJefaturaDummy);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, direccionId, RolDireccion);

        // Act
        var respuesta = await cliente.PostAsJsonAsync(
            $"/api/v1/rankings/convocatorias/{convocatoriaId}/casos-limite/resolver",
            new
            {
                postulacionesSeleccionadasIds = new[] { r2.PostulacionId },
                justificacion = "Desempate formal autorizado por delegación a Dirección conforme a RN-POS-06."
            });
        var dto = await respuesta.Content.ReadFromJsonAsync<RankingConvocatoriaDto>();

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        dto!.TieneCasoLimiteResuelto.Should().BeTrue();
        dto.Elementos.Items.Single(e => e.PostulacionId == r2.PostulacionId).DecididoPorUsuarioId.Should().Be(direccionId);
        repoJefaturaDummy.ReceivedCalls().Should().BeEmpty();
    }

    // HU 10.1 (RF-10 / RN-POS-06): Decisor (COORDINADOR_PROGRAMA o DIRECCION) con conflicto de interés declarado recibe 403 CONFLICTO_INTERES_DECISOR sin persistir.
    [Theory]
    [InlineData(RolCoordinador)]
    [InlineData(RolDireccion)]
    public async Task ResolverCasoLimiteHttp_CuandoDecisorTieneConflictoDeInteres_Retorna403ConflictoInteresDecisor(string rol)
    {
        // Arrange (Stub de verificador con conflicto activo + Mock de UnitOfWork)
        var convocatoriaId = UuidV7.Nuevo();
        var programaId = UuidV7.Nuevo();
        var decisorId = UuidV7.Nuevo();
        var r1 = CrearResultado(convocatoriaId, 88.00m, -25);
        var r2 = CrearResultado(convocatoriaId, 88.00m, -20);

        var verificadorConflicto = Substitute.For<IVerificadorConflictoInteresDecisor>();
        verificadorConflicto.TieneConflictoEnPostulacionesAsync(
                convocatoriaId,
                decisorId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>())
            .Returns(true);
        var uow = Substitute.For<IUnitOfWork>();

        using var fabrica = CrearFabricaEmpatePorCupo(
            convocatoriaId,
            programaId,
            [r1, r2],
            cupos: 1,
            verificadorConflicto: verificadorConflicto,
            uow: uow);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, decisorId, rol);

        // Act
        var respuesta = await cliente.PostAsJsonAsync(
            $"/api/v1/rankings/convocatorias/{convocatoriaId}/casos-limite/resolver",
            new
            {
                postulacionesSeleccionadasIds = new[] { r1.PostulacionId },
                justificacion = "Intento de resolución por decisor con conflicto de interés declarado."
            });

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await VerificarCodigoErrorAsync(respuesta, ConflictoInteresDecisorCasoLimiteException.CodigoError);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 10.1 (RF-10): Solicitudes con cuerpo nulo, vacío ({}), selección vacía o justificación inválida retornan 400 con el código contractual exacto.
    [Theory]
    [InlineData("11111111-1111-7111-8111-111111111111", null, SeleccionCasoLimiteInvalidaException.CodigoError)]
    [InlineData("11111111-1111-7111-8111-111111111111", "{}", SeleccionCasoLimiteInvalidaException.CodigoError)]
    [InlineData("11111111-1111-7111-8111-111111111111", "{\"postulacionesSeleccionadasIds\":[],\"justificacion\":\"Corta\"}", SeleccionCasoLimiteInvalidaException.CodigoError)]
    [InlineData("11111111-1111-7111-8111-111111111111", "{\"postulacionesSeleccionadasIds\":[\"22222222-2222-7222-8222-222222222222\"],\"justificacion\":\"Corta\"}", JustificacionCasoLimiteInvalidaException.CodigoError)]
    [InlineData("11111111-1111-7111-8111-111111111111", "{\"postulacionesSeleccionadasIds\":[\"22222222-2222-7222-8222-222222222222\"],\"justificacion\":\"   \"}", JustificacionCasoLimiteInvalidaException.CodigoError)]
    [InlineData("00000000-0000-0000-0000-000000000000", "{\"postulacionesSeleccionadasIds\":[\"22222222-2222-7222-8222-222222222222\"],\"justificacion\":\"Justificación formal válida de desempate.\"}", RankingInvalidoException.CodigoError)]
    public async Task ResolverCasoLimiteHttp_ConSolicitudInvalidaOBodyVacio_Retorna400ConCodigoContractual(
        string convocatoriaIdTexto,
        string? cuerpoJson,
        string codigoEsperado)
    {
        // Arrange
        using var fabrica = CrearFabrica();
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, UuidV7.Nuevo(), RolCoordinador);
        using HttpContent? contenido = cuerpoJson is null
            ? null
            : new StringContent(cuerpoJson, Encoding.UTF8, "application/json");

        // Act
        var respuesta = await cliente.PostAsync(
            $"/api/v1/rankings/convocatorias/{convocatoriaIdTexto}/casos-limite/resolver",
            contenido);

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        await VerificarCodigoErrorAsync(respuesta, codigoEsperado);
    }

    // HU 10.1 (RF-10): Convocatoria inexistente al consultar ventana de revisión retorna 404 CONVOCATORIA_NO_ENCONTRADA.
    [Fact]
    public async Task ResolverCasoLimiteHttp_CuandoConvocatoriaNoExiste_Retorna404ConvocatoriaNoEncontrada()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var r1 = CrearResultado(convocatoriaId, 88.00m, -25);
        var repoRanking = Substitute.For<IRankingConvocatoriaRepository>();
        repoRanking.ListarParaConfirmarPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns([r1]);
        var repoEstado = Substitute.For<IConsultaEstadoEvaluacionesConvocatoriaRepository>();
        repoEstado.ExistenEvaluacionesPendientesOSinConsolidarAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(false);
        var convocatoriaClient = Substitute.For<IConvocatoriaEvaluacionClient>();
        convocatoriaClient.ObtenerVentanaRevisionAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns((VentanaRevisionConvocatoria?)null);

        using var fabrica = CrearFabrica(
            repoRanking: repoRanking,
            repoEstadoEvaluaciones: repoEstado,
            convocatoriaClient: convocatoriaClient);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, UuidV7.Nuevo(), RolCoordinador);

        // Act
        var respuesta = await cliente.PostAsJsonAsync(
            $"/api/v1/rankings/convocatorias/{convocatoriaId}/casos-limite/resolver",
            new
            {
                postulacionesSeleccionadasIds = new[] { r1.PostulacionId },
                justificacion = "Justificación formal válida de desempate en línea de corte."
            });

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await VerificarCodigoErrorAsync(respuesta, ConvocatoriaNoEncontradaException.CodigoError);
    }

    // HU 10.1 (RF-10 / RN-POS-08): Selección fuera del grupo afectado o que excede cupos retorna 422 con el código de negocio correspondiente.
    [Theory]
    [InlineData("FUERA_DE_GRUPO", SeleccionCasoLimiteInvalidaException.CodigoError)]
    [InlineData("EXCEDE_CUPOS", SeleccionCasoLimiteExcedeDisponibilidadException.CodigoError)]
    public async Task ResolverCasoLimiteHttp_ConSeleccionInvalidaOQueExcedeDisponibilidad_Retorna422ConCodigoEsperado(
        string escenario,
        string codigoEsperado)
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var programaId = UuidV7.Nuevo();
        var r1 = CrearResultado(convocatoriaId, 95.00m, -30);
        var r2 = CrearResultado(convocatoriaId, 88.00m, -25);
        var r3 = CrearResultado(convocatoriaId, 88.00m, -20);

        Guid[] seleccion = escenario == "FUERA_DE_GRUPO"
            ? [r1.PostulacionId]
            : [r2.PostulacionId, r3.PostulacionId];

        using var fabrica = CrearFabricaEmpatePorCupo(convocatoriaId, programaId, [r1, r2, r3], cupos: 2);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, UuidV7.Nuevo(), RolCoordinador);

        // Act
        var respuesta = await cliente.PostAsJsonAsync(
            $"/api/v1/rankings/convocatorias/{convocatoriaId}/casos-limite/resolver",
            new
            {
                postulacionesSeleccionadasIds = seleccion,
                justificacion = "Justificación formal válida de desempate en línea de corte."
            });

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await VerificarCodigoErrorAsync(respuesta, codigoEsperado);
    }

    // HU 10.1 (RF-10): Intentar sobrescribir una resolución de caso límite ya registrada retorna 409 CASO_LIMITE_YA_RESUELTO.
    [Fact]
    public async Task ResolverCasoLimiteHttp_CuandoCasoLimiteYaFueResuelto_Retorna409CasoLimiteYaResuelto()
    {
        // Arrange (Escenario donde r2 y r3 ya tienen decisión de desempate registrada)
        var convocatoriaId = UuidV7.Nuevo();
        var programaId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var r1 = CrearResultado(convocatoriaId, 95.00m, -30);
        var r2 = CrearResultado(convocatoriaId, 88.00m, -25);
        var r3 = CrearResultado(convocatoriaId, 88.00m, -20);
        r2.RegistrarDecisionCasoLimite(TipoCasoLimite.EmpatePorCupo, true, "Decisión formal inalterable ya registrada.", _fechaBaseUtc.AddMinutes(-10), coordinadorId);
        r3.RegistrarDecisionCasoLimite(TipoCasoLimite.EmpatePorCupo, false, "Decisión formal inalterable ya registrada.", _fechaBaseUtc.AddMinutes(-10), coordinadorId);

        using var fabrica = CrearFabricaEmpatePorCupo(convocatoriaId, programaId, [r1, r2, r3], cupos: 2);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, coordinadorId, RolCoordinador);

        // Act
        var respuesta = await cliente.PostAsJsonAsync(
            $"/api/v1/rankings/convocatorias/{convocatoriaId}/casos-limite/resolver",
            new
            {
                postulacionesSeleccionadasIds = new[] { r3.PostulacionId },
                justificacion = "Intento posterior de sobrescribir la decisión inalterable ya registrada."
            });

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await VerificarCodigoErrorAsync(respuesta, CasoLimiteYaResueltoException.CodigoError);
    }

    // HU 10.1 (RF-10 / DEC-08): Política fail-closed retorna 503 DEPENDENCIA_NO_DISPONIBLE cuando MS-PRG falla.
    [Fact]
    public async Task ResolverCasoLimiteHttp_CuandoMsPrgNoEstaDisponible_Retorna503DependenciaNoDisponible()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var r1 = CrearResultado(convocatoriaId, 88.00m, -25);
        var repoRanking = Substitute.For<IRankingConvocatoriaRepository>();
        repoRanking.ListarParaConfirmarPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns([r1]);
        var repoEstado = Substitute.For<IConsultaEstadoEvaluacionesConvocatoriaRepository>();
        repoEstado.ExistenEvaluacionesPendientesOSinConsolidarAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(false);
        var disponibilidadClient = Substitute.For<IDisponibilidadRankingClient>();
        disponibilidadClient
            .When(c => c.ObtenerDisponibilidadPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>()))
            .Do(_ => throw new DependenciaNoDisponibleException("MS-PRG"));

        using var fabrica = CrearFabrica(
            repoRanking: repoRanking,
            repoEstadoEvaluaciones: repoEstado,
            convocatoriaClient: CrearStubVentanaCerrada(convocatoriaId),
            disponibilidadClient: disponibilidadClient);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, UuidV7.Nuevo(), RolCoordinador);

        // Act
        var respuesta = await cliente.PostAsJsonAsync(
            $"/api/v1/rankings/convocatorias/{convocatoriaId}/casos-limite/resolver",
            new
            {
                postulacionesSeleccionadasIds = new[] { r1.PostulacionId },
                justificacion = "Justificación formal válida de desempate en línea de corte."
            });

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        await VerificarCodigoErrorAsync(respuesta, DependenciaNoDisponibleException.CodigoError);
    }

    // HU 10.1 (RF-10 / RBAC): Política ResolucionCasosLimiteRanking autoriza a COORDINADOR_PROGRAMA, MIEMBRO_COMITE y DIRECCION y rechaza el resto.
    [Theory]
    [InlineData(RolCoordinador, true)]
    [InlineData(RolMiembroComite, true)]
    [InlineData(RolDireccion, true)]
    [InlineData(RolAdminFinanciero, false)]
    [InlineData(RolPostulante, false)]
    public async Task PoliticaResolucionCasosLimite_EvaluadaPorRol_AplicaMatrizRbacEsperada(
        string rol,
        bool autorizadoEsperado)
    {
        // Arrange
        using var scope = _fabricaBase.Services.CreateScope();
        var proveedorPoliticas = scope.ServiceProvider.GetRequiredService<IAuthorizationPolicyProvider>();
        var servicioAutorizacion = scope.ServiceProvider.GetRequiredService<IAuthorizationService>();
        var politica = await proveedorPoliticas.GetPolicyAsync(PoliticasAutorizacionConsolidacion.ResolucionCasosLimiteRanking);
        var principal = CrearPrincipal(rol);

        // Act
        var resultado = await servicioAutorizacion.AuthorizeAsync(principal, resource: null, politica!);

        // Assert
        politica.Should().NotBeNull();
        resultado.Succeeded.Should().Be(autorizadoEsperado);
    }

    // HU 10.1 (RF-10 / RBAC): Miembro regular de comité sin jefatura activa y roles no autorizados reciben 403 PERMISO_DENEGADO.
    [Theory]
    [InlineData(RolMiembroComite)]
    [InlineData(RolAdminFinanciero)]
    [InlineData(RolPostulante)]
    public async Task ResolverCasoLimiteHttp_ConRolSinPermisoOMiembroSinJefatura_Retorna403PermisoDenegado(string rol)
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var programaId = UuidV7.Nuevo();
        var r1 = CrearResultado(convocatoriaId, 88.00m, -25);
        var r2 = CrearResultado(convocatoriaId, 88.00m, -20);
        var repoJefatura = Substitute.For<IConsultaJefaturaComiteRepository>();
        repoJefatura.EsJefaturaActivaEnConvocatoriaAsync(convocatoriaId, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(false);

        using var fabrica = CrearFabricaEmpatePorCupo(
            convocatoriaId,
            programaId,
            [r1, r2],
            cupos: 1,
            repoJefatura: repoJefatura);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, UuidV7.Nuevo(), rol);

        // Act
        var respuesta = await cliente.PostAsJsonAsync(
            $"/api/v1/rankings/convocatorias/{convocatoriaId}/casos-limite/resolver",
            new
            {
                postulacionesSeleccionadasIds = new[] { r1.PostulacionId },
                justificacion = "Justificación formal válida de al menos diez caracteres."
            });

        // Assert
        await VerificarPermisoDenegadoAsync(respuesta);
    }

    // HU 10.1 (RF-10 / RBAC): Invocar resolución de caso límite sin token de autenticación retorna 401 Unauthorized.
    [Fact]
    public async Task ResolverCasoLimiteHttp_SinTokenDeAutenticacion_Retorna401Unauthorized()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        using var cliente = _fabricaBase.CrearClienteAnonimo();

        // Act
        var respuesta = await cliente.PostAsJsonAsync(
            $"/api/v1/rankings/convocatorias/{convocatoriaId}/casos-limite/resolver",
            new
            {
                postulacionesSeleccionadasIds = new[] { UuidV7.Nuevo() },
                justificacion = "Justificación formal válida de al menos diez caracteres."
            });

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    private WebApplicationFactory<Program> CrearFabrica(
        IConsultaJefaturaComiteRepository? repoJefatura = null,
        IVerificadorConflictoInteresDecisor? verificadorConflicto = null,
        IRankingConvocatoriaRepository? repoRanking = null,
        IConsultaEstadoEvaluacionesConvocatoriaRepository? repoEstadoEvaluaciones = null,
        IConvocatoriaEvaluacionClient? convocatoriaClient = null,
        IDisponibilidadRankingClient? disponibilidadClient = null,
        IProveedorMontoEstimadoBeca? proveedorMonto = null,
        IUnitOfWork? uow = null)
    {
        return _fabricaBase.ConConfiguracion(
            servicios =>
            {
                PostulacionesWebApplicationFactory.ReemplazarServicio(
                    servicios,
                    repoJefatura ?? Substitute.For<IConsultaJefaturaComiteRepository>());
                PostulacionesWebApplicationFactory.ReemplazarServicio(
                    servicios,
                    verificadorConflicto ?? Substitute.For<IVerificadorConflictoInteresDecisor>());
                PostulacionesWebApplicationFactory.ReemplazarServicio(
                    servicios,
                    repoRanking ?? Substitute.For<IRankingConvocatoriaRepository>());
                PostulacionesWebApplicationFactory.ReemplazarServicio(
                    servicios,
                    repoEstadoEvaluaciones ?? Substitute.For<IConsultaEstadoEvaluacionesConvocatoriaRepository>());
                PostulacionesWebApplicationFactory.ReemplazarServicio(
                    servicios,
                    convocatoriaClient ?? Substitute.For<IConvocatoriaEvaluacionClient>());
                PostulacionesWebApplicationFactory.ReemplazarServicio(
                    servicios,
                    disponibilidadClient ?? Substitute.For<IDisponibilidadRankingClient>());
                PostulacionesWebApplicationFactory.ReemplazarServicio(
                    servicios,
                    proveedorMonto ?? Substitute.For<IProveedorMontoEstimadoBeca>());
                PostulacionesWebApplicationFactory.ReemplazarServicio(
                    servicios,
                    uow ?? Substitute.For<IUnitOfWork>());
            },
            new FakeTimeProvider(_fechaBaseUtc));
    }

    private WebApplicationFactory<Program> CrearFabricaEmpatePorCupo(
        Guid convocatoriaId,
        Guid programaId,
        IReadOnlyList<ResultadoConsolidadoRanking> resultados,
        int cupos,
        IConsultaJefaturaComiteRepository? repoJefatura = null,
        IVerificadorConflictoInteresDecisor? verificadorConflicto = null,
        IUnitOfWork? uow = null)
    {
        var repoRanking = Substitute.For<IRankingConvocatoriaRepository>();
        repoRanking.ListarParaConfirmarPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(resultados);

        var repoEstado = Substitute.For<IConsultaEstadoEvaluacionesConvocatoriaRepository>();
        repoEstado.ExistenEvaluacionesPendientesOSinConsolidarAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(false);

        var montos = resultados.ToDictionary(r => r.PostulacionId, _ => 1500.00m);

        return CrearFabrica(
            repoJefatura: repoJefatura,
            verificadorConflicto: verificadorConflicto,
            repoRanking: repoRanking,
            repoEstadoEvaluaciones: repoEstado,
            convocatoriaClient: CrearStubVentanaCerrada(convocatoriaId),
            disponibilidadClient: CrearStubDisponibilidad(convocatoriaId, programaId, cupos, presupuestoBruto: 10000.00m),
            proveedorMonto: CrearStubMontos(convocatoriaId, programaId, montos),
            uow: uow);
    }

    private static ResultadoConsolidadoRanking CrearResultado(
        Guid convocatoriaId,
        decimal puntaje,
        int offsetMinutos)
        => ResultadoConsolidadoRanking.Crear(
            new ResultadoCalculoConsolidacion(
                convocatoriaId: convocatoriaId,
                postulacionId: UuidV7.Nuevo(),
                excepcionEvaluadorUnico: false,
                justificacionEvaluadorUnico: null,
                autorizadorExcepcionId: null,
                cantidadEvaluacionesValidas: 2,
                puntajeConsolidado: puntaje,
                diferenciaEntreEvaluadores: 4.00m,
                umbralDiscrepanciaAplicado: 20.00m,
                alertaDiscrepancia: false),
            _fechaBaseUtc.AddMinutes(offsetMinutos),
            UuidV7.Nuevo());

    private static IConvocatoriaEvaluacionClient CrearStubVentanaCerrada(Guid convocatoriaId)
    {
        var cliente = Substitute.For<IConvocatoriaEvaluacionClient>();
        cliente.ObtenerVentanaRevisionAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(new VentanaRevisionConvocatoria(
                convocatoriaId,
                EstadoConvocatoriaExterna.Cerrada,
                _fechaBaseUtc.AddDays(-10),
                _fechaBaseUtc.AddMinutes(-5)));
        return cliente;
    }

    private static IDisponibilidadRankingClient CrearStubDisponibilidad(
        Guid convocatoriaId,
        Guid programaId,
        int cupos,
        decimal presupuestoBruto)
    {
        var cliente = Substitute.For<IDisponibilidadRankingClient>();
        cliente.ObtenerDisponibilidadPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(new DisponibilidadProgramaRanking(
                convocatoriaId,
                programaId,
                cuposAsignadosConvocatoria: cupos,
                cuposDisponiblesPrograma: cupos,
                presupuestoDisponibleBruto: presupuestoBruto,
                presupuestoComprometidoRenovaciones: 0.00m,
                moneda: "USD"));
        return cliente;
    }

    private static IProveedorMontoEstimadoBeca CrearStubMontos(
        Guid convocatoriaId,
        Guid programaId,
        IReadOnlyDictionary<Guid, decimal> montos)
    {
        var proveedor = Substitute.For<IProveedorMontoEstimadoBeca>();
        proveedor.ObtenerMontosEstimadosPorPostulacionAsync(
                convocatoriaId,
                programaId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>())
            .Returns(montos);
        return proveedor;
    }

    private static ClaimsPrincipal CrearPrincipal(string rol)
        => new(new ClaimsIdentity(
            [
                new Claim("sub", UuidV7.Nuevo().ToString()),
                new Claim("roles", rol)
            ],
            authenticationType: PostulacionesWebApplicationFactory.EsquemaAutenticacionPrueba,
            nameType: "sub",
            roleType: "roles"));

    private static async Task VerificarCodigoErrorAsync(HttpResponseMessage respuesta, string codigoEsperado)
    {
        using var documento = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        documento.RootElement.GetProperty("codigo").GetString().Should().Be(codigoEsperado);
    }

    private static async Task VerificarPermisoDenegadoAsync(HttpResponseMessage respuesta)
    {
        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        using var documento = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        documento.RootElement.GetProperty("status").GetInt32().Should().Be((int)HttpStatusCode.Forbidden);
        documento.RootElement.GetProperty("codigo").GetString()
            .Should().Be(ManejadorResultadoAutorizacionRubricas.CodigoPermisoDenegado);
    }
}
