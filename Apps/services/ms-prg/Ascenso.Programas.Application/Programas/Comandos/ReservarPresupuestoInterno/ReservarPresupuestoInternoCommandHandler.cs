using System.Globalization;
using Ascenso.Contratos.Auditoria;
using Ascenso.Programas.Application.Convocatorias.Abstracciones;
using Ascenso.Programas.Application.Donantes.Abstracciones;
using Ascenso.Programas.Application.Programas.Abstracciones;
using Ascenso.Programas.Application.Programas.DTOs;
using Ascenso.Programas.Application.Programas.EventosIntegracion;
using Ascenso.Programas.Domain.Comun;
using Ascenso.Programas.Domain.Enums;
using Ascenso.Programas.Domain.Interfaces;
using Ascenso.Programas.Domain.Programas.Entidades;
using FluentValidation;

namespace Ascenso.Programas.Application.Programas.Comandos.ReservarPresupuestoInterno;

public sealed class ReservarPresupuestoInternoCommandHandler
{
    public const string OperacionIdempotencia = "PROGRAMA_RESERVAR";

    private readonly IProgramaBecaRepository _programaRepository;
    private readonly IIdempotenciaOperacionStore _idempotenciaStore;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IIntegrationEventPublisher _eventPublisher;
    private readonly IRelojConvocatorias _reloj;
    private readonly IValidator<ReservarPresupuestoInternoCommand> _validator;

    public ReservarPresupuestoInternoCommandHandler(
        IProgramaBecaRepository programaRepository,
        IIdempotenciaOperacionStore idempotenciaStore,
        IUnitOfWork unitOfWork,
        IIntegrationEventPublisher eventPublisher,
        IRelojConvocatorias reloj,
        IValidator<ReservarPresupuestoInternoCommand> validator)
    {
        _programaRepository = programaRepository ?? throw new ArgumentNullException(nameof(programaRepository));
        _idempotenciaStore = idempotenciaStore ?? throw new ArgumentNullException(nameof(idempotenciaStore));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _eventPublisher = eventPublisher ?? throw new ArgumentNullException(nameof(eventPublisher));
        _reloj = reloj ?? throw new ArgumentNullException(nameof(reloj));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
    }

    public async Task<ResultadoOperacionInternaDto<ReservaPresupuestoInternaDto>> HandleAsync(
        ReservarPresupuestoInternoCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var claveNormalizada = HuellaIdempotencia.NormalizarClave(command.ClaveIdempotencia);
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var tipoNormalizado = command.ReferenciaTipo.Trim().ToUpperInvariant();
        var tipoReserva = tipoNormalizado == "RENOVACION"
            ? TipoReservaPresupuestaria.Renovacion
            : TipoReservaPresupuestaria.OfertaBeca;

        var montoRedondeado = decimal.Round(command.Monto, 2, MidpointRounding.AwayFromZero);
        var periodoTexto = command.PeriodoAcademicoId.ToString("D");

        var huella = HuellaIdempotencia.Calcular(
            OperacionIdempotencia,
            command.ProgramaBecaId.ToString("D"),
            tipoNormalizado,
            command.ReferenciaId.ToString("D"),
            periodoTexto,
            montoRedondeado.ToString("F2", CultureInfo.InvariantCulture),
            command.Cupos.ToString(CultureInfo.InvariantCulture));

        var resultado = await _idempotenciaStore.EjecutarAsync(
            claveNormalizada,
            OperacionIdempotencia,
            huella,
            estadoHttpExito: 201,
            async ct =>
            {
                var fechaReserva = _reloj.Ahora.ToUniversalTime();
                var expiraEn = fechaReserva.AddMinutes(ReservaPresupuestaria.DuracionTtlMinutos);
                var descripcion = $"Reserva interna {tipoNormalizado} para referencia '{command.ReferenciaId}'.";

                var (programa, reserva, movimiento) = await _programaRepository.ReservarPresupuestoInternoAtomicoAsync(
                    command.ProgramaBecaId,
                    tipoReserva,
                    command.ReferenciaId,
                    periodoTexto,
                    montoRedondeado,
                    command.Cupos,
                    descripcion,
                    command.UsuarioAutorId,
                    fechaReserva,
                    expiraEn,
                    command.CorrelacionId,
                    ct);

                await _eventPublisher.PublicarAsync(
                    new PresupuestoProgramaReservado(
                        UuidV7.Nuevo(fechaReserva),
                        programa.Id,
                        reserva.Id,
                        reserva.ReferenciaExternaId,
                        reserva.PeriodoAcademicoId,
                        reserva.Monto,
                        programa.PresupuestoDisponible,
                        programa.CuposDisponibles,
                        movimiento.CorrelacionId,
                        movimiento.FechaMovimiento),
                    ct);

                var tipoOperacion = tipoReserva == TipoReservaPresupuestaria.Renovacion
                    ? TiposOperacionFinancieraPrograma.ReservaRenovacion
                    : TiposOperacionFinancieraPrograma.ReservaOferta;

                await _eventPublisher.PublicarAsync(
                    FabricaMovimientoFinancieroPrograma.CrearDesdePrograma(
                        programa,
                        tipoOperacion,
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
