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

namespace Ascenso.Postulaciones.Application.Postulaciones.Comandos.RechazarDocumentoPostulacion;

public sealed class RechazarDocumentoPostulacionCommandHandler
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
    private readonly IValidator<RechazarDocumentoPostulacionCommand> _validator;

    public RechazarDocumentoPostulacionCommandHandler(
        IUsuarioActual usuarioActual,
        IPostulacionRepository postulacionRepository,
        IConvocatoriasClient convocatoriasClient,
        IVerificadorConflictoInteresDecisor verificadorConflicto,
        IUnitOfWork unitOfWork,
        IPublicadorAuditoria publicadorAuditoria,
        IRegistradorFalloAuditoria registradorFalloAuditoria,
        IPublicadorEventosPostulacion publicadorEventos,
        TimeProvider timeProvider,
        IValidator<RechazarDocumentoPostulacionCommand> validator)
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

    public async Task<DocumentoPostulacionDto> HandleAsync(
        RechazarDocumentoPostulacionCommand command,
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

        var fechaLimite = command.FechaLimiteCorreccion
            ?? convocatoria.FechaLimiteSubsanacionDocumentos;

        if (fechaLimite.ToUniversalTime() > convocatoria.FechaLimiteSubsanacionDocumentos.ToUniversalTime())
        {
            throw new MotivoRechazoInvalidoException(
                "La fecha límite de corrección no puede exceder la fecha límite de subsanación configurada en la convocatoria.");
        }

        var ahora = _timeProvider.GetUtcNow();

        var documento = postulacion.RechazarDocumento(
            command.DocumentoRequeridoId,
            command.MotivoRechazo,
            fechaLimite,
            coordinadorId,
            ahora);

        await _unitOfWork.GuardarCambiosAsync(cancellationToken);

        try
        {
            await _publicadorAuditoria.PublicarRevisionDocumentalAsync(
                new EventoAuditoriaRevisionDocumental(
                    EventoAuditoriaRevisionDocumental.AccionDocumentoRechazado,
                    postulacion.Id,
                    postulacion.CodigoPostulacion,
                    command.DocumentoRequeridoId,
                    postulacion.ConvocatoriaId,
                    coordinadorId,
                    postulacion.Estado.ACodigo(),
                    documento.MotivoRechazo,
                    documento.FechaLimiteCorreccion,
                    ahora),
                cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _registradorFalloAuditoria.RegistrarErrorPublicacion(
                EventoAuditoriaRevisionDocumental.AccionDocumentoRechazado,
                postulacion.Id,
                ex);
        }

        var evento = postulacion.EventosDominio
            .OfType<DocumentoPostulacionRechazadoEvento>()
            .LastOrDefault();

        if (evento is not null)
        {
            try
            {
                await _publicadorEventos.PublicarDocumentoRechazadoAsync(evento, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _registradorFalloAuditoria.RegistrarErrorPublicacion(
                    nameof(DocumentoPostulacionRechazadoEvento),
                    postulacion.Id,
                    ex);
            }
        }

        return documento.ADto(ahora, postulacion.Estado);
    }
}
