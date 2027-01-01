using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Plataforma.Api.Controllers.v1;
using Ascenso.Plataforma.Api.Seguridad;
using Ascenso.Plataforma.Application.Auditoria.Interfaces;
using Ascenso.Plataforma.Application.Calendario.DTOs;
using Ascenso.Plataforma.Domain.Calendario.Agregados;
using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Domain.Rbac.Servicios;
using Ascenso.Plataforma.IntegrationTests.Compartido;
using Ascenso.Plataforma.IntegrationTests.Persistencia;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace Ascenso.Plataforma.IntegrationTests.Controllers;

[Collection(ColeccionPostgreSql.Nombre)]
public sealed class PeriodosAcademicosControllerTests
{
    private static readonly DateTimeOffset _ahoraUtc = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid _actorDireccionId = Guid.Parse("01950000-0000-7000-8000-000000003811");
    private static readonly Guid _actorLecturaId = Guid.Parse("01950000-0000-7000-8000-000000003812");

    private readonly PostgreSqlFixture _pgFixture;

    public PeriodosAcademicosControllerTests(PostgreSqlFixture pgFixture)
    {
        _pgFixture = pgFixture;
    }

    [Fact]
    public async Task FlujoCompleto_CrearConSolapamientoEditarEliminarYConsultarOrdenado_RetornaCodigosEsperados()
    {
        await LimpiarPeriodosAsync();
        var publicadorAuditoria = Substitute.For<IPublicadorAuditoria>();
        var publicadorEventos = Substitute.For<IPublicadorEventosPlataforma>();

        var verificador = Substitute.For<IVerificadorUsoPeriodoAcademico>();
        verificador.TieneRegistrosAsociadosAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(false);
        using var fabrica = CrearFabrica(publicadorAuditoria, publicadorEventos, verificador);
        using var clienteAdmin = CrearClienteGestionCon2Fa(fabrica);
        using var clienteLectura = PlataformaWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            _actorLecturaId,
            roles: [CatalogoRbacSistema.RolAuditorInterno]);

        var respP1 = await clienteAdmin.PostAsJsonAsync(
            "/api/v1/periodos-academicos",
            new CrearPeriodoAcademicoRequest(
                "2026-1",
                "Primer Semestre 2026",
                1,
                new DateOnly(2026, 1, 15),
                new DateOnly(2026, 7, 15)));
        respP1.StatusCode.Should().Be(HttpStatusCode.Created);
        var p1 = await respP1.Content.ReadFromJsonAsync<PeriodoAcademicoDto>();
        p1!.Estado.Should().Be("PROGRAMADO");
        p1.EsActual.Should().BeFalse();

        var respP2 = await clienteAdmin.PostAsJsonAsync(
            "/api/v1/periodos-academicos",
            new CrearPeriodoAcademicoRequest(
                "  2026-2 ",
                "Segundo Semestre 2026",
                2,
                new DateOnly(2026, 6, 20),
                new DateOnly(2026, 12, 15)));
        respP2.StatusCode.Should().Be(HttpStatusCode.Created);
        var p2 = await respP2.Content.ReadFromJsonAsync<PeriodoAcademicoDto>();
        p2!.Codigo.Should().Be("2026-2");

        var respLista = await clienteLectura.GetAsync("/api/v1/periodos-academicos");
        respLista.StatusCode.Should().Be(HttpStatusCode.OK);
        var lista = await respLista.Content.ReadFromJsonAsync<IReadOnlyList<PeriodoAcademicoDto>>();
        lista!.Select(p => p.Codigo).Should().Equal("2026-1", "2026-2");

        var respEditar = await clienteAdmin.PutAsJsonAsync(
            $"/api/v1/periodos-academicos/{p2.Id}",
            new ActualizarPeriodoAcademicoRequest(
                "2026-II",
                "Segundo Semestre 2026 Editado",
                2,
                new DateOnly(2026, 6, 25),
                new DateOnly(2026, 12, 20),
                null,
                Version: 1));
        respEditar.StatusCode.Should().Be(HttpStatusCode.OK);
        var p2Editado = await respEditar.Content.ReadFromJsonAsync<PeriodoAcademicoDto>();
        p2Editado!.Codigo.Should().Be("2026-II");
        p2Editado.Version.Should().Be(2);

        var respConflicto = await clienteAdmin.PutAsJsonAsync(
            $"/api/v1/periodos-academicos/{p2.Id}",
            new ActualizarPeriodoAcademicoRequest(
                "2026-II",
                "Obsoleto",
                2,
                new DateOnly(2026, 6, 25),
                new DateOnly(2026, 12, 22),
                null,
                Version: 1));
        respConflicto.StatusCode.Should().Be(HttpStatusCode.Conflict);
        using (var doc = JsonDocument.Parse(await respConflicto.Content.ReadAsStringAsync()))
        {
            doc.RootElement.GetProperty("codigo").GetString().Should().Be("CONCURRENCY_CONFLICT");
        }

        var respEliminar = await clienteAdmin.DeleteAsync($"/api/v1/periodos-academicos/{p2.Id}");
        respEliminar.StatusCode.Should().Be(HttpStatusCode.NoContent);
        await verificador.Received(1).TieneRegistrosAsociadosAsync(p2.Id, Arg.Any<CancellationToken>());

