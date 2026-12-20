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

namespace Ascenso.Postulaciones.Application.Postulaciones.Comandos.RetirarPostulacion;

public sealed class RetirarPostulacionCommandHandler
{
    public const string CodigoConcurrencia = "CONCURRENCY_CONFLICT";

    private readonly IUsuarioActual _usuarioActual;
    private readonly IPostulanteRepository _postulanteRepository;
    private readonly IPostulacionRepository _postulacionRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IPublicadorAuditoria _publicadorAuditoria;
    private readonly IRegistradorFalloAuditoria _registradorFalloAuditoria;
    private readonly IPublicadorEventosPostulacion _publicadorEventos;
    private readonly TimeProvider _timeProvider;
    private readonly IValidator<RetirarPostulacionCommand> _validator;

    public RetirarPostulacionCommandHandler(
        IUsuarioActual usuarioActual,
        IPostulanteRepository postulanteRepository,
        IPostulacionRepository postulacionRepository,
        IUnitOfWork unitOfWork,
        IPublicadorAuditoria publicadorAuditoria,
        IRegistradorFalloAuditoria registradorFalloAuditoria,
        IPublicadorEventosPostulacion publicadorEventos,
        TimeProvider timeProvider,
        IValidator<RetirarPostulacionCommand> validator)
    {
        _usuarioActual = usuarioActual ?? throw new ArgumentNullException(nameof(usuarioActual));
        _postulanteRepository = postulanteRepository ?? throw new ArgumentNullException(nameof(postulanteRepository));
        _postulacionRepository = postulacionRepository ?? throw new ArgumentNullException(nameof(postulacionRepository));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _publicadorAuditoria = publicadorAuditoria ?? throw new ArgumentNullException(nameof(publicadorAuditoria));
        _registradorFalloAuditoria = registradorFalloAuditoria ?? throw new ArgumentNullException(nameof(registradorFalloAuditoria));
        _publicadorEventos = publicadorEventos ?? throw new ArgumentNullException(nameof(publicadorEventos));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
    }

    public async Task<PostulacionDto> HandleAsync(
        RetirarPostulacionCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var usuarioId = _usuarioActual.ObtenerUsuarioIdRequerido();

        var postulacion = await _postulacionRepository.ObtenerParaActualizarPorIdAsync(
            command.PostulacionId,
            cancellationToken)
            ?? throw new PostulacionNoEncontradaException();

        var postulante = await _postulanteRepository.ObtenerPorUsuarioIdAsync(usuarioId, cancellationToken);
        if (postulante is null || postulacion.PostulanteId != postulante.Id)
        {
            throw new AccesoRetiroPostulacionDenegadoException();
        }

        if (command.VersionEsperada.HasValue && postulacion.Version != command.VersionEsperada.Value)
        {
            throw new ExcepcionConflictoConcurrencia(
                "La postulación fue modificada concurrentemente por otra operación.",
                CodigoConcurrencia);
        }

        var ahora = _timeProvider.GetUtcNow();

        postulacion.RetirarVoluntariamente(usuarioId, ahora, command.Motivo);

        try
        {
            await _unitOfWork.GuardarCambiosAsync(cancellationToken);
        }
        catch (ExcepcionConflictoConcurrencia ex)
        {
            throw new ExcepcionConflictoConcurrencia(ex.Message, CodigoConcurrencia);
        }

        await PublicarTrazabilidadYEventoAsync(postulacion, usuarioId, ahora, cancellationToken);

        return postulacion.ADto(ahora);
    }

    private async Task PublicarTrazabilidadYEventoAsync(
        Postulacion postulacion,
        Guid usuarioId,
        DateTimeOffset ahora,
        CancellationToken cancellationToken)
    {
        try
        {
            await _publicadorAuditoria.PublicarRevisionDocumentalAsync(
                new EventoAuditoriaRevisionDocumental(
                    EventoAuditoriaRevisionDocumental.AccionPostulacionRetirada,
                    postulacion.Id,
                    postulacion.CodigoPostulacion,
                    DocumentoRequeridoId: null,
                    postulacion.ConvocatoriaId,
                    usuarioId,
                    postulacion.Estado.ACodigo(),
                    postulacion.HistorialEstados.LastOrDefault()?.Motivo,
                    FechaLimiteCorreccionUtc: null,
                    ahora.ToUniversalTime()),
                cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _registradorFalloAuditoria.RegistrarErrorPublicacion(
                EventoAuditoriaRevisionDocumental.AccionPostulacionRetirada,
                postulacion.Id,
                ex);
        }

        var eventoRetiro = postulacion.EventosDominio
            .OfType<PostulacionRetiradaVoluntariamenteEvento>()
            .LastOrDefault();

        if (eventoRetiro is not null)
        {
            try
            {
                await _publicadorEventos.PublicarPostulacionRetiradaVoluntariamenteAsync(
                    eventoRetiro,
                    cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _registradorFalloAuditoria.RegistrarErrorPublicacion(
                    nameof(PostulacionRetiradaVoluntariamenteEvento),
                    postulacion.Id,
                    ex);
            }
        }
    }
}
