using Ascenso.Postulaciones.Application.Asignaciones.DTOs;
using Ascenso.Postulaciones.Application.Common;
using Ascenso.Postulaciones.Application.ConflictosInteres.DTOs;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Domain.Interfaces;
using FluentValidation;

namespace Ascenso.Postulaciones.Application.ConflictosInteres.Consultas.ListarConflictosInteres;

public sealed class ListarConflictosInteresQueryHandler
{
    private readonly IUsuarioActual _usuarioActual;
    private readonly IConflictoInteresRepository _conflictoRepository;
    private readonly IValidator<ListarConflictosInteresQuery> _validator;

    public ListarConflictosInteresQueryHandler(
        IUsuarioActual usuarioActual,
        IConflictoInteresRepository conflictoRepository,
        IValidator<ListarConflictosInteresQuery> validator)
    {
        _usuarioActual = usuarioActual ?? throw new ArgumentNullException(nameof(usuarioActual));
        _conflictoRepository = conflictoRepository ?? throw new ArgumentNullException(nameof(conflictoRepository));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
    }

    public async Task<PaginaDto<ConflictoInteresDto>> HandleAsync(
        ListarConflictosInteresQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        await _validator.ValidateAndThrowAsync(query, cancellationToken);

        _ = _usuarioActual.ObtenerUsuarioIdRequerido();

        var pagina = await _conflictoRepository.ListarPaginadoAsync(
            query.ConvocatoriaId,
            query.EstadoSeguimiento,
            query.Pagina,
            query.Tamano,
            cancellationToken);

        var items = pagina.Items
            .OrderBy(conflicto => conflicto.FechaDeclaracion)
            .ThenBy(conflicto => conflicto.Id)
            .Select(conflicto => conflicto.ADto())
            .ToArray();

        return new PaginaDto<ConflictoInteresDto>(
            items,
            query.Pagina,
            query.Tamano,
            pagina.Total);
    }
}
