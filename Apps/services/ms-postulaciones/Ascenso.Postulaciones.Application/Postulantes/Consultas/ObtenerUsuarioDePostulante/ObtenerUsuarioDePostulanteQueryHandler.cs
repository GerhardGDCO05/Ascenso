using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;

namespace Ascenso.Postulaciones.Application.Postulantes.Consultas.ObtenerUsuarioDePostulante;

/// <summary>
/// Devuelve a <c>MS-PLT</c> el usuario de identidad dueño de un expediente de postulante (RF-29 / RF-30),
/// para entregarle sus avisos y registrar el atributo <c>postulante_id</c> en Keycloak.
/// Solo expone los dos identificadores, nunca datos personales.
/// </summary>
public sealed class ObtenerUsuarioDePostulanteQueryHandler
{
    private readonly IPostulanteRepository _postulanteRepository;

    public ObtenerUsuarioDePostulanteQueryHandler(IPostulanteRepository postulanteRepository)
    {
        _postulanteRepository = postulanteRepository
            ?? throw new ArgumentNullException(nameof(postulanteRepository));
    }

    public async Task<UsuarioDePostulanteDto> HandleAsync(
        ObtenerUsuarioDePostulanteQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.PostulanteId == Guid.Empty)
        {
            throw new PostulanteNoEncontradoException();
        }

        var postulante = await _postulanteRepository.ObtenerPorIdAsync(query.PostulanteId, cancellationToken)
            ?? throw new PostulanteNoEncontradoException();

        return new UsuarioDePostulanteDto(postulante.Id, postulante.UsuarioId);
    }
}
