using Ascenso.Programas.Application.Convocatorias.Abstracciones;
using Ascenso.Programas.Application.Convocatorias.DTOs;
using Ascenso.Programas.Application.Convocatorias.EventosIntegracion;
using Ascenso.Programas.Application.Convocatorias.Servicios;
using Ascenso.Programas.Application.Donantes.Abstracciones;
using Ascenso.Programas.Domain.Convocatorias.Eventos;
using Ascenso.Programas.Domain.Excepciones;
using Ascenso.Programas.Domain.Interfaces;

namespace Ascenso.Programas.Application.Convocatorias.Comandos.CancelarConvocatoria;

public sealed class CancelarConvocatoriaCommandHandler
{
    private readonly IConvocatoriaRepository _convocatoriaRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IConvocatoriaTransactionExecutor _transaccion;
    private readonly IRelojConvocatorias _reloj;
    private readonly IIntegrationEventPublisher _eventPublisher;

    public CancelarConvocatoriaCommandHandler(
        IConvocatoriaRepository convocatoriaRepository,
        IUnitOfWork unitOfWork,
        IConvocatoriaTransactionExecutor transaccion,
        IRelojConvocatorias reloj,
        IIntegrationEventPublisher eventPublisher)
    {
        _convocatoriaRepository = convocatoriaRepository ?? throw new ArgumentNullException(nameof(convocatoriaRepository));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _transaccion = transaccion ?? throw new ArgumentNullException(nameof(transaccion));
        _reloj = reloj ?? throw new ArgumentNullException(nameof(reloj));
        _eventPublisher = eventPublisher ?? throw new ArgumentNullException(nameof(eventPublisher));
    }

    public async Task<ConvocatoriaDetalleDto> HandleAsync(
        CancelarConvocatoriaCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (command.ConvocatoriaId == Guid.Empty)
        {
            throw new ArgumentException("El identificador de la convocatoria es obligatorio.", nameof(command));
        }

        if (command.UsuarioModificacionId == Guid.Empty)
        {
            throw new ArgumentException("El usuario que cancela la convocatoria es obligatorio.", nameof(command));
        }

        return await _transaccion.ExecuteAsync(async token =>
        {
            var convocatoria = await _convocatoriaRepository.ObtenerPorIdAsync(command.ConvocatoriaId, token)
                ?? throw new ConvocatoriaNoEncontradaException(command.ConvocatoriaId);

            VerificadorAlcancePrograma.AsegurarAcceso(
                convocatoria.ProgramaBecaId,
                command.EsAccesoGlobal,
                command.ProgramasAutorizados);

            if (command.VersionEsperada.HasValue && convocatoria.Version != command.VersionEsperada.Value)
            {
                throw new ExcepcionConflictoConcurrencia();
            }

            convocatoria.Cancelar(_reloj.Ahora, command.UsuarioModificacionId, command.Motivo);
            _convocatoriaRepository.Actualizar(convocatoria);

            foreach (var eventoDominio in convocatoria.EventosDominio.OfType<ConvocatoriaCanceladaDominioEvent>())
            {
                await _eventPublisher.PublicarAsync(
                    new ConvocatoriaCancelada(
                        eventoDominio.EventId,
                        eventoDominio.ConvocatoriaId,
                        eventoDominio.ProgramaBecaId,
                        eventoDominio.Codigo,
                        eventoDominio.Motivo,
                        eventoDominio.CorrelationId,
                        eventoDominio.OccurredAt),
                    token);
            }

            await _unitOfWork.GuardarCambiosAsync(token);

            return ConvocatoriaMapeador.ADetalleDto(convocatoria);
        }, cancellationToken);
    }
}
