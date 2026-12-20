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

        using var fabrica = CrearFabrica(publicadorAuditoria, publicadorEventos);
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
        using var clienteInterno = fabrica.CreateClient();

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
        using var clienteInterno = fabrica.CreateClient();

        var respEstadoInvalido = await clienteLectura.GetAsync("/api/v1/periodos-academicos?estado=NO_EXISTE");
        respEstadoInvalido.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var respInternoActualSinVigente = await clienteInterno.GetAsync("/internal/v1/periodos-academicos/actual");
        respInternoActualSinVigente.StatusCode.Should().Be(HttpStatusCode.NotFound);

        var respInternoInexistente = await clienteInterno.GetAsync(
            $"/internal/v1/periodos-academicos/{Guid.Parse("01950000-0000-7000-8000-000000009999")}");
        respInternoInexistente.StatusCode.Should().Be(HttpStatusCode.NotFound);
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

    private PlataformaWebApplicationFactory CrearFabrica(
        IPublicadorAuditoria? publicadorAuditoria = null,
        IPublicadorEventosPlataforma? publicadorEventos = null,
        IVerificadorUsoPeriodoAcademico? verificadorUso = null,
        bool exigirAuthInternos = false)
        => PlataformaWebApplicationFactory.Crear(
            _pgFixture.CadenaConexion,
            new FakeTimeProvider(_ahoraUtc),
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

                if (exigirAuthInternos)
                {
                    PlataformaWebApplicationFactory.ReemplazarServicio(
                        servicios,
                        new OpcionesSeguridadPlataforma
                        {
                            Validar2Fa = true,
                            ExigirAutenticacionContratosInternos = true
                        });
                }
            });

    private static HttpClient CrearClienteGestionCon2Fa(PlataformaWebApplicationFactory fabrica)
        => PlataformaWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            _actorDireccionId,
            roles: [CatalogoRbacSistema.RolDireccion],
            permisos: [CatalogoRbacSistema.PermisoCalendarioGestionar],
            claimsAdicionales: [new KeyValuePair<string, string>("amr", "otp")]);

    private async Task LimpiarPeriodosAsync()
    {
        await using var ctx = _pgFixture.CrearContexto();
        await ctx.Database.ExecuteSqlRawAsync("DELETE FROM plataforma.periodos_academicos;");
    }
}