        var respObtenerEliminado = await clienteLectura.GetAsync($"/api/v1/periodos-academicos/{p2.Id}");
        respObtenerEliminado.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ActualizarYEliminar_PeriodoVigenteYFinalizado_AplicaMutabilidadYContratosInternos()
    {
        await LimpiarPeriodosAsync();
        var pFinalizadoId = UuidV7.Nuevo(_ahoraUtc);
        var pVigenteId = UuidV7.Nuevo(_ahoraUtc.AddSeconds(1));

        await using (var ctx = _pgFixture.CrearContexto())
        {
            var finalizado = PeriodoAcademico.Crear(
                pFinalizadoId,
                "2025-2",
                "Segundo Semestre 2025",
                1,
                new DateOnly(2025, 7, 1),
                new DateOnly(2025, 12, 20),
                _ahoraUtc,
                _actorDireccionId);
            finalizado.MarcarComoVigente(_ahoraUtc.AddMinutes(1), _actorDireccionId);
            finalizado.MarcarComoFinalizado(_ahoraUtc.AddMinutes(2), _actorDireccionId);

            var vigente = PeriodoAcademico.Crear(
                pVigenteId,
                "2026-1",
                "Primer Semestre 2026",
                2,
                new DateOnly(2026, 1, 15),
                new DateOnly(2026, 7, 15),
                _ahoraUtc,
                _actorDireccionId);
            vigente.MarcarComoVigente(_ahoraUtc.AddMinutes(3), _actorDireccionId);

            ctx.PeriodosAcademicos.AddRange(finalizado, vigente);
            await ctx.GuardarCambiosAsync();
        }

        using var fabrica = CrearFabrica();
        using var clienteAdmin = CrearClienteGestionCon2Fa(fabrica);
        using var clienteInterno = CrearClienteServicioInterno(fabrica);

        // Extensión sin motivo -> 400 MOTIVO_EXTENSION_REQUERIDO
        var respSinMotivo = await clienteAdmin.PutAsJsonAsync(
            $"/api/v1/periodos-academicos/{pVigenteId}",
            new ActualizarPeriodoAcademicoRequest(
                "2026-1",
                "Primer Semestre 2026",
                2,
                new DateOnly(2026, 1, 15),
                new DateOnly(2026, 8, 15),
                null,
                Version: 2));
        respSinMotivo.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        using (var doc = JsonDocument.Parse(await respSinMotivo.Content.ReadAsStringAsync()))
        {
            doc.RootElement.GetProperty("codigo").GetString().Should().Be("MOTIVO_EXTENSION_REQUERIDO");
        }

        // Extensión auditada válida en VIGENTE
        var respExtension = await clienteAdmin.PutAsJsonAsync(
            $"/api/v1/periodos-academicos/{pVigenteId}",
            new ActualizarPeriodoAcademicoRequest(
                "2026-1",
                "Primer Semestre 2026",
                2,
                new DateOnly(2026, 1, 15),
                new DateOnly(2026, 8, 15),
                "Retraso de cierre en universidad aliada",
                Version: 2));
        respExtension.StatusCode.Should().Be(HttpStatusCode.OK);

        // Edición de FINALIZADO -> 409 PERIODO_INMUTABLE
        var respFinalizado = await clienteAdmin.PutAsJsonAsync(
            $"/api/v1/periodos-academicos/{pFinalizadoId}",
            new ActualizarPeriodoAcademicoRequest(
                "2025-2",
                "Cambio ilegal",
                1,
                new DateOnly(2025, 7, 1),
                new DateOnly(2025, 12, 25),
                "Intento",
                Version: 3));
        respFinalizado.StatusCode.Should().Be(HttpStatusCode.Conflict);
        using (var doc = JsonDocument.Parse(await respFinalizado.Content.ReadAsStringAsync()))
        {
            doc.RootElement.GetProperty("codigo").GetString().Should().Be("PERIODO_INMUTABLE");
        }

        // Eliminación de VIGENTE -> 409 PERIODO_EN_USO
        var respEliminarVigente = await clienteAdmin.DeleteAsync($"/api/v1/periodos-academicos/{pVigenteId}");
        respEliminarVigente.StatusCode.Should().Be(HttpStatusCode.Conflict);
        using (var doc = JsonDocument.Parse(await respEliminarVigente.Content.ReadAsStringAsync()))
        {
            doc.RootElement.GetProperty("codigo").GetString().Should().Be("PERIODO_EN_USO");
        }

        // Contrato interno por ID (compatible con MS-PRG)
        var respInternoPorId = await clienteInterno.GetAsync($"/internal/v1/periodos-academicos/{pVigenteId}");
        respInternoPorId.StatusCode.Should().Be(HttpStatusCode.OK);
        using (var doc = JsonDocument.Parse(await respInternoPorId.Content.ReadAsStringAsync()))
        {
            doc.RootElement.GetProperty("id").GetGuid().Should().Be(pVigenteId);
            doc.RootElement.GetProperty("periodoAcademicoId").GetGuid().Should().Be(pVigenteId);
            doc.RootElement.GetProperty("codigo").GetString().Should().Be("2026-1");
            doc.RootElement.GetProperty("nombre").GetString().Should().Be("Primer Semestre 2026");
            doc.RootElement.GetProperty("estado").GetString().Should().Be("VIGENTE");
            doc.RootElement.GetProperty("esActual").GetBoolean().Should().BeTrue();
            doc.RootElement.GetProperty("fechaInicio").GetString().Should().Be("2026-01-15");
            doc.RootElement.GetProperty("fechaFin").GetString().Should().Be("2026-08-15");
        }

        // Contrato interno /actual (compatible con MS-POS y MS-BEC)
        var respInternoActual = await clienteInterno.GetAsync("/internal/v1/periodos-academicos/actual");
        respInternoActual.StatusCode.Should().Be(HttpStatusCode.OK);
        var actual = await respInternoActual.Content.ReadFromJsonAsync<PeriodoAcademicoInternoDto>();
        actual!.Id.Should().Be(pVigenteId);
        actual.Estado.Should().Be("VIGENTE");
    }

