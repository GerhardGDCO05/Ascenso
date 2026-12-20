using Ascenso.Plataforma.Application.Identidad.DTOs;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;

namespace Ascenso.Plataforma.Application.Identidad.Consultas.ObtenerUsuarioInterno;

public sealed class ObtenerUsuarioInternoQueryHandler
{
    private readonly IUsuarioRepository _usuarioRepository;

    public ObtenerUsuarioInternoQueryHandler(IUsuarioRepository usuarioRepository)
    {
        ArgumentNullException.ThrowIfNull(usuarioRepository);
        _usuarioRepository = usuarioRepository;
    }

    public async Task<UsuarioInternoDto> EjecutarAsync(
        ObtenerUsuarioInternoQuery query,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.UsuarioId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del usuario es obligatorio.", nameof(query));
        }

        var usuario = await _usuarioRepository.ObtenerPorIdAsync(query.UsuarioId, ct)
            ?? throw new UsuarioNoEncontradoException(query.UsuarioId);

        return UsuarioInternoMapeador.MapearDetalle(usuario);
    }
}
