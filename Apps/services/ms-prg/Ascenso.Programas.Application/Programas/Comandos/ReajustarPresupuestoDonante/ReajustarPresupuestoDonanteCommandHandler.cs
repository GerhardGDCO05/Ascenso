using Ascenso.Contratos.Auditoria;
using Ascenso.Programas.Application.Donantes.Abstracciones;
using Ascenso.Programas.Application.Programas.DTOs;
using Ascenso.Programas.Application.Programas.EventosIntegracion;
using Ascenso.Programas.Domain.Excepciones;
using Ascenso.Programas.Domain.Interfaces;
using FluentValidation;

namespace Ascenso.Programas.Application.Programas.Comandos.ReajustarPresupuestoDonante;

public sealed class ReajustarPresupuestoDonanteCommandHandler
{
    private readonly IProgramaBecaRepository _programaRepository;
    private readonly IDonanteRepository _donanteRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<ReajustarPresupuestoDonanteCommand> _validator;
    private readonly IIntegrationEventPublisher? _eventPublisher;

    public ReajustarPresupuestoDonanteCommandHandler(
        IProgramaBecaRepository programaRepository,
        IDonanteRepository donanteRepository,
        IUnitOfWork unitOfWork,
        IValidator<ReajustarPresupuestoDonanteCommand> validator,
        IIntegrationEventPublisher? eventPublisher = null)
    {
        _programaRepository = programaRepository ?? throw new ArgumentNullException(nameof(programaRepository));
        _donanteRepository = donanteRepository ?? throw new ArgumentNullException(nameof(donanteRepository));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
        _eventPublisher = eventPublisher;
    }

    public async Task<ProgramaBecaDetalleDto> HandleAsync(
        ReajustarPresupuestoDonanteCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var programa = await _programaRepository.ObtenerPorIdAsync(command.ProgramaBecaId, cancellationToken)
            ?? throw new ProgramaBecaNoEncontradoException(command.ProgramaBecaId);

        var (donanteId, montoRestituido) = programa.ReajustarAsignacionFondo(
            command.AsignacionId,
            command.MontoAReducir,
            command.UsuarioModificacionId);

        var donante = await _donanteRepository.ObtenerPorIdAsync(donanteId, cancellationToken)
            ?? throw new DonanteNoEncontradoException(donanteId);

        donante.ReintegrarSaldoDePrograma(montoRestituido, command.UsuarioModificacionId);

        if (_eventPublisher is not null)
        {
            var movimiento = programa.MovimientosPresupuestarios.Last();
            await _eventPublisher.PublicarAsync(
                FabricaMovimientoFinancieroPrograma.CrearDesdePrograma(
                    programa,
                    TiposOperacionFinancieraPrograma.ReajusteDonante,
                    movimiento.PeriodoAcademicoId,
                    movimiento.Monto,
                    movimiento.Id,
                    becaId: null,
                    reservaId: null,
                    tipoCierre: null,
                    movimiento.CorrelacionId,
                    movimiento.FechaMovimiento),
                cancellationToken);
        }

        await _unitOfWork.GuardarCambiosAsync(cancellationToken);

        return ProgramaBecaMapeador.ADetalleDto(programa);
    }
}
