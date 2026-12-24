using Ascenso.Postulaciones.Application.Common;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.Postulaciones.DTOs;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using FluentValidation;

namespace Ascenso.Postulaciones.Application.Postulaciones.Consultas.ObtenerVerificacionElegibilidad;

public sealed class ObtenerVerificacionElegibilidadQueryHandler
{
    private readonly IUsuarioActual _usuarioActual;
    private readonly IPostulanteRepository _postulanteRepository;
    private readonly IPostulacionRepository _postulacionRepository;
    private readonly IVerificadorConflictoInteresDecisor _verificadorConflicto;
    private readonly IValidator<ObtenerVerificacionElegibilidadQuery> _validator;

    public ObtenerVerificacionElegibilidadQueryHandler(
        IUsuarioActual usuarioActual,
        IPostulanteRepository postulanteRepository,
        IPostulacionRepository postulacionRepository,
        IVerificadorConflictoInteresDecisor verificadorConflicto,
        IValidator<ObtenerVerificacionElegibilidadQuery> validator)
    {
        _usuarioActual = usuarioActual ?? throw new ArgumentNullException(nameof(usuarioActual));
        _postulanteRepository = postulanteRepository ?? throw new ArgumentNullException(nameof(postulanteRepository));
        _postulacionRepository = postulacionRepository ?? throw new ArgumentNullException(nameof(postulacionRepository));
        _verificadorConflicto = verificadorConflicto ?? throw new ArgumentNullException(nameof(verificadorConflicto));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
    }

    public async Task<VerificacionElegibilidadDto> HandleAsync(
        ObtenerVerificacionElegibilidadQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        await _validator.ValidateAndThrowAsync(query, cancellationToken);

        var usuarioId = _usuarioActual.ObtenerUsuarioIdRequerido();

        var postulacion = await _postulacionRepository.ObtenerPorIdAsync(query.PostulacionId, cancellationToken)
            ?? throw new PostulacionNoEncontradaException();

        var postulantePropio = await _postulanteRepository.ObtenerPorUsuarioIdAsync(
            usuarioId,
            cancellationToken);
        var esTitular = postulantePropio is not null && postulacion.PostulanteId == postulantePropio.Id;
        var tieneAlcanceAdministrativo = query.PermitirAccesoAdministrativo
            && (query.EsAccesoGlobal
                || (query.ProgramasAutorizados is { Count: > 0 }
                    && query.ProgramasAutorizados.Contains(postulacion.ProgramaBecaId)));

        if (!esTitular && !tieneAlcanceAdministrativo)
        {
            throw new AccesoVerificacionElegibilidadDenegadoException();
        }

        var verificacion = postulacion.UltimaVerificacionElegibilidad
            ?? throw new PostulacionNoEncontradaException(
                "La postulación aún no cuenta con un dictamen de verificación de elegibilidad.");

        var puedeAnularElegibilidad = false;
        if (tieneAlcanceAdministrativo
            && query.PuedeEvaluarAnulacion
            && postulacion.Estado == EstadoPostulacion.NoElegible
            && postulacion.CausaNoElegibilidad == CausaNoElegibilidad.ReglaElegibilidad
            && !verificacion.AnuladaPorCoordinador)
        {
            var tieneConflicto = await _verificadorConflicto.TieneConflictoEnPostulacionesAsync(
                postulacion.ConvocatoriaId,
                usuarioId,
                [postulacion.Id],
                cancellationToken);

            puedeAnularElegibilidad = !tieneConflicto;
        }

        return verificacion.ADto(postulacion, puedeAnularElegibilidad);
    }
}
