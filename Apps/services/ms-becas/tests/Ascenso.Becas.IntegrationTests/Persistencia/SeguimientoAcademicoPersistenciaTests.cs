using Ascenso.Becas.Application.Comun;
using Ascenso.Becas.Application.Excepciones;
using Ascenso.Becas.Application.Otorgamiento.Puertos;
using Ascenso.Becas.Application.SeguimientoAcademico.Comandos.AplicarConsecuenciaPermanencia;
using Ascenso.Becas.Application.SeguimientoAcademico.Comandos.ConfirmarEvaluacionPermanencia;
using Ascenso.Becas.Application.SeguimientoAcademico.Comandos.EvaluarPermanencia;
using Ascenso.Becas.Application.SeguimientoAcademico.Comandos.RegistrarReporteAcademico;
using Ascenso.Becas.Application.SeguimientoAcademico.Consultas.ObtenerEvaluacionPermanencia;
using Ascenso.Becas.Application.SeguimientoAcademico.Consultas.ObtenerReporteAcademico;
using Ascenso.Becas.Application.SeguimientoAcademico.Dtos;
using Ascenso.Becas.Application.SeguimientoAcademico.Puertos;
using Ascenso.Becas.Domain.Comun;
using Ascenso.Becas.Domain.Desembolsos.Agregados;
using Ascenso.Becas.Domain.Desembolsos.Datos;
using Ascenso.Becas.Domain.Enums;
using Ascenso.Becas.Domain.Otorgamiento.Agregados;
using Ascenso.Becas.Domain.Otorgamiento.Eventos;
using Ascenso.Becas.Domain.Ports;
using Ascenso.Becas.Domain.SeguimientoAcademico.Agregados;
using Ascenso.Becas.Domain.SeguimientoAcademico.Datos;
using Ascenso.Becas.Domain.SeguimientoAcademico.Eventos;
using Ascenso.Becas.Domain.Servicios;
using Ascenso.Becas.Domain.ValueObjects;
using Ascenso.Becas.Infrastructure.Adapters.Persistence.Consultas;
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
public sealed class SeguimientoAcademicoPersistenciaTests
{
    private readonly PostgreSqlFixture _fixture;

    public SeguimientoAcademicoPersistenciaTests(PostgreSqlFixture fixture)
        => _fixture = fixture;

