using Ascenso.Auditoria.Application.Indicadores.Comandos.ProyectarEventoIndicadorDireccion;
using Ascenso.Auditoria.Domain.Indicadores.Agregados;
using Ascenso.Auditoria.Domain.Indicadores.Entidades;
using Ascenso.Auditoria.Domain.Interfaces;
using Ascenso.Auditoria.Domain.Reportes.Enums;

namespace Ascenso.Auditoria.Application.Tests.RF40_IndicadoresDireccion;

/// <summary>
/// Object Mother, reloj fijo y Fake transaccional en memoria para las pruebas de aplicación de RF-40.
/// </summary>
internal static class IndicadoresDireccionApplicationMother
{
    public static readonly DateTimeOffset FechaFija = new(2026, 12, 25, 14, 0, 0, TimeSpan.Zero);

    public static ProyectarHechoReportableIndicadorCommand PostulacionRecibida(
        Guid programaBecaId,
        Guid periodoAcademicoId,
        Guid postulanteId,
        Guid? aggregateId = null,
        Guid? eventId = null,
        DateTimeOffset? fechaEventoUtc = null)
        => new(
            eventId ?? Guid.NewGuid(),
            fechaEventoUtc ?? FechaFija,
            aggregateId ?? Guid.NewGuid(),
            TipoHechoReporte.PostulacionRecibida,
            programaBecaId,
            periodoAcademicoId,
            PostulanteEstudianteId: postulanteId);

    public static ProyectarHechoReportableIndicadorCommand BecaActivada(
        Guid programaBecaId,
        Guid periodoAcademicoId,
        Guid becaId,
        Guid? postulanteId = null,
        Guid? eventId = null,
        DateTimeOffset? fechaEventoUtc = null)
        => new(
            eventId ?? Guid.NewGuid(),
            fechaEventoUtc ?? FechaFija,
            becaId,
            TipoHechoReporte.BecaActivada,
            programaBecaId,
            periodoAcademicoId,
            PostulanteEstudianteId: postulanteId,
            BecaId: becaId);

    public static ProyectarHechoReportableIndicadorCommand MovimientoPresupuestario(
        TipoHechoReporte tipo,
        Guid programaBecaId,
        Guid periodoAcademicoId,
        decimal monto,
        string moneda,
        Guid? eventId = null,
        DateTimeOffset? fechaEventoUtc = null)
        => new(
            eventId ?? Guid.NewGuid(),
            fechaEventoUtc ?? FechaFija,
            Guid.NewGuid(),
            tipo,
            programaBecaId,
            periodoAcademicoId,
            BecaId: tipo == TipoHechoReporte.PresupuestoAsignado ? null : Guid.NewGuid(),
            Monto: monto,
            Moneda: moneda);

    public static ProyectarHechoHistorialBecaIndicadorCommand HechoHistorialBeca(
        Guid becaId,
        Guid programaBecaId,
        Guid periodoAcademicoId,
        Guid postulanteId,
        string estadoNuevo,
        string tipoEntidad = "BECA",
        Guid? eventId = null,
        DateTimeOffset? fechaEventoUtc = null)
        => new(
            eventId ?? Guid.NewGuid(),
            fechaEventoUtc ?? FechaFija,
            becaId,
            programaBecaId,
            periodoAcademicoId,
            postulanteId,
            tipoEntidad,
            estadoNuevo);
}

/// <summary>
/// Reloj determinista para evitar dependencias con <see cref="DateTimeOffset.UtcNow"/>.
/// </summary>
internal sealed class RelojFijoIndicadores(DateTimeOffset ahoraUtc) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => ahoraUtc;
}

/// <summary>
/// Fake en memoria de <see cref="IIndicadoresDireccionRepository"/> y <see cref="IUnitOfWork"/>
/// para verificar flujos multi-paso verificando el estado final.
/// </summary>
internal sealed class IndicadoresDireccionRepositorioFake : IIndicadoresDireccionRepository, IUnitOfWork
{
    private readonly Dictionary<Guid, EventoProcesadoIndicador> _inbox = [];
    private readonly Dictionary<(Guid ProgramaId, Guid PeriodoId), IndicadorDireccion> _indicadores = [];
    private readonly Dictionary<(Guid ProgramaId, Guid PeriodoId, string Moneda), IndicadorDireccionPresupuesto> _presupuestos = [];
    private readonly Dictionary<Guid, EstadoBecaIndicador> _becas = [];
    private readonly Dictionary<Guid, EstadoPostulacionIndicador> _postulaciones = [];

