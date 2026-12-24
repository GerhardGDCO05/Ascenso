using Ascenso.Becas.Application.Comun;
using Ascenso.Becas.Application.Otorgamiento.Puertos;
using Ascenso.Becas.Application.Pausas.Comandos;
using Ascenso.Becas.Application.Pausas.Puertos;
using Ascenso.Becas.Domain.Enums;
using Ascenso.Becas.Domain.Pausas.Agregados;
using Ascenso.Becas.Domain.Pausas.Datos;
using Ascenso.Becas.Domain.Ports;
using Ascenso.Becas.Infrastructure.Adapters.Persistence.Repositorios;
using Ascenso.Becas.Infrastructure.Adapters.Persistence.UnidadDeTrabajo;
using Ascenso.Becas.Infrastructure.Adapters.Trabajos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Npgsql;
using NSubstitute;

namespace Ascenso.Becas.IntegrationTests.Persistencia;

[Collection(ColeccionPostgreSql.Nombre)]
public sealed class PausaAplazamientoPersistenciaTests
{
    private readonly PostgreSqlFixture _fixture;

    public PausaAplazamientoPersistenciaTests(PostgreSqlFixture fixture)
        => _fixture = fixture;

    [Fact]
    public async Task ComandosSolicitanYApruebanConBecaYSuspensionPersistidas()
    {
        var beca = DatosPrueba.CrearBecaActiva(DatosPrueba.CrearDatosBeca(),
            DatosPrueba.CrearContextoOperacion());
        await using (var inicio = _fixture.CrearContexto())
        {
            inicio.Becas.Add(beca);
            await inicio.SaveChangesAsync();
        }

        Guid pausaId;
        await using (var escritura = _fixture.CrearContexto())
        {
            var configuracion = Substitute.For<IConfiguracionPausaPrograma>();
            configuracion.ObtenerAsync(beca.ProgramaBecaId,
                beca.PeriodoVigenteActualId,
                Arg.Any<CancellationToken>())
                .Returns(new ConfiguracionPausaPrograma(2));
            var periodos = Substitute.For<IPeriodosAcademicosClient>();
            periodos.ObtenerActualAsync(Arg.Any<CancellationToken>())
                .Returns(new ResultadoPeriodoAcademico(
                    beca.PeriodoVigenteActualId, "2026-1", "Periodo vigente", 1,
                    new DateOnly(2026, 3, 1), new DateOnly(2026, 8, 31),
                    "ACTIVO", true));
            var movimientos = Substitute.For<IMovimientoPresupuestoPrograma>();
            var contextoActual = Substitute.For<IContextoOperacionActual>();
            contextoActual.UsuarioId.Returns(Guid.CreateVersion7());
            contextoActual.CorrelationId.Returns(Guid.CreateVersion7().ToString());
            var reloj = Substitute.For<IClock>();
            reloj.UtcNow.Returns(DatosPrueba.FechaBase);
            var comandos = new CasosUsoPausa(
                new PausaAplazamientoRepository(escritura),
                new BecaRepository(escritura),
                new CalendarioDesembolsoRepository(escritura),
                new ReporteAcademicoRepository(escritura), configuracion,
                periodos, new IntencionMovimientoFinancieroStore(escritura),
                movimientos, new UnidadDeTrabajo(escritura), contextoActual,
                reloj, Substitute.For<IOutboxBeca>());
            pausaId = await comandos.HandleAsync(new SolicitarPausaCommand(
                new DatosSolicitudPausa($"PAU-{Guid.NewGuid():N}", beca.Id,
                    TipoPausa.Pausa, "Licencia médica temporal",
                    new DateOnly(2026, 3, 2), new DateOnly(2026, 4, 2), 1,
                    "gs://ascenso/becas/soporte.pdf", new string('a', 64),
                    1024, "application/pdf")));
            await comandos.HandleAsync(new EvaluarPausaCommand(pausaId, true,
                "Licencia médica aprobada", new DateOnly(2026, 3, 20)));
        }

        await using var lectura = _fixture.CrearContexto();
        var pausa = await lectura.PausasAplazamientos.AsNoTracking()
            .SingleAsync(valor => valor.Id == pausaId);
        var becaReconstruida = await new BecaRepository(lectura).ObtenerPorIdAsync(beca.Id);
        Assert.Equal(EstadoPausa.AprobadaActiva, pausa.Estado);
        Assert.Equal(EstadoBeca.Suspendida, becaReconstruida!.Estado);
        Assert.Contains(becaReconstruida.Suspensiones,
            suspension => suspension.Id == pausa.SuspensionDesembolsoId);
    }

