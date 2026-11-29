using Ascenso.Postulaciones.Application.Common;
using Ascenso.Postulaciones.Application.ConflictosInteres.DTOs;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Domain.Interfaces;
using FluentValidation;

namespace Ascenso.Postulaciones.Application.ConflictosInteres.Consultas.ObtenerConflictosInteresPostulacion;

public sealed class ObtenerConflictosInteresPostulacionQueryHandler
{
    public const string RolCoordinadorPrograma = "COORDINADOR_PROGRAMA";

    public const string RolDireccion = "DIRECCION";

    private readonly IUsuarioActual _usuarioActual;
    private readonly IRolesUsuarioActual _rolesUsuarioActual;
    private readonly IConflictoInteresRepository _conflictoRepository;
    private readonly IValidator<ObtenerConflictosInteresPostulacionQuery> _validator;

    public ObtenerConflictosInteresPostulacionQueryHandler(
        IUsuarioActual usuarioActual,
        IRolesUsuarioActual rolesUsuarioActual,
        IConflictoInteresRepository conflictoRepository,
        IValidator<ObtenerConflictosInteresPostulacionQuery> validator)
    {
        _usuarioActual = usuarioActual ?? throw new ArgumentNullException(nameof(usuarioActual));
        _rolesUsuarioActual = rolesUsuarioActual ?? throw new ArgumentNullException(nameof(rolesUsuarioActual));
        _conflictoRepository = conflictoRepository ?? throw new ArgumentNullException(nameof(conflictoRepository));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
    }

    public async Task<IReadOnlyList<ConflictoInteresDto>> HandleAsync(
        ObtenerConflictosInteresPostulacionQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        await _validator.ValidateAndThrowAsync(query, cancellationToken);

        var usuarioId = _usuarioActual.ObtenerUsuarioIdRequerido();

        var conflictos = await _conflictoRepository
            .ListarPorPostulacionAsync(query.PostulacionId, cancellationToken);

        var puedeVerTodos = _rolesUsuarioActual.TieneRol(RolCoordinadorPrograma)
            || _rolesUsuarioActual.TieneRol(RolDireccion);

        var visibles = puedeVerTodos
            ? conflictos
            : conflictos.Where(conflicto => conflicto.UsuarioDeclaranteId == usuarioId);

        return visibles
            .OrderBy(conflicto => conflicto.FechaDeclaracion)
            .ThenBy(conflicto => conflicto.Id)
            .Select(conflicto => conflicto.ADto())
            .ToArray();
    }
}
