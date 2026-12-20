using Ascenso.Plataforma.Application.Rbac.DTOs;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;

namespace Ascenso.Plataforma.Application.Rbac.Consultas.ObtenerRol;

public sealed class ObtenerRolQueryHandler
{
    private readonly IRolRepository _rolRepository;

    public ObtenerRolQueryHandler(IRolRepository rolRepository)
    {
        ArgumentNullException.ThrowIfNull(rolRepository);
        _rolRepository = rolRepository;
    }

    public async Task<RolDto> EjecutarAsync(ObtenerRolQuery query, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.RolId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del rol es obligatorio.", nameof(query));
        }

        var rol = await _rolRepository.ObtenerPorIdAsync(query.RolId, ct)
            ?? throw new RolNoEncontradoException(query.RolId);

        return RbacMapeador.MapearRol(rol);
    }
}
