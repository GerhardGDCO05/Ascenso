using Ascenso.Programas.Application.Convocatorias.Abstracciones;
using Ascenso.Programas.Application.Convocatorias.DTOs;
using Ascenso.Programas.Application.Convocatorias.EventosIntegracion;
using Ascenso.Programas.Application.Convocatorias.Servicios;
using Ascenso.Programas.Application.Donantes.Abstracciones;
using Ascenso.Programas.Domain.Convocatorias.Eventos;
using Ascenso.Programas.Domain.Excepciones;
using Ascenso.Programas.Domain.Interfaces;

namespace Ascenso.Programas.Application.Convocatorias.Comandos.CerrarConvocatoriaManual;

public sealed class CerrarConvocatoriaManualCommandHandler
{
    private readonly IConvocatoriaRepository _convocatoriaRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IConvocatoriaTransactionExecutor _transaccion;
    private readonly IRelojConvocatorias _reloj;
    private readonly IIntegrationEventPublisher _eventPublisher;

    public CerrarConvocatoriaManualCommandHandler(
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
        CerrarConvocatoriaManualCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (command.ConvocatoriaId == Guid.Empty)
        {
            throw new ArgumentException("El identificador de la convocatoria es obligatorio.", nameof(command));
        }

        if (command.UsuarioModificacionId == Guid.Empty)
        {
            throw new ArgumentException("El usuario que cierra la convocatoria es obligatorio.", nameof(command));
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

            convocatoria.CerrarManual(_reloj.Ahora, command.UsuarioModificacionId);
            _convocatoriaRepository.Actualizar(convocatoria);

            foreach (var eventoDominio in convocatoria.EventosDominio.OfType<ConvocatoriaCerradaDominioEvent>())
            {
                await _eventPublisher.PublicarAsync(
                    new ConvocatoriaCerrada(
                        eventoDominio.EventId,
                        eventoDominio.ConvocatoriaId,
                        eventoDominio.ProgramaBecaId,
                        eventoDominio.Codigo,
                        eventoDominio.FechaCierre,
                        eventoDominio.CorrelationId,
                        eventoDominio.OccurredAt),
                    token);
            }

            await _unitOfWork.GuardarCambiosAsync(token);

            return ConvocatoriaMapeador.ADetalleDto(convocatoria);
        }, cancellationToken);
    }
}