    [Fact]
    public async Task ReintentaAprobacionConMismaClaveTrasAckRemotoYRollbackLocal()
    {
        var contexto = DatosPrueba.CrearContextoOperacion();
        var beca = DatosPrueba.CrearBecaActiva(DatosPrueba.CrearDatosBeca(), contexto);
        var pausa = CrearPausa(beca.Id, contexto);
        await using (var inicio = _fixture.CrearContexto())
        {
            inicio.Becas.Add(beca);
            await new PausaAplazamientoRepository(inicio).AgregarAsync(pausa);
            await inicio.SaveChangesAsync();
        }

        var configuracion = Substitute.For<IConfiguracionPausaPrograma>();
        configuracion.ObtenerAsync(beca.ProgramaBecaId,
            beca.PeriodoVigenteActualId, Arg.Any<CancellationToken>())
            .Returns(new ConfiguracionPausaPrograma(2));
        var periodos = Substitute.For<IPeriodosAcademicosClient>();
        var movimientos = Substitute.For<IMovimientoPresupuestoPrograma>();
        var claves = new List<string>();
        movimientos.RegistrarAsync(Arg.Any<MovimientoPresupuestoPrograma>(),
                Arg.Any<CancellationToken>())
            .Returns(info =>
            {
                claves.Add(info.Arg<MovimientoPresupuestoPrograma>().ClaveIdempotencia);
                return Task.CompletedTask;
            });
        var contextoActual = Substitute.For<IContextoOperacionActual>();
        contextoActual.UsuarioId.Returns(Guid.CreateVersion7());
        contextoActual.CorrelationId.Returns(Guid.CreateVersion7().ToString());
        var reloj = Substitute.For<IClock>();
        reloj.UtcNow.Returns(DatosPrueba.FechaBase);
        var comando = new EvaluarPausaCommand(pausa.Id, true,
            "Licencia médica aprobada", new DateOnly(2026, 3, 20));

        await using (var fallida = _fixture.CrearContexto())
        {
            var outbox = Substitute.For<IOutboxBeca>();
            outbox.EncolarAsync(Arg.Any<Ascenso.Becas.Domain.Comun.IDomainEvent>(),
                    Arg.Any<int>(), Arg.Any<CancellationToken>())
                .Returns(Task.FromException(new InvalidOperationException("Fallo local.")));
            var casos = new CasosUsoPausa(new PausaAplazamientoRepository(fallida),
                new BecaRepository(fallida), new CalendarioDesembolsoRepository(fallida),
                new ReporteAcademicoRepository(fallida), configuracion, periodos,
                new IntencionMovimientoFinancieroStore(fallida), movimientos,
                new UnidadDeTrabajo(fallida), contextoActual, reloj, outbox);
            await Assert.ThrowsAsync<InvalidOperationException>(() => casos.HandleAsync(comando));
        }

        Assert.Single(claves);
        await using var recuperacion = _fixture.CrearContexto();
        var store = new IntencionMovimientoFinancieroStore(recuperacion);
        Assert.NotNull(await store.ObtenerAsync(claves[0]));
        Assert.Equal(EstadoPausa.Solicitada,
            (await recuperacion.PausasAplazamientos.SingleAsync(item => item.Id == pausa.Id)).Estado);
        configuracion.ObtenerAsync(beca.ProgramaBecaId,
            beca.PeriodoVigenteActualId, Arg.Any<CancellationToken>())
            .Returns((ConfiguracionPausaPrograma?)null);
        var casosRecuperacion = new CasosUsoPausa(
            new PausaAplazamientoRepository(recuperacion),
            new BecaRepository(recuperacion), new CalendarioDesembolsoRepository(recuperacion),
            new ReporteAcademicoRepository(recuperacion), configuracion, periodos,
            store, movimientos, new UnidadDeTrabajo(recuperacion),
            contextoActual, reloj, Substitute.For<IOutboxBeca>());
        using var proveedor = new ServiceCollection()
            .AddSingleton(casosRecuperacion).BuildServiceProvider();
        var job = new ReconciliarMovimientosFinancierosJob(store, proveedor,
            Options.Create(new OpcionesTrabajosHangfire()),
            NullLogger<ReconciliarMovimientosFinancierosJob>.Instance);
        await job.Ejecutar();

        Assert.Equal([claves[0], claves[0]], claves);
        Assert.Equal(EstadoPausa.AprobadaActiva,
            (await recuperacion.PausasAplazamientos.SingleAsync(item => item.Id == pausa.Id)).Estado);
        Assert.Null(await store.ObtenerAsync(claves[0]));
    }