    [Fact]
    public async Task Crear_SinPermisoCalendarioGestionar_Retorna403Forbidden()
    {
        await LimpiarPeriodosAsync();
        using var fabrica = CrearFabrica();

        using var clienteSinPermiso = PlataformaWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            _actorLecturaId,
            roles: [CatalogoRbacSistema.RolMiembroComite],
            claimsAdicionales: [new KeyValuePair<string, string>("amr", "otp")]);

        var respSinPermiso = await clienteSinPermiso.PostAsJsonAsync(
            "/api/v1/periodos-academicos",
            new CrearPeriodoAcademicoRequest(
                "2026-1",
                "Sin permiso",
                1,
                new DateOnly(2026, 1, 15),
                new DateOnly(2026, 7, 15)));

        respSinPermiso.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Crear_SinSegundoFactor2Fa_Retorna401SegundoFactorRequerido()
    {
        await LimpiarPeriodosAsync();
        using var fabrica = CrearFabrica();

        using var clienteSin2Fa = PlataformaWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            _actorDireccionId,
            roles: [CatalogoRbacSistema.RolDireccion],
            permisos: [CatalogoRbacSistema.PermisoCalendarioGestionar]);

        var respSin2Fa = await clienteSin2Fa.PostAsJsonAsync(
            "/api/v1/periodos-academicos",
            new CrearPeriodoAcademicoRequest(
                "2026-1",
                "Sin 2FA",
                1,
                new DateOnly(2026, 1, 15),
                new DateOnly(2026, 7, 15)));

