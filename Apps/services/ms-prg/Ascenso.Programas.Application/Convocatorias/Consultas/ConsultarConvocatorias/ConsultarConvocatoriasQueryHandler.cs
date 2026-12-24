using Ascenso.Programas.Application.Convocatorias.Servicios;
using Ascenso.Programas.Application.Donantes.DTOs;
using Ascenso.Programas.Domain.Enums;
using Ascenso.Programas.Domain.Interfaces;

namespace Ascenso.Programas.Application.Convocatorias.Consultas.ConsultarConvocatorias;

public sealed class ConsultarConvocatoriasQueryHandler
{
    private readonly IConvocatoriaRepository _convocatoriaRepository;

    public ConsultarConvocatoriasQueryHandler(IConvocatoriaRepository convocatoriaRepository)
    {
        _convocatoriaRepository = convocatoriaRepository ?? throw new ArgumentNullException(nameof(convocatoriaRepository));
    }

    public async Task<PaginadoResponse<DTOs.ConvocatoriaResumenDto>> HandleAsync(
        ConsultarConvocatoriasQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.Pagina < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(query), "La página debe ser mayor o igual a 1.");
        }

        if (query.TamanoPagina is < 1 or > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(query), "El tamaño de página debe estar entre 1 y 100.");
        }

        if (!query.EsAccesoGlobal)
        {
            if (query.ProgramasAutorizados is not { Count: > 0 })
            {
                return new PaginadoResponse<DTOs.ConvocatoriaResumenDto>(
                    [],
                    query.Pagina,
                    query.TamanoPagina,
                    0);
            }

            if (query.ProgramaBecaId.HasValue && query.ProgramaBecaId.Value != Guid.Empty)
            {
                VerificadorAlcancePrograma.AsegurarAcceso(
                    query.ProgramaBecaId.Value,
                    query.EsAccesoGlobal,
                    query.ProgramasAutorizados);
            }
        }

        EstadoConvocatoria? estado = string.IsNullOrWhiteSpace(query.Estado)
            ? null
            : CodigoEnum.DesdeCodigo<EstadoConvocatoria>(query.Estado);

        var (items, totalCount) = await _convocatoriaRepository.ConsultarPaginadoAsync(
            query.Pagina,
            query.TamanoPagina,
            estado,
            query.ProgramaBecaId,
            query.Busqueda,
            query.EsAccesoGlobal ? null : query.ProgramasAutorizados,
            cancellationToken);

        return new PaginadoResponse<DTOs.ConvocatoriaResumenDto>(
            items.Select(ConvocatoriaMapeador.AResumenDto).ToArray(),
            query.Pagina,
            query.TamanoPagina,
            totalCount);
    }
}
