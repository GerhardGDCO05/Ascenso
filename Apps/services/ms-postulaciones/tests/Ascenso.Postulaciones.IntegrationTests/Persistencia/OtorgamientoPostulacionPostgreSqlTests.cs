using System.Net;
using System.Text.Json;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Consolidacion.Agregados;
using Ascenso.Postulaciones.Domain.Consolidacion.ObjetosValor;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Infrastructure.Persistence.Repositorios;
using Ascenso.Postulaciones.IntegrationTests.Compartido;
using FluentAssertions;

namespace Ascenso.Postulaciones.IntegrationTests.Persistencia;

// RF-15 (Tabla 3.1 / §6.2 B ítem 8): Integración E2E y concurrencia optimista en PostgreSQL real para /internal/v1/postulaciones/{id}/otorgar.
[Collection(ColeccionPostgreSql.Nombre)]
public sealed class OtorgamientoPostulacionPostgreSqlTests
{
    private static readonly DateTimeOffset _fechaFijaUtc = new(2026, 12, 22, 19, 0, 0, TimeSpan.Zero);
    private readonly PostgreSqlFixture _fixture;

    public OtorgamientoPostulacionPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    // RF-15: Transición EN_EVALUACION → OTORGADA, persistencia de historial, reintento idempotente (204) y conflicto con otra clave (409).
    [Fact]
    public async Task OtorgarPostulacion_FlujoCompletoIdempotenciaYConflictoClave_PersisteCorrectamenteEnPostgreSql()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo(_fechaFijaUtc);
        var correlacionId = UuidV7.Nuevo(_fechaFijaUtc);
        var postulacionId = await SembrarPostulacionAdjudicableAsync(convocatoriaId, ClasificacionRanking.DentroDeCupo);

        using var fabricaBase = PostulacionesWebApplicationFactory.Crear(
            cadenaConexionPostgreSql: _fixture.CadenaConexion,
            reloj: new FakeTimeProvider(_fechaFijaUtc));
        using var fabrica = fabricaBase.WithWebHostBuilder(builder =>
            builder.UseSetting("Mensajeria:Habilitada", "false"));
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteTokenServicio(
            fabrica,
            scopes: ["postulaciones.internal.write"]);

        // Act 1: Primer otorgamiento
        using var primeraSolicitud = CrearSolicitudOtorgar(postulacionId, "otorgar-pg-001", correlacionId);
        var primeraRespuesta = await cliente.SendAsync(primeraSolicitud);

        // Assert 1: 204 y persistencia real
        primeraRespuesta.StatusCode.Should().Be(HttpStatusCode.NoContent);

        int versionTrasOtorgar;
        await using (var ctxLectura1 = _fixture.CrearContexto())
        {
            var persistida = await new PostulacionRepository(ctxLectura1).ObtenerPorIdAsync(postulacionId);
            persistida.Should().NotBeNull();
            persistida!.Estado.Should().Be(EstadoPostulacion.Otorgada);
            versionTrasOtorgar = persistida.Version;
            persistida.HistorialEstados.Should().ContainSingle(h =>
                h.EstadoAnterior == EstadoPostulacion.EnEvaluacion
                && h.EstadoNuevo == EstadoPostulacion.Otorgada
                && h.Motivo == "Otorgamiento confirmado por MS-BEC [Idempotency-Key: otorgar-pg-001]"
                && h.UsuarioAutorId == UsuarioSistema.Id
                && h.CorrelacionId == correlacionId
                && h.FechaCambio == _fechaFijaUtc);
        }

        // Act 2: Reintento idempotente con la misma clave
        using var reintentoSolicitud = CrearSolicitudOtorgar(postulacionId, "otorgar-pg-001");
        var reintentoRespuesta = await cliente.SendAsync(reintentoSolicitud);

        // Assert 2: 204 sin modificar Version ni duplicar historial
        reintentoRespuesta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        await using (var ctxLectura2 = _fixture.CrearContexto())
        {
            var persistida = await new PostulacionRepository(ctxLectura2).ObtenerPorIdAsync(postulacionId);
            persistida!.Estado.Should().Be(EstadoPostulacion.Otorgada);
            persistida.Version.Should().Be(versionTrasOtorgar);
            persistida.HistorialEstados.Should().ContainSingle();
        }