        respSin2Fa.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        using var doc = JsonDocument.Parse(await respSin2Fa.Content.ReadAsStringAsync());
        doc.RootElement.GetProperty("codigo").GetString().Should().Be("SEGUNDO_FACTOR_REQUERIDO");
    }

    [Fact]
    public async Task Crear_ConCodigoDuplicadoSecuenciaDuplicadaOFechasInvalidas_RetornaErroresEspecificos()
    {
        await LimpiarPeriodosAsync();
        using var fabrica = CrearFabrica();
        using var clienteAdmin = CrearClienteGestionCon2Fa(fabrica);

        var respBase = await clienteAdmin.PostAsJsonAsync(
            "/api/v1/periodos-academicos",
            new CrearPeriodoAcademicoRequest(
                "2026-1",
                "Primer Semestre 2026",
                1,
                new DateOnly(2026, 1, 15),
                new DateOnly(2026, 7, 15)));
        respBase.StatusCode.Should().Be(HttpStatusCode.Created);

        var respCodigoDuplicado = await clienteAdmin.PostAsJsonAsync(
            "/api/v1/periodos-academicos",
            new CrearPeriodoAcademicoRequest(
                " 2026-1 ",
                "Duplicado",
                2,
                new DateOnly(2026, 8, 1),
                new DateOnly(2026, 12, 15)));
        respCodigoDuplicado.StatusCode.Should().Be(HttpStatusCode.Conflict);
        using (var doc = JsonDocument.Parse(await respCodigoDuplicado.Content.ReadAsStringAsync()))
        {
            doc.RootElement.GetProperty("codigo").GetString().Should().Be("CODIGO_PERIODO_DUPLICADO");
        }

        var respSecuenciaDuplicada = await clienteAdmin.PostAsJsonAsync(
            "/api/v1/periodos-academicos",
            new CrearPeriodoAcademicoRequest(
                "2026-2",
                "Secuencia duplicada",
                1,
                new DateOnly(2026, 8, 1),
                new DateOnly(2026, 12, 15)));
        respSecuenciaDuplicada.StatusCode.Should().Be(HttpStatusCode.Conflict);
        using (var doc = JsonDocument.Parse(await respSecuenciaDuplicada.Content.ReadAsStringAsync()))
        {
            doc.RootElement.GetProperty("codigo").GetString().Should().Be("ORDEN_SECUENCIA_PERIODO_DUPLICADO");
        }

        var respFechasInvalidas = await clienteAdmin.PostAsJsonAsync(
            "/api/v1/periodos-academicos",
            new CrearPeriodoAcademicoRequest(
                "2026-3",
                "Rango inválido",
                3,
                new DateOnly(2026, 8, 1),
                new DateOnly(2026, 8, 1)));
        respFechasInvalidas.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        using (var doc = JsonDocument.Parse(await respFechasInvalidas.Content.ReadAsStringAsync()))
        {
            doc.RootElement.GetProperty("codigo").GetString().Should().Be("RANGO_FECHAS_PERIODO_INVALIDO");
        }
    }

    [Fact]
    public async Task Eliminar_SinServiciosDeVerificacionConfigurados_Retorna503YConservaPeriodo()
    {
        await LimpiarPeriodosAsync();
        using var fabrica = CrearFabrica();
        using var cliente = CrearClienteGestionCon2Fa(fabrica);
        var alta = await cliente.PostAsJsonAsync("/api/v1/periodos-academicos",
            new CrearPeriodoAcademicoRequest("2027-1", "Periodo de prueba", 1,
                new DateOnly(2027, 1, 1), new DateOnly(2027, 6, 30)));
        alta.StatusCode.Should().Be(HttpStatusCode.Created);
        var periodo = await alta.Content.ReadFromJsonAsync<PeriodoAcademicoDto>();
        var ruta = $"/api/v1/periodos-academicos/{periodo!.Id}";

        (await cliente.DeleteAsync(ruta)).StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await cliente.GetAsync(ruta)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Eliminar_ProgramadoReportadoEnUsoExterno_Retorna409PeriodoEnUso()
    {
        await LimpiarPeriodosAsync();
        var verificador = Substitute.For<IVerificadorUsoPeriodoAcademico>();
        verificador.TieneRegistrosAsociadosAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(true);

        using var fabrica = CrearFabrica(verificadorUso: verificador);
        using var clienteAdmin = CrearClienteGestionCon2Fa(fabrica);

        var respCrear = await clienteAdmin.PostAsJsonAsync(
            "/api/v1/periodos-academicos",
            new CrearPeriodoAcademicoRequest(
                "2026-2",
                "Con convocatoria vinculada",
                2,
                new DateOnly(2026, 6, 20),
                new DateOnly(2026, 12, 15)));
        var creado = await respCrear.Content.ReadFromJsonAsync<PeriodoAcademicoDto>();

        var respEliminar = await clienteAdmin.DeleteAsync($"/api/v1/periodos-academicos/{creado!.Id}");

        respEliminar.StatusCode.Should().Be(HttpStatusCode.Conflict);
        using var doc = JsonDocument.Parse(await respEliminar.Content.ReadAsStringAsync());
        doc.RootElement.GetProperty("codigo").GetString().Should().Be("PERIODO_EN_USO");
    }

    [Fact]
    public async Task ListarYContratosInternos_ConFiltroEstadoYRecursosInexistentes_RespondeCodigosEsperados()
    {
        await LimpiarPeriodosAsync();
        using var fabrica = CrearFabrica();
        using var clienteLectura = PlataformaWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            _actorLecturaId,
            roles: [CatalogoRbacSistema.RolAuditorInterno]);
        using var clienteInterno = CrearClienteServicioInterno(fabrica);

        var respEstadoInvalido = await clienteLectura.GetAsync("/api/v1/periodos-academicos?estado=NO_EXISTE");
        respEstadoInvalido.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var respInternoActualSinVigente = await clienteInterno.GetAsync("/internal/v1/periodos-academicos/actual");
        respInternoActualSinVigente.StatusCode.Should().Be(HttpStatusCode.NotFound);

        var respInternoInexistente = await clienteInterno.GetAsync(
            $"/internal/v1/periodos-academicos/{Guid.Parse("01950000-0000-7000-8000-000000009999")}");
        respInternoInexistente.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ContratoInterno_ConAutenticacionPorDefecto_RechazaPeticionAnonima401()
    {
        await LimpiarPeriodosAsync();
        using var fabrica = CrearFabrica();
        using var clienteAnonimo = fabrica.CreateClient();

        var resp = await clienteAnonimo.GetAsync("/internal/v1/periodos-academicos/actual");

        resp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ContratoInterno_ConAutenticacionExigida_RechazaPeticionAnonima401()
    {
        await LimpiarPeriodosAsync();
        using var fabrica = CrearFabrica(exigirAuthInternos: true);
        using var clienteAnonimo = fabrica.CreateClient();

        var resp = await clienteAnonimo.GetAsync("/internal/v1/periodos-academicos/actual");

        resp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // RF-38 (Contrato S2S): GET /internal/v1/periodos-academicos/{id} soporta periodos PROGRAMADO (esActual == false) con id == periodoAcademicoId.
    [Fact]
    public async Task ObtenerPorIdInterno_PeriodoProgramadoNoActual_Retorna200ConContratoCompleto()
    {
        // Arrange
        await LimpiarPeriodosAsync();
        var periodoProgramadoId = UuidV7.Nuevo(_ahoraUtc);

        await using (var ctx = _pgFixture.CrearContexto())
        {
            var programado = PeriodoAcademico.Crear(
                periodoProgramadoId,
                "2027-1",
                "Primer Semestre 2027",
                1,
                new DateOnly(2027, 1, 15),
                new DateOnly(2027, 6, 30),
                _ahoraUtc,
                _actorDireccionId);

            ctx.PeriodosAcademicos.Add(programado);
            await ctx.GuardarCambiosAsync();
        }

        using var fabrica = CrearFabrica();
        using var clienteInterno = CrearClienteServicioInterno(fabrica);

        // Act
        var resp = await clienteInterno.GetAsync($"/internal/v1/periodos-academicos/{periodoProgramadoId}");

        // Assert
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
        doc.RootElement.GetProperty("id").GetGuid().Should().Be(periodoProgramadoId);
        doc.RootElement.GetProperty("periodoAcademicoId").GetGuid().Should().Be(periodoProgramadoId);
        doc.RootElement.GetProperty("codigo").GetString().Should().Be("2027-1");
        doc.RootElement.GetProperty("nombre").GetString().Should().Be("Primer Semestre 2027");
        doc.RootElement.GetProperty("ordenSecuencia").GetInt32().Should().Be(1);
        doc.RootElement.GetProperty("fechaInicio").GetString().Should().Be("2027-01-15");
        doc.RootElement.GetProperty("fechaFin").GetString().Should().Be("2027-06-30");
        doc.RootElement.GetProperty("estado").GetString().Should().Be("PROGRAMADO");
        doc.RootElement.GetProperty("esActual").GetBoolean().Should().BeFalse();
    }

    // RF-38 (Contrato S2S): GET /internal/v1/periodos-academicos/{id} sin token responde 401 Unauthorized.
    [Fact]
    public async Task ObtenerPorIdInterno_SinToken_Retorna401Unauthorized()
    {
        // Arrange
        await LimpiarPeriodosAsync();
        var periodoId = UuidV7.Nuevo(_ahoraUtc);
        using var fabrica = CrearFabrica();
        using var clienteAnonimo = fabrica.CreateClient();

        // Act
        var resp = await clienteAnonimo.GetAsync($"/internal/v1/periodos-academicos/{periodoId}");

        // Assert
        resp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // RF-38 (Contrato S2S): Política ServicioInterno con ClientesInternosPermitidos rechaza clientes no permitidos (403) y acepta ms-bec-internal (200) en /{id} y /actual.
    [Fact]
    public async Task ContratosInternos_ConClientesInternosPermitidos_Rechaza403AAjenoYAcepta200AMsBecInternal()
    {
        // Arrange
        await LimpiarPeriodosAsync();
        var periodoVigenteId = UuidV7.Nuevo(_ahoraUtc);

        await using (var ctx = _pgFixture.CrearContexto())
        {
            var vigente = PeriodoAcademico.Crear(
                periodoVigenteId,
                "2026-2",
                "Segundo Semestre 2026",
                1,
                new DateOnly(2026, 7, 1),
                new DateOnly(2026, 12, 20),
                _ahoraUtc,
                _actorDireccionId);
            vigente.MarcarComoVigente(_ahoraUtc.AddMinutes(1), _actorDireccionId);

            ctx.PeriodosAcademicos.Add(vigente);
            await ctx.GuardarCambiosAsync();
        }

        using var fabrica = CrearFabrica(
            exigirAuthInternos: true,
            clientesInternosPermitidos: ["ms-bec-internal"]);
        using var clienteNoPermitido = PlataformaWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            Guid.Parse("01950000-0000-7000-8000-000000009902"),
            claimsAdicionales: [new KeyValuePair<string, string>("client_id", "ms-externo-no-autorizado")]);
        using var clienteBecPermitido = PlataformaWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            Guid.Parse("01950000-0000-7000-8000-000000009903"),
            claimsAdicionales: [new KeyValuePair<string, string>("client_id", "ms-bec-internal")]);

        // Act
        var respAjenoPorId = await clienteNoPermitido.GetAsync($"/internal/v1/periodos-academicos/{periodoVigenteId}");
        var respAjenoActual = await clienteNoPermitido.GetAsync("/internal/v1/periodos-academicos/actual");
        var respPermitidoPorId = await clienteBecPermitido.GetAsync($"/internal/v1/periodos-academicos/{periodoVigenteId}");
        var respPermitidoActual = await clienteBecPermitido.GetAsync("/internal/v1/periodos-academicos/actual");

        // Assert
        respAjenoPorId.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        respAjenoActual.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        respPermitidoPorId.StatusCode.Should().Be(HttpStatusCode.OK);
        respPermitidoActual.StatusCode.Should().Be(HttpStatusCode.OK);

        var dtoPorId = await respPermitidoPorId.Content.ReadFromJsonAsync<PeriodoAcademicoInternoDto>();
        dtoPorId!.Id.Should().Be(periodoVigenteId);
        dtoPorId.PeriodoAcademicoId.Should().Be(periodoVigenteId);
        dtoPorId.Estado.Should().Be("VIGENTE");

        var dtoActual = await respPermitidoActual.Content.ReadFromJsonAsync<PeriodoAcademicoInternoDto>();
        dtoActual!.Id.Should().Be(periodoVigenteId);
        dtoActual.EsActual.Should().BeTrue();
    }

    // RF-38 (Seguridad S2S fail-closed): con ClientesInternosPermitidos vacío rechaza 403 a JWTs de POSTULANTE/BECARIO; con allowlist responde 200 al S2S permitido.
    [Theory]
    [InlineData(CatalogoRbacSistema.RolPostulante)]
    [InlineData(CatalogoRbacSistema.RolBecario)]
    public async Task ContratosInternos_ConClientesInternosPermitidosVacio_Rechaza403AUsuarioFinal(string rolExterno)
    {
        // Arrange
        await LimpiarPeriodosAsync();
        using var fabricaListaVacia = CrearFabrica(
            exigirAuthInternos: true,
            clientesInternosPermitidos: []);
        using var clienteUsuarioFinal = PlataformaWebApplicationFactory.CrearClienteConClaims(
            fabricaListaVacia,
            Guid.Parse("01950000-0000-7000-8000-000000009904"),
            roles: [rolExterno],
            claimsAdicionales: [new KeyValuePair<string, string>("azp", "ascenso-web")]);

        // Act
        var respActual = await clienteUsuarioFinal.GetAsync("/internal/v1/periodos-academicos/actual");

        // Assert
        respActual.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    // RF-38 (Contrato S2S): GET /internal/v1/periodos-academicos/{Guid.Empty} responde 400 Bad Request ProblemDetails sin consultar PostgreSQL.
    [Fact]
    public async Task ObtenerPorIdInterno_ConGuidVacio_Retorna400ProblemDetails()
    {
        // Arrange
        await LimpiarPeriodosAsync();
        using var fabrica = CrearFabrica();
        using var clienteInterno = CrearClienteServicioInterno(fabrica);

        // Act
        var resp = await clienteInterno.GetAsync($"/internal/v1/periodos-academicos/{Guid.Empty}");

        // Assert
        resp.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        resp.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
        using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
        doc.RootElement.GetProperty("status").GetInt32().Should().Be(400);
        doc.RootElement.GetProperty("codigo").GetString().Should().Be("SOLICITUD_INVALIDA");
    }

    [Fact]
    public async Task EstadoActivacion_ConAlertaPreventivaYSinAlerta_NoMutaElPeriodoVigente()
    {
        await LimpiarPeriodosAsync();
        var idSaliente = UuidV7.Nuevo(_ahoraUtc);
        var idEntrante = UuidV7.Nuevo(_ahoraUtc.AddSeconds(1));

        await using (var ctx = _pgFixture.CrearContexto())
        {
            var p1 = PeriodoAcademico.Crear(
                idSaliente,
                "2026-1",
                "Primer Semestre 2026",
                1,
                new DateOnly(2026, 1, 15),
                new DateOnly(2026, 7, 15),
                _ahoraUtc,
                _actorDireccionId);
            p1.MarcarComoVigente(_ahoraUtc.AddMinutes(1), _actorDireccionId);

            var p2 = PeriodoAcademico.Crear(
                idEntrante,
                "2026-2",
                "Segundo Semestre 2026",
                2,
                new DateOnly(2026, 12, 15),
                new DateOnly(2027, 5, 15),
                _ahoraUtc,
                _actorDireccionId);

            ctx.PeriodosAcademicos.AddRange(p1, p2);
            await ctx.GuardarCambiosAsync();
        }

        // Con fecha local 2026-12-20 (>= 2026-12-15) -> alerta preventiva activa (5 días)
        using (var fabricaAlerta = CrearFabrica())
        using (var clienteAlerta = CrearClienteActivacionCon2Fa(fabricaAlerta))
        {
            var resp = await clienteAlerta.GetAsync("/api/v1/periodos-academicos/estado-activacion");
            resp.StatusCode.Should().Be(HttpStatusCode.OK);
            var dto = await resp.Content.ReadFromJsonAsync<EstadoActivacionCalendarioDto>();

            dto!.RequiereAlertaPreventiva.Should().BeTrue();
            dto.DiasTranscurridosDesdeFechaInicio.Should().Be(5);
            dto.FechaReferenciaServidor.Should().Be(new DateOnly(2026, 12, 20));
            dto.PeriodoVigenteActual!.Codigo.Should().Be("2026-1");
            dto.SiguientePeriodoProgramado!.Codigo.Should().Be("2026-2");
        }

        // Confirmar que la consulta no mutó ningún estado
        await using (var ctxVerificacion = _pgFixture.CrearContexto())
        {
            var p1Actual = await ctxVerificacion.PeriodosAcademicos.SingleAsync(p => p.Id == idSaliente);
            var p2Actual = await ctxVerificacion.PeriodosAcademicos.SingleAsync(p => p.Id == idEntrante);
            p1Actual.EsActual.Should().BeTrue();
            p2Actual.EsActual.Should().BeFalse();
        }

        // Con fecha local 2026-12-14 (antes de 2026-12-15) -> sin alerta preventiva
        using (var fabricaSinAlerta = CrearFabrica(relojUtc: new DateTimeOffset(2026, 12, 15, 3, 59, 59, TimeSpan.Zero)))
        using (var clienteSinAlerta = CrearClienteActivacionCon2Fa(fabricaSinAlerta))
        {
            var resp = await clienteSinAlerta.GetAsync("/api/v1/periodos-academicos/estado-activacion");
            resp.StatusCode.Should().Be(HttpStatusCode.OK);
            var dto = await resp.Content.ReadFromJsonAsync<EstadoActivacionCalendarioDto>();

            dto!.RequiereAlertaPreventiva.Should().BeFalse();
            dto.DiasTranscurridosDesdeFechaInicio.Should().Be(0);
            dto.FechaReferenciaServidor.Should().Be(new DateOnly(2026, 12, 14));
        }
    }

    [Fact]
    public async Task ActivarPeriodo_FlujoCompleto_RotaActualPreservaHistoricoYPublicaEventos()
    {
        await LimpiarPeriodosAsync();
        var idHistorico = UuidV7.Nuevo(_ahoraUtc);
        var idSaliente = UuidV7.Nuevo(_ahoraUtc.AddSeconds(2));
        var idEntrante = UuidV7.Nuevo(_ahoraUtc.AddSeconds(1)); // Id entrante < Id saliente
        var idFuturo = UuidV7.Nuevo(_ahoraUtc.AddSeconds(3));

        await using (var ctx = _pgFixture.CrearContexto())
        {
            var historico = PeriodoAcademico.Crear(
                idHistorico,
                "2025-2",
                "Segundo Semestre 2025",
                1,
                new DateOnly(2025, 7, 1),
                new DateOnly(2025, 12, 15),
                _ahoraUtc,
                _actorDireccionId);
            historico.MarcarComoVigente(_ahoraUtc.AddMinutes(1), _actorDireccionId);
            historico.MarcarComoFinalizado(_ahoraUtc.AddMinutes(2), _actorDireccionId);

            var saliente = PeriodoAcademico.Crear(
                idSaliente,
                "2026-1",
                "Primer Semestre 2026",
                2,
                new DateOnly(2026, 1, 15),
                new DateOnly(2026, 7, 15),
                _ahoraUtc,
                _actorDireccionId);
            saliente.MarcarComoVigente(_ahoraUtc.AddMinutes(3), _actorDireccionId);

            var entrante = PeriodoAcademico.Crear(
                idEntrante,
                "2026-2",
                "Segundo Semestre 2026",
                3,
                new DateOnly(2026, 6, 20),
                new DateOnly(2026, 12, 15),
                _ahoraUtc,
                _actorDireccionId);

            var futuro = PeriodoAcademico.Crear(
                idFuturo,
                "2027-1",
                "Primer Semestre 2027",
                4,
                new DateOnly(2027, 1, 15),
                new DateOnly(2027, 7, 15),
                _ahoraUtc,
                _actorDireccionId);

            ctx.PeriodosAcademicos.AddRange(historico, saliente, entrante, futuro);
            await ctx.GuardarCambiosAsync();
        }

        var publicadorAuditoria = Substitute.For<IPublicadorAuditoria>();
        var publicadorEventos = Substitute.For<IPublicadorEventosPlataforma>();

        using var fabrica = CrearFabrica(publicadorAuditoria, publicadorEventos);
        using var clienteDireccion = CrearClienteActivacionCon2Fa(fabrica);
        using var clienteInterno = CrearClienteServicioInterno(fabrica);

        // Confirmación explícita requerida -> 400
        var respSinConfirmar = await clienteDireccion.PostAsJsonAsync(
            $"/api/v1/periodos-academicos/{idEntrante}/activar",
            new ActivarPeriodoAcademicoRequest(false, VersionEntrante: 1, VersionSaliente: 2));
        respSinConfirmar.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        using (var doc = JsonDocument.Parse(await respSinConfirmar.Content.ReadAsStringAsync()))
        {
            doc.RootElement.GetProperty("codigo").GetString().Should().Be("CONFIRMACION_ACTIVACION_REQUERIDA");
        }

        // Reactivar FINALIZADO -> 409 TRANSICION_INVALIDA
        var respHistorico = await clienteDireccion.PostAsJsonAsync(
            $"/api/v1/periodos-academicos/{idHistorico}/activar",
            new ActivarPeriodoAcademicoRequest(true, VersionEntrante: 3, VersionSaliente: 2));
        respHistorico.StatusCode.Should().Be(HttpStatusCode.Conflict);
        using (var doc = JsonDocument.Parse(await respHistorico.Content.ReadAsStringAsync()))
        {
            doc.RootElement.GetProperty("codigo").GetString().Should().Be("TRANSICION_INVALIDA");
        }

        // Salto de secuencia -> 409 TRANSICION_INVALIDA
        var respSalto = await clienteDireccion.PostAsJsonAsync(
            $"/api/v1/periodos-academicos/{idFuturo}/activar",
            new ActivarPeriodoAcademicoRequest(true, VersionEntrante: 1, VersionSaliente: 2));
        respSalto.StatusCode.Should().Be(HttpStatusCode.Conflict);
        using (var doc = JsonDocument.Parse(await respSalto.Content.ReadAsStringAsync()))
        {
            doc.RootElement.GetProperty("codigo").GetString().Should().Be("TRANSICION_INVALIDA");
        }

        // Versión saliente obsoleta -> 409 CONCURRENCY_CONFLICT
        var respConflicto = await clienteDireccion.PostAsJsonAsync(
            $"/api/v1/periodos-academicos/{idEntrante}/activar",
            new ActivarPeriodoAcademicoRequest(true, VersionEntrante: 1, VersionSaliente: 1));
        respConflicto.StatusCode.Should().Be(HttpStatusCode.Conflict);
        using (var doc = JsonDocument.Parse(await respConflicto.Content.ReadAsStringAsync()))
        {
            doc.RootElement.GetProperty("codigo").GetString().Should().Be("CONCURRENCY_CONFLICT");
        }

        // Activación manual válida (incluyendo Id entrante < Id saliente)
        var respActivar = await clienteDireccion.PostAsJsonAsync(
            $"/api/v1/periodos-academicos/{idEntrante}/activar",
            new ActivarPeriodoAcademicoRequest(true, VersionEntrante: 1, VersionSaliente: 2));
        respActivar.StatusCode.Should().Be(HttpStatusCode.OK);
        var activado = await respActivar.Content.ReadFromJsonAsync<ResultadoActivacionPeriodoDto>();
        activado!.PeriodoActivado.Id.Should().Be(idEntrante);
        activado.PeriodoActivado.Estado.Should().Be("VIGENTE");
        activado.PeriodoActivado.EsActual.Should().BeTrue();
        activado.PeriodoFinalizado!.Id.Should().Be(idSaliente);
        activado.PeriodoFinalizado.Estado.Should().Be("FINALIZADO");
        activado.PeriodoFinalizado.EsActual.Should().BeFalse();

        // Contrato interno /actual ahora apunta a 2026-2
        var respActual = await clienteInterno.GetAsync("/internal/v1/periodos-academicos/actual");
        respActual.StatusCode.Should().Be(HttpStatusCode.OK);
        var actualInterno = await respActual.Content.ReadFromJsonAsync<PeriodoAcademicoInternoDto>();
        actualInterno!.Id.Should().Be(idEntrante);
        actualInterno.Estado.Should().Be("VIGENTE");

        // Contrato interno /{idSaliente} sigue accesible en FINALIZADO (continuidad de trámites)
        var respSalienteInterno = await clienteInterno.GetAsync($"/internal/v1/periodos-academicos/{idSaliente}");
        respSalienteInterno.StatusCode.Should().Be(HttpStatusCode.OK);
        var salienteInterno = await respSalienteInterno.Content.ReadFromJsonAsync<PeriodoAcademicoInternoDto>();
        salienteInterno!.Id.Should().Be(idSaliente);
        salienteInterno.Estado.Should().Be("FINALIZADO");
        salienteInterno.EsActual.Should().BeFalse();

        await publicadorAuditoria.Received(1).PublicarEventoAsync(
            Arg.Is<Application.Auditoria.Eventos.EventoAuditoriaPlataforma>(e =>
                e.Accion == "PERIODO_ACADEMICO_ACTIVADO" && e.EntidadId == idEntrante),
            Arg.Any<CancellationToken>());
        await publicadorEventos.Received(1).PublicarPeriodoAcademicoActivadoAsync(
            Arg.Is<Domain.Calendario.Eventos.PeriodoAcademicoActivadoEvento>(e =>
                e.PeriodoEntranteId == idEntrante && e.PeriodoSalienteId == idSaliente),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ActivarPeriodo_InicialSinVigente_PromuevePrimerProgramado()
    {
        await LimpiarPeriodosAsync();
        var idPrimero = UuidV7.Nuevo(_ahoraUtc);

        await using (var ctx = _pgFixture.CrearContexto())
        {
            ctx.PeriodosAcademicos.Add(PeriodoAcademico.Crear(
                idPrimero,
                "2026-1",
                "Primer Semestre 2026",
                1,
                new DateOnly(2026, 1, 15),
                new DateOnly(2026, 7, 15),
                _ahoraUtc,
                _actorDireccionId));
            await ctx.GuardarCambiosAsync();
        }

        using var fabrica = CrearFabrica();
        using var clienteDireccion = CrearClienteActivacionCon2Fa(fabrica);

        var resp = await clienteDireccion.PostAsJsonAsync(
            $"/api/v1/periodos-academicos/{idPrimero}/activar",
            new ActivarPeriodoAcademicoRequest(true, VersionEntrante: 1, VersionSaliente: null));

        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        var dto = await resp.Content.ReadFromJsonAsync<ResultadoActivacionPeriodoDto>();
        dto!.PeriodoActivado.Id.Should().Be(idPrimero);
        dto.PeriodoActivado.Estado.Should().Be("VIGENTE");
        dto.PeriodoFinalizado.Should().BeNull();
    }

    [Fact]
    public async Task EstadoActivacionYActivar_ConCoordinadorSinPermisoActivarOSin2Fa_Retorna403Y401()
    {
        await LimpiarPeriodosAsync();
        using var fabrica = CrearFabrica();

        using var clienteCoordinadorCon2Fa = PlataformaWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            _actorLecturaId,
            roles: [CatalogoRbacSistema.RolCoordinadorPrograma],
            permisos: [CatalogoRbacSistema.PermisoCalendarioGestionar],
            claimsAdicionales: [new KeyValuePair<string, string>("amr", "otp")]);

        var respEstadoCoordinador = await clienteCoordinadorCon2Fa.GetAsync("/api/v1/periodos-academicos/estado-activacion");
        respEstadoCoordinador.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var respActivarCoordinador = await clienteCoordinadorCon2Fa.PostAsJsonAsync(
            $"/api/v1/periodos-academicos/{UuidV7.Nuevo(_ahoraUtc)}/activar",
            new ActivarPeriodoAcademicoRequest(true, VersionEntrante: 1, VersionSaliente: null));
        respActivarCoordinador.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        using var clienteDireccionSin2Fa = PlataformaWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            _actorDireccionId,
            roles: [CatalogoRbacSistema.RolDireccion],
            permisos: [CatalogoRbacSistema.PermisoCalendarioActivarPeriodo]);

        var respEstadoSin2Fa = await clienteDireccionSin2Fa.GetAsync("/api/v1/periodos-academicos/estado-activacion");
        respEstadoSin2Fa.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        using (var doc = JsonDocument.Parse(await respEstadoSin2Fa.Content.ReadAsStringAsync()))
        {
            doc.RootElement.GetProperty("codigo").GetString().Should().Be("SEGUNDO_FACTOR_REQUERIDO");
        }

        var respActivarSin2Fa = await clienteDireccionSin2Fa.PostAsJsonAsync(
            $"/api/v1/periodos-academicos/{UuidV7.Nuevo(_ahoraUtc)}/activar",
            new ActivarPeriodoAcademicoRequest(true, VersionEntrante: 1, VersionSaliente: null));
        respActivarSin2Fa.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        using (var doc = JsonDocument.Parse(await respActivarSin2Fa.Content.ReadAsStringAsync()))
        {
            doc.RootElement.GetProperty("codigo").GetString().Should().Be("SEGUNDO_FACTOR_REQUERIDO");
        }
    }

    private PlataformaWebApplicationFactory CrearFabrica(
        IPublicadorAuditoria? publicadorAuditoria = null,
        IPublicadorEventosPlataforma? publicadorEventos = null,
        IVerificadorUsoPeriodoAcademico? verificadorUso = null,
        bool exigirAuthInternos = false,
        string[]? clientesInternosPermitidos = null,
        DateTimeOffset? relojUtc = null)
        => PlataformaWebApplicationFactory.Crear(
            _pgFixture.CadenaConexion,
            new FakeTimeProvider(relojUtc ?? _ahoraUtc),
            servicios =>
            {
                if (publicadorAuditoria is not null)
                {
                    PlataformaWebApplicationFactory.ReemplazarServicio(servicios, publicadorAuditoria);
                }

                if (publicadorEventos is not null)
                {
                    PlataformaWebApplicationFactory.ReemplazarServicio(servicios, publicadorEventos);
                }

                if (verificadorUso is not null)
                {
                    PlataformaWebApplicationFactory.ReemplazarServicio(servicios, verificadorUso);
                }

                PlataformaWebApplicationFactory.ReemplazarServicio(
                    servicios,
                    new OpcionesSeguridadPlataforma
                    {
                        Validar2Fa = true,
                        ExigirAutenticacionContratosInternos = true,
                        ClientesInternosPermitidos = clientesInternosPermitidos
                            ?? (exigirAuthInternos ? [] : ["ms-bec-internal"])
                    });
            });

    private static HttpClient CrearClienteServicioInterno(PlataformaWebApplicationFactory fabrica)
        => PlataformaWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            Guid.Parse("01950000-0000-7000-8000-000000009901"),
            roles: ["SERVICE_INTERNAL"],
            claimsAdicionales: [new KeyValuePair<string, string>("client_id", "ms-bec-internal")]);

    private static HttpClient CrearClienteGestionCon2Fa(PlataformaWebApplicationFactory fabrica)
        => PlataformaWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            _actorDireccionId,
            roles: [CatalogoRbacSistema.RolDireccion],
            permisos: [CatalogoRbacSistema.PermisoCalendarioGestionar],
            claimsAdicionales: [new KeyValuePair<string, string>("amr", "otp")]);

    private static HttpClient CrearClienteActivacionCon2Fa(PlataformaWebApplicationFactory fabrica)
        => PlataformaWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            _actorDireccionId,
            roles: [CatalogoRbacSistema.RolDireccion],
            permisos: [CatalogoRbacSistema.PermisoCalendarioActivarPeriodo],
            claimsAdicionales: [new KeyValuePair<string, string>("amr", "otp")]);

    private async Task LimpiarPeriodosAsync()
    {
        await using var ctx = _pgFixture.CrearContexto();
        await ctx.Database.ExecuteSqlRawAsync("DELETE FROM plataforma.periodos_academicos;");
    }
}
