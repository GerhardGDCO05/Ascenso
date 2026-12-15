using Ascenso.Postulaciones.Application.Common;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.Postulaciones.DTOs;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using FluentValidation;

namespace Ascenso.Postulaciones.Application.Postulaciones.Consultas.ObtenerVerificacionElegibilidad;

public sealed class ObtenerVerificacionElegibilidadQueryHandler
{
    private readonly IUsuarioActual _usuarioActual;
    private readonly IPostulanteRepository _postulanteRepository;
    private readonly IPostulacionRepository _postulacionRepository;
    private readonly IValidator<ObtenerVerificacionElegibilidadQuery> _validator;

    public ObtenerVerificacionElegibilidadQueryHandler(
        IUsuarioActual usuarioActual,
        IPostulanteRepository postulanteRepository,
        IPostulacionRepository postulacionRepository,
        IValidator<ObtenerVerificacionElegibilidadQuery> validator)
    {
        _usuarioActual = usuarioActual ?? throw new ArgumentNullException(nameof(usuarioActual));
        _postulanteRepository = postulanteRepository ?? throw new ArgumentNullException(nameof(postulanteRepository));
        _postulacionRepository = postulacionRepository ?? throw new ArgumentNullException(nameof(postulacionRepository));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
    }

    public async Task<VerificacionElegibilidadDto> HandleAsync(
        ObtenerVerificacionElegibilidadQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        await _validator.ValidateAndThrowAsync(query, cancellationToken);

        _usuarioActual.ObtenerUsuarioIdRequerido();

        var postulacion = await _postulacionRepository.ObtenerPorIdAsync(query.PostulacionId, cancellationToken)
            ?? throw new PostulacionNoEncontradaException();

        if (!query.PermitirAccesoCoordinador)
        {
            var usuarioId = _usuarioActual.ObtenerUsuarioIdRequerido();
            var postulante = await _postulanteRepository.ObtenerPorUsuarioIdAsync(usuarioId, cancellationToken)
                ?? throw new PostulacionNoEncontradaException();

            if (postulacion.PostulanteId != postulante.Id)
            {
                throw new PostulacionNoEncontradaException();
            }
        }

        var verificacion = postulacion.UltimaVerificacionElegibilidad
            ?? throw new PostulacionNoEncontradaException(
                "La postulación aún no cuenta con un dictamen de verificación de elegibilidad.");

        return verificacion.ADto();
    }
}
