using Ascenso.Postulaciones.Application.Common;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.Postulaciones.DTOs;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using FluentValidation;

namespace Ascenso.Postulaciones.Application.Postulaciones.Consultas.ObtenerMiPostulacion;

public sealed class ObtenerMiPostulacionQueryHandler
{
    private readonly IUsuarioActual _usuarioActual;
    private readonly IPostulanteRepository _postulanteRepository;
    private readonly IPostulacionRepository _postulacionRepository;
    private readonly TimeProvider _timeProvider;
    private readonly IValidator<ObtenerMiPostulacionQuery> _validator;

    public ObtenerMiPostulacionQueryHandler(
        IUsuarioActual usuarioActual,
        IPostulanteRepository postulanteRepository,
        IPostulacionRepository postulacionRepository,
        TimeProvider timeProvider,
        IValidator<ObtenerMiPostulacionQuery> validator)
    {
        _usuarioActual = usuarioActual ?? throw new ArgumentNullException(nameof(usuarioActual));
        _postulanteRepository = postulanteRepository ?? throw new ArgumentNullException(nameof(postulanteRepository));
        _postulacionRepository = postulacionRepository ?? throw new ArgumentNullException(nameof(postulacionRepository));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
    }

    public async Task<PostulacionDto> HandleAsync(
        ObtenerMiPostulacionQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        await _validator.ValidateAndThrowAsync(query, cancellationToken);

        var usuarioId = _usuarioActual.ObtenerUsuarioIdRequerido();

        var postulacion = await _postulacionRepository.ObtenerPorIdAsync(
            query.PostulacionId,
            cancellationToken)
            ?? throw new PostulacionNoEncontradaException();

        var postulantePropio = await _postulanteRepository.ObtenerPorUsuarioIdAsync(
            usuarioId,
            cancellationToken);
        var esTitular = postulantePropio is not null && postulacion.PostulanteId == postulantePropio.Id;

        if (esTitular)
        {
            return postulacion.ADto(
                _timeProvider.GetUtcNow(),
                postulantePropio!.ADatosClaveResumenDto());
        }

        if (!query.PermitirAccesoAdministrativo)
        {
            throw new PostulacionNoEncontradaException();
        }

        if (!query.EsAccesoGlobal
            && (query.ProgramasAutorizados is not { Count: > 0 }
                || !query.ProgramasAutorizados.Contains(postulacion.ProgramaBecaId)))
        {
            throw new PostulacionNoEncontradaException();
        }

        var postulanteAdmin = await _postulanteRepository.ObtenerPorIdAsync(
            postulacion.PostulanteId,
            cancellationToken);

        return postulacion.ADto(
            _timeProvider.GetUtcNow(),
            postulanteAdmin?.ADatosClaveResumenDto());
    }
}
