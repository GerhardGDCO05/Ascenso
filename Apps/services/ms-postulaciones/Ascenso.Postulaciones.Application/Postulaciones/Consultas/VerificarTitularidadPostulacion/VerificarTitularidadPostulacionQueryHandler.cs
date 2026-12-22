using Ascenso.Postulaciones.Domain.Interfaces;
using FluentValidation;

namespace Ascenso.Postulaciones.Application.Postulaciones.Consultas.VerificarTitularidadPostulacion;

/// <summary>
/// Verifica de forma segura la existencia y titularidad de una postulación para <c>MS-PLT</c> (RF-32).
/// Nunca expone <see cref="TitularidadPostulacionDto.ProgramaId"/> cuando el usuario no es titular.
/// </summary>
public sealed class VerificarTitularidadPostulacionQueryHandler
{
    private readonly IPostulacionRepository _postulacionRepository;
    private readonly IPostulanteRepository _postulanteRepository;
    private readonly IValidator<VerificarTitularidadPostulacionQuery> _validator;

    public VerificarTitularidadPostulacionQueryHandler(
        IPostulacionRepository postulacionRepository,
        IPostulanteRepository postulanteRepository,
        IValidator<VerificarTitularidadPostulacionQuery> validator)
    {
        _postulacionRepository = postulacionRepository
            ?? throw new ArgumentNullException(nameof(postulacionRepository));
        _postulanteRepository = postulanteRepository
            ?? throw new ArgumentNullException(nameof(postulanteRepository));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
    }

    public async Task<TitularidadPostulacionDto> HandleAsync(
        VerificarTitularidadPostulacionQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        await _validator.ValidateAndThrowAsync(query, cancellationToken);

        var postulacion = await _postulacionRepository
            .ObtenerPorIdAsync(query.PostulacionId, cancellationToken);

        if (postulacion is null)
        {
            return new TitularidadPostulacionDto(
                Existe: false,
                EsTitular: false,
                ProgramaId: Guid.Empty);
        }

        var postulante = await _postulanteRepository
            .ObtenerPorIdAsync(postulacion.PostulanteId, cancellationToken);

        var esTitularPorUsuario = postulante is not null && postulante.UsuarioId == query.UsuarioId;
        var esTitularPorPostulante = query.PostulanteId.HasValue
            && query.PostulanteId.Value != Guid.Empty
            && postulacion.PostulanteId == query.PostulanteId.Value;

        var esTitular = esTitularPorUsuario || esTitularPorPostulante;

        return new TitularidadPostulacionDto(
            Existe: true,
            EsTitular: esTitular,
            ProgramaId: esTitular ? postulacion.ProgramaBecaId : Guid.Empty);
    }
}