    [Theory]
    [InlineData(FuenteReporte.Becario, false)]
    [InlineData(FuenteReporte.Universidad, true)]
    public async Task RegistraDesdeAmbasFuentesYAlertaSoloSiEsTardio(
        FuenteReporte fuente, bool tardio)
    {
        var beca = DatosPrueba.CrearBecaActiva(DatosPrueba.CrearDatosBeca() with
        {
            UniversidadAliadaId = Guid.CreateVersion7(),
            CarreraId = Guid.CreateVersion7()
        },
            DatosPrueba.CrearContextoOperacion());
        await using (var escritura = _fixture.CrearContexto())
        {
            escritura.Becas.Add(beca);
            await escritura.SaveChangesAsync();
        }

        await using var contexto = _fixture.CrearContexto();
        var consultas = new ConsultasBeca(contexto);
        var destino = await consultas.ObtenerDestinoReporteAsync(beca.CodigoBeca);
        Assert.Equal(beca.Id, destino!.BecaId);
        Assert.Equal(beca.UniversidadAliadaId, destino.UniversidadAliadaId);
        Assert.Equal(beca.PeriodoVigenteActualId, destino.PeriodoAcademicoId);
        Assert.Null(await consultas.ObtenerDestinoReporteAsync("INEXISTENTE"));
        var calendario = Substitute.For<ICalendarioAcademicoPrograma>();
        calendario.ObtenerFechaLimiteReporteAsync(beca.ProgramaBecaId,
            beca.PeriodoVigenteActualId, Arg.Any<CancellationToken>())
            .Returns(tardio ? new DateOnly(2026, 2, 28) : new DateOnly(2026, 3, 1));
        var eventos = new List<IDomainEvent>();
        var outbox = Substitute.For<IOutboxBeca>();
        outbox.EncolarAsync(Arg.Any<IDomainEvent>(), Arg.Any<int>(),
            Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        outbox.When(valor => valor.EncolarAsync(Arg.Any<IDomainEvent>(),
            Arg.Any<int>(), Arg.Any<CancellationToken>()))
            .Do(llamada => eventos.Add(llamada.ArgAt<IDomainEvent>(0)));
        var contextoActual = Substitute.For<IContextoOperacionActual>();
        contextoActual.UsuarioId.Returns(Guid.CreateVersion7());
        contextoActual.CorrelationId.Returns(Guid.CreateVersion7().ToString());
        var reloj = Substitute.For<IClock>();
        reloj.UtcNow.Returns(DatosPrueba.FechaBase);
        var registrar = new RegistrarReporteAcademicoHandler(
            new BecaRepository(contexto), new ReporteAcademicoRepository(contexto),
            calendario, new UnidadDeTrabajo(contexto), outbox, contextoActual, reloj);

        var comando = CrearComandoRegistro(beca.Id, beca.PeriodoVigenteActualId, fuente) with
        {
            UniversidadAliadaId = beca.UniversidadAliadaId!.Value
        };
        var resultado = await registrar.HandleAsync(comando);
        await Assert.ThrowsAsync<ConflictoOperacionException>(() => registrar.HandleAsync(comando));

        Assert.Equal(tardio, resultado.EntregaTardia);
        await outbox.Received(1).EncolarMensajeAsync(
            Arg.Is<Ascenso.Contratos.Auditoria.EventoIntegracion<Ascenso.Contratos.Auditoria.HechoReportable>>(
                hecho => hecho.Payload.TipoHecho == "RESULTADO_ACADEMICO_REGISTRADO"
                    && hecho.Payload.BecaId == beca.Id
                    && hecho.Payload.UniversidadAliadaId == beca.UniversidadAliadaId
                    && hecho.Payload.CarreraId == beca.CarreraId
                    && hecho.Payload.PromedioAcademico == comando.PromedioPeriodo),
            Arg.Any<CancellationToken>());
        Assert.Single(eventos.OfType<ReporteAcademicoEntregadoEvento>());
        Assert.Equal(tardio ? 1 : 0,
            eventos.OfType<AlertaReporteAcademicoTardioEvento>().Count());
        Assert.True(await contexto.ReportesAcademicos.AnyAsync(
            reporte => reporte.Id == resultado.Id));
    }

    [Theory]
    [InlineData(TipoSuspensionBeca.PausaAplazamiento, 0, 'd')]
    [InlineData(TipoSuspensionBeca.PausaAplazamiento, 1, 'a')]
    [InlineData(TipoSuspensionBeca.Manual, 1, 'd')]
    public async Task RechazaEntregaSinEvidenciaNuevaPosteriorAUnaPausa(
        TipoSuspensionBeca tipo, int minutosTrasSuspender, char caracterHash)
    {
        var beca = DatosPrueba.CrearBecaActiva(DatosPrueba.CrearDatosBeca(),
            DatosPrueba.CrearContextoOperacion());
        var instantePausa = DatosPrueba.FechaBase.AddDays(1);
        beca.Suspender(tipo, "Licencia documentada", "Nuevo reporte", new DateOnly(2026, 3, 2),
            new DateOnly(2026, 3, 10), false,
            new(Guid.CreateVersion7(), Guid.CreateVersion7(), instantePausa, "Licencia documentada"));
        var comando = CrearComandoRegistro(beca.Id, beca.PeriodoVigenteActualId, FuenteReporte.Becario);
        var previo = ReporteAcademico.Registrar(new DatosReporteAcademico(
            beca.Id, beca.PeriodoVigenteActualId, 17m, 5, 0, 0, 20,
            EstadoMatricula.Matriculado, comando.UrlComprobanteNotasFirebase, comando.HashComprobanteSha256,
            1024, "application/pdf", FuenteReporte.Becario, comando.UniversidadAliadaId,
            new DateOnly(2026, 3, 15)), DatosPrueba.CrearContextoOperacion());
        await using (var escritura = _fixture.CrearContexto())
        {
            escritura.Becas.Add(beca);
            escritura.ReportesAcademicos.Add(previo);
            await escritura.SaveChangesAsync();
        }

        await using var contexto = _fixture.CrearContexto();
        var calendario = Substitute.For<ICalendarioAcademicoPrograma>();
        calendario.ObtenerFechaLimiteReporteAsync(beca.ProgramaBecaId, beca.PeriodoVigenteActualId,
            Arg.Any<CancellationToken>()).Returns(new DateOnly(2026, 3, 15));
        var autor = Substitute.For<IContextoOperacionActual>();
        autor.UsuarioId.Returns(Guid.CreateVersion7());
        autor.CorrelationId.Returns(Guid.CreateVersion7().ToString());
        var reloj = Substitute.For<IClock>();
        reloj.UtcNow.Returns(instantePausa.AddMinutes(minutosTrasSuspender));
        var registrar = new RegistrarReporteAcademicoHandler(
            new BecaRepository(contexto), new ReporteAcademicoRepository(contexto),
            calendario, new UnidadDeTrabajo(contexto), Substitute.For<IOutboxBeca>(), autor, reloj);

        await Assert.ThrowsAsync<ConflictoOperacionException>(() => registrar.HandleAsync(comando with
        {
            HashComprobanteSha256 = new string(caracterHash, 64)
        }));
        Assert.Equal(previo.Id, await contexto.ReportesAcademicos.Where(r => r.BecaId == beca.Id)
            .Select(r => r.Id).SingleAsync());
    }

    [Fact]
    public async Task RechazaRegistroSinFechaLimiteOficial()
    {
        var beca = DatosPrueba.CrearBecaActiva(DatosPrueba.CrearDatosBeca(),
            DatosPrueba.CrearContextoOperacion());
        await using (var escritura = _fixture.CrearContexto())
        {
            escritura.Becas.Add(beca);
            await escritura.SaveChangesAsync();
        }

        await using var contexto = _fixture.CrearContexto();
        var calendario = Substitute.For<ICalendarioAcademicoPrograma>();
        calendario.ObtenerFechaLimiteReporteAsync(Arg.Any<Guid>(),
            Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns((DateOnly?)null);
        var registrar = new RegistrarReporteAcademicoHandler(
            new BecaRepository(contexto), new ReporteAcademicoRepository(contexto),
            calendario, new UnidadDeTrabajo(contexto), Substitute.For<IOutboxBeca>(),
            Substitute.For<IContextoOperacionActual>(), Substitute.For<IClock>());

        var error = await Assert.ThrowsAsync<ConfiguracionProgramaNoDisponibleException>(
            () => registrar.HandleAsync(CrearComandoRegistro(beca.Id,
                beca.PeriodoVigenteActualId, FuenteReporte.Becario)));
        Assert.Equal(422, error.EstadoHttp);
        Assert.False(await contexto.ReportesAcademicos.AnyAsync(
            reporte => reporte.BecaId == beca.Id));
    }

    [Fact]
    public async Task RechazaEvaluacionSinSnapshotDeCondiciones()
    {
        var beca = Beca.CrearOtorgada(DatosPrueba.CrearDatosBeca(),
            DatosPrueba.CrearContextoOperacion());
        var reporte = ReporteAcademico.Registrar(new DatosReporteAcademico(
            beca.Id, beca.PeriodoVigenteActualId, 17m, 5, 0, 0, 20,
            EstadoMatricula.Matriculado, "gs://becas/reportes/notas.pdf",
            new string('a', 64), 1024, "application/pdf", FuenteReporte.Becario,
            Guid.CreateVersion7(), new DateOnly(2026, 3, 1)),
            DatosPrueba.CrearContextoOperacion());
        await using (var escritura = _fixture.CrearContexto())
        {
            escritura.Becas.Add(beca);
            escritura.ReportesAcademicos.Add(reporte);
            await escritura.SaveChangesAsync();
        }

        await using var contexto = _fixture.CrearContexto();
        var evaluar = new EvaluarPermanenciaHandler(
            new ReporteAcademicoRepository(contexto), new BecaRepository(contexto),
            new UnidadDeTrabajo(contexto), Substitute.For<IContextoOperacionActual>(),
            Substitute.For<IClock>(), Substitute.For<IOutboxBeca>());
        var error = await Assert.ThrowsAsync<ConfiguracionProgramaNoDisponibleException>(
            () => evaluar.HandleAsync(new EvaluarPermanenciaCommand(reporte.Id)));
        Assert.Equal(422, error.EstadoHttp);
        Assert.Null((await contexto.ReportesAcademicos.AsNoTracking()
            .Include(valor => valor.Evaluacion)
            .SingleAsync(valor => valor.Id == reporte.Id)).Evaluacion);
    }

    private static RegistrarReporteAcademicoCommand CrearComandoRegistro(
        Guid becaId, Guid periodoId, FuenteReporte fuente)
        => new(becaId, periodoId, 17m, 5, 0, 0, 20,
            EstadoMatricula.Matriculado, "gs://becas/reportes/notas.pdf",
            new string('a', 64), 1024, "application/pdf", fuente,
            Guid.CreateVersion7(), 40,
            "gs://becas/servicio/constancia.pdf", new string('b', 64));

    [Fact]
    public async Task EvaluaConfirmaYConsultaElReporteConLaFotografiaDeLaOferta()
    {
        var beca = DatosPrueba.CrearBecaActiva(DatosPrueba.CrearDatosBeca(),
            DatosPrueba.CrearContextoOperacion());
        var reporte = ReporteAcademico.Registrar(new DatosReporteAcademico(
            beca.Id, beca.PeriodoVigenteActualId, 12m, 5, 0, 0, 20,
            EstadoMatricula.Matriculado, "gs://becas/reportes/notas.pdf",
            new string('a', 64), 1024, "application/pdf", FuenteReporte.Universidad,
            Guid.CreateVersion7(), new DateOnly(2026, 3, 1), 40,
            "gs://becas/servicio/constancia.pdf", new string('b', 64)),
            DatosPrueba.CrearContextoOperacion());
        await using (var escritura = _fixture.CrearContexto())
        {
            escritura.Becas.Add(beca);
            escritura.ReportesAcademicos.Add(reporte);
            await escritura.SaveChangesAsync();
        }

        await using var contexto = _fixture.CrearContexto();
        var reportes = new ReporteAcademicoRepository(contexto);
        var usuario = Guid.CreateVersion7();
        var contextoActual = Substitute.For<IContextoOperacionActual>();
        contextoActual.UsuarioId.Returns(usuario);
        contextoActual.CorrelationId.Returns(Guid.CreateVersion7().ToString());
        var reloj = Substitute.For<IClock>();
        reloj.UtcNow.Returns(DatosPrueba.FechaBase);
        var unidad = new UnidadDeTrabajo(contexto);
        var outbox = Substitute.For<IOutboxBeca>();

        var evaluar = new EvaluarPermanenciaHandler(reportes,
            new BecaRepository(contexto), unidad, contextoActual, reloj, outbox);
        var evaluacion = await evaluar.HandleAsync(new EvaluarPermanenciaCommand(reporte.Id));
        Assert.False(evaluacion.CumpleCondiciones);
        Assert.Equal(ConsecuenciaPermanencia.LlamadoAtencion,
            evaluacion.ConsecuenciaRecomendada);
        Assert.Equal(4, evaluacion.DetalleCondiciones.Count);
        var evaluacionPersistida = await contexto.ReportesAcademicos.AsNoTracking()
            .Include(valor => valor.Evaluacion!)
            .ThenInclude(valor => valor.DetalleCondiciones)
            .SingleAsync(valor => valor.Id == reporte.Id);
        Assert.Equal(4, evaluacionPersistida.Evaluacion?.DetalleCondiciones.Count);

        var aplicar = new AplicarConsecuenciaPermanenciaHandler(
            reportes, unidad, contextoActual, reloj, outbox,
            new BecaRepository(contexto), new CalendarioDesembolsoRepository(contexto),
            Substitute.For<IMovimientoPresupuestoPrograma>(),
            Substitute.For<IIntencionMovimientoFinancieroStore>(),
            Substitute.For<IOtpClient>(),
            Substitute.For<IIntentoRevocacionAcademicaStore>());
        await Assert.ThrowsAsync<ConflictoOperacionException>(() =>
            aplicar.HandleAsync(new AplicarConsecuenciaPermanenciaCommand(reporte.Id)));

        var confirmar = new ConfirmarEvaluacionPermanenciaHandler(
            reportes, unidad, contextoActual, reloj);
        var confirmada = await confirmar.HandleAsync(
            new ConfirmarEvaluacionPermanenciaCommand(reporte.Id, true,
                "Cumple las condiciones", "Continuar en el siguiente periodo"));
        Assert.Equal(EstadoConsecuencia.Confirmada, confirmada.EstadoConfirmacion);
        Assert.Equal(usuario, confirmada.EvaluadoPorCoordinadorId);

        var aplicada = await aplicar.HandleAsync(
            new AplicarConsecuenciaPermanenciaCommand(reporte.Id));
        Assert.Equal(ConsecuenciaPermanencia.LlamadoAtencion,
            aplicada.ConsecuenciaAplicada);
        Assert.Equal(EstadoBeca.Activa,
            (await contexto.Becas.SingleAsync(valor => valor.Id == beca.Id)).Estado);
        await outbox.Received(1).EncolarAsync(
            Arg.Is<IDomainEvent>(evento => evento is EvaluacionPermanenciaRegistradaEvento),
            Arg.Any<int>(), Arg.Any<CancellationToken>());
        await outbox.Received(1).EncolarAsync(
            Arg.Is<IDomainEvent>(evento => evento is ConsecuenciaPermanenciaAplicadaEvento),
            Arg.Any<int>(), Arg.Any<CancellationToken>());
        await Assert.ThrowsAsync<ConflictoOperacionException>(() =>
            aplicar.HandleAsync(new AplicarConsecuenciaPermanenciaCommand(reporte.Id)));

        var consultaReporte = await new ObtenerReporteAcademicoHandler(reportes)
            .HandleAsync(new ObtenerReporteAcademicoQuery(reporte.Id));
        var consultaEvaluacion = await new ObtenerEvaluacionPermanenciaHandler(reportes)
            .HandleAsync(new ObtenerEvaluacionPermanenciaQuery(evaluacion.Id));
        Assert.Equal(EstadoReporteAcademico.Aprobado, consultaReporte.Estado);
        Assert.Equal(FuenteReporte.Universidad, consultaReporte.FuenteEntrega);
        Assert.Equal(4, consultaEvaluacion.DetalleCondiciones.Count);
        var listado = await new ConsultasBeca(contexto).ListarReportesAcademicosAsync(
            new FiltroListadoReportesAcademicos(null, null, null, null, beca.Id, beca.PostulanteEstudianteId,
                null, 1, 10));
        var visible = Assert.Single(listado.Items).Evaluacion;
        Assert.NotNull(visible);
        Assert.Equal(4, visible.DetalleCondiciones.Count);
        Assert.Equal(confirmada.SiguientePasoBecario, visible.SiguientePasoBecario);
        var reportePorPeriodo = await reportes.ObtenerPorBecaYPeriodoParaConsultaAsync(
            beca.Id, beca.PeriodoVigenteActualId);
        Assert.Equal(reporte.Id, reportePorPeriodo?.Id);
    }

    [Theory]
    [InlineData(ConsecuenciaPermanencia.Suspension)]
    [InlineData(ConsecuenciaPermanencia.Revocacion)]
    public async Task ReporteTardioYEvaluacionConConsecuenciaPendienteNoCambianLaBeca(
        ConsecuenciaPermanencia consecuencia)
    {
        var datos = DatosPrueba.CrearDatosBeca();
        var operacion = DatosPrueba.CrearContextoOperacion();
        var beca = Beca.CrearOtorgada(datos, operacion);
        var oferta = beca.EmitirOferta(DatosPrueba.CrearDatosOferta(datos) with
        {
            CondicionesSnapshot = new CondicionesPermanencia(
                13m, 4, 1, 40, consecuencia)
        }, operacion);
        beca.AceptarOferta(oferta.Id, operacion);
        var historialInicial = beca.Historial.Count;
        await using (var escritura = _fixture.CrearContexto())
        {
            escritura.Becas.Add(beca);
            await escritura.SaveChangesAsync();
        }

        await using var contexto = _fixture.CrearContexto();
        var reportes = new ReporteAcademicoRepository(contexto);
        var unidad = new UnidadDeTrabajo(contexto);
        var calendario = Substitute.For<ICalendarioAcademicoPrograma>();
        calendario.ObtenerFechaLimiteReporteAsync(beca.ProgramaBecaId,
            beca.PeriodoVigenteActualId, Arg.Any<CancellationToken>())
            .Returns(new DateOnly(2026, 2, 28));
        var eventos = new List<IDomainEvent>();
        var outbox = Substitute.For<IOutboxBeca>();
        outbox.EncolarAsync(Arg.Any<IDomainEvent>(), Arg.Any<int>(),
            Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        outbox.When(valor => valor.EncolarAsync(Arg.Any<IDomainEvent>(),
            Arg.Any<int>(), Arg.Any<CancellationToken>()))
            .Do(llamada => eventos.Add(llamada.ArgAt<IDomainEvent>(0)));
        var contextoActual = Substitute.For<IContextoOperacionActual>();
        contextoActual.UsuarioId.Returns(Guid.CreateVersion7());
        contextoActual.CorrelationId.Returns(Guid.CreateVersion7().ToString());
        var reloj = Substitute.For<IClock>();
        reloj.UtcNow.Returns(DatosPrueba.FechaBase);

        var registrar = new RegistrarReporteAcademicoHandler(
            new BecaRepository(contexto), reportes, calendario, unidad,
            outbox, contextoActual, reloj);
        var comando = CrearComandoRegistro(beca.Id,
            beca.PeriodoVigenteActualId, FuenteReporte.Becario);
        await Assert.ThrowsAsync<SolicitudInvalidaException>(() => registrar.HandleAsync(
            comando with { HorasServicioCumplidas = null, UrlComprobanteServicio = null, HashComprobanteServicioSha256 = null }));
        var reporte = await registrar.HandleAsync(
            comando with { PromedioPeriodo = 12m });
        Assert.True(reporte.EntregaTardia);

        var evaluar = new EvaluarPermanenciaHandler(reportes,
            new BecaRepository(contexto), unidad, contextoActual, reloj, outbox);
        var evaluacion = await evaluar.HandleAsync(
            new EvaluarPermanenciaCommand(reporte.Id));
        Assert.Equal(consecuencia, evaluacion.ConsecuenciaRecomendada);

        var confirmar = new ConfirmarEvaluacionPermanenciaHandler(
            reportes, unidad, contextoActual, reloj);
        await confirmar.HandleAsync(new ConfirmarEvaluacionPermanenciaCommand(
            reporte.Id, true, "Promedio menor al mínimo",
            "Presentar plan de recuperación académica"));

        var movimientos = Substitute.For<IMovimientoPresupuestoPrograma>();
        movimientos.AsegurarDisponibleAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new DependenciaNoDisponibleException("MS-PRG")));
        var aplicar = new AplicarConsecuenciaPermanenciaHandler(
            reportes, unidad, contextoActual, reloj, outbox,
            new BecaRepository(contexto), new CalendarioDesembolsoRepository(contexto),
            movimientos, Substitute.For<IIntencionMovimientoFinancieroStore>(),
            Substitute.For<IOtpClient>(),
            Substitute.For<IIntentoRevocacionAcademicaStore>());
        if (consecuencia == ConsecuenciaPermanencia.Suspension)
            await Assert.ThrowsAsync<DependenciaNoDisponibleException>(() =>
                aplicar.HandleAsync(new AplicarConsecuenciaPermanenciaCommand(reporte.Id)));
        else
            await Assert.ThrowsAsync<SolicitudInvalidaException>(() =>
                aplicar.HandleAsync(new AplicarConsecuenciaPermanenciaCommand(reporte.Id)));

        Assert.Single(eventos.OfType<ReporteAcademicoEntregadoEvento>());
        Assert.Single(eventos.OfType<AlertaReporteAcademicoTardioEvento>());
        Assert.Single(eventos.OfType<EvaluacionPermanenciaRegistradaEvento>());
        Assert.Empty(eventos.OfType<ConsecuenciaPermanenciaAplicadaEvento>());
        await using var verificacion = _fixture.CrearContexto();
        var becaPersistida = await verificacion.Becas.SingleAsync(valor => valor.Id == beca.Id);
        var reportePersistido = await verificacion.ReportesAcademicos
            .Include(valor => valor.Evaluacion)
            .SingleAsync(valor => valor.Id == reporte.Id);
        Assert.Equal(EstadoBeca.Activa, becaPersistida.Estado);
        Assert.Equal(historialInicial, await verificacion.HistorialEstadosBeca
            .CountAsync(valor => valor.BecaId == beca.Id));
        Assert.Equal(EstadoConsecuencia.Confirmada,
            reportePersistido.Evaluacion?.EstadoConfirmacion);
        Assert.Null(reportePersistido.Evaluacion?.ConsecuenciaAplicada);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SuspensionAcademicaConMovimientoConfirmadoORechazadoMantieneConsistencia(
        bool fallarMovimiento)
    {
        var datos = DatosPrueba.CrearDatosBeca();
        var operacion = DatosPrueba.CrearContextoOperacion();
        var beca = Beca.CrearOtorgada(datos, operacion);
        var oferta = beca.EmitirOferta(DatosPrueba.CrearDatosOferta(datos) with
        {
            CondicionesSnapshot = new CondicionesPermanencia(
                13m, 4, 1, 40, ConsecuenciaPermanencia.Suspension)
        }, operacion);
        beca.AceptarOferta(oferta.Id, operacion);
        await using (var inicio = _fixture.CrearContexto())
        {
            inicio.Becas.Add(beca);
            await inicio.SaveChangesAsync();
        }

        await using var contexto = _fixture.CrearContexto();
        var reportes = new ReporteAcademicoRepository(contexto);
        var unidad = new UnidadDeTrabajo(contexto);
        var calendario = Substitute.For<ICalendarioAcademicoPrograma>();
        calendario.ObtenerFechaLimiteReporteAsync(beca.ProgramaBecaId,
            beca.PeriodoVigenteActualId, Arg.Any<CancellationToken>())
            .Returns(new DateOnly(2026, 2, 28));
        var outbox = Substitute.For<IOutboxBeca>();
        var actual = Substitute.For<IContextoOperacionActual>();
        actual.UsuarioId.Returns(Guid.CreateVersion7());
        actual.CorrelationId.Returns(Guid.CreateVersion7().ToString());
        var reloj = Substitute.For<IClock>();
        reloj.UtcNow.Returns(DatosPrueba.FechaBase);
        var registrar = new RegistrarReporteAcademicoHandler(
            new BecaRepository(contexto), reportes, calendario, unidad,
            outbox, actual, reloj);
        var datosReporte = CrearComandoRegistro(beca.Id,
            beca.PeriodoVigenteActualId, FuenteReporte.Becario);
        datosReporte = datosReporte with { PromedioPeriodo = 12m };
        var reporte = await registrar.HandleAsync(datosReporte);
        var evaluar = new EvaluarPermanenciaHandler(reportes,
            new BecaRepository(contexto), unidad, actual, reloj, outbox);
        var evaluacion = await evaluar.HandleAsync(
            new EvaluarPermanenciaCommand(reporte.Id));
        Assert.Equal(ConsecuenciaPermanencia.Suspension,
            evaluacion.ConsecuenciaRecomendada);
        var confirmar = new ConfirmarEvaluacionPermanenciaHandler(
            reportes, unidad, actual, reloj);
        await confirmar.HandleAsync(new ConfirmarEvaluacionPermanenciaCommand(
            reporte.Id, true, "Promedio menor al mínimo del programa",
            "Presentar un plan de recuperación académica"));

        var movimientos = Substitute.For<IMovimientoPresupuestoPrograma>();
        if (fallarMovimiento)
            movimientos.RegistrarAsync(Arg.Any<MovimientoPresupuestoPrograma>(),
                    Arg.Any<CancellationToken>())
                .Returns(Task.FromException(
                    new DependenciaNoDisponibleException("MS-PRG")));
        var intenciones = Substitute.For<IIntencionMovimientoFinancieroStore>();
        var aplicar = new AplicarConsecuenciaPermanenciaHandler(
            reportes, unidad, actual, reloj, outbox,
            new BecaRepository(contexto), new CalendarioDesembolsoRepository(contexto),
            movimientos, intenciones, Substitute.For<IOtpClient>(),
            Substitute.For<IIntentoRevocacionAcademicaStore>());
        await Assert.ThrowsAsync<SolicitudInvalidaException>(() =>
            aplicar.HandleAsync(new AplicarConsecuenciaPermanenciaCommand(reporte.Id, "123456")));
        await intenciones.DidNotReceive().GuardarAsync(Arg.Any<IntencionMovimientoFinanciero>(), Arg.Any<CancellationToken>());
        if (fallarMovimiento)
            await Assert.ThrowsAsync<DependenciaNoDisponibleException>(() =>
                aplicar.HandleAsync(new AplicarConsecuenciaPermanenciaCommand(reporte.Id)));
        else
        {
            var aplicada = await aplicar.HandleAsync(
                new AplicarConsecuenciaPermanenciaCommand(reporte.Id));
            Assert.Equal(ConsecuenciaPermanencia.Suspension,
                aplicada.ConsecuenciaAplicada);
        }
        await movimientos.Received(1).RegistrarAsync(
            Arg.Is<MovimientoPresupuestoPrograma>(item =>
                item.BecaId == beca.Id
                && item.Tipo == TipoMovimientoPresupuestoPrograma.Suspension
                && item.Monto == beca.MontoComprometidoPeriodoActual),
            Arg.Any<CancellationToken>());
        await intenciones.Received(1).GuardarAsync(
            Arg.Is<IntencionMovimientoFinanciero>(item =>
                item.ConsecuenciaAcademica != null
                && item.ConsecuenciaAcademica.ReporteAcademicoId == reporte.Id),
            Arg.Any<CancellationToken>());
        await using var lectura = _fixture.CrearContexto();
        var becaGuardada = await new BecaRepository(lectura).ObtenerPorIdAsync(beca.Id);
        var reporteGuardado = await lectura.ReportesAcademicos
            .Include(item => item.Evaluacion)
            .SingleAsync(item => item.Id == reporte.Id);
        if (fallarMovimiento)
        {
            Assert.Equal(EstadoBeca.Activa, becaGuardada!.Estado);
            Assert.Null(reporteGuardado.Evaluacion?.ConsecuenciaAplicada);
            await intenciones.DidNotReceive().EliminarEnTransaccionAsync(
                Arg.Any<string>(), Arg.Any<CancellationToken>());
        }
        else
        {
            Assert.Equal(EstadoBeca.Suspendida, becaGuardada!.Estado);
            VerificarAuditoria(outbox, actual.UsuarioId!.Value, false);
            Assert.Contains(becaGuardada.Suspensiones, item =>
                item.TipoSuspension == TipoSuspensionBeca.IncumplimientoAcademico);
            Assert.Equal(ConsecuenciaPermanencia.Suspension,
                reporteGuardado.Evaluacion?.ConsecuenciaAplicada);
            await outbox.Received(1).EncolarAsync(
                Arg.Is<IDomainEvent>(item => item is DesembolsosBecaSuspendidosEvento),
                Arg.Any<int>(), Arg.Any<CancellationToken>());
            await outbox.Received(1).EncolarAsync(
                Arg.Is<IDomainEvent>(item => item is ConsecuenciaPermanenciaAplicadaEvento),
                Arg.Any<int>(), Arg.Any<CancellationToken>());
            await Assert.ThrowsAsync<ConflictoOperacionException>(() =>
                aplicar.HandleAsync(new AplicarConsecuenciaPermanenciaCommand(reporte.Id)));
            await movimientos.Received(1).RegistrarAsync(
                Arg.Any<MovimientoPresupuestoPrograma>(), Arg.Any<CancellationToken>());
        }
    }

    [Theory]
    [InlineData("confirmada")]
    [InlineData("otp-rechazado")]
    [InlineData("otp-ambiguo")]
    [InlineData("otp-conciliado")]
    [InlineData("movimiento-fallido")]
    public async Task RevocacionAcademicaExigeOtpYConfirmaMovimientoAntesDeAplicarse(
        string escenario)
    {
        var operacion = DatosPrueba.CrearContextoOperacion();
        var datos = DatosPrueba.CrearDatosBeca();
        var beca = Beca.CrearOtorgada(datos, operacion);
        var oferta = beca.EmitirOferta(DatosPrueba.CrearDatosOferta(datos) with
        {
            CondicionesSnapshot = new CondicionesPermanencia(
                13m, 4, 1, 40, ConsecuenciaPermanencia.Revocacion)
        }, operacion);
        beca.AceptarOferta(oferta.Id, operacion);
        var montoPendiente = beca.MontoComprometidoPeriodoActual;
        var fechaInicio = new DateOnly(2026, 9, 1);
        var calendario = CalendarioDesembolso.Programar(beca.Id,
            beca.PeriodoVigenteActualId, FrecuenciaDesembolso.Mensual,
            DestinatarioPago.Institucion, 200m, fechaInicio,
            fechaInicio.AddMonths(1),
            [new CuotaProgramada(1, fechaInicio, 100m),
                new CuotaProgramada(2, fechaInicio.AddMonths(1), 100m)], operacion);
        var reporte = ReporteAcademico.Registrar(new DatosReporteAcademico(
            beca.Id, beca.PeriodoVigenteActualId, 12m, 5, 0, 0, 20,
            EstadoMatricula.Matriculado, "gs://becas/reportes/notas.pdf",
            new string('a', 64), 1024, "application/pdf", FuenteReporte.Becario,
            Guid.CreateVersion7(), new DateOnly(2026, 3, 1), 40,
            "gs://becas/servicio/constancia.pdf", new string('b', 64)), operacion);
        reporte.IniciarRevision(operacion);
        reporte.Evaluar(oferta.CondicionesSnapshot, operacion);
        const string motivo = "Promedio menor al mínimo del programa";
        reporte.DecidirConsecuencia(true, motivo,
            "Notificar la decisión al becario", operacion);
        reporte.ResolverRevision(true, operacion);
        await using (var inicio = _fixture.CrearContexto())
        {
            inicio.Becas.Add(beca);
            inicio.CalendariosDesembolso.Add(calendario);
            inicio.ReportesAcademicos.Add(reporte);
            await inicio.SaveChangesAsync();
        }

        await using var contexto = _fixture.CrearContexto();
        var autorizacionOtpId = Guid.CreateVersion7();
        var usuario = Guid.CreateVersion7();
        var actual = Substitute.For<IContextoOperacionActual>();
        actual.UsuarioId.Returns(usuario);
        actual.CorrelationId.Returns(Guid.CreateVersion7().ToString());
        actual.AutorizacionOtpId.Returns(autorizacionOtpId);
        var reloj = Substitute.For<IClock>();
        reloj.UtcNow.Returns(DatosPrueba.FechaBase);
        var otp = Substitute.For<IOtpClient>();
        otp.ConsumirAsync(Arg.Any<Guid>(), Arg.Any<Guid>(),
                Arg.Any<TipoOperacionOTP>(), Arg.Any<string>(), Arg.Any<Guid>(),
                Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                if (escenario == "otp-rechazado")
                    return new ResultadoConsumoOtp(false, "OTP_INVALIDO");
                var autorizacion = call.ArgAt<Guid>(0);
                var usuarioId = call.ArgAt<Guid>(1);
                var operacion = call.ArgAt<TipoOperacionOTP>(2);
                var recursoTipo = call.ArgAt<string>(3);
                var recursoId = call.ArgAt<Guid>(4);
                var payload = call.ArgAt<string>(5);
                var huella = CalculadorHuellaVinculacionOtp.Calcular(
                    autorizacion, usuarioId, operacion, recursoTipo, recursoId, payload);
                return new ResultadoConsumoOtp(true, null, Guid.CreateVersion7(), autorizacion,
                    $"otp-{autorizacion:N}", huella, DatosPrueba.FechaBase);
            });
        if (escenario is "otp-ambiguo" or "otp-conciliado")
            otp.ConsumirAsync(Arg.Any<Guid>(), Arg.Any<Guid>(),
                    Arg.Any<TipoOperacionOTP>(), Arg.Any<string>(), Arg.Any<Guid>(),
                    Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(Task.FromException<ResultadoConsumoOtp>(
                    new DependenciaNoDisponibleException("MS-PLT")));
        var movimientos = Substitute.For<IMovimientoPresupuestoPrograma>();
        if (escenario == "movimiento-fallido")
            movimientos.RegistrarAsync(Arg.Any<MovimientoPresupuestoPrograma>(),
                    Arg.Any<CancellationToken>())
                .Returns(Task.FromException(new DependenciaNoDisponibleException("MS-PRG")));
        var outbox = Substitute.For<IOutboxBeca>();
        var aplicar = new AplicarConsecuenciaPermanenciaHandler(
            new ReporteAcademicoRepository(contexto), new UnidadDeTrabajo(contexto),
            actual, reloj, outbox, new BecaRepository(contexto),
            new CalendarioDesembolsoRepository(contexto), movimientos,
            Substitute.For<IIntencionMovimientoFinancieroStore>(), otp,
            new IntentoRevocacionAcademicaStore(contexto));
        var comando = new AplicarConsecuenciaPermanenciaCommand(reporte.Id, "123456");

        if (escenario == "otp-rechazado")
            await Assert.ThrowsAsync<OperacionNoPermitidaException>(
                () => aplicar.HandleAsync(comando));
        else if (escenario is "otp-ambiguo" or "otp-conciliado" or "movimiento-fallido")
            await Assert.ThrowsAsync<DependenciaNoDisponibleException>(
                () => aplicar.HandleAsync(comando));
        else
            Assert.Equal(ConsecuenciaPermanencia.Revocacion,
                (await aplicar.HandleAsync(comando)).ConsecuenciaAplicada);

        var huella = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes($"{beca.Id:N}|{motivo}")));
        await otp.Received(1).ConsumirAsync(autorizacionOtpId, usuario,
            TipoOperacionOTP.RevocarBeca, "BECA", beca.Id, huella, "123456",
            Arg.Any<CancellationToken>());
        await movimientos.Received(escenario is "otp-rechazado" or "otp-ambiguo" or "otp-conciliado" ? 0 : 1)
            .RegistrarAsync(Arg.Is<MovimientoPresupuestoPrograma>(item =>
                item.BecaId == beca.Id
                && item.Tipo == TipoMovimientoPresupuestoPrograma.Revocacion
                && item.Monto == montoPendiente), Arg.Any<CancellationToken>());

        await using var lectura = _fixture.CrearContexto();
        var becaGuardada = await new BecaRepository(lectura).ObtenerPorIdAsync(beca.Id);
        var calendarioGuardado = await new CalendarioDesembolsoRepository(lectura)
            .ObtenerPorBecaYPeriodoAsync(beca.Id, beca.PeriodoVigenteActualId);
        var reporteGuardado = await lectura.ReportesAcademicos
            .Include(item => item.Evaluacion)
            .SingleAsync(item => item.Id == reporte.Id);
        if (escenario == "confirmada")
        {
            Assert.Equal(EstadoBeca.Revocada, becaGuardada!.Estado);
            VerificarAuditoria(outbox, usuario, true);
            Assert.All(calendarioGuardado!.Desembolsos,
                item => Assert.Equal(EstadoDesembolso.Cancelado, item.Estado));
            Assert.Equal(ConsecuenciaPermanencia.Revocacion,
                reporteGuardado.Evaluacion?.ConsecuenciaAplicada);
            await outbox.Received(1).EncolarAsync(
                Arg.Is<IDomainEvent>(item => item is ConsecuenciaPermanenciaAplicadaEvento),
                Arg.Any<int>(), Arg.Any<CancellationToken>());
        }
        else
        {
            Assert.Equal(EstadoBeca.Activa, becaGuardada!.Estado);
            Assert.All(calendarioGuardado!.Desembolsos,
                item => Assert.Equal(EstadoDesembolso.Programado, item.Estado));
            Assert.Null(reporteGuardado.Evaluacion?.ConsecuenciaAplicada);
            await outbox.DidNotReceive().EncolarAsync(
                Arg.Is<IDomainEvent>(item => item is ConsecuenciaPermanenciaAplicadaEvento),
                Arg.Any<int>(), Arg.Any<CancellationToken>());
        }
        await using var conexion = new NpgsqlConnection(
            lectura.Database.GetConnectionString());
        await conexion.OpenAsync();
        await using var consultaIntento = new NpgsqlCommand("""
            SELECT count(*) FROM becas.intento_revocacion_academica
            WHERE reporte_id = @reporte
            """, conexion);
        consultaIntento.Parameters.AddWithValue("reporte", reporte.Id);
        var pendientes = (long)(await consultaIntento.ExecuteScalarAsync())!;
        Assert.Equal(escenario is "otp-ambiguo" or "otp-conciliado" or "movimiento-fallido" ? 1 : 0,
            pendientes);
        Assert.Equal(pendientes == 1, await new IntencionMovimientoFinancieroStore(lectura)
            .TieneRevocacionAcademicaPendienteAsync(beca.Id));
        if (pendientes == 1)
        {
            await using var reintento = _fixture.CrearContexto();
            var aplicarOtraVez = new AplicarConsecuenciaPermanenciaHandler(
                new ReporteAcademicoRepository(reintento),
                new UnidadDeTrabajo(reintento), actual, reloj, outbox,
                new BecaRepository(reintento),
                new CalendarioDesembolsoRepository(reintento), movimientos,
                Substitute.For<IIntencionMovimientoFinancieroStore>(), otp,
                new IntentoRevocacionAcademicaStore(reintento));
            await Assert.ThrowsAsync<ConflictoOperacionException>(() =>
                aplicarOtraVez.HandleAsync(new AplicarConsecuenciaPermanenciaCommand(reporte.Id, "654321")));
            if (escenario == "movimiento-fallido")
            {
                var movimiento = movimientos.ReceivedCalls()
                    .SelectMany(llamada => llamada.GetArguments()).OfType<MovimientoPresupuestoPrograma>().Single();
                movimientos.ConsultarAsync(beca.ProgramaBecaId, movimiento.ClaveIdempotencia, Arg.Any<CancellationToken>())
                    .Returns(new ResultadoMovimientoPresupuesto(Guid.CreateVersion7(), beca.Id, movimiento.ClaveIdempotencia,
                        "REGISTRADO", HuellaMovimientoPresupuesto.Calcular(movimiento)));
            }
            else
            {
                var original = await new IntentoRevocacionAcademicaStore(reintento).ObtenerAsync(reporte.Id);
                Assert.NotNull(original);
                otp.ConsultarConsumoAsync(autorizacionOtpId, usuario, TipoOperacionOTP.RevocarBeca, "BECA", beca.Id,
                        huella, Arg.Any<CancellationToken>())
                    .Returns(escenario == "otp-conciliado"
                        ? new ResultadoConsultaConsumoOtp(EstadoConciliacionOtp.Consumido, Guid.CreateVersion7(),
                            autorizacionOtpId, original.ClaveIdempotencia, original.HuellaVinculacionOtp, DatosPrueba.FechaBase)
                        : new ResultadoConsultaConsumoOtp(EstadoConciliacionOtp.Expirado, null,
                            autorizacionOtpId, original.ClaveIdempotencia, original.HuellaVinculacionOtp));
            }
            actual.UsuarioId.Returns((Guid?)null);
            actual.AutorizacionOtpId.Returns((Guid?)null);
            await using var proveedor = new ServiceCollection()
                .AddSingleton<IIntentoRevocacionAcademicaStore>(new IntentoRevocacionAcademicaStore(reintento))
                .AddSingleton(aplicarOtraVez).BuildServiceProvider();
            var store = new IntencionMovimientoFinancieroStore(reintento);
            var job = new ReconciliarMovimientosFinancierosJob(store, proveedor,
                Options.Create(new OpcionesTrabajosHangfire()), NullLogger<ReconciliarMovimientosFinancierosJob>.Instance);
            await job.Ejecutar();
            Assert.Null(await new IntentoRevocacionAcademicaStore(reintento).ObtenerAsync(reporte.Id));
            var estado = await reintento.Becas.AsNoTracking().Where(b => b.Id == beca.Id)
                .Select(b => b.Estado).SingleAsync();
            var revocada = escenario is "movimiento-fallido" or "otp-conciliado";
            Assert.Equal(revocada ? EstadoBeca.Revocada : EstadoBeca.Activa, estado);
            if (revocada)
                VerificarAuditoria(outbox, usuario, true);
            await movimientos.Received(revocada ? 1 : 0)
                .RegistrarAsync(Arg.Any<MovimientoPresupuestoPrograma>(), Arg.Any<CancellationToken>());
            await otp.Received(1).ConsumirAsync(Arg.Any<Guid>(), Arg.Any<Guid>(),
                Arg.Any<TipoOperacionOTP>(), Arg.Any<string>(), Arg.Any<Guid>(),
                Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        }
    }

    private static void VerificarAuditoria(IOutboxBeca outbox, Guid autor, bool revocacion)
    {
        var mensajes = outbox.ReceivedCalls().SelectMany(llamada => llamada.GetArguments()).ToList();
        var historial = Assert.Single(mensajes.OfType<HistorialEstadoBecaRegistradoEvento>());
        var decision = Assert.Single(mensajes.OfType<
            Ascenso.Contratos.Auditoria.EventoIntegracion<Ascenso.Contratos.Auditoria.DecisionAuditable>>());
        Assert.Equal(historial.EventId, decision.EventId);
        Assert.Equal(historial.UsuarioAutorId, decision.Payload.UsuarioAutorId);
        Assert.Equal(autor, decision.Payload.UsuarioAutorId);
        Assert.Equal(historial.EstadoAnterior, decision.Payload.EstadoAnterior);
        Assert.Equal(historial.EstadoNuevo, decision.Payload.EstadoNuevo);
        Assert.Equal(revocacion, decision.Payload.OperacionCriticaConOtp);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ReconciliacionAcademicaConsultaElAcuseYConservaClaveYAutor(bool acuseDisponible)
    {
        var datos = DatosPrueba.CrearDatosBeca();
        var operacion = DatosPrueba.CrearContextoOperacion();
        var beca = Beca.CrearOtorgada(datos, operacion);
        var oferta = beca.EmitirOferta(DatosPrueba.CrearDatosOferta(datos) with
        {
            CondicionesSnapshot = new CondicionesPermanencia(
                13m, 4, 1, 40, ConsecuenciaPermanencia.Suspension)
        }, operacion);
        beca.AceptarOferta(oferta.Id, operacion);
        var reporte = ReporteAcademico.Registrar(new DatosReporteAcademico(
            beca.Id, beca.PeriodoVigenteActualId, 12m, 5, 0, 0, 20,
            EstadoMatricula.Matriculado, "gs://becas/reportes/notas.pdf",
            new string('a', 64), 1024, "application/pdf", FuenteReporte.Becario,
            Guid.CreateVersion7(), new DateOnly(2026, 3, 1), 40,
            "gs://becas/servicio/constancia.pdf", new string('b', 64)), operacion);
        reporte.IniciarRevision(operacion);
        reporte.Evaluar(oferta.CondicionesSnapshot, operacion);
        reporte.DecidirConsecuencia(true,
            "Promedio menor al mínimo del programa",
            "Presentar un plan de recuperación académica", operacion);
        reporte.ResolverRevision(true, operacion);
        await using (var inicio = _fixture.CrearContexto())
        {
            inicio.Becas.Add(beca);
            inicio.ReportesAcademicos.Add(reporte);
            await inicio.SaveChangesAsync();
        }

        var claves = new List<string>();
        var movimientos = Substitute.For<IMovimientoPresupuestoPrograma>();
        movimientos.RegistrarAsync(Arg.Any<MovimientoPresupuestoPrograma>(),
                Arg.Any<CancellationToken>())
            .Returns(llamada =>
            {
                claves.Add(llamada.Arg<MovimientoPresupuestoPrograma>().ClaveIdempotencia);
                return Task.CompletedTask;
            });
        var autorOriginal = Guid.CreateVersion7();
        var actual = Substitute.For<IContextoOperacionActual>();
        actual.UsuarioId.Returns(autorOriginal);
        actual.CorrelationId.Returns(Guid.CreateVersion7().ToString());
        var reloj = Substitute.For<IClock>();
        reloj.UtcNow.Returns(DatosPrueba.FechaBase);
        var comando = new AplicarConsecuenciaPermanenciaCommand(reporte.Id);

        await using (var fallida = _fixture.CrearContexto())
        {
            var outbox = Substitute.For<IOutboxBeca>();
            outbox.EncolarAsync(Arg.Any<IDomainEvent>(), Arg.Any<int>(),
                    Arg.Any<CancellationToken>())
                .Returns(Task.FromException(new InvalidOperationException("Fallo local.")));
            var aplicar = new AplicarConsecuenciaPermanenciaHandler(
                new ReporteAcademicoRepository(fallida), new UnidadDeTrabajo(fallida),
                actual, reloj, outbox, new BecaRepository(fallida),
                new CalendarioDesembolsoRepository(fallida), movimientos,
                new IntencionMovimientoFinancieroStore(fallida),
                Substitute.For<IOtpClient>(),
                Substitute.For<IIntentoRevocacionAcademicaStore>());
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                aplicar.HandleAsync(comando));
        }

        Assert.Single(claves);
        await using var recuperacion = _fixture.CrearContexto();
        var store = new IntencionMovimientoFinancieroStore(recuperacion);
        var pendiente = await store.ObtenerAsync(claves[0]);
        Assert.NotNull(pendiente);
        Assert.Equal(autorOriginal, pendiente.Contexto.UsuarioAutorId);
        if (acuseDisponible)
            movimientos.ConsultarAsync(beca.ProgramaBecaId, claves[0], Arg.Any<CancellationToken>())
                .Returns(new ResultadoMovimientoPresupuesto(Guid.CreateVersion7(), beca.Id, claves[0],
                    "REGISTRADO", HuellaMovimientoPresupuesto.Calcular(pendiente.Movimiento)));
        Assert.Equal(EstadoBeca.Activa,
            (await recuperacion.Becas.SingleAsync(item => item.Id == beca.Id)).Estado);
        actual.UsuarioId.Returns(Guid.CreateVersion7());
        reloj.UtcNow.Returns(DatosPrueba.FechaBase.AddDays(2));
        var aplicarRecuperacion = new AplicarConsecuenciaPermanenciaHandler(
            new ReporteAcademicoRepository(recuperacion),
            new UnidadDeTrabajo(recuperacion), actual, reloj,
            Substitute.For<IOutboxBeca>(), new BecaRepository(recuperacion),
            new CalendarioDesembolsoRepository(recuperacion), movimientos, store,
            Substitute.For<IOtpClient>(),
            Substitute.For<IIntentoRevocacionAcademicaStore>());
        using var proveedor = new ServiceCollection()
            .AddSingleton(aplicarRecuperacion).BuildServiceProvider();
        var job = new ReconciliarMovimientosFinancierosJob(store, proveedor,
            Options.Create(new OpcionesTrabajosHangfire()),
            NullLogger<ReconciliarMovimientosFinancierosJob>.Instance);
        await job.Ejecutar();

        await movimientos.Received(1).ConsultarAsync(beca.ProgramaBecaId, claves[0], Arg.Any<CancellationToken>());
        Assert.Equal(acuseDisponible ? 1 : 2, claves.Count);
        Assert.All(claves, clave => Assert.Equal(pendiente.Movimiento.ClaveIdempotencia, clave));
        Assert.Null(await store.ObtenerAsync(claves[0]));
        await using var lectura = _fixture.CrearContexto();
        var restaurada = await new BecaRepository(lectura).ObtenerPorIdAsync(beca.Id);
        var evaluacion = await lectura.ReportesAcademicos
            .Include(item => item.Evaluacion)
            .SingleAsync(item => item.Id == reporte.Id);
        Assert.Equal(EstadoBeca.Suspendida, restaurada!.Estado);
        var suspension = Assert.Single(restaurada.Suspensiones);
        Assert.Equal(autorOriginal, suspension.RegistradaPorCoordinadorId);
        Assert.Equal(ConsecuenciaPermanencia.Suspension,
            evaluacion.Evaluacion?.ConsecuenciaAplicada);
    }

    [Fact]
    public async Task ReconstruyeReporteConEvaluacionYCuatroCondiciones()
    {
        var beca = DatosPrueba.CrearBecaActiva(DatosPrueba.CrearDatosBeca(),
            DatosPrueba.CrearContextoOperacion());
        var contextoOperacion = DatosPrueba.CrearContextoOperacion();
        var datos = new DatosReporteAcademico(beca.Id,
            beca.PeriodoVigenteActualId, 17m, 5, 0, 0, 20,
            EstadoMatricula.Matriculado, "gs://becas/reportes/notas.pdf",
            new string('a', 64), 1024, "application/pdf", FuenteReporte.Becario,
            Guid.CreateVersion7(), new DateOnly(2026, 3, 1), 40,
            "gs://becas/servicio/constancia.pdf", new string('b', 64));
        var reporte = ReporteAcademico.Registrar(datos, contextoOperacion);
        reporte.IniciarRevision(contextoOperacion);
        reporte.Evaluar(beca.Oferta!.CondicionesSnapshot, contextoOperacion);
        reporte.DecidirConsecuencia(true, "Cumple las condiciones",
            "Continuar en el siguiente periodo", contextoOperacion);

        await using (var escritura = _fixture.CrearContexto())
        {
            escritura.Becas.Add(beca);
            escritura.ReportesAcademicos.Add(reporte);
            await escritura.SaveChangesAsync();
        }

        await using var lectura = _fixture.CrearContexto();
        var reconstruido = await lectura.ReportesAcademicos
            .Include(valor => valor.Evaluacion!)
            .ThenInclude(valor => valor.DetalleCondiciones)
            .AsSplitQuery()
            .SingleAsync(valor => valor.Id == reporte.Id);
        Assert.Equal(40, reconstruido.HorasServicioCumplidas);
        Assert.Equal("gs://becas/servicio/constancia.pdf", reconstruido.UrlComprobanteServicio);
        Assert.NotNull(reconstruido.Evaluacion);
        Assert.True(reconstruido.Evaluacion.CumpleCondiciones);
        Assert.Equal(4, reconstruido.Evaluacion.DetalleCondiciones.Count);
        Assert.All(reconstruido.Evaluacion.DetalleCondiciones,
            detalle => Assert.True(detalle.Cumple));
        Assert.Equal(EstadoConsecuencia.Confirmada,
            reconstruido.Evaluacion.EstadoConfirmacion);

        var repositorio = new ReporteAcademicoRepository(lectura);
        var consultaReporte = await repositorio.ObtenerParaConsultaAsync(reporte.Id);
        var consultaEvaluacion = await repositorio.ObtenerPorEvaluacionParaConsultaAsync(
            reconstruido.Evaluacion.Id);
        Assert.NotNull(consultaReporte?.Evaluacion);
        Assert.Equal(4, consultaEvaluacion?.Evaluacion?.DetalleCondiciones.Count);
        Assert.True(await repositorio.ExistePorBecaYPeriodoAsync(
            beca.Id, beca.PeriodoVigenteActualId));
    }

    [Fact]
    public async Task RechazaPromedioFueraDeRangoEnPostgreSql()
    {
        var beca = DatosPrueba.CrearBecaActiva(DatosPrueba.CrearDatosBeca(),
            DatosPrueba.CrearContextoOperacion());
        var datos = new DatosReporteAcademico(beca.Id,
            beca.PeriodoVigenteActualId, 16m, 4, 0, 0, 16,
            EstadoMatricula.Matriculado, "gs://becas/reportes/notas.pdf",
            new string('a', 64), 1024, "application/pdf", FuenteReporte.Becario,
            Guid.CreateVersion7(), new DateOnly(2026, 3, 1));
        var reporte = ReporteAcademico.Registrar(datos, DatosPrueba.CrearContextoOperacion());

        await using var contexto = _fixture.CrearContexto();
        contexto.Becas.Add(beca);
        contexto.ReportesAcademicos.Add(reporte);
        await contexto.SaveChangesAsync();

        var excepcion = await Assert.ThrowsAsync<PostgresException>(() =>
            contexto.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE becas.reporte_academico SET promedio_periodo = 21 WHERE id = {reporte.Id}"));
        Assert.Equal("ck_reporte_academico_promedio", excepcion.ConstraintName);
    }
}
