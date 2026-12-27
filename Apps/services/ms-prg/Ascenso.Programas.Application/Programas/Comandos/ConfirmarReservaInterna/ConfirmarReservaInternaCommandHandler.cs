using Ascenso.Programas.Application.Convocatorias.Abstracciones;
using Ascenso.Programas.Application.Programas.Abstracciones;
using Ascenso.Programas.Application.Programas.DTOs;
using Ascenso.Programas.Domain.Excepciones;
using Ascenso.Programas.Domain.Interfaces;
using FluentValidation;

namespace Ascenso.Programas.Application.Programas.Comandos.ConfirmarReservaInterna;

public sealed class ConfirmarReservaInternaCommandHandler
{
    public const string OperacionIdempotencia = "PROGRAMA_RESERVA_CONFIRMAR";

    private readonly IProgramaBecaRepository _programaRepository;
    private readonly IIdempotenciaOperacionStore _idempotenciaStore;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IRelojConvocatorias _reloj;
    private readonly IValidator<ConfirmarReservaInternaCommand> _validator;

    public ConfirmarReservaInternaCommandHandler(
        IProgramaBecaRepository programaRepository,
        IIdempotenciaOperacionStore idempotenciaStore,
        IUnitOfWork unitOfWork,
        IRelojConvocatorias reloj,
        IValidator<ConfirmarReservaInternaCommand> validator)
    {
        _programaRepository = programaRepository ?? throw new ArgumentNullException(nameof(programaRepository));
        _idempotenciaStore = idempotenciaStore ?? throw new ArgumentNullException(nameof(idempotenciaStore));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _reloj = reloj ?? throw new ArgumentNullException(nameof(reloj));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
    }

    public async Task<ResultadoOperacionInternaDto<ReservaPresupuestoInternaDto>> HandleAsync(
        ConfirmarReservaInternaCommand command,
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

                var (reserva, _) = programa.ConfirmarReservaInterna(
                    command.ReservaId,
                    command.UsuarioModificacionId,
                    _reloj.Ahora,
                    command.CorrelacionId);

                await _unitOfWork.GuardarCambiosAsync(ct);

                return ProgramaBecaMapeador.AReservaInternaDto(reserva);
            },
            cancellationToken);

        return new ResultadoOperacionInternaDto<ReservaPresupuestoInternaDto>(
            resultado.Respuesta,
            resultado.EsReintento);
    }
}
