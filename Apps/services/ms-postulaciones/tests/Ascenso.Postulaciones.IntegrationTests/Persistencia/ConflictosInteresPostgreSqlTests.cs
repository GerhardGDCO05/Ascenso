using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Postulaciones.Application.Asignaciones.DTOs;
using Ascenso.Postulaciones.Application.Auditoria.Interfaces;
using Ascenso.Postulaciones.Application.ConflictosInteres.Comandos.AsignarDelegadoConflictoInteres;
using Ascenso.Postulaciones.Application.ConflictosInteres.Comandos.RegistrarConflictoInteres;
using Ascenso.Postulaciones.Application.ConflictosInteres.DTOs;
using Ascenso.Postulaciones.Application.Consolidacion.Interfaces;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.ListaEspera.Interfaces;
using Ascenso.Postulaciones.Domain.Asignaciones.Agregados;
using Ascenso.Postulaciones.Domain.Comites.Agregados;
using Ascenso.Postulaciones.Domain.ConflictosInteres.Agregados;
using Ascenso.Postulaciones.Domain.Consolidacion.Agregados;
using Ascenso.Postulaciones.Domain.Consolidacion.ObjetosValor;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Evaluaciones.Agregados;
using Ascenso.Postulaciones.Domain.Evaluaciones.ObjetosValor;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Rubricas.Agregados;
using Ascenso.Postulaciones.Infrastructure.Adapters;
using Ascenso.Postulaciones.Infrastructure.Persistence;
using Ascenso.Postulaciones.Infrastructure.Persistence.Repositorios;
using Ascenso.Postulaciones.IntegrationTests.Controllers;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using NSubstitute;

namespace Ascenso.Postulaciones.IntegrationTests.Persistencia;

[Collection(ColeccionPostgreSql.Nombre)]
public sealed class ConflictosInteresPostgreSqlTests : IClassFixture<WebApplicationFactory<Program>>
{
    private static readonly JsonSerializerOptions _opcionesJson = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly WebApplicationFactory<Program> _fabricaBase;
    private readonly PostgreSqlFixture _fixture;

    public ConflictosInteresPostgreSqlTests(
        WebApplicationFactory<Program> fabricaBase,
        PostgreSqlFixture fixture)
    {
        _fabricaBase = fabricaBase;
        _fixture = fixture;
    }

    [Fact]
    public async Task Debe_InvalidarEvaluacionDefinitivaReasignarYCrearReemplazoConPuntajeConservado_EnPostgreSqlReal()
    {
        var ahora = new DateTimeOffset(2026, 11, 29, 10, 0, 0, TimeSpan.Zero);
        var programaId = Guid.CreateVersion7();
        var convocatoriaId = Guid.CreateVersion7();
        var postulacionId = Guid.CreateVersion7();
        var coordinadorId = Guid.CreateVersion7();
        var evaluadorA = Guid.CreateVersion7();
        var evaluadorB = Guid.CreateVersion7();
        var evaluadorC = Guid.CreateVersion7();

        var (_, criterio, comite, asignaciones) = await SembrarBaseEvaluacionAsync(
            programaId,
            convocatoriaId,
            postulacionId,
            coordinadorId,
            [evaluadorA, evaluadorB, evaluadorC],
            [evaluadorA, evaluadorB],
            ahora);

        var asignacionA = asignaciones[evaluadorA];
        var fechaEnvioOriginal = ahora.AddMinutes(30);
        var evaluacionA = await SembrarEvaluacionDefinitivaAsync(
            comite.ConvocatoriaId,
            asignacionA.Id,
            criterio.RubricaEvaluacionId,
            criterio.Id,
            evaluadorA,
            puntaje: 80.00m,
            fechaEnvioOriginal);

        using var fabrica = FabricaApiConflictosInteres.Crear(
            _fabricaBase,
            _fixture,
            new ProveedorTiempoFijo(ahora.AddHours(1)),
            CrearConvocatoriaClient(convocatoriaId, EstadoConvocatoriaExterna.Publicada, ahora.AddHours(1)));

        using var clienteA = FabricaApiConflictosInteres.CrearClienteAutenticado(
            fabrica,
            evaluadorA,
            ["MIEMBRO_COMITE"],
            ipRemota: "203.0.113.50");

        var respuesta = await clienteA.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes",
            new { motivoJustificado = "Relación de tutoría académica reciente con el postulante." });

        respuesta.StatusCode.Should().Be(HttpStatusCode.Created);
        var dto = await respuesta.Content.ReadFromJsonAsync<ConflictoInteresDto>(_opcionesJson);
        dto.Should().NotBeNull();
        dto!.EstadoSeguimiento.Should().Be("REEMPLAZADO");
        dto.AsignacionReasignadaId.Should().Be(asignacionA.Id);
        dto.AsignacionReemplazoId.Should().NotBeNull();

        await using (var contextoVerificar = _fixture.CrearContexto())
        {
            var asignacionReasignada = await contextoVerificar.AsignacionesEvaluacion
                .AsNoTracking()
                .SingleAsync(a => a.Id == asignacionA.Id);
            asignacionReasignada.Estado.Should().Be(EstadoAsignacionEvaluacion.ReasignadaPorConflicto);

            var asignacionReemplazo = await contextoVerificar.AsignacionesEvaluacion
                .AsNoTracking()
                .SingleAsync(a => a.Id == dto.AsignacionReemplazoId!.Value);
            asignacionReemplazo.UsuarioEvaluadorId.Should().Be(evaluadorC);
            asignacionReemplazo.Estado.Should().Be(EstadoAsignacionEvaluacion.Pendiente);
            asignacionReemplazo.FechaLimiteEvaluacion.Should().Be(asignacionA.FechaLimiteEvaluacion);

            var evaluacionInvalidada = await contextoVerificar.Evaluaciones
                .AsNoTracking()
                .SingleAsync(e => e.Id == evaluacionA.Id);
            evaluacionInvalidada.Estado.Should().Be(EstadoEvaluacion.InvalidadaPorConflicto);
            evaluacionInvalidada.PuntajeTotalPonderado.Should().Be(80.00m);
            evaluacionInvalidada.FechaEnvio.Should().Be(fechaEnvioOriginal);
            evaluacionInvalidada.MotivoInvalidacion.Should().NotBeNullOrWhiteSpace();
            evaluacionInvalidada.Version.Should().BeGreaterThan(evaluacionA.Version);
        }

        // Acceso confidencial revocado tras declarar conflicto
        var respIntentoBorrador = await clienteA.PutAsJsonAsync(
            $"/api/v1/evaluaciones/asignaciones/{asignacionA.Id}/borrador",
            new
            {
                comentariosGenerales = "Intento tras conflicto",
                calificaciones = new[] { new { criterioEvaluacionId = criterio.Id, puntajeAsignado = 85.00m, comentario = "ok" } }
            });
        respIntentoBorrador.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Debe_PersistirReemplazoPendienteSinCrearAsignacion_Cuando_NoHayCandidatoElegibleEnPostgreSqlReal()
    {
        var ahora = new DateTimeOffset(2026, 11, 29, 10, 30, 0, TimeSpan.Zero);
        var programaId = Guid.CreateVersion7();
        var convocatoriaId = Guid.CreateVersion7();
        var postulacionId = Guid.CreateVersion7();
        var coordinadorId = Guid.CreateVersion7();
        var evaluadorA = Guid.CreateVersion7();
        var evaluadorB = Guid.CreateVersion7();

        var (_, criterio, _, asignaciones) = await SembrarBaseEvaluacionAsync(
            programaId,
            convocatoriaId,
            postulacionId,
            coordinadorId,
            [evaluadorA, evaluadorB],
            [evaluadorA, evaluadorB],
            ahora);

        var evaluacionA = await SembrarEvaluacionDefinitivaAsync(
            convocatoriaId,
            asignaciones[evaluadorA].Id,
            criterio.RubricaEvaluacionId,
            criterio.Id,
            evaluadorA,
            puntaje: 75.00m,
            ahora.AddMinutes(15));

        using var fabrica = FabricaApiConflictosInteres.Crear(
            _fabricaBase,
            _fixture,
            new ProveedorTiempoFijo(ahora.AddMinutes(45)));

        using var clienteA = FabricaApiConflictosInteres.CrearClienteAutenticado(
            fabrica,
            evaluadorA,
            ["MIEMBRO_COMITE"]);

        var respuesta = await clienteA.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes",
            new { motivoJustificado = "Conflicto sin suplentes disponibles en el comité." });

        respuesta.StatusCode.Should().Be(HttpStatusCode.Created);
        var dto = await respuesta.Content.ReadFromJsonAsync<ConflictoInteresDto>(_opcionesJson);
        dto!.EstadoSeguimiento.Should().Be("REEMPLAZO_PENDIENTE");
        dto.AsignacionReemplazoId.Should().BeNull();

        await using var contextoVerificar = _fixture.CrearContexto();
        var totalAsignaciones = await contextoVerificar.AsignacionesEvaluacion
            .CountAsync(a => a.PostulacionId == postulacionId);
        totalAsignaciones.Should().Be(2);