    public IReadOnlyDictionary<Guid, EventoProcesadoIndicador> Inbox => _inbox;

    public IReadOnlyDictionary<(Guid ProgramaId, Guid PeriodoId), IndicadorDireccion> Indicadores => _indicadores;

    public IReadOnlyDictionary<(Guid ProgramaId, Guid PeriodoId, string Moneda), IndicadorDireccionPresupuesto> Presupuestos => _presupuestos;

    public IReadOnlyDictionary<Guid, EstadoBecaIndicador> Becas => _becas;

    public IReadOnlyDictionary<Guid, EstadoPostulacionIndicador> Postulaciones => _postulaciones;

    public int TransaccionesConfirmadas { get; private set; }

    public Task<bool> IntentarRegistrarEventoProcesadoAsync(
        EventoProcesadoIndicador evento,
        CancellationToken cancellationToken = default)
        => Task.FromResult(_inbox.TryAdd(evento.EventoOrigenId, evento));

    public Task AdquirirBloqueoIndicadorAsync(
        Guid programaBecaId,
        Guid periodoAcademicoId,
        CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task<IndicadorDireccion?> ObtenerIndicadorAsync(
        Guid programaBecaId,
        Guid periodoAcademicoId,
        CancellationToken cancellationToken = default)
        => Task.FromResult(_indicadores.GetValueOrDefault((programaBecaId, periodoAcademicoId)));

    public Task AgregarIndicadorAsync(
        IndicadorDireccion indicador,
        CancellationToken cancellationToken = default)
    {
        _indicadores[(indicador.ProgramaBecaId, indicador.PeriodoAcademicoId)] = indicador;
        return Task.CompletedTask;
    }

    public Task<IndicadorDireccionPresupuesto?> ObtenerPresupuestoAsync(
        Guid programaBecaId,
        Guid periodoAcademicoId,
        string moneda,
        CancellationToken cancellationToken = default)
        => Task.FromResult(_presupuestos.GetValueOrDefault((programaBecaId, periodoAcademicoId, moneda)));

    public Task AgregarPresupuestoAsync(
        IndicadorDireccionPresupuesto presupuesto,
        CancellationToken cancellationToken = default)
    {
        _presupuestos[(presupuesto.ProgramaBecaId, presupuesto.PeriodoAcademicoId, presupuesto.Moneda)] = presupuesto;
        return Task.CompletedTask;
    }

    public Task<EstadoBecaIndicador?> ObtenerEstadoBecaAsync(
        Guid becaId,
        CancellationToken cancellationToken = default)
        => Task.FromResult(_becas.GetValueOrDefault(becaId));

    public Task AgregarEstadoBecaAsync(
        EstadoBecaIndicador estadoBeca,
        CancellationToken cancellationToken = default)
    {
        _becas[estadoBeca.BecaId] = estadoBeca;
        return Task.CompletedTask;
    }

    public Task<EstadoPostulacionIndicador?> ObtenerEstadoPostulacionAsync(
        Guid clavePostulacion,
        CancellationToken cancellationToken = default)
        => Task.FromResult(_postulaciones.GetValueOrDefault(clavePostulacion));

    public Task AgregarEstadoPostulacionAsync(
        EstadoPostulacionIndicador estadoPostulacion,
        CancellationToken cancellationToken = default)
    {
        _postulaciones[estadoPostulacion.ClavePostulacion] = estadoPostulacion;
        return Task.CompletedTask;
    }

    public async Task EjecutarEnTransaccionAsync(
        Func<CancellationToken, Task> operacion,
        CancellationToken cancellationToken = default)
    {
        await operacion(cancellationToken);
        TransaccionesConfirmadas++;
    }
}
