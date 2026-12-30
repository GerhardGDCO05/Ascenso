using Ascenso.Becas.Application.Comun;
using Ascenso.Becas.Application.Despacho;
using Ascenso.Becas.Application.Excepciones;
using Ascenso.Becas.Application.Otorgamiento;
using Ascenso.Becas.Application.Otorgamiento.Puertos;
using Ascenso.Becas.Application.Renovacion.Puertos;
using Ascenso.Becas.Application.Renovacion.Servicios;
using Ascenso.Becas.Domain.Enums;
using Ascenso.Becas.Domain.Ports;

namespace Ascenso.Becas.Application.Renovacion.Comandos.ExpirarSolicitudRenovacion;

/// <summary>Concluye una solicitud existente que venció sin decisión.</summary>
public sealed class ExpirarSolicitudRenovacionHandler
    : ICommandHandler<ExpirarSolicitudRenovacionCommand, bool>
{
    private readonly ISolicitudRenovacionRepository _solicitudes;
    private readonly IBecaRepository _becas;
    private readonly IPeriodoSiguienteRenovacionPrograma _siguientes;
    private readonly IVentanaRenovacionPrograma _ventanas;
    private readonly ILiberacionCupoPrograma _cupos;
    private readonly IProgramasClient _programas;
    private readonly IUnitOfWork _unidad;
    private readonly IContextoOperacionActual _contextoActual;
    private readonly IClock _reloj;
    private readonly IOutboxBeca _outbox;
    private readonly IIntencionAprobacionRenovacionStore _intenciones;
    private readonly IIntencionMovimientoFinancieroStore _movimientos;

    public ExpirarSolicitudRenovacionHandler(
        ISolicitudRenovacionRepository solicitudes, IBecaRepository becas,
        IPeriodoSiguienteRenovacionPrograma siguientes,
        IVentanaRenovacionPrograma ventanas, ILiberacionCupoPrograma cupos,
        IProgramasClient programas, IUnitOfWork unidad,
        IContextoOperacionActual contextoActual, IClock reloj, IOutboxBeca outbox,
        IIntencionAprobacionRenovacionStore intenciones,
        IIntencionMovimientoFinancieroStore movimientos)
    {
        _solicitudes = solicitudes ?? throw new ArgumentNullException(nameof(solicitudes));
        _becas = becas ?? throw new ArgumentNullException(nameof(becas));
        _siguientes = siguientes ?? throw new ArgumentNullException(nameof(siguientes));
        _ventanas = ventanas ?? throw new ArgumentNullException(nameof(ventanas));
        _cupos = cupos ?? throw new ArgumentNullException(nameof(cupos));
        _programas = programas ?? throw new ArgumentNullException(nameof(programas));
        _unidad = unidad ?? throw new ArgumentNullException(nameof(unidad));
        _contextoActual = contextoActual ?? throw new ArgumentNullException(nameof(contextoActual));
        _reloj = reloj ?? throw new ArgumentNullException(nameof(reloj));
        _outbox = outbox ?? throw new ArgumentNullException(nameof(outbox));
        _movimientos = movimientos ?? throw new ArgumentNullException(nameof(movimientos));
        _intenciones = intenciones ?? throw new ArgumentNullException(nameof(intenciones));
    }

    public async Task<bool> HandleAsync(ExpirarSolicitudRenovacionCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.SolicitudId == Guid.Empty)
            throw new SolicitudInvalidaException(
                "La solicitud de renovación es obligatoria.");

        var referencia = await _solicitudes.ObtenerPorIdAsync(
            command.SolicitudId, cancellationToken);
        if (referencia is null || referencia.Estado != EstadoRenovacion.SolicitadaEnCurso)
            return false;
        var hoy = DateOnly.FromDateTime(_reloj.UtcNow.UtcDateTime);
        if (hoy <= referencia.FechaLimiteVentanaRenovacion)
            return false;
        var becaReferencia = await _becas.ObtenerPorIdAsync(
            referencia.BecaId, cancellationToken)
            ?? throw new RecursoNoEncontradoException("beca", referencia.BecaId);
        var ventana = await CalendarioRenovacion.ObtenerVentanaAsync(_siguientes,
            _ventanas, becaReferencia.ProgramaBecaId, becaReferencia.PeriodoVigenteActualId,
            referencia.PeriodoSolicitadoId, cancellationToken, esVencimiento: true);
        if (ventana.PermiteRenovacionTardiaExcepcional is null)
            throw new ConfiguracionProgramaNoDisponibleException(
                becaReferencia.ProgramaBecaId,
                "No están confirmadas la ventana y la política de renovación tardía.");
        if (ventana.PermiteRenovacionTardiaExcepcional.Value
            || hoy <= ventana.Fin)
            return false;

        var expirada = false;
        await _unidad.EjecutarEnTransaccionAsync(async token =>
        {
            var solicitud = await _solicitudes.ObtenerParaActualizarAsync(
                command.SolicitudId, token);
            if (solicitud is null
                || solicitud.Estado != EstadoRenovacion.SolicitadaEnCurso
                || DateOnly.FromDateTime(_reloj.UtcNow.UtcDateTime)
                    <= solicitud.FechaLimiteVentanaRenovacion)
                return;
            if (await _intenciones.ObtenerAsync(solicitud.Id, token) is not null)
                return;
            var beca = await _becas.ObtenerBecaParaActualizarAsync(
                solicitud.BecaId, token)
                ?? throw new RecursoNoEncontradoException("beca", solicitud.BecaId);
            if (beca.Estado != EstadoBeca.Activa || !beca.TieneRenovacionEnCurso
                || beca.PeriodoVigenteActualId != solicitud.PeriodoOrigenId)
                throw new ConflictoOperacionException(
                    "La beca no coincide con la renovación pendiente de vencimiento.");

            if ((await _movimientos.ObtenerPorBecaAsync(beca.Id, token)).Count != 0)
                return;

            if (solicitud.ReservaPresupuestoId is Guid reservaId)
                await _programas.LiberarReservaAsync(beca.ProgramaBecaId,
                    reservaId, solicitud.Id, token);
            var cupoLiberado = await _cupos.LiberarPorConclusionAsync(
                beca.ProgramaBecaId, beca.Id, beca.PeriodoVigenteActualId,
                await ReservaVigente.ObtenerIdAsync(beca, _solicitudes, token),
                beca.ObtenerSaldoReservaVigente(), token);
            if (cupoLiberado is not true)
                throw new DependenciaNoDisponibleException("MS-PRG",
                    new InvalidOperationException(
                        "MS-PRG no confirmó la liberación del cupo ocupado."));

            var contexto = ContextoAplicacion.Crear(_contextoActual, _reloj,
                "Venció la ventana de renovación sin decisión.",
                exigirUsuario: false);
            solicitud.Expirar(contexto);
            beca.ConcluirPorVencimientoRenovacion(
                solicitud.PeriodoSolicitadoId, contexto);
            await PublicacionConclusion.EncolarAsync(_outbox, beca, contexto, token);
            await _unidad.GuardarCambiosAsync(token);
            expirada = true;
        }, NivelAislamientoTransaccion.Serializable, cancellationToken);
        return expirada;
    }
}
