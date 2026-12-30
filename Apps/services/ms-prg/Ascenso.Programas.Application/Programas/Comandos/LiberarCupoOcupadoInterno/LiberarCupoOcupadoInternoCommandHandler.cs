using System.Globalization;
using Ascenso.Contratos.Auditoria;
using Ascenso.Programas.Application.Convocatorias.Abstracciones;
using Ascenso.Programas.Application.Donantes.Abstracciones;
using Ascenso.Programas.Application.Programas.Abstracciones;
using Ascenso.Programas.Application.Programas.DTOs;
using Ascenso.Programas.Application.Programas.EventosIntegracion;
using Ascenso.Programas.Domain.Excepciones;
using Ascenso.Programas.Domain.Interfaces;
using FluentValidation;

namespace Ascenso.Programas.Application.Programas.Comandos.LiberarCupoOcupadoInterno;

public sealed class LiberarCupoOcupadoInternoCommandHandler
{
    public const string OperacionIdempotencia = "PROGRAMA_CUPO_LIBERAR";
    public const string EstadoLiberado = "LIBERADO";

    private readonly IProgramaBecaRepository _programaRepository;
    private readonly IIdempotenciaOperacionStore _idempotenciaStore;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IRelojConvocatorias _reloj;
    private readonly IValidator<LiberarCupoOcupadoInternoCommand> _validator;
    private readonly IIntegrationEventPublisher? _eventPublisher;

    public LiberarCupoOcupadoInternoCommandHandler(
        IProgramaBecaRepository programaRepository,
        IIdempotenciaOperacionStore idempotenciaStore,
        IUnitOfWork unitOfWork,
        IRelojConvocatorias reloj,
        IValidator<LiberarCupoOcupadoInternoCommand> validator,
        IIntegrationEventPublisher? eventPublisher = null)
    {
        _programaRepository = programaRepository ?? throw new ArgumentNullException(nameof(programaRepository));
        _idempotenciaStore = idempotenciaStore ?? throw new ArgumentNullException(nameof(idempotenciaStore));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _reloj = reloj ?? throw new ArgumentNullException(nameof(reloj));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
        _eventPublisher = eventPublisher;
    }

    public async Task<ResultadoOperacionInternaDto<LiberacionCupoInternoAcuseDto>> HandleAsync(
        LiberarCupoOcupadoInternoCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var claveNormalizada = HuellaIdempotencia.NormalizarClave(command.ClaveIdempotencia);
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var motivoNormalizado = command.Motivo.Trim();
        var periodoTexto = command.PeriodoAcademicoId.ToString("D");

        var partes = new List<string>
        {
            OperacionIdempotencia,
            command.ProgramaBecaId.ToString("D"),
            command.BecaId.ToString("D"),
            periodoTexto,
            motivoNormalizado
        };
        if (command.ReservaId.HasValue || command.MontoPendiente.HasValue)
        {
            partes.Add(command.ReservaId?.ToString("D") ?? string.Empty);
            partes.Add(command.MontoPendiente?.ToString("F2", CultureInfo.InvariantCulture) ?? string.Empty);
        }
        var huella = HuellaIdempotencia.Calcular(partes.ToArray());

        var resultado = await _idempotenciaStore.EjecutarAsync(
            claveNormalizada,
            OperacionIdempotencia,
            huella,
            estadoHttpExito: 200,
            async ct =>
            {
                var programa = await _programaRepository.ObtenerPorIdAsync(command.ProgramaBecaId, ct)
                    ?? throw new ProgramaBecaNoEncontradoException(command.ProgramaBecaId);

                var yaLiquidada = await _programaRepository.BecaTieneCierreTerminalEnProgramaAsync(
                    command.ProgramaBecaId,
                    command.BecaId,
                    ct);

                var movimiento = programa.RegistrarConclusionBeca(
                    command.BecaId,
                    periodoTexto,
                    motivoNormalizado,
                    yaLiquidada,
                    command.UsuarioAutorId,
                    _reloj.Ahora,
                    command.CorrelacionId,
                    command.ReservaId,
                    command.MontoPendiente);

                if (_eventPublisher is not null)
                {
                    await _eventPublisher.PublicarAsync(
                        FabricaMovimientoFinancieroPrograma.CrearDesdePrograma(
                            programa,
                            TiposOperacionFinancieraPrograma.ConclusionBeca,
                            movimiento.PeriodoAcademicoId,
                            movimiento.Monto,
                            movimiento.Id,
                            becaId: command.BecaId,
                            reservaId: command.ReservaId,
                            tipoCierre: null,
                            movimiento.CorrelacionId,
                            movimiento.FechaMovimiento),
                        ct);
                }

                await _unitOfWork.GuardarCambiosAsync(ct);

                return new LiberacionCupoInternoAcuseDto(
                    movimiento.Id,
                    command.ProgramaBecaId,
                    command.BecaId,
                    command.PeriodoAcademicoId,
                    claveNormalizada,
                    EstadoLiberado,
                    command.ReservaId,
                    command.MontoPendiente);
            },
            cancellationToken);

        return new ResultadoOperacionInternaDto<LiberacionCupoInternoAcuseDto>(
            resultado.Respuesta,
            resultado.EsReintento);
    }
}
