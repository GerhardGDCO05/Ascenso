using Ascenso.Postulaciones.Application.Common;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.Postulaciones.DTOs;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using FluentValidation;

namespace Ascenso.Postulaciones.Application.Postulaciones.Consultas.ListarPostulacionesEquipo;

public sealed class ListarPostulacionesEquipoQueryHandler
{
    private readonly IUsuarioActual _usuarioActual;
    private readonly IPostulacionRepository _postulacionRepository;
    private readonly TimeProvider _timeProvider;
    private readonly IValidator<ListarPostulacionesEquipoQuery> _validator;

    public ListarPostulacionesEquipoQueryHandler(
        IUsuarioActual usuarioActual,
        IPostulacionRepository postulacionRepository,
        TimeProvider timeProvider,
        IValidator<ListarPostulacionesEquipoQuery> validator)
    {
        _usuarioActual = usuarioActual ?? throw new ArgumentNullException(nameof(usuarioActual));
        _postulacionRepository = postulacionRepository ?? throw new ArgumentNullException(nameof(postulacionRepository));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
    }

    public async Task<ListaPaginadaPostulacionesDto> HandleAsync(
        ListarPostulacionesEquipoQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        await _validator.ValidateAndThrowAsync(query, cancellationToken);
        _ = _usuarioActual.ObtenerUsuarioIdRequerido();

        EstadoPostulacion? estadoFiltro = string.IsNullOrWhiteSpace(query.Estado)
            ? null
            : CodigoEnum.DesdeCodigo<EstadoPostulacion>(query.Estado);

        if (!query.EsAccesoGlobal && query.ProgramasAutorizados is not { Count: > 0 })
        {
            return new ListaPaginadaPostulacionesDto(
                [],
                0,
                query.Pagina,
                query.TamanioPagina,
                0);
        }

        var programasFiltro = query.EsAccesoGlobal
            ? null
            : query.ProgramasAutorizados;

        var resultado = await _postulacionRepository.ListarPaginadoEquipoAsync(
            new FiltroListadoPostulacionesEquipo(
                query.ConvocatoriaId,
                estadoFiltro,
                query.Busqueda,
                programasFiltro,
                query.Pagina,
                query.TamanioPagina),
            cancellationToken);

        var ahoraUtc = _timeProvider.GetUtcNow();
        var elementos = resultado.Elementos
            .Select(item => item.AEquipoResumenDto(ahoraUtc))
            .ToArray();

        var totalPaginas = resultado.TotalElementos == 0
            ? 0
            : (int)Math.Ceiling(resultado.TotalElementos / (double)query.TamanioPagina);

        return new ListaPaginadaPostulacionesDto(
            elementos,
            resultado.TotalElementos,
            query.Pagina,
            query.TamanioPagina,
            totalPaginas);
    }
}
