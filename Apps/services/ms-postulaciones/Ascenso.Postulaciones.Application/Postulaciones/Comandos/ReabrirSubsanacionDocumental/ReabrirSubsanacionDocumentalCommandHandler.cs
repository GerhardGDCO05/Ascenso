using Ascenso.Postulaciones.Application.Auditoria.Eventos;
using Ascenso.Postulaciones.Application.Auditoria.Interfaces;
using Ascenso.Postulaciones.Application.Common;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.Postulaciones.DTOs;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Postulaciones.Eventos;
using FluentValidation;

namespace Ascenso.Postulaciones.Application.Postulaciones.Comandos.ReabrirSubsanacionDocumental;

public sealed class ReabrirSubsanacionDocumentalCommandHandler
{
    private readonly IUsuarioActual _usuarioActual;
    private readonly IPostulacionRepository _postulacionRepository;
    private readonly IConvocatoriasClient _convocatoriasClient;
    private readonly IVerificadorConflictoInteresDecisor _verificadorConflicto;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IPublicadorAuditoria _publicadorAuditoria;
    private readonly IRegistradorFalloAuditoria _registradorFalloAuditoria;
    private readonly IPublicadorEventosPostulacion _publicadorEventos;
    private readonly TimeProvider _timeProvider;
    private readonly IValidator<ReabrirSubsanacionDocumentalCommand> _validator;

    public ReabrirSubsanacionDocumentalCommandHandler(
        IUsuarioActual usuarioActual,
        IPostulacionRepository postulacionRepository,
        IConvocatoriasClient convocatoriasClient,
        IVerificadorConflictoInteresDecisor verificadorConflicto,
        IUnitOfWork unitOfWork,
        IPublicadorAuditoria publicadorAuditoria,
        IRegistradorFalloAuditoria registradorFalloAuditoria,
        IPublicadorEventosPostulacion publicadorEventos,
        TimeProvider timeProvider,
        IValidator<ReabrirSubsanacionDocumentalCommand> validator)
    {
        _usuarioActual = usuarioActual ?? throw new ArgumentNullException(nameof(usuarioActual));
        _postulacionRepository = postulacionRepository ?? throw new ArgumentNullException(nameof(postulacionRepository));
        _convocatoriasClient = convocatoriasClient ?? throw new ArgumentNullException(nameof(convocatoriasClient));
        _verificadorConflicto = verificadorConflicto ?? throw new ArgumentNullException(nameof(verificadorConflicto));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _publicadorAuditoria = publicadorAuditoria ?? throw new ArgumentNullException(nameof(publicadorAuditoria));
        _registradorFalloAuditoria = registradorFalloAuditoria ?? throw new ArgumentNullException(nameof(registradorFalloAuditoria));
        _publicadorEventos = publicadorEventos ?? throw new ArgumentNullException(nameof(publicadorEventos));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
    }

    public async Task<PostulacionDto> HandleAsync(
        ReabrirSubsanacionDocumentalCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var coordinadorId = _usuarioActual.ObtenerUsuarioIdRequerido();

        var postulacion = await _postulacionRepository.ObtenerParaActualizarPorIdAsync(
            command.PostulacionId,
            cancellationToken)
            ?? throw new PostulacionNoEncontradaException();

        if (!command.EsAccesoGlobal
            && (command.ProgramasAutorizados is not { Count: > 0 }
                || !command.ProgramasAutorizados.Contains(postulacion.ProgramaBecaId)))
        {
            throw new ProgramaNoAutorizadoAnulacionException();
        }

        var tieneConflicto = await _verificadorConflicto.TieneConflictoEnPostulacionesAsync(
            postulacion.ConvocatoriaId,
            coordinadorId,
            [postulacion.Id],
            cancellationToken);

        if (tieneConflicto)
        {
            throw new CoordinadorConConflictoInteresException();
        }

        var convocatoria = await _convocatoriasClient.ObtenerPorIdAsync(
            postulacion.ConvocatoriaId,
            cancellationToken)
            ?? throw new ConvocatoriaNoEncontradaException();

        if (command.NuevaFechaLimiteCorreccion.ToUniversalTime()
            > convocatoria.FechaCierreEvaluacion.ToUniversalTime())
        {
            throw new ReaperturaSubsanacionInvalidaException(
                "La nueva fecha límite de subsanación no puede exceder la fecha de cierre de evaluación de la convocatoria.",
                estadoHttp: 422);
        }

        var ahora = _timeProvider.GetUtcNow();

        postulacion.ReabrirSubsanacionDocumental(
            command.Justificacion,
            command.NuevaFechaLimiteCorreccion,
            coordinadorId,
            ahora);

        await _unitOfWork.GuardarCambiosAsync(cancellationToken);

        try
        {
            await _publicadorAuditoria.PublicarRevisionDocumentalAsync(
                new EventoAuditoriaRevisionDocumental(
                    EventoAuditoriaRevisionDocumental.AccionSubsanacionReabierta,
                    postulacion.Id,
                    postulacion.CodigoPostulacion,
                    DocumentoRequeridoId: null,
                    postulacion.ConvocatoriaId,
                    coordinadorId,
                    postulacion.Estado.ACodigo(),
                    postulacion.JustificacionUltimaReapertura,
                    command.NuevaFechaLimiteCorreccion.ToUniversalTime(),
                    ahora),
                cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _registradorFalloAuditoria.RegistrarErrorPublicacion(
                EventoAuditoriaRevisionDocumental.AccionSubsanacionReabierta,
                postulacion.Id,
                ex);
        }

        var evento = postulacion.EventosDominio
            .OfType<SubsanacionDocumentalReabiertaEvento>()
            .LastOrDefault();

        if (evento is not null)
        {
            try
            {
                await _publicadorEventos.PublicarSubsanacionReabiertaAsync(evento, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _registradorFalloAuditoria.RegistrarErrorPublicacion(
                    nameof(SubsanacionDocumentalReabiertaEvento),
                    postulacion.Id,
                    ex);
            }
        }

        return postulacion.ADto(ahora);
    }
}