        var evaluacionPers = await contextoVerificar.Evaluaciones.AsNoTracking().SingleAsync(e => e.Id == evaluacionA.Id);
        evaluacionPers.Estado.Should().Be(EstadoEvaluacion.InvalidadaPorConflicto);
    }

    [Fact]
    public async Task Debe_EliminarProvisionalYBloquearConfirmarRankingConMenosDeDosEvaluaciones_FlujoS3EnPostgreSqlReal()
    {
        var ahora = new DateTimeOffset(2026, 11, 29, 11, 0, 0, TimeSpan.Zero);
        var programaId = Guid.CreateVersion7();
        var convocatoriaId = Guid.CreateVersion7();
        var postulacionId = Guid.CreateVersion7();
        var coordinadorId = Guid.CreateVersion7();
        var evaluadorA = Guid.CreateVersion7();
        var evaluadorB = Guid.CreateVersion7();

        var (_, criterio, _, asignaciones) = await SembrarBaseEvaluacionAsync(
            programaId,
            convocatoriaId,
            postulacionId,
            coordinadorId,
            [evaluadorA, evaluadorB],
            [evaluadorA, evaluadorB],
            ahora);

        await SembrarEvaluacionDefinitivaAsync(
            convocatoriaId,
            asignaciones[evaluadorA].Id,
            criterio.RubricaEvaluacionId,
            criterio.Id,
            evaluadorA,
            puntaje: 80.00m,
            ahora.AddMinutes(10));
        await SembrarEvaluacionDefinitivaAsync(
            convocatoriaId,
            asignaciones[evaluadorB].Id,
            criterio.RubricaEvaluacionId,
            criterio.Id,
            evaluadorB,
            puntaje: 90.00m,
            ahora.AddMinutes(12));

        await SembrarResultadoConsolidadoProvisionalAsync(
            convocatoriaId,
            postulacionId,
            puntajeConsolidado: 85.00m,
            cantidadEvaluaciones: 2,
            ahora.AddMinutes(20),
            coordinadorId);

        var instanteDeclaracion = ahora.AddMinutes(30);
        var disponibilidad = CrearDisponibilidadClient(convocatoriaId, programaId, cupos: 2, presupuesto: 5000.00m);
        var montos = CrearProveedorMonto(convocatoriaId, programaId, new Dictionary<Guid, decimal> { [postulacionId] = 1000.00m });

        using var fabrica = FabricaApiConflictosInteres.Crear(
            _fabricaBase,
            _fixture,
            new ProveedorTiempoFijo(instanteDeclaracion),
            CrearConvocatoriaClient(convocatoriaId, EstadoConvocatoriaExterna.Cerrada, instanteDeclaracion),
            disponibilidad,
            montos,
            Substitute.For<IGeneradorListaEsperaRanking>());

        using var clienteA = FabricaApiConflictosInteres.CrearClienteAutenticado(
            fabrica,
            evaluadorA,
            ["MIEMBRO_COMITE"]);

        var respConflicto = await clienteA.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes",
            new { motivoJustificado = "Conflicto declarado cuando el ranking aún es provisional." });
        respConflicto.StatusCode.Should().Be(HttpStatusCode.Created);

        // El resultado provisional debe haberse eliminado en la transacción y NO quedar obsoleto (< 2 definitivas)
        await using (var contextoVerificar = _fixture.CrearContexto())
        {
            var resultadoRestante = await new ResultadoConsolidadoRepository(contextoVerificar)
                .ObtenerPorPostulacionAsync(postulacionId);
            resultadoRestante.Should().BeNull();
        }

        // ConfirmarRanking debe bloquearse al no existir resultado consolidado válido
        using var clienteCoord = FabricaApiConflictosInteres.CrearClienteAutenticado(
            fabrica,
            coordinadorId,
            ["COORDINADOR_PROGRAMA"]);

        var respConfirmar = await clienteCoord.PostAsJsonAsync(
            $"/api/v1/rankings/convocatorias/{convocatoriaId}/confirmar",
            new { });
        respConfirmar.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Debe_EliminarProvisionalYRecalcularSinEvaluacionInvalidada_Cuando_QuedanDosDefinitivasSinPendientesEnPostgreSqlReal()
    {
        var ahora = new DateTimeOffset(2026, 11, 29, 11, 30, 0, TimeSpan.Zero);
        var programaId = Guid.CreateVersion7();
        var convocatoriaId = Guid.CreateVersion7();
        var postulacionId = Guid.CreateVersion7();
        var coordinadorId = Guid.CreateVersion7();
        var evaluadorA = Guid.CreateVersion7();
        var evaluadorB = Guid.CreateVersion7();
        var evaluadorC = Guid.CreateVersion7();

        var (_, criterio, _, asignaciones) = await SembrarBaseEvaluacionAsync(
            programaId,
            convocatoriaId,
            postulacionId,
            coordinadorId,
            [evaluadorA, evaluadorB, evaluadorC],
            [evaluadorA, evaluadorB, evaluadorC],
            ahora);

        await SembrarEvaluacionDefinitivaAsync(
            convocatoriaId,
            asignaciones[evaluadorA].Id,
            criterio.RubricaEvaluacionId,
            criterio.Id,
            evaluadorA,
            puntaje: 60.00m,
            ahora.AddMinutes(10));
        await SembrarEvaluacionDefinitivaAsync(
            convocatoriaId,
            asignaciones[evaluadorB].Id,
            criterio.RubricaEvaluacionId,
            criterio.Id,
            evaluadorB,
            puntaje: 94.00m,
            ahora.AddMinutes(11));
        await SembrarEvaluacionDefinitivaAsync(
            convocatoriaId,
            asignaciones[evaluadorC].Id,
            criterio.RubricaEvaluacionId,
            criterio.Id,
            evaluadorC,
            puntaje: 86.00m,
            ahora.AddMinutes(12));

        await SembrarResultadoConsolidadoProvisionalAsync(
            convocatoriaId,
            postulacionId,
            puntajeConsolidado: 80.00m,
            cantidadEvaluaciones: 3,
            ahora.AddMinutes(20),
            coordinadorId);

        using var fabrica = FabricaApiConflictosInteres.Crear(
            _fabricaBase,
            _fixture,
            new ProveedorTiempoFijo(ahora.AddMinutes(30)));

        using var clienteA = FabricaApiConflictosInteres.CrearClienteAutenticado(
            fabrica,
            evaluadorA,
            ["MIEMBRO_COMITE"]);

        var respConflicto = await clienteA.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes",
            new { motivoJustificado = "Conflicto con 3 evaluadores: debe recalcular con las 2 válidas." });
        respConflicto.StatusCode.Should().Be(HttpStatusCode.Created);

        await using var contextoVerificar = _fixture.CrearContexto();
        var recalculado = await new ResultadoConsolidadoRepository(contextoVerificar)
            .ObtenerPorPostulacionAsync(postulacionId);
        recalculado.Should().NotBeNull();
        recalculado!.CantidadEvaluacionesValidas.Should().Be(2);
        recalculado.PuntajeConsolidado.Should().Be(90.00m);
        recalculado.EstadoConfirmacionRanking.Should().Be(EstadoRanking.Provisional);
    }

    [Fact]
    public async Task Debe_HacerRollbackAtomicoTotalSinDatosParciales_Cuando_FallaConcurrenciaAlConfirmarDeclaracionEnPostgreSqlReal()
    {
        var ahora = new DateTimeOffset(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);
        var programaId = Guid.CreateVersion7();
        var convocatoriaId = Guid.CreateVersion7();
        var postulacionId = Guid.CreateVersion7();
        var coordinadorId = Guid.CreateVersion7();
        var evaluadorA = Guid.CreateVersion7();
        var evaluadorB = Guid.CreateVersion7();
        var evaluadorC = Guid.CreateVersion7();

        var (_, criterio, _, asignaciones) = await SembrarBaseEvaluacionAsync(
            programaId,
            convocatoriaId,
            postulacionId,
            coordinadorId,
            [evaluadorA, evaluadorB, evaluadorC],
            [evaluadorA, evaluadorB],
            ahora);

        var asignacionAId = asignaciones[evaluadorA].Id;
        var evaluacionA = await SembrarEvaluacionDefinitivaAsync(
            convocatoriaId,
            asignacionAId,
            criterio.RubricaEvaluacionId,
            criterio.Id,
            evaluadorA,
            puntaje: 88.00m,
            ahora.AddMinutes(10));

        // Interceptor que avanza la version de la asignación desde otra conexión justo antes del commit
        var interceptorMutacionExterna = new MutadorExternoPreCommitInterceptor(async () =>
        {
            await using var contextoExterno = _fixture.CrearContexto();
            await contextoExterno.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE postulaciones.asignaciones_evaluacion
                SET version = version + 1
                WHERE id = {asignacionAId}
                """);
        });

        await using var contextoHandler = CrearContextoConInterceptor(interceptorMutacionExterna);
        var handler = CrearRegistrarHandler(
            contextoHandler,
            evaluadorA,
            ["MIEMBRO_COMITE"],
            ahora.AddMinutes(30));

        var accion = () => handler.HandleAsync(new RegistrarConflictoInteresCommand(
            postulacionId,
            "Declaración que debe revertir por completo al fallar concurrencia optimista."));

        var ex = (await accion.Should().ThrowAsync<ExcepcionConflictoConcurrencia>()).Which;
        ex.EstadoHttp.Should().Be(409);

        await using var contextoVerificar = _fixture.CrearContexto();
        (await contextoVerificar.ConflictosInteres.CountAsync(c => c.PostulacionId == postulacionId)).Should().Be(0);
        (await contextoVerificar.AsignacionesEvaluacion.CountAsync(a => a.PostulacionId == postulacionId)).Should().Be(2);
        var evalPers = await contextoVerificar.Evaluaciones.AsNoTracking().SingleAsync(e => e.Id == evaluacionA.Id);
        evalPers.Estado.Should().Be(EstadoEvaluacion.EnviadaDefinitiva);
    }

    [Fact]
    public async Task Debe_PermitirSoloUnaDeclaracionYRechazarLaDuplicadaCon409_Cuando_DosScopesDeclaranSimultaneamenteConTaskWhenAll()
    {
        var ahora = new DateTimeOffset(2026, 11, 29, 13, 0, 0, TimeSpan.Zero);
        var convocatoriaId = Guid.CreateVersion7();
        var postulacionId = Guid.CreateVersion7();
        var coordinadorId = Guid.CreateVersion7();
        var evaluadorA = Guid.CreateVersion7();

        await SembrarBaseEvaluacionAsync(
            Guid.CreateVersion7(),
            convocatoriaId,
            postulacionId,
            coordinadorId,
            [evaluadorA],
            [evaluadorA],
            ahora);

        var barrera = new BarreraPreCommitInterceptor(participantes: 2);
        using var proveedor = CrearProveedorScopesConcurrencia(barrera, ahora.AddMinutes(20));

        var tarea1 = EjecutarRegistroEnScopeAsync(
            proveedor,
            coordinadorId,
            ["COORDINADOR_PROGRAMA"],
            postulacionId,
            "Declaración concurrente 1 del mismo coordinador.");
        var tarea2 = EjecutarRegistroEnScopeAsync(
            proveedor,
            coordinadorId,
            ["COORDINADOR_PROGRAMA"],
            postulacionId,
            "Declaración concurrente 2 del mismo coordinador.");

        var resultados = await Task.WhenAll(tarea1, tarea2);

        resultados.Count(r => r.Exito).Should().Be(1);
        resultados.Count(r => r.Error is ConflictoInteresYaDeclaradoException).Should().Be(1);

        var fallo = (ConflictoInteresYaDeclaradoException)resultados.Single(r => r.Error is not null).Error!;
        fallo.EstadoHttp.Should().Be(409);
        fallo.Codigo.Should().Be(ConflictoInteresYaDeclaradoException.CodigoError);

        await using var contextoVerificar = _fixture.CrearContexto();
        (await contextoVerificar.ConflictosInteres.CountAsync(
            c => c.PostulacionId == postulacionId && c.UsuarioDeclaranteId == coordinadorId))
            .Should().Be(1);
    }

    [Fact]
    public async Task Debe_RechazarCon409ConflictoConcurrenciaSinDatosParcialesYPermitirReintento_Cuando_DosDeclaracionesCompitenPorMismoSuplenteEnMismaPostulacion()
    {
        var ahora = new DateTimeOffset(2026, 11, 29, 13, 30, 0, TimeSpan.Zero);
        var convocatoriaId = Guid.CreateVersion7();
        var postulacionId = Guid.CreateVersion7();
        var coordinadorId = Guid.CreateVersion7();
        var evaluadorA = Guid.CreateVersion7();
        var evaluadorB = Guid.CreateVersion7();
        var suplenteC = Guid.CreateVersion7();

        await SembrarBaseEvaluacionAsync(
            Guid.CreateVersion7(),
            convocatoriaId,
            postulacionId,
            coordinadorId,
            [evaluadorA, evaluadorB, suplenteC],
            [evaluadorA, evaluadorB],
            ahora);

        var barrera = new BarreraPreCommitInterceptor(participantes: 2);
        using var proveedor = CrearProveedorScopesConcurrencia(barrera, ahora.AddMinutes(20));

        var tareaA = EjecutarRegistroEnScopeAsync(
            proveedor,
            evaluadorA,
            ["MIEMBRO_COMITE"],
            postulacionId,
            "Declaración simultánea del evaluador A compitiendo por el suplente C.");
        var tareaB = EjecutarRegistroEnScopeAsync(
            proveedor,
            evaluadorB,
            ["MIEMBRO_COMITE"],
            postulacionId,
            "Declaración simultánea del evaluador B compitiendo por el suplente C.");

        var resultados = await Task.WhenAll(tareaA, tareaB);

        var ganador = resultados.Single(r => r.Exito);
        var perdedor = resultados.Single(r => !r.Exito);

        ganador.Resultado!.EstadoSeguimiento.Should().Be("REEMPLAZADO");
        var exConcurrencia = perdedor.Error.Should().BeOfType<ExcepcionConflictoConcurrencia>().Subject;
        exConcurrencia.EstadoHttp.Should().Be(409);
        exConcurrencia.Codigo.Should().Be(ExcepcionConflictoConcurrencia.CodigoError);

        // Verificar que la transacción perdedora no dejó datos parciales en PostgreSQL
        await using (var contextoVerificar = _fixture.CrearContexto())
        {
            var conflictos = await contextoVerificar.ConflictosInteres
                .AsNoTracking()
                .Where(c => c.PostulacionId == postulacionId)
                .ToListAsync();
            conflictos.Should().ContainSingle(c => c.UsuarioDeclaranteId == ganador.UsuarioId);

            var asignacionPerdedor = await contextoVerificar.AsignacionesEvaluacion
                .AsNoTracking()
                .SingleAsync(a => a.PostulacionId == postulacionId && a.UsuarioEvaluadorId == perdedor.UsuarioId);
            asignacionPerdedor.Estado.Should().Be(EstadoAsignacionEvaluacion.Pendiente);

            var asignacionSuplente = await contextoVerificar.AsignacionesEvaluacion
                .AsNoTracking()
                .SingleAsync(a => a.PostulacionId == postulacionId && a.UsuarioEvaluadorId == suplenteC);
            asignacionSuplente.Estado.Should().Be(EstadoAsignacionEvaluacion.Pendiente);
        }

        // Reintento limpio de la declaración perdedora en un nuevo scope sin contención -> éxito en REEMPLAZO_PENDIENTE
        await using var contextoReintento = _fixture.CrearContexto();
        var handlerReintento = CrearRegistrarHandler(
            contextoReintento,
            perdedor.UsuarioId,
            ["MIEMBRO_COMITE"],
            ahora.AddMinutes(25));

        var reintentoDto = await handlerReintento.HandleAsync(new RegistrarConflictoInteresCommand(
            postulacionId,
            "Reintento posterior de la declaración perdedora tras 409."));
        reintentoDto.EstadoSeguimiento.Should().Be("REEMPLAZO_PENDIENTE");
        reintentoDto.AsignacionReemplazoId.Should().BeNull();
    }

    [Fact]
    public async Task Debe_PermitirSoloUnaDelegacionYRechazarLaOtraCon409_Cuando_DosScopesDeleganSimultaneamenteConTaskWhenAll()
    {
        var ahora = new DateTimeOffset(2026, 11, 29, 14, 0, 0, TimeSpan.Zero);
        var convocatoriaId = Guid.CreateVersion7();
        var postulacionId = Guid.CreateVersion7();
        var coordinadorDeclarante = Guid.CreateVersion7();
        var direccionActor = Guid.CreateVersion7();
        var otroCoordinadorActor = Guid.CreateVersion7();
        var delegado1 = Guid.CreateVersion7();
        var delegado2 = Guid.CreateVersion7();

        var conflicto = ConflictoInteres.Registrar(
            postulacionId,
            convocatoriaId,
            coordinadorDeclarante,
            RolConflicto.Coordinador,
            "Conflicto de coordinador sujeto a delegaciones concurrentes.",
            "203.0.113.77",
            ahora);

        await using (var contextoSemilla = _fixture.CrearContexto())
        {
            contextoSemilla.ConflictosInteres.Add(conflicto);
            await contextoSemilla.GuardarCambiosAsync();
        }

        var barrera = new BarreraPreCommitInterceptor(participantes: 2);
        using var proveedor = CrearProveedorScopesConcurrencia(barrera, ahora.AddMinutes(10));

        var tarea1 = EjecutarDelegacionEnScopeAsync(
            proveedor,
            direccionActor,
            postulacionId,
            conflicto.Id,
            delegado1,
            TipoDelegado.Direccion);
        var tarea2 = EjecutarDelegacionEnScopeAsync(
            proveedor,
            otroCoordinadorActor,
            postulacionId,
            conflicto.Id,
            delegado2,
            TipoDelegado.Coordinador);

        var resultados = await Task.WhenAll(tarea1, tarea2);

        var ganador = resultados.Single(r => r.Exito);
        var perdedor = resultados.Single(r => !r.Exito);

        ganador.Resultado!.EstadoSeguimiento.Should().Be("DELEGADO");
        var errorDominio = perdedor.Error.Should().BeAssignableTo<DomainException>().Subject;
        errorDominio.EstadoHttp.Should().Be(409);
        errorDominio.Codigo.Should().BeOneOf(
            ExcepcionConflictoConcurrencia.CodigoError,
            DelegacionYaAsignadaException.CodigoError);

        await using var contextoVerificar = _fixture.CrearContexto();
        var persistido = await new ConflictoInteresRepository(contextoVerificar)
            .ObtenerPorIdAsync(conflicto.Id);
        persistido!.EstadoSeguimiento.Should().Be(EstadoSeguimientoConflictoInteres.Delegado);
        persistido.Version.Should().Be(2);
        persistido.UsuarioReemplazoDelegadoId.Should().Be(ganador.Resultado.UsuarioReemplazoDelegadoId);
        persistido.MotivoJustificado.Should().Be("Conflicto de coordinador sujeto a delegaciones concurrentes.");
        persistido.IpOrigen.Should().Be("203.0.113.77");
    }

    [Fact]
    public async Task Debe_RechazarInsercionesDirectasInvalidasPorCheckIncluyendoColumnasParcialmenteNulas_EnPostgreSqlReal()
    {
        var ahora = new DateTimeOffset(2026, 11, 29, 14, 30, 0, TimeSpan.Zero);
        var convocatoriaId = Guid.CreateVersion7();
        var postulacionId = Guid.CreateVersion7();
        var coordinadorId = Guid.CreateVersion7();
        var evaluadorA = Guid.CreateVersion7();

        var (_, _, _, asignaciones) = await SembrarBaseEvaluacionAsync(
            Guid.CreateVersion7(),
            convocatoriaId,
            postulacionId,
            coordinadorId,
            [evaluadorA],
            [evaluadorA],
            ahora);
        var asignacionId = asignaciones[evaluadorA].Id;

        await using var contextoSql = _fixture.CrearContexto();

        async Task InsertarDirectoAsync(
            string rolDeclarante,
            string motivoJustificado,
            bool irreversible,
            string estadoSeguimiento,
            Guid? asignacionReasignadaId,
            Guid? asignacionReemplazoId,
            Guid? usuarioDelegadoId,
            string? tipoDelegado,
            DateTimeOffset? fechaDelegacion,
            Guid? delegadoPorId)
        {
            await contextoSql.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO postulaciones.conflictos_interes
                    (id, postulacion_id, convocatoria_id, usuario_declarante_id, rol_declarante,
                     motivo_justificado, fecha_declaracion, ip_origen, irreversible, estado_seguimiento,
                     asignacion_reasignada_id, asignacion_reemplazo_id, usuario_reemplazo_delegado_id,
                     tipo_delegado, fecha_delegacion, delegado_por_usuario_id,
                     fecha_creacion, usuario_creacion_id, fecha_ultima_modificacion, usuario_modificacion_id, version)
                VALUES
                    ({Guid.CreateVersion7()}, {postulacionId}, {convocatoriaId}, {Guid.CreateVersion7()}, {rolDeclarante},
                     {motivoJustificado}, {ahora}, {"203.0.113.1"}, {irreversible}, {estadoSeguimiento},
                     {asignacionReasignadaId}, {asignacionReemplazoId}, {usuarioDelegadoId},
                     {tipoDelegado}, {fechaDelegacion}, {delegadoPorId},
                     {ahora}, {coordinadorId}, {ahora}, {coordinadorId}, {1})
                """);
        }

        // 1. irreversible = false -> ck_conflictos_interes_irreversible
        var exIrreversible = (await FluentActions.Awaiting(() => InsertarDirectoAsync(
            "COORDINADOR", "Motivo suficientemente largo.", false, "DELEGACION_PENDIENTE",
            null, null, null, null, null, null)).Should().ThrowAsync<PostgresException>()).Which;
        exIrreversible.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
        exIrreversible.ConstraintName.Should().Be("ck_conflictos_interes_irreversible");

        // 2. motivo corto tras btrim -> ck_conflictos_interes_motivo
        var exMotivo = (await FluentActions.Awaiting(() => InsertarDirectoAsync(
            "COORDINADOR", "   123456789   ", true, "DELEGACION_PENDIENTE",
            null, null, null, null, null, null)).Should().ThrowAsync<PostgresException>()).Which;
        exMotivo.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
        exMotivo.ConstraintName.Should().Be("ck_conflictos_interes_motivo");

        // 3. EVALUADOR con tipo_delegado informado -> ck_conflictos_interes_coherencia
        var exEvalConDelegado = (await FluentActions.Awaiting(() => InsertarDirectoAsync(
            "EVALUADOR", "Motivo suficientemente largo.", true, "REEMPLAZO_PENDIENTE",
            asignacionId, null, null, "DIRECCION", null, null)).Should().ThrowAsync<PostgresException>()).Which;
        exEvalConDelegado.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
        exEvalConDelegado.ConstraintName.Should().Be("ck_conflictos_interes_coherencia");

        // 4. EVALUADOR REEMPLAZADO con asignacion_reemplazo_id NULL -> ck_conflictos_interes_coherencia
        var exEvalSinReemplazo = (await FluentActions.Awaiting(() => InsertarDirectoAsync(
            "EVALUADOR", "Motivo suficientemente largo.", true, "REEMPLAZADO",
            asignacionId, null, null, null, null, null)).Should().ThrowAsync<PostgresException>()).Which;
        exEvalSinReemplazo.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
        exEvalSinReemplazo.ConstraintName.Should().Be("ck_conflictos_interes_coherencia");

        // 5. EVALUADOR REEMPLAZO_PENDIENTE con asignacion_reasignada_id NULL -> ck_conflictos_interes_coherencia
        var exEvalSinReasignada = (await FluentActions.Awaiting(() => InsertarDirectoAsync(
            "EVALUADOR", "Motivo suficientemente largo.", true, "REEMPLAZO_PENDIENTE",
            null, null, null, null, null, null)).Should().ThrowAsync<PostgresException>()).Which;
        exEvalSinReasignada.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
        exEvalSinReasignada.ConstraintName.Should().Be("ck_conflictos_interes_coherencia");

        // 6. COORDINADOR DELEGADO con tipo_delegado NULL (trivaluada NULL) -> ck_conflictos_interes_coherencia
        var exCoordDelegadoNulo = (await FluentActions.Awaiting(() => InsertarDirectoAsync(
            "COORDINADOR", "Motivo suficientemente largo.", true, "DELEGADO",
            null, null, Guid.CreateVersion7(), null, ahora, coordinadorId)).Should().ThrowAsync<PostgresException>()).Which;
        exCoordDelegadoNulo.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
        exCoordDelegadoNulo.ConstraintName.Should().Be("ck_conflictos_interes_coherencia");

        // 7. COORDINADOR DELEGACION_PENDIENTE con usuario_reemplazo_delegado_id poblado -> ck_conflictos_interes_coherencia
        var exCoordPendienteConDelegado = (await FluentActions.Awaiting(() => InsertarDirectoAsync(
            "COORDINADOR", "Motivo suficientemente largo.", true, "DELEGACION_PENDIENTE",
            null, null, Guid.CreateVersion7(), null, null, null)).Should().ThrowAsync<PostgresException>()).Which;
        exCoordPendienteConDelegado.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
        exCoordPendienteConDelegado.ConstraintName.Should().Be("ck_conflictos_interes_coherencia");

        // 8. rol_declarante inválido -> delega limpiamente a ck_conflictos_interes_rol
        var exRol = (await FluentActions.Awaiting(() => InsertarDirectoAsync(
            "INVALIDO", "Motivo suficientemente largo.", true, "DELEGACION_PENDIENTE",
            null, null, null, null, null, null)).Should().ThrowAsync<PostgresException>()).Which;
        exRol.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
        exRol.ConstraintName.Should().Be("ck_conflictos_interes_rol");

        // 9. estado_seguimiento inválido -> delega limpiamente a ck_conflictos_interes_estado
        var exEstado = (await FluentActions.Awaiting(() => InsertarDirectoAsync(
            "COORDINADOR", "Motivo suficientemente largo.", true, "INVALIDO",
            null, null, null, null, null, null)).Should().ThrowAsync<PostgresException>()).Which;
        exEstado.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
        exEstado.ConstraintName.Should().Be("ck_conflictos_interes_estado");

        // 10. tipo_delegado inválido -> delega limpiamente a ck_conflictos_interes_tipo_delegado
        var exTipoDelegado = (await FluentActions.Awaiting(() => InsertarDirectoAsync(
            "COORDINADOR", "Motivo suficientemente largo.", true, "DELEGADO",
            null, null, Guid.CreateVersion7(), "INVALIDO", ahora, coordinadorId)).Should().ThrowAsync<PostgresException>()).Which;
        exTipoDelegado.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
        exTipoDelegado.ConstraintName.Should().Be("ck_conflictos_interes_tipo_delegado");
    }

    [Fact]
    public async Task Debe_BloquearCon403ConflictoInteresDecisorEnExcepcionEvaluadorUnicoYRf10SinBloquearOtraPostulacion_EnPostgreSqlReal()
    {
        var ahora = new DateTimeOffset(2026, 11, 29, 15, 0, 0, TimeSpan.Zero);
        var programaId = Guid.CreateVersion7();
        var convocatoriaExcepcionId = Guid.CreateVersion7();
        var convocatoriaCasoLimiteId = Guid.CreateVersion7();
        var postulacionP = Guid.CreateVersion7();
        var postulacionQ = Guid.CreateVersion7();
        var postulacionCasoLimiteP = Guid.CreateVersion7();
        var postulacionEmpateR = Guid.CreateVersion7();
        var coordinadorId = Guid.CreateVersion7();
        var evaluador1 = Guid.CreateVersion7();

        // Sembrar comité con 1 asignación vigente sobre P y 1 sobre Q (para excepción de evaluador único)
        var comite = ComiteEvaluador.Crear(
            programaId,
            convocatoriaExcepcionId,
            "Comité Bloqueos Coordinador",
            evaluador1,
            ahora.AddHours(-2),
            coordinadorId);
        var miembro1 = comite.Miembros.Single();

        await using (var contextoSemilla = _fixture.CrearContexto())
        {
            contextoSemilla.ComitesEvaluadores.Add(comite);
            contextoSemilla.AsignacionesEvaluacion.AddRange(
                AsignacionEvaluacion.Crear(comite, miembro1.Id, postulacionP, ahora.AddHours(-1), ahora.AddDays(5), coordinadorId),
                AsignacionEvaluacion.Crear(comite, miembro1.Id, postulacionQ, ahora.AddHours(-1), ahora.AddDays(5), coordinadorId));
            // Sembrar empate por cupo en convocatoriaCasoLimiteId sin asignaciones pendientes (ambos 90.00, 1 cupo)
            contextoSemilla.ResultadosConsolidadosRanking.AddRange(
                CrearResultadoProvisional(convocatoriaCasoLimiteId, postulacionCasoLimiteP, 90.00m, 2, ahora.AddMinutes(-10), coordinadorId),
                CrearResultadoProvisional(convocatoriaCasoLimiteId, postulacionEmpateR, 90.00m, 2, ahora.AddMinutes(-9), coordinadorId));
            await contextoSemilla.GuardarCambiosAsync();
        }

        var instante = ahora.AddMinutes(30);
        var disponibilidad = CrearDisponibilidadClient(convocatoriaCasoLimiteId, programaId, cupos: 1, presupuesto: 5000.00m);
        var montos = CrearProveedorMonto(
            convocatoriaCasoLimiteId,
            programaId,
            new Dictionary<Guid, decimal>
            {
                [postulacionCasoLimiteP] = 1000.00m,
                [postulacionEmpateR] = 1000.00m
            });

        using var fabrica = FabricaApiConflictosInteres.Crear(
            _fabricaBase,
            _fixture,
            new ProveedorTiempoFijo(instante),
            CrearConvocatoriaClient(convocatoriaCasoLimiteId, EstadoConvocatoriaExterna.Cerrada, instante),
            disponibilidad,
            montos,
            Substitute.For<IGeneradorListaEsperaRanking>());

        using var clienteCoord = FabricaApiConflictosInteres.CrearClienteAutenticado(
            fabrica,
            coordinadorId,
            ["COORDINADOR_PROGRAMA"]);

        // 1. Coordinador declara conflicto sobre P y sobre postulacionCasoLimiteP (derivada desde resultados consolidados)
        var respDeclaracionP = await clienteCoord.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionP}/conflictos-interes",
            new { motivoJustificado = "Vínculo familiar directo del coordinador con la postulación P." });
        respDeclaracionP.StatusCode.Should().Be(HttpStatusCode.Created);

        var respDeclaracionCL = await clienteCoord.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionCasoLimiteP}/conflictos-interes",
            new { motivoJustificado = "Vínculo familiar directo del coordinador con postulación en caso límite." });
        respDeclaracionCL.StatusCode.Should().Be(HttpStatusCode.Created);

        // 2. Excepción de evaluador único sobre P -> 403 CONFLICTO_INTERES_DECISOR
        var respExcepcionP = await clienteCoord.PostAsJsonAsync(
            $"/api/v1/asignaciones-evaluacion/postulaciones/{postulacionP}/excepcion-evaluador-unico",
            new { justificacion = "Intento bloqueado por conflicto declarado sobre P." });
        respExcepcionP.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await VerificarCodigoErrorAsync(respExcepcionP, "CONFLICTO_INTERES_DECISOR");

        // 3. Resolución de caso límite RF-10 que incluye postulacionCasoLimiteP -> 403 CONFLICTO_INTERES_DECISOR (adaptador real)
        var respCasoLimite = await clienteCoord.PostAsJsonAsync(
            $"/api/v1/rankings/convocatorias/{convocatoriaCasoLimiteId}/casos-limite/resolver",
            new
            {
                postulacionesSeleccionadasIds = new[] { postulacionEmpateR },
                justificacion = "Intento de resolver desempate donde el coordinador tiene conflicto sobre P."
            });
        respCasoLimite.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await VerificarCodigoErrorAsync(respCasoLimite, "CONFLICTO_INTERES_DECISOR");

        // 4. Excepción de evaluador único sobre Q (otra postulación sin conflicto) -> 201 Created
        var respExcepcionQ = await clienteCoord.PostAsJsonAsync(
            $"/api/v1/asignaciones-evaluacion/postulaciones/{postulacionQ}/excepcion-evaluador-unico",
            new { justificacion = "Justificación formal válida de evaluador único sobre postulación Q." });
        respExcepcionQ.StatusCode.Should().Be(HttpStatusCode.Created);

        await using var contextoVerificar = _fixture.CrearContexto();
        (await contextoVerificar.ExcepcionesEvaluadorUnico.AnyAsync(e => e.PostulacionId == postulacionP)).Should().BeFalse();
        (await contextoVerificar.ExcepcionesEvaluadorUnico.AnyAsync(e => e.PostulacionId == postulacionQ)).Should().BeTrue();
    }

    [Fact]
    public async Task Debe_RechazarCon409ConsolidacionCerradaSinMutarNada_Cuando_RankingConfirmadoOTieneDecisionCasoLimiteEnPostgreSqlReal()
    {
        var ahora = new DateTimeOffset(2026, 11, 29, 15, 30, 0, TimeSpan.Zero);
        var programaId = Guid.CreateVersion7();
        var convocatoriaConfirmadaId = Guid.CreateVersion7();
        var convocatoriaCasoLimiteId = Guid.CreateVersion7();
        var postulacionConfirmada = Guid.CreateVersion7();
        var postulacionCasoLimite = Guid.CreateVersion7();
        var coordinadorId = Guid.CreateVersion7();
        var evaluadorA = Guid.CreateVersion7();
        var evaluadorB = Guid.CreateVersion7();

        var (_, criterioConf, _, asigsConf) = await SembrarBaseEvaluacionAsync(
            programaId,
            convocatoriaConfirmadaId,
            postulacionConfirmada,
            coordinadorId,
            [evaluadorA, evaluadorB],
            [evaluadorA],
            ahora);
        var evalConf = await SembrarEvaluacionDefinitivaAsync(
            convocatoriaConfirmadaId,
            asigsConf[evaluadorA].Id,
            criterioConf.RubricaEvaluacionId,
            criterioConf.Id,
            evaluadorA,
            85.00m,
            ahora.AddMinutes(5));

        var resultadoConfirmado = CrearResultadoProvisional(
            convocatoriaConfirmadaId,
            postulacionConfirmada,
            85.00m,
            2,
            ahora.AddMinutes(10),
            coordinadorId);
        resultadoConfirmado.ConfirmarRanking(
            posicionRanking: 1,
            montoEstimadoBeca: 1000.00m,
            clasificacion: ClasificacionRanking.DentroDeCupo,
            fechaConfirmacion: ahora.AddMinutes(15),
            usuarioConfirmadorId: coordinadorId);

        var (_, criterioCL, _, asigsCL) = await SembrarBaseEvaluacionAsync(
            programaId,
            convocatoriaCasoLimiteId,
            postulacionCasoLimite,
            coordinadorId,
            [evaluadorA, evaluadorB],
            [evaluadorA],
            ahora);
        await SembrarEvaluacionDefinitivaAsync(
            convocatoriaCasoLimiteId,
            asigsCL[evaluadorA].Id,
            criterioCL.RubricaEvaluacionId,
            criterioCL.Id,
            evaluadorA,
            88.00m,
            ahora.AddMinutes(5));

        var resultadoConCasoLimite = CrearResultadoProvisional(
            convocatoriaCasoLimiteId,
            postulacionCasoLimite,
            88.00m,
            2,
            ahora.AddMinutes(10),
            coordinadorId);
        resultadoConCasoLimite.RegistrarDecisionCasoLimite(
            TipoCasoLimite.EmpatePorCupo,
            seleccionado: true,
            justificacion: "Decisión formal de desempate ya registrada por el comité.",
            fechaDecision: ahora.AddMinutes(15),
            usuarioDecisorId: coordinadorId);

        await using (var contextoSemilla = _fixture.CrearContexto())
        {
            contextoSemilla.ResultadosConsolidadosRanking.AddRange(resultadoConfirmado, resultadoConCasoLimite);
            await contextoSemilla.GuardarCambiosAsync();
        }

        using var fabrica = FabricaApiConflictosInteres.Crear(
            _fabricaBase,
            _fixture,
            new ProveedorTiempoFijo(ahora.AddMinutes(30)));

        using var clienteA = FabricaApiConflictosInteres.CrearClienteAutenticado(
            fabrica,
            evaluadorA,
            ["MIEMBRO_COMITE"]);

        var respConfirmado = await clienteA.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionConfirmada}/conflictos-interes",
            new { motivoJustificado = "Intento de declarar conflicto sobre ranking ya confirmado." });
        respConfirmado.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await VerificarCodigoErrorAsync(respConfirmado, "CONSOLIDACION_CERRADA");

        var respCasoLimite = await clienteA.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionCasoLimite}/conflictos-interes",
            new { motivoJustificado = "Intento de declarar conflicto con decisión formal de caso límite." });
        respCasoLimite.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await VerificarCodigoErrorAsync(respCasoLimite, "CONSOLIDACION_CERRADA");

        await using var contextoVerificar = _fixture.CrearContexto();
        (await contextoVerificar.ConflictosInteres.AnyAsync(c => c.PostulacionId == postulacionConfirmada)).Should().BeFalse();
        (await contextoVerificar.ConflictosInteres.AnyAsync(c => c.PostulacionId == postulacionCasoLimite)).Should().BeFalse();

        var evalPers = await contextoVerificar.Evaluaciones.AsNoTracking().SingleAsync(e => e.Id == evalConf.Id);
        evalPers.Estado.Should().Be(EstadoEvaluacion.EnviadaDefinitiva);
        var asigPers = await contextoVerificar.AsignacionesEvaluacion.AsNoTracking().SingleAsync(a => a.Id == asigsConf[evaluadorA].Id);
        asigPers.Estado.Should().Be(EstadoAsignacionEvaluacion.Completada);
    }

    [Fact]
    public async Task Debe_CompletarFlujoDelegacionE2EConInmutabilidadYReglasDeNegocio_EnPostgreSqlReal()
    {
        var ahora = new DateTimeOffset(2026, 11, 29, 16, 0, 0, TimeSpan.Zero);
        var convocatoriaId = Guid.CreateVersion7();
        var postulacionId = Guid.CreateVersion7();
        var coordinadorDeclarante = Guid.CreateVersion7();
        var otroCoordinador = Guid.CreateVersion7();
        var direccionId = Guid.CreateVersion7();
        var evaluadorA = Guid.CreateVersion7();
        var delegadoValido = Guid.CreateVersion7();

        await SembrarBaseEvaluacionAsync(
            Guid.CreateVersion7(),
            convocatoriaId,
            postulacionId,
            coordinadorDeclarante,
            [evaluadorA],
            [evaluadorA],
            ahora);

        using var fabrica = FabricaApiConflictosInteres.Crear(
            _fabricaBase,
            _fixture,
            new ProveedorTiempoFijo(ahora.AddMinutes(10)));

        // Registrar conflicto de evaluador A y conflicto de coordinadorDeclarante
        using var clienteEvalA = FabricaApiConflictosInteres.CrearClienteAutenticado(fabrica, evaluadorA, ["MIEMBRO_COMITE"]);
        var respEval = await clienteEvalA.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes",
            new { motivoJustificado = "Conflicto de evaluador para probar rechazo de delegación." });
        var conflictoEval = (await respEval.Content.ReadFromJsonAsync<ConflictoInteresDto>(_opcionesJson))!;

        using var clienteDeclarante = FabricaApiConflictosInteres.CrearClienteAutenticado(
            fabrica,
            coordinadorDeclarante,
            ["COORDINADOR_PROGRAMA"],
            ipRemota: "203.0.113.90");
        var respCoord = await clienteDeclarante.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes",
            new { motivoJustificado = "Motivo original inmutable del coordinador declarante." });
        var conflictoCoord = (await respCoord.Content.ReadFromJsonAsync<ConflictoInteresDto>(_opcionesJson))!;

        // 1. Declarante intenta delegar su propio conflicto -> 403 CONFLICTO_INTERES_DECISOR
        var respAutodelegacion = await clienteDeclarante.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes/{conflictoCoord.Id}/delegacion",
            new { usuarioDelegadoId = delegadoValido, tipoDelegado = "COORDINADOR" });
        respAutodelegacion.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await VerificarCodigoErrorAsync(respAutodelegacion, "CONFLICTO_INTERES_DECISOR");

        // 2. Otro coordinador intenta designar a evaluadorA (que tiene conflicto sobre P) -> 422 DELEGADO_INVALIDO
        using var clienteOtroCoord = FabricaApiConflictosInteres.CrearClienteAutenticado(
            fabrica,
            otroCoordinador,
            ["COORDINADOR_PROGRAMA"]);
        var respDelegadoConConflicto = await clienteOtroCoord.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes/{conflictoCoord.Id}/delegacion",
            new { usuarioDelegadoId = evaluadorA, tipoDelegado = "COORDINADOR" });
        respDelegadoConConflicto.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await VerificarCodigoErrorAsync(respDelegadoConConflicto, "DELEGADO_INVALIDO");

        // 3. Delegación sobre conflicto de evaluador -> 422 CONFLICTO_NO_REQUIERE_DELEGACION
        var respSobreEvaluador = await clienteOtroCoord.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes/{conflictoEval.Id}/delegacion",
            new { usuarioDelegadoId = delegadoValido, tipoDelegado = "COORDINADOR" });
        respSobreEvaluador.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await VerificarCodigoErrorAsync(respSobreEvaluador, "CONFLICTO_NO_REQUIERE_DELEGACION");

        // 4. Otro coordinador sin conflicto delega exitosamente -> 200 OK
        var respDelegacionOk = await clienteOtroCoord.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes/{conflictoCoord.Id}/delegacion",
            new { usuarioDelegadoId = delegadoValido, tipoDelegado = "COORDINADOR" });
        respDelegacionOk.StatusCode.Should().Be(HttpStatusCode.OK);
        var dtoDelegado = (await respDelegacionOk.Content.ReadFromJsonAsync<ConflictoInteresDto>(_opcionesJson))!;
        dtoDelegado.EstadoSeguimiento.Should().Be("DELEGADO");
        dtoDelegado.UsuarioReemplazoDelegadoId.Should().Be(delegadoValido);
        dtoDelegado.TipoDelegado.Should().Be("COORDINADOR");

        // 5. Segundo intento de delegación por DIRECCION -> 409 DELEGACION_YA_ASIGNADA
        using var clienteDireccion = FabricaApiConflictosInteres.CrearClienteAutenticado(fabrica, direccionId, ["DIRECCION"]);
        var respYaDelegado = await clienteDireccion.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes/{conflictoCoord.Id}/delegacion",
            new { usuarioDelegadoId = Guid.CreateVersion7(), tipoDelegado = "DIRECCION" });
        respYaDelegado.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await VerificarCodigoErrorAsync(respYaDelegado, "DELEGACION_YA_ASIGNADA");

        // 6. Verificar inmutabilidad en PostgreSQL
        await using var contextoVerificar = _fixture.CrearContexto();
        var persistido = await new ConflictoInteresRepository(contextoVerificar).ObtenerPorIdAsync(conflictoCoord.Id);
        persistido!.MotivoJustificado.Should().Be("Motivo original inmutable del coordinador declarante.");
        persistido.RolDeclarante.Should().Be(RolConflicto.Coordinador);
        persistido.FechaDeclaracion.Should().Be(conflictoCoord.FechaDeclaracion);
        persistido.IpOrigen.Should().Be("203.0.113.90");
        persistido.UsuarioReemplazoDelegadoId.Should().Be(delegadoValido);
    }

    [Fact]
    public async Task Debe_ExcluirEvaluadorConConflictoYCerrarReemplazoPendienteEnRf06E2E_EnPostgreSqlReal()
    {
        var ahora = new DateTimeOffset(2026, 11, 29, 16, 30, 0, TimeSpan.Zero);
        var convocatoriaId = Guid.CreateVersion7();
        var postulacionId = Guid.CreateVersion7();
        var coordinadorId = Guid.CreateVersion7();
        var evaluadorA = Guid.CreateVersion7();
        var evaluadorB = Guid.CreateVersion7();
        var evaluadorNuevoD = Guid.CreateVersion7();

        var (_, _, comite, _) = await SembrarBaseEvaluacionAsync(
            Guid.CreateVersion7(),
            convocatoriaId,
            postulacionId,
            coordinadorId,
            [evaluadorA, evaluadorB],
            [evaluadorA, evaluadorB],
            ahora);

        using var fabrica = FabricaApiConflictosInteres.Crear(
            _fabricaBase,
            _fixture,
            new ProveedorTiempoFijo(ahora.AddMinutes(15)));

        // 1. Evaluador A declara conflicto sin suplentes -> queda REEMPLAZO_PENDIENTE
        using var clienteA = FabricaApiConflictosInteres.CrearClienteAutenticado(fabrica, evaluadorA, ["MIEMBRO_COMITE"]);
        var respConflicto = await clienteA.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes",
            new { motivoJustificado = "Conflicto sin reemplazo inmediato para cerrar vía RF-06." });
        respConflicto.StatusCode.Should().Be(HttpStatusCode.Created);
        var conflictoPendiente = (await respConflicto.Content.ReadFromJsonAsync<ConflictoInteresDto>(_opcionesJson))!;
        conflictoPendiente.EstadoSeguimiento.Should().Be("REEMPLAZO_PENDIENTE");

        using var clienteCoord = FabricaApiConflictosInteres.CrearClienteAutenticado(
            fabrica,
            coordinadorId,
            ["COORDINADOR_PROGRAMA"]);

        // 2. RF-06 rechaza asignación manual de A (con conflicto declarado sobre P) -> 422 EVALUADOR_CON_CONFLICTO_INTERES
        var respAsignarConflictuado = await clienteCoord.PostAsJsonAsync(
            "/api/v1/asignaciones-evaluacion",
            new
            {
                comiteId = comite.Id,
                postulacionId,
                fechaLimiteEvaluacion = ahora.AddDays(5),
                usuariosEvaluadoresIds = new[] { evaluadorA }
            });
        respAsignarConflictuado.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await VerificarCodigoErrorAsync(respAsignarConflictuado, "EVALUADOR_CON_CONFLICTO_INTERES");

        // 3. Agregar nuevo miembro D al comité y asignarlo vía RF-06 -> cierra REEMPLAZO_PENDIENTE en la misma transacción
        var respAgregarMiembro = await clienteCoord.PostAsJsonAsync(
            $"/api/v1/comites-evaluadores/{comite.Id}/miembros",
            new { usuarioEvaluadorId = evaluadorNuevoD, tipo = "EXTERNO" });
        respAgregarMiembro.StatusCode.Should().Be(HttpStatusCode.Created);

        var respAsignarNuevo = await clienteCoord.PostAsJsonAsync(
            "/api/v1/asignaciones-evaluacion",
            new
            {
                comiteId = comite.Id,
                postulacionId,
                fechaLimiteEvaluacion = ahora.AddDays(5),
                usuariosEvaluadoresIds = new[] { evaluadorNuevoD }
            });
        respAsignarNuevo.StatusCode.Should().Be(HttpStatusCode.Created);
        var asignacionesCreadas = (await respAsignarNuevo.Content.ReadFromJsonAsync<AsignacionesPostulacionDto>(_opcionesJson))!;
        var nuevaAsignacionId = asignacionesCreadas.Asignaciones.Single().Id;

        await using var contextoVerificar = _fixture.CrearContexto();
        var conflictoCerrado = await new ConflictoInteresRepository(contextoVerificar)
            .ObtenerPorIdAsync(conflictoPendiente.Id);
        conflictoCerrado!.EstadoSeguimiento.Should().Be(EstadoSeguimientoConflictoInteres.Reemplazado);
        conflictoCerrado.AsignacionReemplazoId.Should().Be(nuevaAsignacionId);
    }

    [Fact]
    public async Task Debe_DenegarAccesoAEvaluadorAlIntentarGuardarBorradorYConsultarCoevaluadores_TrasDeclararConflicto()
    {
        var ahora = new DateTimeOffset(2026, 11, 29, 14, 0, 0, TimeSpan.Zero);
        var programaId = Guid.CreateVersion7();
        var convocatoriaId = Guid.CreateVersion7();
        var postulacionId = Guid.CreateVersion7();
        var coordinadorId = Guid.CreateVersion7();
        var evaluadorA = Guid.CreateVersion7();
        var evaluadorB = Guid.CreateVersion7();
        var evaluadorC = Guid.CreateVersion7();

        var (_, criterio, _, asignaciones) = await SembrarBaseEvaluacionAsync(
            programaId,
            convocatoriaId,
            postulacionId,
            coordinadorId,
            [evaluadorA, evaluadorB, evaluadorC],
            [evaluadorA, evaluadorB],
            ahora);

        var asignacionA = asignaciones[evaluadorA];

        using var fabrica = FabricaApiConflictosInteres.Crear(
            _fabricaBase,
            _fixture,
            new ProveedorTiempoFijo(ahora.AddMinutes(30)),
            CrearConvocatoriaClient(convocatoriaId, EstadoConvocatoriaExterna.Publicada, ahora.AddMinutes(30)));

        using var clienteA = FabricaApiConflictosInteres.CrearClienteAutenticado(
            fabrica,
            evaluadorA,
            ["MIEMBRO_COMITE"],
            ipRemota: "203.0.113.60");

        var respRegistro = await clienteA.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes",
            new { motivoJustificado = "Relación académica incompatible con la evaluación imparcial." });
        respRegistro.StatusCode.Should().Be(HttpStatusCode.Created);

        var respBorrador = await clienteA.PutAsJsonAsync(
            $"/api/v1/evaluaciones/asignaciones/{asignacionA.Id}/borrador",
            new
            {
                calificaciones = new[]
                {
                    new
                    {
                        criterioEvaluacionId = criterio.Id,
                        puntajeAsignado = 75.00m,
                        comentario = "Intento de borrador tras declarar conflicto."
                    }
                },
                comentariosGenerales = "Intento posterior al conflicto."
            });
        respBorrador.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await VerificarCodigoErrorAsync(respBorrador, "ASIGNACION_NO_EVALUABLE");

        var respCoevaluadores = await clienteA.GetAsync(
            $"/api/v1/evaluaciones/postulaciones/{postulacionId}/coevaluadores");
        respCoevaluadores.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await VerificarCodigoErrorAsync(respCoevaluadores, "EVALUACION_CONFIDENCIAL");
    }

    private async Task<(
        RubricaEvaluacion Rubrica,
        Domain.Rubricas.Entidades.CriterioEvaluacion Criterio,
        ComiteEvaluador Comite,
        Dictionary<Guid, AsignacionEvaluacion> AsignacionesPorUsuario)> SembrarBaseEvaluacionAsync(
        Guid programaId,
        Guid convocatoriaId,
        Guid postulacionId,
        Guid coordinadorId,
        Guid[] usuariosComite,
        Guid[] usuariosAsignados,
        DateTimeOffset ahora)
    {
        var rubrica = RubricaEvaluacion.Crear(
            programaId,
            convocatoriaId,
            $"Rúbrica Conflictos {Guid.NewGuid():N}",
            ahora.AddHours(-3),
            coordinadorId);
        var criterio = rubrica.AgregarCriterio(
            "Evaluación integral",
            "Puntaje global 0 a 100",
            100.00m,
            0.00m,
            100.00m,
            ahora.AddHours(-2),
            coordinadorId);
        rubrica.Publicar(ahora.AddHours(-2).AddMinutes(5), coordinadorId);

        var comite = ComiteEvaluador.Crear(
            programaId,
            convocatoriaId,
            $"Comité Conflictos {Guid.NewGuid():N}",
            usuariosComite[0],
            ahora.AddHours(-2),
            coordinadorId);

        for (var i = 1; i < usuariosComite.Length; i++)
        {
            comite.AgregarMiembro(usuariosComite[i], TipoEvaluador.Interno, ahora.AddHours(-1).AddMinutes(i), coordinadorId);
        }

        var mapaAsignaciones = new Dictionary<Guid, AsignacionEvaluacion>();
        await using var contexto = _fixture.CrearContexto();
        contexto.Rubricas.Add(rubrica);
        contexto.ComitesEvaluadores.Add(comite);

        foreach (var usuario in usuariosAsignados)
        {
            var miembro = comite.Miembros.Single(m => m.UsuarioEvaluadorId == usuario);
            var asignacion = AsignacionEvaluacion.Crear(
                comite,
                miembro.Id,
                postulacionId,
                ahora.AddMinutes(-30),
                ahora.AddDays(5),
                coordinadorId);
            mapaAsignaciones[usuario] = asignacion;
            contexto.AsignacionesEvaluacion.Add(asignacion);
        }

        await contexto.GuardarCambiosAsync();
        return (rubrica, criterio, comite, mapaAsignaciones);
    }

    private async Task<Evaluacion> SembrarEvaluacionDefinitivaAsync(
        Guid convocatoriaId,
        Guid asignacionId,
        Guid rubricaId,
        Guid criterioId,
        Guid evaluadorId,
        decimal puntaje,
        DateTimeOffset fechaEnvio)
    {
        await using var contexto = _fixture.CrearContexto();
        var asignacion = await contexto.AsignacionesEvaluacion.SingleAsync(a => a.Id == asignacionId);
        var rubrica = await contexto.Rubricas.Include(r => r.Criterios).SingleAsync(r => r.Id == rubricaId);

        var evaluacion = Evaluacion.CrearBorrador(
            asignacion,
            rubrica,
            [new DatosCalificacionCriterio(criterioId, puntaje, "Calificación registrada para prueba.")],
            "Comentarios generales de evaluación.",
            fechaEnvio.AddMinutes(-5),
            evaluadorId);
        asignacion.IniciarEvaluacion(fechaEnvio.AddMinutes(-5), evaluadorId);
        evaluacion.EnviarDefinitiva(rubrica, asignacion.FechaLimiteEvaluacion, fechaEnvio, evaluadorId);
        asignacion.CompletarEvaluacion(fechaEnvio, evaluadorId);

        contexto.Evaluaciones.Add(evaluacion);
        await contexto.GuardarCambiosAsync();
        return evaluacion;
    }

    private async Task SembrarResultadoConsolidadoProvisionalAsync(
        Guid convocatoriaId,
        Guid postulacionId,
        decimal puntajeConsolidado,
        int cantidadEvaluaciones,
        DateTimeOffset fechaConsolidacion,
        Guid actorId)
    {
        await using var contexto = _fixture.CrearContexto();
        contexto.ResultadosConsolidadosRanking.Add(CrearResultadoProvisional(
            convocatoriaId,
            postulacionId,
            puntajeConsolidado,
            cantidadEvaluaciones,
            fechaConsolidacion,
            actorId));
        await contexto.GuardarCambiosAsync();
    }

    private static ResultadoConsolidadoRanking CrearResultadoProvisional(
        Guid convocatoriaId,
        Guid postulacionId,
        decimal puntajeConsolidado,
        int cantidadEvaluaciones,
        DateTimeOffset fechaConsolidacion,
        Guid actorId)
    {
        var calculo = new ResultadoCalculoConsolidacion(
            convocatoriaId,
            postulacionId,
            excepcionEvaluadorUnico: false,
            justificacionEvaluadorUnico: null,
            autorizadorExcepcionId: null,
            cantidadEvaluacionesValidas: cantidadEvaluaciones,
            puntajeConsolidado: puntajeConsolidado,
            diferenciaEntreEvaluadores: 6.00m,
            umbralDiscrepanciaAplicado: 20.00m,
            alertaDiscrepancia: false);

        return ResultadoConsolidadoRanking.Crear(calculo, fechaConsolidacion, actorId);
    }

    private PostulacionesDbContext CrearContextoConInterceptor(IInterceptor interceptor)
    {
        var opciones = new DbContextOptionsBuilder<PostulacionesDbContext>()
            .UseNpgsql(
                _fixture.CadenaConexion,
                npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", PostulacionesDbContext.Esquema))
            .AddInterceptors(interceptor)
            .Options;

        return new PostulacionesDbContext(opciones);
    }

    private ServiceProvider CrearProveedorScopesConcurrencia(
        IInterceptor interceptor,
        DateTimeOffset instanteUtc)
    {
        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AddDbContext<PostulacionesDbContext>(opciones =>
            opciones.UseNpgsql(
                    _fixture.CadenaConexion,
                    npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", PostulacionesDbContext.Esquema))
                .AddInterceptors(interceptor));
        servicios.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<PostulacionesDbContext>());
        servicios.AddScoped<IConflictoInteresRepository, ConflictoInteresRepository>();
        servicios.AddScoped<IConsultaContextoConflictoInteresRepository, ConsultaContextoConflictoInteresRepository>();
        servicios.AddScoped<IAsignacionEvaluacionRepository, AsignacionEvaluacionRepository>();
        servicios.AddScoped<IConsultaAsignacionParaEvaluacionRepository, ConsultaAsignacionParaEvaluacionRepository>();
        servicios.AddScoped<IEvaluacionRepository, EvaluacionRepository>();
        servicios.AddScoped<IComiteEvaluadorRepository, ComiteEvaluadorRepository>();
        servicios.AddScoped<IResultadoConsolidadoRepository, ResultadoConsolidadoRepository>();
        servicios.AddScoped<IVerificadorConflictoInteresDecisor, VerificadorConflictoInteresDecisor>();
        servicios.AddScoped<IPublicadorAuditoria, PublicadorAuditoriaSinOperacion>();
        servicios.AddScoped<IRegistradorFalloAuditoria, RegistradorFalloAuditoriaLogger>();
        servicios.AddSingleton(Substitute.For<IConsolidadorPostulacionEvaluacion>());
        servicios.AddSingleton<TimeProvider>(new ProveedorTiempoFijo(instanteUtc));
        return servicios.BuildServiceProvider();
    }

    private static async Task<(Guid UsuarioId, bool Exito, ConflictoInteresDto? Resultado, Exception? Error)>
        EjecutarRegistroEnScopeAsync(
            IServiceProvider proveedor,
            Guid usuarioId,
            string[] roles,
            Guid postulacionId,
            string motivo)
    {
        using var scope = proveedor.CreateScope();
        var sp = scope.ServiceProvider;
        var handler = new RegistrarConflictoInteresCommandHandler(
            new UsuarioActualFijo(usuarioId),
            new RolesUsuarioActualFijo(roles),
            sp.GetRequiredService<IConflictoInteresRepository>(),
            sp.GetRequiredService<IConsultaContextoConflictoInteresRepository>(),
            sp.GetRequiredService<IAsignacionEvaluacionRepository>(),
            sp.GetRequiredService<IConsultaAsignacionParaEvaluacionRepository>(),
            sp.GetRequiredService<IEvaluacionRepository>(),
            sp.GetRequiredService<IComiteEvaluadorRepository>(),
            sp.GetRequiredService<IResultadoConsolidadoRepository>(),
            sp.GetRequiredService<IConsolidadorPostulacionEvaluacion>(),
            sp.GetRequiredService<IPublicadorAuditoria>(),
            sp.GetRequiredService<IRegistradorFalloAuditoria>(),
            sp.GetRequiredService<IUnitOfWork>(),
            new RegistrarConflictoInteresCommandValidator(),
            sp.GetRequiredService<TimeProvider>());

        try
        {
            var dto = await handler.HandleAsync(new RegistrarConflictoInteresCommand(postulacionId, motivo));
            return (usuarioId, true, dto, null);
        }
        catch (Exception ex)
        {
            return (usuarioId, false, null, ex);
        }
    }

    private static async Task<(Guid UsuarioId, bool Exito, ConflictoInteresDto? Resultado, Exception? Error)>
        EjecutarDelegacionEnScopeAsync(
            IServiceProvider proveedor,
            Guid actorId,
            Guid postulacionId,
            Guid conflictoId,
            Guid delegadoId,
            TipoDelegado tipoDelegado)
    {
        using var scope = proveedor.CreateScope();
        var sp = scope.ServiceProvider;
        var handler = new AsignarDelegadoConflictoInteresCommandHandler(
            new UsuarioActualFijo(actorId),
            sp.GetRequiredService<IConflictoInteresRepository>(),
            sp.GetRequiredService<IVerificadorConflictoInteresDecisor>(),
            sp.GetRequiredService<IPublicadorAuditoria>(),
            sp.GetRequiredService<IRegistradorFalloAuditoria>(),
            sp.GetRequiredService<IUnitOfWork>(),
            new AsignarDelegadoConflictoInteresCommandValidator(),
            sp.GetRequiredService<TimeProvider>());

        try
        {
            var dto = await handler.HandleAsync(new AsignarDelegadoConflictoInteresCommand(
                postulacionId,
                conflictoId,
                delegadoId,
                tipoDelegado));
            return (actorId, true, dto, null);
        }
        catch (Exception ex)
        {
            return (actorId, false, null, ex);
        }
    }

    private static RegistrarConflictoInteresCommandHandler CrearRegistrarHandler(
        PostulacionesDbContext contexto,
        Guid usuarioId,
        string[] roles,
        DateTimeOffset instanteUtc)
        => new(
            new UsuarioActualFijo(usuarioId),
            new RolesUsuarioActualFijo(roles),
            new ConflictoInteresRepository(contexto),
            new ConsultaContextoConflictoInteresRepository(contexto),
            new AsignacionEvaluacionRepository(contexto),
            new ConsultaAsignacionParaEvaluacionRepository(contexto),
            new EvaluacionRepository(contexto),
            new ComiteEvaluadorRepository(contexto),
            new ResultadoConsolidadoRepository(contexto),
            Substitute.For<IConsolidadorPostulacionEvaluacion>(),
            new PublicadorAuditoriaSinOperacion(),
            Substitute.For<IRegistradorFalloAuditoria>(),
            contexto,
            new RegistrarConflictoInteresCommandValidator(),
            new ProveedorTiempoFijo(instanteUtc));

    private static IConvocatoriaEvaluacionClient CrearConvocatoriaClient(
        Guid convocatoriaId,
        EstadoConvocatoriaExterna estado,
        DateTimeOffset ahora)
    {
        var client = Substitute.For<IConvocatoriaEvaluacionClient>();
        client.ObtenerVentanaRevisionAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(new VentanaRevisionConvocatoria(
                convocatoriaId,
                estado,
                ahora.AddDays(-10),
                estado == EstadoConvocatoriaExterna.Cerrada ? ahora.AddMinutes(-5) : ahora.AddDays(5)));
        return client;
    }

    private static IDisponibilidadRankingClient CrearDisponibilidadClient(
        Guid convocatoriaId,
        Guid programaId,
        int cupos,
        decimal presupuesto)
    {
        var client = Substitute.For<IDisponibilidadRankingClient>();
        client.ObtenerDisponibilidadPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(new DisponibilidadProgramaRanking(
                convocatoriaId,
                programaId,
                cuposAsignadosConvocatoria: cupos,
                cuposDisponiblesPrograma: cupos,
                presupuestoDisponibleBruto: presupuesto,
                presupuestoComprometidoRenovaciones: 0.00m,
                moneda: "USD"));
        return client;
    }

    private static IProveedorMontoEstimadoBeca CrearProveedorMonto(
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

    private static async Task VerificarCodigoErrorAsync(HttpResponseMessage respuesta, string codigoEsperado)
    {
        using var documento = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        documento.RootElement.GetProperty("codigo").GetString().Should().Be(codigoEsperado);
    }

    private sealed class BarreraPreCommitInterceptor : SaveChangesInterceptor
    {
        private readonly TaskCompletionSource _liberados = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _pendientes;

        public BarreraPreCommitInterceptor(int participantes)
        {
            _pendientes = participantes;
        }

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (Interlocked.Decrement(ref _pendientes) <= 0)
            {
                _liberados.TrySetResult();
            }

            await _liberados.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken);
            return await base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    private sealed class MutadorExternoPreCommitInterceptor(Func<Task> accionExterna) : SaveChangesInterceptor
    {
        private int _ejecutado;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (Interlocked.Exchange(ref _ejecutado, 1) == 0)
            {
                await accionExterna();
            }

            return await base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    private sealed class UsuarioActualFijo(Guid usuarioId) : IUsuarioActual
    {
        public Guid UsuarioId { get; } = usuarioId;

        public bool EstaAutenticado => true;
    }

    private sealed class RolesUsuarioActualFijo(string[] rolesActivos) : IRolesUsuarioActual
    {
        public bool TieneRol(string rol)
            => rolesActivos.Any(r => string.Equals(r, rol, StringComparison.Ordinal));
    }

    private sealed class ProveedorTiempoFijo(DateTimeOffset instanteUtc) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => instanteUtc;
    }
}
