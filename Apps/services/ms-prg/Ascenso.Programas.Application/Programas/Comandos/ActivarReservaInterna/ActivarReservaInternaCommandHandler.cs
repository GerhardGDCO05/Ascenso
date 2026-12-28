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

namespace Ascenso.Programas.Application.Programas.Comandos.ActivarReservaInterna;

public sealed class ActivarReservaInternaCommandHandler
{
    public const string OperacionIdempotencia = "PROGRAMA_RESERVA_ACTIVAR";

    private readonly IProgramaBecaRepository _programaRepository;
    private readonly IIdempotenciaOperacionStore _idempotenciaStore;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IIntegrationEventPublisher _eventPublisher;
    private readonly IRelojConvocatorias _reloj;
    private readonly IValidator<ActivarReservaInternaCommand> _validator;

    public ActivarReservaInternaCommandHandler(
        IProgramaBecaRepository programaRepository,
        IIdempotenciaOperacionStore idempotenciaStore,
        IUnitOfWork unitOfWork,
        IIntegrationEventPublisher eventPublisher,
        IRelojConvocatorias reloj,
        IValidator<ActivarReservaInternaCommand> validator)
    {
        _programaRepository = programaRepository ?? throw new ArgumentNullException(nameof(programaRepository));
        _idempotenciaStore = idempotenciaStore ?? throw new ArgumentNullException(nameof(idempotenciaStore));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _eventPublisher = eventPublisher ?? throw new ArgumentNullException(nameof(eventPublisher));
        _reloj = reloj ?? throw new ArgumentNullException(nameof(reloj));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
    }

    public async Task<ResultadoOperacionInternaDto<ReservaPresupuestoInternaDto>> HandleAsync(
        ActivarReservaInternaCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var claveNormalizada = HuellaIdempotencia.NormalizarClave(command.ClaveIdempotencia);
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var huella = HuellaIdempotencia.Calcular(
            OperacionIdempotencia,
            command.ProgramaBecaId.ToString("D"),
            command.ReservaId.ToString("D"));

        var resultado = await _idempotenciaStore.EjecutarAsync(
            claveNormalizada,
            OperacionIdempotencia,
            huella,
            estadoHttpExito: 200,
            async ct =>
            {
                var programa = await _programaRepository.ObtenerPorIdAsync(command.ProgramaBecaId, ct)
                    ?? throw new ProgramaBecaNoEncontradoException(command.ProgramaBecaId);

                var (reserva, movimiento) = programa.ActivarReservaInterna(
                    command.ReservaId,
                    command.UsuarioModificacionId,
                    _reloj.Ahora,
                    command.CorrelacionId);

                var eventoDominio = programa.EventosDominio
                    .OfType<PresupuestoProgramaConfirmadoDominioEvent>()
                    .LastOrDefault();

                if (eventoDominio is not null)
                {
                    await _eventPublisher.PublicarAsync(
                        new PresupuestoProgramaConfirmado(
                            eventoDominio.EventId,
                            eventoDominio.ProgramaBecaId,
                            eventoDominio.ReservaId,
                            eventoDominio.ReferenciaExternaId,
                            eventoDominio.PeriodoAcademicoId,
                            eventoDominio.MontoConfirmado,
                            eventoDominio.PresupuestoEjecutadoResultante,
                            eventoDominio.ComprometidoBecasActivasResultante,
                            eventoDominio.CuposOcupadosResultantes,
                            eventoDominio.CorrelationId,
                            eventoDominio.OccurredAt,
                            eventoDominio.PresupuestoDisponibleResultante,
                            eventoDominio.EstadoReserva,
                            eventoDominio.Version),
                        ct);
                }

                await _eventPublisher.PublicarAsync(
                    FabricaMovimientoFinancieroPrograma.CrearDesdePrograma(
                        programa,
                        TiposOperacionFinancieraPrograma.ActivacionReserva,
                        reserva.PeriodoAcademicoId,
                        reserva.Monto,
                        movimiento.Id,
                        becaId: null,
                        reservaId: reserva.Id,
                        tipoCierre: null,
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
