using Ascenso.Postulaciones.Application.Auditoria.Eventos;
using Ascenso.Postulaciones.Application.Auditoria.Interfaces;
using Ascenso.Postulaciones.Application.Common;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.Postulaciones.DTOs;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Postulaciones.Agregados;
using Ascenso.Postulaciones.Domain.Postulaciones.Eventos;
using FluentValidation;

namespace Ascenso.Postulaciones.Application.Postulaciones.Comandos.AnularElegibilidad;

public sealed class AnularElegibilidadCommandHandler
{
    public const string CodigoConcurrencia = "CONCURRENCY_CONFLICT";

    private readonly IUsuarioActual _usuarioActual;
    private readonly IPostulacionRepository _postulacionRepository;
    private readonly IConvocatoriasClient _convocatoriasClient;
    private readonly IVerificadorConflictoInteresDecisor _verificadorConflicto;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IPublicadorAuditoria _publicadorAuditoria;
    private readonly IRegistradorFalloAuditoria _registradorFalloAuditoria;
    private readonly IPublicadorEventosPostulacion _publicadorEventos;
    private readonly TimeProvider _timeProvider;
    private readonly IValidator<AnularElegibilidadCommand> _validator;

    public AnularElegibilidadCommandHandler(
        IUsuarioActual usuarioActual,
        IPostulacionRepository postulacionRepository,
        IConvocatoriasClient convocatoriasClient,
        IVerificadorConflictoInteresDecisor verificadorConflicto,
        IUnitOfWork unitOfWork,
        IPublicadorAuditoria publicadorAuditoria,
        IRegistradorFalloAuditoria registradorFalloAuditoria,
        IPublicadorEventosPostulacion publicadorEventos,
        TimeProvider timeProvider,
        IValidator<AnularElegibilidadCommand> validator)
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
        AnularElegibilidadCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var actorId = _usuarioActual.ObtenerUsuarioIdRequerido();

        var postulacion = await _postulacionRepository.ObtenerParaActualizarPorIdAsync(
            command.PostulacionId,
            cancellationToken)
            ?? throw new PostulacionNoEncontradaException();

        if (!command.EsDireccion
            && command.ProgramasAutorizados is { Count: > 0 }
            && !command.ProgramasAutorizados.Contains(postulacion.ProgramaBecaId))
        {
            throw new ProgramaNoAutorizadoAnulacionException();
        }

        if (command.VersionEsperada.HasValue && postulacion.Version != command.VersionEsperada.Value)
        {
            throw new ExcepcionConflictoConcurrencia(
                "La postulación fue modificada concurrentemente por otra operación.",
                CodigoConcurrencia);
        }

        var tieneConflicto = await _verificadorConflicto.TieneConflictoEnPostulacionesAsync(
            postulacion.ConvocatoriaId,
            actorId,
            [postulacion.Id],
            cancellationToken);

        if (tieneConflicto)
        {
            throw new ConflictoInteresAnulacionElegibilidadException();
        }

        if (postulacion.Estado != EstadoPostulacion.NoElegible
            || postulacion.CausaNoElegibilidad != CausaNoElegibilidad.ReglaElegibilidad)
        {
            throw new TransicionPostulacionInvalidaException(
                "Solo es posible anular la elegibilidad de postulaciones en estado NO_ELEGIBLE por causa REGLA_ELEGIBILIDAD.");
        }

        var convocatoria = await _convocatoriasClient.ObtenerPorIdAsync(
            postulacion.ConvocatoriaId,
            cancellationToken)
            ?? throw new DependenciaNoDisponibleException(
                "No se encontró la configuración de la convocatoria en MS-PRG.");

        var ahora = _timeProvider.GetUtcNow();

        postulacion.AnularElegibilidad(
            command.Justificacion,
            convocatoria.RequiereRevisionDocumentalPrevia,
            actorId,
            ahora);

        try
        {
            await _unitOfWork.GuardarCambiosAsync(cancellationToken);
        }
        catch (ExcepcionConflictoConcurrencia ex)
        {
            throw new ExcepcionConflictoConcurrencia(ex.Message, CodigoConcurrencia);
        }

        await PublicarTrazabilidadYEventosAsync(postulacion, actorId, ahora, cancellationToken);

        return postulacion.ADto(ahora);
    }

    private async Task PublicarTrazabilidadYEventosAsync(
        Postulacion postulacion,
        Guid actorId,
        DateTimeOffset ahora,
        CancellationToken cancellationToken)
    {
        try
        {
            await _publicadorAuditoria.PublicarRevisionDocumentalAsync(
                new EventoAuditoriaRevisionDocumental(
                    EventoAuditoriaRevisionDocumental.AccionElegibilidadAnuladaPorExcepcion,
                    postulacion.Id,
                    postulacion.CodigoPostulacion,
                    DocumentoRequeridoId: null,
                    postulacion.ConvocatoriaId,
                    actorId,
                    postulacion.Estado.ACodigo(),
                    postulacion.UltimaVerificacionElegibilidad?.JustificacionAnulacion,
                    FechaLimiteCorreccionUtc: null,
                    ahora.ToUniversalTime()),
                cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _registradorFalloAuditoria.RegistrarErrorPublicacion(
                EventoAuditoriaRevisionDocumental.AccionElegibilidadAnuladaPorExcepcion,
                postulacion.Id,
                ex);
        }

        var eventoAnulacion = postulacion.EventosDominio
            .OfType<ElegibilidadAnuladaPorExcepcionEvento>()
            .LastOrDefault();

        if (eventoAnulacion is not null)
        {
            try
            {
                await _publicadorEventos.PublicarElegibilidadAnuladaPorExcepcionAsync(
                    eventoAnulacion,
                    cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _registradorFalloAuditoria.RegistrarErrorPublicacion(
                    nameof(ElegibilidadAnuladaPorExcepcionEvento),
                    postulacion.Id,
                    ex);
            }
        }

        var eventoEvaluacion = postulacion.EventosDominio
            .OfType<PostulacionElegibleParaEvaluacionEvento>()
            .LastOrDefault();

        if (eventoEvaluacion is not null)
        {
            try
            {
                await _publicadorEventos.PublicarPostulacionElegibleParaEvaluacionAsync(
                    eventoEvaluacion,
                    cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _registradorFalloAuditoria.RegistrarErrorPublicacion(
                    nameof(PostulacionElegibleParaEvaluacionEvento),
                    postulacion.Id,
                    ex);
            }
        }
    }
}
