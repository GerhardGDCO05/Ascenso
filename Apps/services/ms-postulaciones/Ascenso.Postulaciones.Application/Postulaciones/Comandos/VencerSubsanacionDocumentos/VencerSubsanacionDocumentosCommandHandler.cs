using Ascenso.Postulaciones.Application.Auditoria.Eventos;
using Ascenso.Postulaciones.Application.Auditoria.Interfaces;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;

namespace Ascenso.Postulaciones.Application.Postulaciones.Comandos.VencerSubsanacionDocumentos;

public sealed class VencerSubsanacionDocumentosCommandHandler
{
    private readonly IPostulacionRepository _postulacionRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IPublicadorAuditoria _publicadorAuditoria;
    private readonly IRegistradorFalloAuditoria _registradorFalloAuditoria;
    private readonly TimeProvider _timeProvider;

    public VencerSubsanacionDocumentosCommandHandler(
        IPostulacionRepository postulacionRepository,
        IUnitOfWork unitOfWork,
        IPublicadorAuditoria publicadorAuditoria,
        IRegistradorFalloAuditoria registradorFalloAuditoria,
        TimeProvider timeProvider)
    {
        _postulacionRepository = postulacionRepository ?? throw new ArgumentNullException(nameof(postulacionRepository));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _publicadorAuditoria = publicadorAuditoria ?? throw new ArgumentNullException(nameof(publicadorAuditoria));
        _registradorFalloAuditoria = registradorFalloAuditoria ?? throw new ArgumentNullException(nameof(registradorFalloAuditoria));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task<int> HandleAsync(
        VencerSubsanacionDocumentosCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var ahora = _timeProvider.GetUtcNow();
        var candidatas = await _postulacionRepository.ListarConSubsanacionVencidaAsync(ahora, cancellationToken);
        var vencidas = 0;

        foreach (var candidata in candidatas)
        {
            var postulacion = await _postulacionRepository.ObtenerParaActualizarPorIdAsync(
                candidata.Id,
                cancellationToken);

            if (postulacion is null)
            {
                continue;
            }

            if (!postulacion.VencerSubsanacion(ahora, UsuarioSistema.Id))
            {
                continue;
            }

            try
            {
                await _unitOfWork.GuardarCambiosAsync(cancellationToken);
                vencidas++;
            }
            catch (ExcepcionConflictoConcurrencia)
            {
                // Si una subsanación tardía o una acción concurrente modificó la postulación en paralelo,
                // se omite esta iteración sin corromper el estado y se reevaluará en el siguiente ciclo.
                continue;
            }

            try
            {
                await _publicadorAuditoria.PublicarRevisionDocumentalAsync(
                    new EventoAuditoriaRevisionDocumental(
                        EventoAuditoriaRevisionDocumental.AccionSubsanacionVencida,
                        postulacion.Id,
                        postulacion.CodigoPostulacion,
                        DocumentoRequeridoId: null,
                        postulacion.ConvocatoriaId,
                        UsuarioSistema.Id,
                        postulacion.Estado.ACodigo(),
                        CausaNoElegibilidad.DocumentacionNoSubsanada.ACodigo(),
                        FechaLimiteCorreccionUtc: null,
                        ahora),
                    cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _registradorFalloAuditoria.RegistrarErrorPublicacion(
                    EventoAuditoriaRevisionDocumental.AccionSubsanacionVencida,
                    postulacion.Id,
                    ex);
            }
        }

        return vencidas;
    }
}
