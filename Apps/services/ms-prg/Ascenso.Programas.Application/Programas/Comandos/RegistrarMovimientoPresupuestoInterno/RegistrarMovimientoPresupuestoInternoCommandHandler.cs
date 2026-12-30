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

namespace Ascenso.Programas.Application.Programas.Comandos.RegistrarMovimientoPresupuestoInterno;

public sealed class RegistrarMovimientoPresupuestoInternoCommandHandler
{
    public const string OperacionIdempotencia = "PROGRAMA_MOVIMIENTO_PRESUPUESTO";
    public const string EstadoRegistrado = "REGISTRADO";

    private readonly IProgramaBecaRepository _programaRepository;
    private readonly IIdempotenciaOperacionStore _idempotenciaStore;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IRelojConvocatorias _reloj;
    private readonly IValidator<RegistrarMovimientoPresupuestoInternoCommand> _validator;
    private readonly IIntegrationEventPublisher? _eventPublisher;

    public RegistrarMovimientoPresupuestoInternoCommandHandler(
        IProgramaBecaRepository programaRepository,
        IIdempotenciaOperacionStore idempotenciaStore,
        IUnitOfWork unitOfWork,
        IRelojConvocatorias reloj,
        IValidator<RegistrarMovimientoPresupuestoInternoCommand> validator,
        IIntegrationEventPublisher? eventPublisher = null)
    {
        _programaRepository = programaRepository ?? throw new ArgumentNullException(nameof(programaRepository));
        _idempotenciaStore = idempotenciaStore ?? throw new ArgumentNullException(nameof(idempotenciaStore));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _reloj = reloj ?? throw new ArgumentNullException(nameof(reloj));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
        _eventPublisher = eventPublisher;
    }

    public async Task<ResultadoOperacionInternaDto<MovimientoPresupuestoInternoAcuseDto>> HandleAsync(
        RegistrarMovimientoPresupuestoInternoCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var claveNormalizada = HuellaIdempotencia.NormalizarClave(command.ClaveIdempotencia);
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var tipoNormalizado = command.TipoMovimiento.Trim().ToUpperInvariant();
        var montoRedondeado = decimal.Round(command.Monto, 2, MidpointRounding.AwayFromZero);
        var periodoTexto = command.PeriodoAcademicoId.ToString("D");

        var huella = HuellaIdempotencia.Calcular(
            OperacionIdempotencia,
            command.ProgramaBecaId.ToString("D"),
            command.BecaId.ToString("D"),
            periodoTexto,
            command.ReferenciaId.ToString("D"),
            tipoNormalizado,
            montoRedondeado.ToString("0.00", CultureInfo.InvariantCulture)
                + (command.ReservaId.HasValue ? $"|{command.ReservaId:D}" : string.Empty));

        var resultado = await _idempotenciaStore.EjecutarAsync(
            claveNormalizada,
            OperacionIdempotencia,
            huella,
            estadoHttpExito: 200,
            async ct =>
            {
                var programa = await _programaRepository.ObtenerPorIdAsync(command.ProgramaBecaId, ct)
                    ?? throw new ProgramaBecaNoEncontradoException(command.ProgramaBecaId);

                var ahora = _reloj.Ahora;
                var movimiento = tipoNormalizado switch
                {
                    RegistrarMovimientoPresupuestoInternoCommandValidator.TipoDesembolsoConfirmado =>
                        programa.RegistrarDesembolsoConfirmado(
                            command.BecaId,
                            command.ReferenciaId,
                            periodoTexto,
                            montoRedondeado,
                            command.UsuarioAutorId,
                            ahora,
                            command.CorrelacionId),

                    RegistrarMovimientoPresupuestoInternoCommandValidator.TipoSuspension =>
                        programa.RegistrarSuspensionBeca(
                            command.BecaId,
                            command.ReferenciaId,
                            periodoTexto,
                            montoRedondeado,
                            command.UsuarioAutorId,
                            ahora,
                            command.CorrelacionId),

                    RegistrarMovimientoPresupuestoInternoCommandValidator.TipoReanudacion =>
                        programa.RegistrarReanudacionBeca(
                            command.BecaId,
                            command.ReferenciaId,
                            periodoTexto,
                            montoRedondeado,
                            command.UsuarioAutorId,
                            ahora,
                            command.CorrelacionId),

                    RegistrarMovimientoPresupuestoInternoCommandValidator.TipoRevocacion =>
                        programa.RegistrarRevocacionBeca(
                            command.BecaId,
                            command.ReferenciaId,
                            periodoTexto,
                            montoRedondeado,
                            await _programaRepository.BecaEstaSuspendidaEnProgramaAsync(
                                command.ProgramaBecaId,
                                command.BecaId,
                                ct),
                            command.UsuarioAutorId,
                            ahora,
                            command.CorrelacionId,
                            await _programaRepository.BecaTieneCierreTerminalEnProgramaAsync(
                                command.ProgramaBecaId,
                                command.BecaId,
                                ct),
                            command.ReservaId),

                    _ => throw new ArgumentOutOfRangeException(
                        nameof(command),
                        command.TipoMovimiento,
                        "El tipo de movimiento contable no es válido.")
                };

                if (_eventPublisher is not null)
                {
                    var (tipoOperacion, tipoCierre) = tipoNormalizado switch
                    {
                        RegistrarMovimientoPresupuestoInternoCommandValidator.TipoDesembolsoConfirmado =>
                            (TiposOperacionFinancieraPrograma.DesembolsoConfirmado, (string?)null),
                        RegistrarMovimientoPresupuestoInternoCommandValidator.TipoSuspension =>
                            (TiposOperacionFinancieraPrograma.Suspension, (string?)null),
                        RegistrarMovimientoPresupuestoInternoCommandValidator.TipoReanudacion =>
                            (TiposOperacionFinancieraPrograma.Reanudacion, (string?)null),
                        RegistrarMovimientoPresupuestoInternoCommandValidator.TipoRevocacion =>
                            (TiposOperacionFinancieraPrograma.Revocacion, TiposCierreFinancieroPrograma.RevocacionDefinitiva),
                        _ => throw new ArgumentOutOfRangeException(
                            nameof(command),
                            command.TipoMovimiento,
                            "El tipo de movimiento contable no es válido.")
                    };

                    await _eventPublisher.PublicarAsync(
                        FabricaMovimientoFinancieroPrograma.CrearDesdePrograma(
                            programa,
                            tipoOperacion,
                            movimiento.PeriodoAcademicoId,
                            movimiento.Monto,
                            movimiento.Id,
                            becaId: command.BecaId,
                            reservaId: command.ReservaId,
                            tipoCierre: tipoCierre,
                            movimiento.CorrelacionId,
                            movimiento.FechaMovimiento),
                        ct);
                }

                await _unitOfWork.GuardarCambiosAsync(ct);

                return new MovimientoPresupuestoInternoAcuseDto(
                    movimiento.Id,
                    command.ReferenciaId,
                    claveNormalizada,
                    EstadoRegistrado,
                    huella,
                    command.ReservaId);
            },
            cancellationToken);

        return new ResultadoOperacionInternaDto<MovimientoPresupuestoInternoAcuseDto>(
            resultado.Respuesta,
            resultado.EsReintento);
    }
}
