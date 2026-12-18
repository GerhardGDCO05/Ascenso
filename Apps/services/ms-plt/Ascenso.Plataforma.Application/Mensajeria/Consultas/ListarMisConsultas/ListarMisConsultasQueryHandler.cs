using Ascenso.Plataforma.Application.Common;
using Ascenso.Plataforma.Application.Identidad.DTOs;
using Ascenso.Plataforma.Application.Interfaces;
using Ascenso.Plataforma.Application.Mensajeria.DTOs;
using Ascenso.Plataforma.Application.Mensajeria.Servicios;
using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Domain.Mensajeria.Enums;
using FluentValidation;

namespace Ascenso.Plataforma.Application.Mensajeria.Consultas.ListarMisConsultas;

public sealed class ListarMisConsultasQueryHandler
{
    private readonly IConsultaRepository _consultaRepository;
    private readonly IUsuarioActual _usuarioActual;
    private readonly IValidator<ListarMisConsultasQuery> _validator;

    public ListarMisConsultasQueryHandler(
        IConsultaRepository consultaRepository,
        IUsuarioActual usuarioActual,
        IValidator<ListarMisConsultasQuery> validator)
    {
        ArgumentNullException.ThrowIfNull(consultaRepository);
        ArgumentNullException.ThrowIfNull(usuarioActual);
        ArgumentNullException.ThrowIfNull(validator);

        _consultaRepository = consultaRepository;
        _usuarioActual = usuarioActual;
        _validator = validator;
    }

    public async Task<ListaPaginadaDto<ConsultaResumenDto>> EjecutarAsync(
        ListarMisConsultasQuery query,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var usuarioId = _usuarioActual.ObtenerUsuarioIdRequerido();
        await _validator.ValidateAndThrowAsync(query, ct);

        EstadoConsulta? estado = null;
        if (!string.IsNullOrWhiteSpace(query.Estado)
            && ConsultaMapeador.TryParsearEstado(query.Estado, out var estadoParsed))
        {
            estado = estadoParsed;
        }

        TipoReferenciaConsulta? tipoReferencia = null;
        if (!string.IsNullOrWhiteSpace(query.TipoReferencia)
            && ConsultaMapeador.TryParsearTipoReferencia(query.TipoReferencia, out var tipoParsed))
        {
            tipoReferencia = tipoParsed;
        }

        var (elementos, totalRegistros) = await _consultaRepository.ListarPorSolicitanteAsync(
            usuarioId,
            estado,
            tipoReferencia,
            query.Pagina,
            query.TamanoPagina,
            ct);

        var resumenes = elementos
            .Select(ConsultaMapeador.MapearResumen)
            .ToArray();

        var totalPaginas = totalRegistros == 0
            ? 0
            : (int)Math.Ceiling(totalRegistros / (double)query.TamanoPagina);

        return new ListaPaginadaDto<ConsultaResumenDto>(
            resumenes,
            query.Pagina,
            query.TamanoPagina,
            totalRegistros,
            totalPaginas);
    }
}
