using Ascenso.Auditoria.Application.Auditoria.Comandos.RegistrarDecisionAuditada;
using Ascenso.Auditoria.Application.Auditoria.Consultas.ObtenerRegistrosAuditoria;
using Ascenso.Auditoria.Application.Auditoria.Consultas.VerificarIntegridadCadena;
using Ascenso.Auditoria.Domain.Auditoria.Enums;
using Ascenso.Auditoria.Infrastructure.Adapters.Persistence;
using Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Lecturas;
using Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Repositorios;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Auditoria.IntegrationTests.Persistencia;

/// <summary>
/// Verifica contra PostgreSQL real la búsqueda filtrada y la verificación de
/// integridad de la bitácora (HU-35B).
/// </summary>
public sealed class RegistroAuditoriaLecturaTests : IClassFixture<PostgreSqlAuditoriaFixture>
{
    private readonly PostgreSqlAuditoriaFixture _fixture;

    public RegistroAuditoriaLecturaTests(PostgreSqlAuditoriaFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Debe_ReconstruirElExpedienteEnOrdenCronologico_Cuando_SeFiltraPorBecario()
    {
        var becario = Guid.NewGuid();
        await RegistrarAsync(CrearComando(TipoAccionAuditoria.Otorgamiento, postulanteId: becario));
        await RegistrarAsync(CrearComando(TipoAccionAuditoria.Activacion, postulanteId: becario));
        await RegistrarAsync(CrearComando(TipoAccionAuditoria.Suspension));

        var pagina = await BuscarAsync(new ObtenerRegistrosAuditoriaQuery(PostulanteEstudianteId: becario));

        Assert.Equal(2, pagina.TotalElementos);
        Assert.Equal(["OTORGAMIENTO", "ACTIVACION"], pagina.Elementos.Select(r => r.TipoAccion));
        Assert.True(pagina.Elementos[0].Secuencia < pagina.Elementos[1].Secuencia);
        Assert.All(pagina.Elementos, r => Assert.False(string.IsNullOrWhiteSpace(r.MotivoJustificado)));
    }

    [Fact]
    public async Task Debe_FiltrarPorResolutorYRango_Cuando_DireccionBuscaDecisionesDeUnCoordinador()
    {
        var coordinador = Guid.NewGuid();
        var dentro = new DateTimeOffset(2026, 12, 10, 10, 0, 0, TimeSpan.Zero);
        await RegistrarAsync(CrearComando(TipoAccionAuditoria.Rechazo, autorId: coordinador, fecha: dentro));
        await RegistrarAsync(CrearComando(TipoAccionAuditoria.Aprobacion, autorId: coordinador, fecha: dentro.AddMonths(-2)));

        var pagina = await BuscarAsync(new ObtenerRegistrosAuditoriaQuery(
            Desde: dentro.AddDays(-1), Hasta: dentro.AddDays(1), UsuarioAutorId: coordinador));

        var registro = Assert.Single(pagina.Elementos);
        Assert.Equal("RECHAZO", registro.TipoAccion);
        Assert.Equal("Coordinador de Prueba", registro.NombreAutor);
    }

    [Fact]
    public async Task Debe_Paginar_Cuando_HayMasResultadosQueElTamanoDePagina()
    {
        var programa = Guid.NewGuid();
        for (var i = 0; i < 5; i++)
        {
            await RegistrarAsync(CrearComando(TipoAccionAuditoria.Aprobacion, programaId: programa));
        }

        var pagina = await BuscarAsync(new ObtenerRegistrosAuditoriaQuery(ProgramaBecaId: programa, Pagina: 2, TamanoPagina: 2));

        Assert.Equal(5, pagina.TotalElementos);
        Assert.Equal(3, pagina.TotalPaginas);
        Assert.Equal(2, pagina.Elementos.Count);
    }

    [Fact]
    public async Task Debe_DetectarLaSecuenciaAlterada_Cuando_UnAdministradorManipulaLaBaseSaltandoseElTrigger()
    {
        var comando = CrearComando(TipoAccionAuditoria.Revocacion);
        var registrado = await RegistrarAsync(comando);
        await RegistrarAsync(CrearComando(TipoAccionAuditoria.Aprobacion));

        Assert.True((await VerificarAsync()).EsIntegra);

        // Un superusuario desactiva el trigger y reescribe la justificación: la cadena lo delata.
        await using (var dbContext = _fixture.CrearDbContext())
        {
            await dbContext.Database.ExecuteSqlRawAsync("ALTER TABLE audit.registro_auditoria DISABLE TRIGGER tr_registro_auditoria_inmutable");
            await dbContext.Database.ExecuteSqlAsync(
                $"UPDATE audit.registro_auditoria SET motivo_justificado = 'Justificación reescrita' WHERE secuencia = {registrado.Secuencia}");
            await dbContext.Database.ExecuteSqlRawAsync("ALTER TABLE audit.registro_auditoria ENABLE TRIGGER tr_registro_auditoria_inmutable");
        }

        var resultado = await VerificarAsync();

        Assert.False(resultado.EsIntegra);
        Assert.Equal(registrado.Secuencia, resultado.SecuenciaComprometida);
    }

    private async Task<PaginaResultado> BuscarAsync(ObtenerRegistrosAuditoriaQuery query)
    {
        await using var dbContext = _fixture.CrearDbContext();
        var resultado = await new ObtenerRegistrosAuditoriaQueryHandler(new RegistroAuditoriaLectura(dbContext)).HandleAsync(query);
        return new PaginaResultado(resultado.Elementos, resultado.TotalElementos, resultado.TotalPaginas);
    }

    private async Task<ResultadoIntegridadCadenaDto> VerificarAsync()
    {
        await using var dbContext = _fixture.CrearDbContext();
        return await new VerificarIntegridadCadenaQueryHandler(new RegistroAuditoriaLectura(dbContext), TimeProvider.System)
            .HandleAsync(new VerificarIntegridadCadenaQuery());
    }

    private async Task<RegistrarDecisionAuditadaResponse> RegistrarAsync(RegistrarDecisionAuditadaCommand comando)
    {
        await using var dbContext = _fixture.CrearDbContext();
        return await new RegistrarDecisionAuditadaCommandHandler(
            new RegistroAuditoriaRepository(dbContext), new UnitOfWork(dbContext), TimeProvider.System).HandleAsync(comando);
    }

    private static RegistrarDecisionAuditadaCommand CrearComando(
        TipoAccionAuditoria tipo,
        Guid? postulanteId = null,
        Guid? programaId = null,
        Guid? autorId = null,
        DateTimeOffset? fecha = null)
        => new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "ms-bec",
            fecha ?? new DateTimeOffset(2026, 12, 15, 9, 0, 0, TimeSpan.Zero),
            autorId ?? Guid.NewGuid(),
            "COORDINADOR_PROGRAMA",
            "Coordinador de Prueba",
            tipo,
            "Beca",
            Guid.NewGuid(),
            "ACTIVA",
            "SUSPENDIDA",
            "Decisión justificada por el comité.",
            PostulanteEstudianteId: postulanteId,
            BecaId: Guid.NewGuid(),
            ProgramaBecaId: programaId);

    private sealed record PaginaResultado(
        IReadOnlyList<RegistroAuditoriaDto> Elementos,
        long TotalElementos,
        int TotalPaginas);
}
