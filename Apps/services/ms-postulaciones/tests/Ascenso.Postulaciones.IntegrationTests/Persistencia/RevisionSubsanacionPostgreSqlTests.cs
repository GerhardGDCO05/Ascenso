using Ascenso.Postulaciones.Domain.Borradores.Agregados;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using Ascenso.Postulaciones.Domain.Postulaciones.Agregados;
using Ascenso.Postulaciones.Domain.Postulantes.Agregados;
using Ascenso.Postulaciones.Domain.Postulantes.ObjetosValor;
using Ascenso.Postulaciones.Infrastructure.Persistence.Repositorios;
using FluentAssertions;

namespace Ascenso.Postulaciones.IntegrationTests.Persistencia;

[Collection(ColeccionPostgreSql.Nombre)]
public sealed class RevisionSubsanacionPostgreSqlTests
{
    private static readonly DateTimeOffset _ahora = new(2026, 12, 12, 14, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _fechaLimite = new(2026, 12, 15, 3, 59, 59, TimeSpan.Zero);
    private readonly PostgreSqlFixture _fixture;

    public RevisionSubsanacionPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task RechazarYSubsanar_EnPostgreSql_PersisteHistorialVersion1YVersion2SinBorrarPrevia()
    {
        var (postulacionId, reqCedulaId, _, postulanteUsuarioId, coordinadorId) = await SembrarPostulacionEnVerificacionAsync();

        await using (var ctxRechazo = _fixture.CrearContexto())
        {
            var repo = new PostulacionRepository(ctxRechazo);
            var p = (await repo.ObtenerParaActualizarPorIdAsync(postulacionId))!;
            p.RechazarDocumento(reqCedulaId, "Imagen ilegible.", _fechaLimite, coordinadorId, _ahora);
            await ctxRechazo.GuardarCambiosAsync();
        }

        await using (var ctxSubsanacion = _fixture.CrearContexto())
        {
            var repo = new PostulacionRepository(ctxSubsanacion);
            var p = (await repo.ObtenerParaActualizarPorIdAsync(postulacionId))!;
            p.SubsanarDocumento(
                reqCedulaId,
                "cedula_v2.pdf",
                "application/pdf",
                4096,
                "gs://ascenso/postulaciones/v2/cedula.pdf",
                new string('b', 64),
                postulanteUsuarioId,
                _ahora.AddHours(1));
            await ctxSubsanacion.GuardarCambiosAsync();
        }

        await using var ctxLectura = _fixture.CrearContexto();
        var persistida = await new PostulacionRepository(ctxLectura).ObtenerPorIdAsync(postulacionId);
        var cedula = persistida!.Documentos.Single(d => d.DocumentoRequeridoId == reqCedulaId);

        cedula.Estado.Should().Be(EstadoDocumentoPostulacion.Corregido);
        cedula.VersionActual.Should().Be(2);
        cedula.Historial.Select(h => h.NumeroVersion).Should().Equal(1, 2);
        cedula.Historial.First().Estado.Should().Be(EstadoDocumentoPostulacion.Cargado);
        cedula.Historial.Last().Estado.Should().Be(EstadoDocumentoPostulacion.Corregido);
    }

    [Fact]
    public async Task ListarConSubsanacionVencidaYVencer_EnPostgreSql_TransicionaANoElegiblePorDocumentacionNoSubsanada()
    {
        var (postulacionId, reqCedulaId, _, _, coordinadorId) = await SembrarPostulacionEnVerificacionAsync();

        await using (var ctxRechazo = _fixture.CrearContexto())
        {
            var p = (await new PostulacionRepository(ctxRechazo).ObtenerParaActualizarPorIdAsync(postulacionId))!;
            p.RechazarDocumento(reqCedulaId, "Falta sello.", _fechaLimite, coordinadorId, _ahora);
            await ctxRechazo.GuardarCambiosAsync();
        }

        var despuesDelVencimiento = _fechaLimite.AddMinutes(5);

        await using (var ctxJob = _fixture.CrearContexto())
        {
            var repo = new PostulacionRepository(ctxJob);
            var vencidas = await repo.ListarConSubsanacionVencidaAsync(despuesDelVencimiento);
            vencidas.Should().Contain(p => p.Id == postulacionId);

            var p = (await repo.ObtenerParaActualizarPorIdAsync(postulacionId))!;
            p.VencerSubsanacion(despuesDelVencimiento, Guid.CreateVersion7());
            await ctxJob.GuardarCambiosAsync();
        }

        await using var ctxLectura = _fixture.CrearContexto();
        var final = await new PostulacionRepository(ctxLectura).ObtenerPorIdAsync(postulacionId);
        final!.Estado.Should().Be(EstadoPostulacion.NoElegible);
        final.CausaNoElegibilidad.Should().Be(CausaNoElegibilidad.DocumentacionNoSubsanada);
        final.Documentos.Single(d => d.DocumentoRequeridoId == reqCedulaId).Estado
            .Should().Be(EstadoDocumentoPostulacion.NoSubsanado);
    }

    [Fact]
    public async Task ReabrirSubsanacionYAprobarTodo_EnPostgreSql_TransicionaAEnEvaluacion()
    {
        var (postulacionId, reqCedulaId, reqNotasId, postulanteUsuarioId, coordinadorId) = await SembrarPostulacionEnVerificacionAsync();

        await using (var ctx1 = _fixture.CrearContexto())
        {
            var p = (await new PostulacionRepository(ctx1).ObtenerParaActualizarPorIdAsync(postulacionId))!;
            p.AprobarDocumento(reqNotasId, coordinadorId, [reqCedulaId, reqNotasId], _ahora);
            p.RechazarDocumento(reqCedulaId, "Borroso.", _fechaLimite, coordinadorId, _ahora);
            await ctx1.GuardarCambiosAsync();
        }

        await using (var ctx2 = _fixture.CrearContexto())
        {
            var p = (await new PostulacionRepository(ctx2).ObtenerParaActualizarPorIdAsync(postulacionId))!;
            p.VencerSubsanacion(_fechaLimite.AddHours(1), Guid.CreateVersion7());
            await ctx2.GuardarCambiosAsync();
        }

        var nuevaFecha = _fechaLimite.AddDays(3);
        await using (var ctx3 = _fixture.CrearContexto())
        {
            var p = (await new PostulacionRepository(ctx3).ObtenerParaActualizarPorIdAsync(postulacionId))!;
            p.ReabrirSubsanacionDocumental(
                "Prórroga aprobada por falla técnica reportada.",
                nuevaFecha,
                coordinadorId,
                _fechaLimite.AddHours(2));
            await ctx3.GuardarCambiosAsync();
        }

        await using (var ctx4 = _fixture.CrearContexto())
        {
            var p = (await new PostulacionRepository(ctx4).ObtenerParaActualizarPorIdAsync(postulacionId))!;
            p.SubsanarDocumento(
                reqCedulaId,
                "cedula_reabierta.pdf",
                "application/pdf",
                2048,
                "gs://ascenso/postulaciones/v2/reabierta.pdf",
                new string('d', 64),
                postulanteUsuarioId,
                _fechaLimite.AddHours(3));
            await ctx4.GuardarCambiosAsync();
        }

        await using (var ctx5 = _fixture.CrearContexto())
        {
            var p = (await new PostulacionRepository(ctx5).ObtenerParaActualizarPorIdAsync(postulacionId))!;
            p.AprobarDocumento(reqCedulaId, coordinadorId, [reqCedulaId, reqNotasId], _fechaLimite.AddHours(4));
            await ctx5.GuardarCambiosAsync();
        }

        await using var ctxFinal = _fixture.CrearContexto();
        var persistida = await new PostulacionRepository(ctxFinal).ObtenerPorIdAsync(postulacionId);
        persistida!.Estado.Should().Be(EstadoPostulacion.EnEvaluacion);
        persistida.CausaNoElegibilidad.Should().BeNull();
    }

    [Fact]
    public async Task ConcurrenciaOptimista_SubsanacionSimultaneaConVencimiento_LanzaExcepcionConflictoConcurrenciaSinCorromper()
    {
        var (postulacionId, reqCedulaId, _, postulanteUsuarioId, coordinadorId) = await SembrarPostulacionEnVerificacionAsync();

        await using (var ctxRechazo = _fixture.CrearContexto())
        {
            var p = (await new PostulacionRepository(ctxRechazo).ObtenerParaActualizarPorIdAsync(postulacionId))!;
            p.RechazarDocumento(reqCedulaId, "Ilegible.", _fechaLimite, coordinadorId, _ahora);
            await ctxRechazo.GuardarCambiosAsync();
        }

        await using var ctxSubsanacion = _fixture.CrearContexto();
        await using var ctxVencimiento = _fixture.CrearContexto();

        var pSubsanar = (await new PostulacionRepository(ctxSubsanacion).ObtenerParaActualizarPorIdAsync(postulacionId))!;
        var pVencer = (await new PostulacionRepository(ctxVencimiento).ObtenerParaActualizarPorIdAsync(postulacionId))!;

        pSubsanar.SubsanarDocumento(
            reqCedulaId,
            "cedula_limite.pdf",
            "application/pdf",
            2048,
            "gs://ascenso/postulaciones/v2/limite.pdf",
            new string('e', 64),
            postulanteUsuarioId,
            _fechaLimite);
        await ctxSubsanacion.GuardarCambiosAsync();

        pVencer.VencerSubsanacion(_fechaLimite.AddSeconds(1), Guid.CreateVersion7());
        var accion = () => ctxVencimiento.GuardarCambiosAsync();

        await accion.Should().ThrowAsync<ExcepcionConflictoConcurrencia>();
    }

    private async Task<(Guid PostulacionId, Guid ReqCedulaId, Guid ReqNotasId, Guid PostulanteUsuarioId, Guid CoordinadorId)>
        SembrarPostulacionEnVerificacionAsync()
    {
        var usuarioId = Guid.CreateVersion7();
        var coordinadorId = Guid.CreateVersion7();
        var postulante = Postulante.Crear(
            personaId: null,
            usuarioId,
            $"{Random.Shared.Next(10000000, 99999999)}",
            "Ana",
            "Pérez",
            new DatosContacto($"ana-{usuarioId:N}@example.com", "+59170000000"),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            CondicionAcademicaIngreso.Admitido,
            aceptaTratamientoDatos: true,
            _ahora.AddDays(-10));

        var reqCedulaId = Guid.CreateVersion7();
        var reqNotasId = Guid.CreateVersion7();
        var requisitos = new[]
        {
            new DocumentoRequeridoConvocatoria(reqCedulaId, "CEDULA", "Cédula", null, true, ["application/pdf"], 5),
            new DocumentoRequeridoConvocatoria(reqNotasId, "NOTAS", "Notas", null, true, ["application/pdf"], 5)
        };

        var borrador = BorradorPostulacion.Crear(
            postulante.Id,
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            usuarioId,
            _ahora.AddDays(-5));

        foreach (var reqId in new[] { reqCedulaId, reqNotasId })
        {
            borrador.RegistrarOReemplazarDocumento(
                reqId,
                $"doc-{reqId:N}.pdf",
                "application/pdf",
                1024,
                $"gs://ascenso/borradores/{reqId:N}.pdf",
                new string('a', 64),
                usuarioId,
                _ahora.AddDays(-4));
        }

        var postulacion = Postulacion.CrearDesdeBorrador(borrador, requisitos, usuarioId, _ahora.AddDays(-3));
        postulacion.HabilitarVerificacionDocumental(
            EstadoElegibilidadAutomatica.Aprobada,
            Guid.CreateVersion7(),
            _ahora.AddDays(-2));

        await using var ctx = _fixture.CrearContexto();
        await new PostulanteRepository(ctx).AgregarAsync(postulante);
        await new BorradorPostulacionRepository(ctx).AgregarAsync(borrador);
        await new PostulacionRepository(ctx).AgregarAsync(postulacion);
        await ctx.GuardarCambiosAsync();

        return (postulacion.Id, reqCedulaId, reqNotasId, usuarioId, coordinadorId);
    }
}