        // Act 3: Intento con clave distinta
        using var conflictoSolicitud = CrearSolicitudOtorgar(postulacionId, "otorgar-pg-002");
        var conflictoRespuesta = await cliente.SendAsync(conflictoSolicitud);

        // Assert 3: 409 POSTULACION_YA_OTORGADA sin alterar entidad
        conflictoRespuesta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await LeerCodigoErrorAsync(conflictoRespuesta)).Should().Be(PostulacionYaOtorgadaException.CodigoError);
    }

    // RF-15: Verifica 422 (no adjudicable), 404 (no encontrada), 401 (sin token) y 403 (sin scope de escritura) sobre PostgreSQL real.
    [Fact]
    public async Task OtorgarPostulacion_Errores422_404_401Y403_RespondenSegunContratoEnPostgreSql()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo(_fechaFijaUtc);
        var postulacionNoAdjudicableId = await SembrarPostulacionEnEvaluacionSinResultadoAsync(convocatoriaId);
        var postulacionInexistenteId = UuidV7.Nuevo(_fechaFijaUtc);

        using var fabricaBase = PostulacionesWebApplicationFactory.Crear(
            cadenaConexionPostgreSql: _fixture.CadenaConexion,
            reloj: new FakeTimeProvider(_fechaFijaUtc));
        using var fabrica = fabricaBase.WithWebHostBuilder(builder =>
            builder.UseSetting("Mensajeria:Habilitada", "false"));
        using var clienteAutorizado = PostulacionesWebApplicationFactory.CrearClienteTokenServicio(
            fabrica,
            scopes: ["postulaciones.internal.write"]);
        using var clienteAnonimo = PostulacionesWebApplicationFactory.CrearClienteAnonimo(fabrica);
        using var clienteSoloLectura = PostulacionesWebApplicationFactory.CrearClienteTokenServicio(
            fabrica,
            scopes: ["postulaciones.internal.read"]);

        // Act
        using var req422 = CrearSolicitudOtorgar(postulacionNoAdjudicableId, "otorgar-pg-422");
        using var req404 = CrearSolicitudOtorgar(postulacionInexistenteId, "otorgar-pg-404");
        using var req401 = CrearSolicitudOtorgar(postulacionNoAdjudicableId, "otorgar-pg-401");
        using var req403 = CrearSolicitudOtorgar(postulacionNoAdjudicableId, "otorgar-pg-403");

        var resp422 = await clienteAutorizado.SendAsync(req422);
        var resp404 = await clienteAutorizado.SendAsync(req404);
        var resp401 = await clienteAnonimo.SendAsync(req401);
        var resp403 = await clienteSoloLectura.SendAsync(req403);

        // Assert
        resp422.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await LeerCodigoErrorAsync(resp422)).Should().Be(PostulacionNoOtorgableException.CodigoError);

        resp404.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await LeerCodigoErrorAsync(resp404)).Should().Be(PostulacionNoEncontradaException.CodigoError);

        resp401.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        resp403.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await LeerCodigoErrorAsync(resp403)).Should().Be("PERMISO_DENEGADO");
    }

    // RF-15: Dos transacciones concurrentes que cargan la misma Version colisionan y la segunda lanza 409 CONFLICTO_CONCURRENCIA.
    [Fact]
    public async Task GuardarCambiosAsync_DosOtorgamientosConcurrentesConMismaVersion_SegundoLanzaConflictoConcurrencia409()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo(_fechaFijaUtc);
        var postulacionId = await SembrarPostulacionAdjudicableAsync(convocatoriaId, ClasificacionRanking.DentroDeCupo);

        await using var ctxPrimero = _fixture.CrearContexto();
        await using var ctxSegundo = _fixture.CrearContexto();

        var postulacionPrimero = (await new PostulacionRepository(ctxPrimero)
            .ObtenerParaActualizarPorIdAsync(postulacionId))!;
        var postulacionSegundo = (await new PostulacionRepository(ctxSegundo)
            .ObtenerParaActualizarPorIdAsync(postulacionId))!;

        postulacionPrimero.Otorgar(UsuarioSistema.Id, postulacionId, "otorgar-conc-1", _fechaFijaUtc);
        await ctxPrimero.GuardarCambiosAsync();

        // Act
        postulacionSegundo.Otorgar(UsuarioSistema.Id, postulacionId, "otorgar-conc-2", _fechaFijaUtc.AddSeconds(1));
        var accionConcurrente = () => ctxSegundo.GuardarCambiosAsync();

        // Assert
        await accionConcurrente.Should()
            .ThrowAsync<ExcepcionConflictoConcurrencia>()
            .Where(ex => ex.EstadoHttp == 409 && ex.Codigo == ExcepcionConflictoConcurrencia.CodigoError);

        await using var ctxVerificacion = _fixture.CrearContexto();
        var persistida = await new PostulacionRepository(ctxVerificacion).ObtenerPorIdAsync(postulacionId);
        persistida!.Estado.Should().Be(EstadoPostulacion.Otorgada);
        persistida.HistorialEstados.Should().ContainSingle(h =>
            h.Motivo == "Otorgamiento confirmado por MS-BEC [Idempotency-Key: otorgar-conc-1]");
    }

    private async Task<Guid> SembrarPostulacionAdjudicableAsync(
        Guid convocatoriaId,
        ClasificacionRanking clasificacion)
    {
        await using var ctx = _fixture.CrearContexto();
        var postulacion = await SemillaPostulacionEvaluacionHelper.SembrarAsync(
            ctx,
            convocatoriaId,
            estado: EstadoPostulacion.EnEvaluacion,
            fechaEnvio: _fechaFijaUtc.AddDays(-2));

        var calculo = new ResultadoCalculoConsolidacion(
            convocatoriaId,
            postulacion.Id,
            excepcionEvaluadorUnico: false,
            justificacionEvaluadorUnico: null,
            autorizadorExcepcionId: null,
            cantidadEvaluacionesValidas: 2,
            puntajeConsolidado: 92.50m,
            diferenciaEntreEvaluadores: 4.00m,
            umbralDiscrepanciaAplicado: 20.00m,
            alertaDiscrepancia: false);

        var resultado = ResultadoConsolidadoRanking.Crear(calculo, _fechaFijaUtc.AddDays(-1), UsuarioSistema.Id);
        resultado.ConfirmarRanking(
            posicionRanking: 1,
            montoEstimadoBeca: 1500.00m,
            clasificacion,
            _fechaFijaUtc.AddHours(-4),
            UsuarioSistema.Id);

        ctx.ResultadosConsolidadosRanking.Add(resultado);
        await ctx.GuardarCambiosAsync();

        return postulacion.Id;
    }

    private async Task<Guid> SembrarPostulacionEnEvaluacionSinResultadoAsync(Guid convocatoriaId)
    {
        await using var ctx = _fixture.CrearContexto();
        var postulacion = await SemillaPostulacionEvaluacionHelper.SembrarAsync(
            ctx,
            convocatoriaId,
            estado: EstadoPostulacion.EnEvaluacion,
            fechaEnvio: _fechaFijaUtc.AddDays(-2));

        return postulacion.Id;
    }

    private static HttpRequestMessage CrearSolicitudOtorgar(
        Guid postulacionId,
        string claveIdempotencia,
        Guid? correlacionId = null)
    {
        var solicitud = new HttpRequestMessage(
            HttpMethod.Post,
            $"/internal/v1/postulaciones/{postulacionId}/otorgar");
        solicitud.Headers.Add("Idempotency-Key", claveIdempotencia);
        if (correlacionId.HasValue)
        {
            solicitud.Headers.Add("X-Correlation-Id", correlacionId.Value.ToString());
        }

        return solicitud;
    }

    private static async Task<string?> LeerCodigoErrorAsync(HttpResponseMessage respuesta)
    {
        using var doc = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("codigo").GetString();
    }
}
