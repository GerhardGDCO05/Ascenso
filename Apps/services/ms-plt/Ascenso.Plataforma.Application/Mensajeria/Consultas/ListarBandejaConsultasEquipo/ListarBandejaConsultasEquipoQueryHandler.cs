using Ascenso.Plataforma.Application.Common;
using Ascenso.Plataforma.Application.Comunicaciones.Opciones;
using Ascenso.Plataforma.Application.Identidad.DTOs;
using Ascenso.Plataforma.Application.Interfaces;
using Ascenso.Plataforma.Application.Mensajeria.DTOs;
using Ascenso.Plataforma.Application.Mensajeria.Servicios;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Domain.Mensajeria.Enums;
using FluentValidation;

namespace Ascenso.Plataforma.Application.Mensajeria.Consultas.ListarBandejaConsultasEquipo;

public sealed class ListarBandejaConsultasEquipoQueryHandler
{
    private readonly IConsultaRepository _consultaRepository;
    private readonly IUsuarioActual _usuarioActual;
    private readonly IValidator<ListarBandejaConsultasEquipoQuery> _validator;
    private readonly OpcionesComunicaciones _opcionesComunicaciones;

    public ListarBandejaConsultasEquipoQueryHandler(
        IConsultaRepository consultaRepository,
        IUsuarioActual usuarioActual,
        IValidator<ListarBandejaConsultasEquipoQuery> validator,
        OpcionesComunicaciones opcionesComunicaciones)
    {
        ArgumentNullException.ThrowIfNull(consultaRepository);
        ArgumentNullException.ThrowIfNull(usuarioActual);
        ArgumentNullException.ThrowIfNull(validator);
        ArgumentNullException.ThrowIfNull(opcionesComunicaciones);

        _consultaRepository = consultaRepository;
        _usuarioActual = usuarioActual;
        _validator = validator;
        _opcionesComunicaciones = opcionesComunicaciones;
    }

    public async Task<ListaPaginadaDto<ConsultaBandejaEquipoDto>> EjecutarAsync(
        ListarBandejaConsultasEquipoQuery query,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        _ = _usuarioActual.ObtenerUsuarioIdRequerido();
        await _validator.ValidateAndThrowAsync(query, ct);

        var tiposPermitidos = ValidadorAlcanceEquipoConsultas.ObtenerTiposPermitidos(_usuarioActual);

        if (!string.IsNullOrWhiteSpace(query.TipoReferencia)
            && ConsultaMapeador.TryParsearTipoReferencia(query.TipoReferencia, out var tipoFiltro))
        {
            if (!tiposPermitidos.Contains(tipoFiltro))
            {
                throw new AccesoConsultaDenegadoException(
                    "No tienes permiso para listar consultas de este tipo de expediente.");
            }

            tiposPermitidos = [tipoFiltro];
        }

        var programasRestringidos = ValidadorAlcanceEquipoConsultas.ObtenerProgramasRestringidos(_usuarioActual);
        if (query.ProgramaId.HasValue
            && programasRestringidos is not null
            && !programasRestringidos.Contains(query.ProgramaId.Value))
        {
            throw new AccesoConsultaDenegadoException(
                "No tienes alcance sobre el programa solicitado.");
        }

        if (programasRestringidos is not null && programasRestringidos.Count == 0)
        {
            return new ListaPaginadaDto<ConsultaBandejaEquipoDto>(
                [],
                query.Pagina,
                query.TamanoPagina,
                0,
                0);
        }

        EstadoConsulta? estado = null;
        if (!string.IsNullOrWhiteSpace(query.Estado)
            && ConsultaMapeador.TryParsearEstado(query.Estado, out var estadoParsed))
        {
            estado = estadoParsed;
        }

        var (elementos, totalRegistros) = await _consultaRepository.ListarBandejaEquipoAsync(
            tiposPermitidos,
            programasRestringidos,
            estado,
            query.ProgramaId,
            query.Pagina,
            query.TamanoPagina,
            ct);

        IReadOnlyDictionary<Guid, string> nombresSolicitantes = elementos.Count == 0
            ? new Dictionary<Guid, string>()
            : await _consultaRepository.ObtenerNombresSolicitantesAsync(
                elementos.Select(c => c.UsuarioSolicitanteId).Distinct().ToArray(),
                ct);

        var items = elementos
            .Select(c =>
            {
                nombresSolicitantes.TryGetValue(c.UsuarioSolicitanteId, out var nombre);
                return ConsultaMapeador.MapearBandejaEquipo(c, nombre, _opcionesComunicaciones.UrlBaseFrontend);
            })
            .ToArray();

        var totalPaginas = totalRegistros == 0
            ? 0
            : (int)Math.Ceiling(totalRegistros / (double)query.TamanoPagina);

        return new ListaPaginadaDto<ConsultaBandejaEquipoDto>(
            items,
            query.Pagina,
            query.TamanoPagina,
            totalRegistros,
            totalPaginas);
    }
}
