using Ascenso.Becas.Application.Comun;
using Ascenso.Becas.Application.Despacho;
using Ascenso.Becas.Application.Excepciones;
using Ascenso.Becas.Application.Otorgamiento;
using Ascenso.Becas.Application.Otorgamiento.Puertos;
using Ascenso.Becas.Application.Renovacion.Puertos;
using Ascenso.Becas.Application.Renovacion.Servicios;
using Ascenso.Becas.Domain.Enums;
using Ascenso.Becas.Domain.Ports;

namespace Ascenso.Becas.Application.Renovacion.Comandos.ConcluirBecaPorVencimiento;

/// <summary>Concluye sin crear una solicitud ficticia, tras liberar el cupo ocupado.</summary>
public sealed class ConcluirBecaPorVencimientoHandler
    : ICommandHandler<ConcluirBecaPorVencimientoCommand, bool>
{
    private readonly IBecaRepository _becas;
    private readonly ISolicitudRenovacionRepository _solicitudes;
    private readonly IPeriodoSiguienteRenovacionPrograma _siguientes;
    private readonly IVentanaRenovacionPrograma _ventanas;
    private readonly ILiberacionCupoPrograma _cupos;
    private readonly IUnitOfWork _unidad;
    private readonly IContextoOperacionActual _contextoActual;
    private readonly IClock _reloj;
    private readonly IOutboxBeca _outbox;
    private readonly IPeriodosAcademicosClient _periodos;
    private readonly IIntencionMovimientoFinancieroStore _movimientos;

    public ConcluirBecaPorVencimientoHandler(
        IBecaRepository becas, ISolicitudRenovacionRepository solicitudes,
        IPeriodoSiguienteRenovacionPrograma siguientes,
        IVentanaRenovacionPrograma ventanas, ILiberacionCupoPrograma cupos,
        IUnitOfWork unidad, IContextoOperacionActual contextoActual, IClock reloj,
        IOutboxBeca outbox, IPeriodosAcademicosClient periodos,
        IIntencionMovimientoFinancieroStore movimientos)
    {
        _periodos = periodos ?? throw new ArgumentNullException(nameof(periodos));
        _movimientos = movimientos ?? throw new ArgumentNullException(nameof(movimientos));
        _becas = becas ?? throw new ArgumentNullException(nameof(becas));
        _solicitudes = solicitudes ?? throw new ArgumentNullException(nameof(solicitudes));
        _siguientes = siguientes ?? throw new ArgumentNullException(nameof(siguientes));
        _ventanas = ventanas ?? throw new ArgumentNullException(nameof(ventanas));
        _cupos = cupos ?? throw new ArgumentNullException(nameof(cupos));
        _unidad = unidad ?? throw new ArgumentNullException(nameof(unidad));
        _contextoActual = contextoActual ?? throw new ArgumentNullException(nameof(contextoActual));
        _reloj = reloj ?? throw new ArgumentNullException(nameof(reloj));
        _outbox = outbox ?? throw new ArgumentNullException(nameof(outbox));
    }

    public async Task<bool> HandleAsync(ConcluirBecaPorVencimientoCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.BecaId == Guid.Empty || command.PeriodoSolicitadoId == Guid.Empty)
            throw new SolicitudInvalidaException(
                "La beca y el periodo siguiente son obligatorios.");

        var referencia = await _becas.ObtenerPorIdAsync(command.BecaId, cancellationToken)
            ?? throw new RecursoNoEncontradoException("beca", command.BecaId);
        if (referencia.Estado != EstadoBeca.Activa)
            return false;
        var porDuracion = referencia.EsUltimoPeriodo();
        var hoy = DateOnly.FromDateTime(_reloj.UtcNow.UtcDateTime);
        if (porDuracion)
        {
            var periodo = await _periodos.ObtenerPorIdAsync(
                referencia.PeriodoVigenteActualId, cancellationToken);
            if (periodo is null || periodo.PeriodoAcademicoId != referencia.PeriodoVigenteActualId
                || periodo.Estado != "FINALIZADO" || periodo.EsActual
                || periodo.FechaInicio == default || periodo.FechaFin <= periodo.FechaInicio
                || hoy <= periodo.FechaFin)
                return false;
        }
        else
        {
            if (command.PeriodoSolicitadoId is not Guid siguiente
                || siguiente == referencia.PeriodoVigenteActualId)
                throw new SolicitudInvalidaException(
                    "El periodo siguiente debe diferir del periodo vigente.");

            var ventana = await CalendarioRenovacion.ObtenerVentanaAsync(_siguientes,
                _ventanas, referencia.ProgramaBecaId, referencia.PeriodoVigenteActualId,
                siguiente, cancellationToken, esVencimiento: true);
            if (ventana.PermiteRenovacionTardiaExcepcional is null)
                throw new ConfiguracionProgramaNoDisponibleException(
                    referencia.ProgramaBecaId,
                    "No están confirmadas la ventana y la política de renovación tardía.");
            if (ventana.PermiteRenovacionTardiaExcepcional.Value || hoy <= ventana.Fin)
                return false;
        }

        var concluida = false;
        await _unidad.EjecutarEnTransaccionAsync(async token =>
        {
            var beca = await _becas.ObtenerBecaParaActualizarAsync(command.BecaId, token)
                ?? throw new RecursoNoEncontradoException("beca", command.BecaId);
            if (beca.Estado != EstadoBeca.Activa || beca.TieneRenovacionEnCurso
                || beca.PeriodoVigenteActualId != referencia.PeriodoVigenteActualId
                || beca.EsUltimoPeriodo() != porDuracion
                || (await _movimientos.ObtenerPorBecaAsync(beca.Id, token)).Count != 0
                || (!porDuracion && await _solicitudes.ExistePorBecaYPeriodoAsync(
                    beca.Id, command.PeriodoSolicitadoId!.Value, token)))
                return;

            var liberado = await _cupos.LiberarPorConclusionAsync(
                beca.ProgramaBecaId, beca.Id, beca.PeriodoVigenteActualId,
                await ReservaVigente.ObtenerIdAsync(beca, _solicitudes, token),
                beca.ObtenerSaldoReservaVigente(), token);
            if (liberado is not true)
                throw new DependenciaNoDisponibleException("MS-PRG",
                    new InvalidOperationException(
                        "MS-PRG no confirmó la liberación del cupo ocupado."));

            var contexto = ContextoAplicacion.Crear(_contextoActual, _reloj,
                porDuracion ? "Finalizó el último periodo de cobertura de la beca."
                    : "Venció la ventana de renovación sin solicitud.", exigirUsuario: false);
            if (porDuracion)
                beca.ConcluirPorDuracion(contexto);
            else
                beca.ConcluirPorVencimientoRenovacion(command.PeriodoSolicitadoId!.Value, contexto);
            await PublicacionConclusion.EncolarAsync(_outbox, beca, contexto, token);
            await _unidad.GuardarCambiosAsync(token);
            concluida = true;
        }, NivelAislamientoTransaccion.Serializable, cancellationToken);

        return concluida;
    }
}