    [Fact]
    public async Task ReconstruyeSolicitudAprobadaYSuspensionVinculada()
    {
        var contexto = DatosPrueba.CrearContextoOperacion();
        var beca = DatosPrueba.CrearBecaActiva(DatosPrueba.CrearDatosBeca(), contexto);
        var pausa = CrearPausa(beca.Id, contexto);
        pausa.IniciarRevision(contexto);
        pausa.Aprobar("Licencia médica aprobada", "Nuevo reporte académico",
            new DateOnly(2026, 3, 20), contexto);
        var suspension = beca.Suspender(TipoSuspensionBeca.PausaAplazamiento,
            pausa.Motivo, "Nuevo reporte académico", pausa.FechaInicio,
            pausa.FechaRevisionObligatoria, false,
            new Ascenso.Becas.Domain.Otorgamiento.ValueObjects.ContextoOperacion(
                contexto.UsuarioAutorId, contexto.CorrelacionId, contexto.Fecha,
                "Licencia médica aprobada"));
        pausa.VincularSuspension(suspension.Id, contexto);

        await using (var escritura = _fixture.CrearContexto())
        {
            escritura.Becas.Add(beca);
            await new PausaAplazamientoRepository(escritura).AgregarAsync(pausa);
            await escritura.SaveChangesAsync();
        }

        await using var lectura = _fixture.CrearContexto();
        await using var transaccion = await lectura.Database.BeginTransactionAsync();
        var repositorio = new PausaAplazamientoRepository(lectura);
        var reconstruida = await repositorio.ObtenerParaActualizarAsync(pausa.Id);

        Assert.NotNull(reconstruida);
        Assert.Equal(EstadoPausa.AprobadaActiva, reconstruida.Estado);
        Assert.Equal(TipoPausa.Pausa, reconstruida.TipoPausa);
        Assert.Equal(suspension.Id, reconstruida.SuspensionDesembolsoId);
        Assert.Equal(pausa.Version, reconstruida.Version);
        Assert.Equal(pausa.HashDocumentoSoporteSha256,
            reconstruida.HashDocumentoSoporteSha256);
        Assert.True(await repositorio.ExisteAbiertaPorBecaAsync(beca.Id));
    }

    [Fact]
    public async Task ImpideDosPausasAbiertasDeLaMismaBeca()
    {
        var contexto = DatosPrueba.CrearContextoOperacion();
        var beca = DatosPrueba.CrearBecaActiva(DatosPrueba.CrearDatosBeca(), contexto);
        await using (var escritura = _fixture.CrearContexto())
        {
            escritura.Becas.Add(beca);
            escritura.PausasAplazamientos.Add(CrearPausa(beca.Id, contexto));
            await escritura.SaveChangesAsync();
        }

        await using var duplicado = _fixture.CrearContexto();
        duplicado.PausasAplazamientos.Add(CrearPausa(beca.Id, contexto));
        var error = await Assert.ThrowsAsync<DbUpdateException>(() =>
            duplicado.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.UniqueViolation,
            Assert.IsType<PostgresException>(error.InnerException).SqlState);
    }

    private static PausaAplazamiento CrearPausa(Guid becaId,
        Ascenso.Becas.Domain.Otorgamiento.ValueObjects.ContextoOperacion contexto)
        => PausaAplazamiento.Solicitar(new DatosSolicitudPausa(
            $"PAU-{Guid.NewGuid():N}", becaId, TipoPausa.Pausa,
            "Licencia médica temporal", new DateOnly(2026, 3, 2),
            new DateOnly(2026, 4, 2), 1, "gs://ascenso/becas/soporte.pdf",
            new string('a', 64), 1024, "application/pdf"), 2, contexto);
}
