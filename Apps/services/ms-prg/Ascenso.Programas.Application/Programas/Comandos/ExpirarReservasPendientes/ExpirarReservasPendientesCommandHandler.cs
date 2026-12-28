using Ascenso.Programas.Application.Convocatorias.Abstracciones;
using Ascenso.Programas.Application.Donantes.Abstracciones;
using Ascenso.Programas.Application.Programas.EventosIntegracion;
using Ascenso.Programas.Domain.Comun;
using Ascenso.Programas.Domain.Interfaces;

namespace Ascenso.Programas.Application.Programas.Comandos.ExpirarReservasPendientes;

public sealed class ExpirarReservasPendientesCommandHandler
{
    private readonly IProgramaBecaRepository _programaRepository;
    private readonly IRelojConvocatorias _reloj;
    private readonly IIntegrationEventPublisher _eventPublisher;

    public ExpirarReservasPendientesCommandHandler(
        IProgramaBecaRepository programaRepository,
        IRelojConvocatorias reloj,
        IIntegrationEventPublisher eventPublisher)
    {
        _programaRepository = programaRepository ?? throw new ArgumentNullException(nameof(programaRepository));
        _reloj = reloj ?? throw new ArgumentNullException(nameof(reloj));
        _eventPublisher = eventPublisher ?? throw new ArgumentNullException(nameof(eventPublisher));
    }

    public async Task<int> HandleAsync(
        ExpirarReservasPendientesCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (command.UsuarioSistemaId == Guid.Empty)
        {
            throw new ArgumentException("El usuario de sistema es obligatorio.", nameof(command));
        }

        if (command.LimiteLote <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(command), "El tamaño del lote debe ser mayor que cero.");
        }

        var ahora = _reloj.Ahora;
        var candidatas = await _programaRepository.ObtenerReservasPendientesVencidasAsync(
            ahora,
            command.LimiteLote,
            cancellationToken);

        if (candidatas.Count == 0)
        {
            return 0;
        }

        var expiradas = 0;

        foreach (var (reservaId, programaBecaId) in candidatas)
        {
            var correlacionId = UuidV7.Nuevo(ahora);
            var resultado = await _programaRepository.ExpirarReservaPendienteAtomicaAsync(
                programaBecaId,
                reservaId,
                ahora,
                command.UsuarioSistemaId,
                correlacionId,
                async (evento, ct) =>
                {
                    await _eventPublisher.PublicarAsync(
                        new ReservaPresupuestoLiberada(
                            evento.EventoId,
                            evento.ProgramaBecaId,
                            evento.ReservaId,
                            evento.ReferenciaExternaId,
                            evento.PeriodoAcademicoId,
                            evento.MontoLiberado,
                            evento.Motivo,
                            evento.PresupuestoDisponibleResultante,
                            evento.CuposDisponiblesResultantes,
                            evento.CorrelacionId,
                            evento.OcurridoEn),
                        ct);

                    await _eventPublisher.PublicarAsync(
                        FabricaMovimientoFinancieroPrograma.CrearDesdeExpiracion(evento),
                        ct);
                },
                cancellationToken);

            if (resultado is not null)
            {
                expiradas++;
            }
        }

        return expiradas;
    }
}
