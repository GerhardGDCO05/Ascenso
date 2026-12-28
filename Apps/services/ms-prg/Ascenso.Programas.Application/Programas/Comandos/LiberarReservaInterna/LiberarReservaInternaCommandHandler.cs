using Ascenso.Contratos.Auditoria;
using Ascenso.Programas.Application.Convocatorias.Abstracciones;
using Ascenso.Programas.Application.Donantes.Abstracciones;
using Ascenso.Programas.Application.Programas.Abstracciones;
using Ascenso.Programas.Application.Programas.DTOs;
using Ascenso.Programas.Application.Programas.EventosIntegracion;
using Ascenso.Programas.Domain.Excepciones;
using Ascenso.Programas.Domain.Interfaces;
using Ascenso.Programas.Domain.Programas.Eventos;
using FluentValidation;

namespace Ascenso.Programas.Application.Programas.Comandos.LiberarReservaInterna;

public sealed class LiberarReservaInternaCommandHandler
{
    public const string OperacionIdempotencia = "PROGRAMA_RESERVA_LIBERAR";
    public const string MotivoPorDefecto = "Liberación de reserva solicitada por contrato interno.";

    private readonly IProgramaBecaRepository _programaRepository;
    private readonly IIdempotenciaOperacionStore _idempotenciaStore;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IIntegrationEventPublisher _eventPublisher;
    private readonly IRelojConvocatorias _reloj;
    private readonly IValidator<LiberarReservaInternaCommand> _validator;

    public LiberarReservaInternaCommandHandler(
        IProgramaBecaRepository programaRepository,
        IIdempotenciaOperacionStore idempotenciaStore,
        IUnitOfWork unitOfWork,
        IIntegrationEventPublisher eventPublisher,
        IRelojConvocatorias reloj,
        IValidator<LiberarReservaInternaCommand> validator)
    {
        _programaRepository = programaRepository ?? throw new ArgumentNullException(nameof(programaRepository));
        _idempotenciaStore = idempotenciaStore ?? throw new ArgumentNullException(nameof(idempotenciaStore));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _eventPublisher = eventPublisher ?? throw new ArgumentNullException(nameof(eventPublisher));
        _reloj = reloj ?? throw new ArgumentNullException(nameof(reloj));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
    }

    public async Task<ResultadoOperacionInternaDto<ReservaPresupuestoInternaDto>> HandleAsync(
        LiberarReservaInternaCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var claveNormalizada = HuellaIdempotencia.NormalizarClave(command.ClaveIdempotencia);
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var motivoEfectivo = string.IsNullOrWhiteSpace(command.Motivo)
            ? MotivoPorDefecto
            : command.Motivo.Trim();

        var huella = HuellaIdempotencia.Calcular(
            OperacionIdempotencia,
            command.ProgramaBecaId.ToString("D"),
            command.ReservaId.ToString("D"),
            motivoEfectivo);

        var resultado = await _idempotenciaStore.EjecutarAsync(
            claveNormalizada,
            OperacionIdempotencia,
            huella,
            estadoHttpExito: 200,
            async ct =>
            {
                var programa = await _programaRepository.ObtenerPorIdAsync(command.ProgramaBecaId, ct)
                    ?? throw new ProgramaBecaNoEncontradoException(command.ProgramaBecaId);

                var reservaExistente = programa.ReservasPresupuestarias
                    .SingleOrDefault(item => item.Id == command.ReservaId);

                var yaLiquidadaPorMovimiento = reservaExistente is not null
                    && reservaExistente.Estado == Domain.Enums.EstadoReservaPresupuestaria.Activada
                    && await _programaRepository.ReferenciaTieneCierreTerminalEnProgramaAsync(
                        command.ProgramaBecaId,
                        reservaExistente.ReferenciaExternaId,
                        ct);

                var (reserva, movimiento) = programa.LiberarReservaInterna(
                    command.ReservaId,
                    motivoEfectivo,
                    command.UsuarioModificacionId,
                    _reloj.Ahora,
                    correlacionId: command.CorrelacionId,
                    yaLiquidadaPorMovimientoTerminal: yaLiquidadaPorMovimiento);

                var eventoDominio = programa.EventosDominio
                    .OfType<ReservaPresupuestoLiberadaDominioEvent>()
                    .LastOrDefault();

                if (eventoDominio is not null)
                {
                    await _eventPublisher.PublicarAsync(
                        new ReservaPresupuestoLiberada(
                            eventoDominio.EventId,
                            eventoDominio.ProgramaBecaId,
                            eventoDominio.ReservaId,
                            eventoDominio.ReferenciaExternaId,
                            eventoDominio.PeriodoAcademicoId,
                            eventoDominio.MontoLiberado,
                            eventoDominio.Motivo,
                            eventoDominio.PresupuestoDisponibleResultante,
                            eventoDominio.CuposDisponiblesResultantes,
                            eventoDominio.CorrelationId,
                            eventoDominio.OccurredAt),
                        ct);
                }

                await _eventPublisher.PublicarAsync(
                    FabricaMovimientoFinancieroPrograma.CrearDesdePrograma(
                        programa,
                        TiposOperacionFinancieraPrograma.LiberacionReserva,
                        reserva.PeriodoAcademicoId,
                        reserva.Monto,
                        movimiento.Id,
                        becaId: null,
                        reservaId: reserva.Id,
                        tipoCierre: FabricaMovimientoFinancieroPrograma.ResolverTipoCierreLiberacion(motivoEfectivo),
                        movimiento.CorrelacionId,
                        movimiento.FechaMovimiento),
                    ct);

                await _unitOfWork.GuardarCambiosAsync(ct);

                return ProgramaBecaMapeador.AReservaInternaDto(reserva);
            },
            cancellationToken);

        return new ResultadoOperacionInternaDto<ReservaPresupuestoInternaDto>(
            resultado.Respuesta,
            resultado.EsReintento);
    }
}
