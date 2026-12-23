using Ascenso.Postulaciones.Application.Asignaciones.DTOs;
using Ascenso.Postulaciones.Application.Common;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Interfaces;
using FluentValidation;

namespace Ascenso.Postulaciones.Application.Asignaciones.Consultas.ObtenerMisAsignaciones;

public sealed class ObtenerMisAsignacionesQueryHandler
{
    private readonly IUsuarioActual _usuarioActual;
    private readonly IAsignacionEvaluacionRepository _asignacionRepository;
    private readonly IComiteEvaluadorRepository _comiteRepository;
    private readonly IConsultaRubricaParaEvaluacionRepository _rubricaRepository;
    private readonly IValidator<ObtenerMisAsignacionesQuery> _validator;

    public ObtenerMisAsignacionesQueryHandler(
        IUsuarioActual usuarioActual,
        IAsignacionEvaluacionRepository asignacionRepository,
        IComiteEvaluadorRepository comiteRepository,
        IConsultaRubricaParaEvaluacionRepository rubricaRepository,
        IValidator<ObtenerMisAsignacionesQuery> validator)
    {
        _usuarioActual = usuarioActual ?? throw new ArgumentNullException(nameof(usuarioActual));
        _asignacionRepository = asignacionRepository ?? throw new ArgumentNullException(nameof(asignacionRepository));
        _comiteRepository = comiteRepository ?? throw new ArgumentNullException(nameof(comiteRepository));
        _rubricaRepository = rubricaRepository ?? throw new ArgumentNullException(nameof(rubricaRepository));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
    }

    public async Task<PaginaDto<MiAsignacionDto>> HandleAsync(
        ObtenerMisAsignacionesQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        await _validator.ValidateAndThrowAsync(query, cancellationToken);

        var usuarioEvaluadorId = _usuarioActual.ObtenerUsuarioIdRequerido();

        EstadoAsignacionEvaluacion? estadoFiltro = string.IsNullOrWhiteSpace(query.Estado)
            ? null
            : CodigoEnum.DesdeCodigo<EstadoAsignacionEvaluacion>(query.Estado);

        var pagina = await _asignacionRepository.ListarPorEvaluadorAsync(
            usuarioEvaluadorId,
            estadoFiltro,
            query.Pagina,
            query.Tamano,
            cancellationToken);

        if (pagina.Items.Count == 0)
        {
            return new PaginaDto<MiAsignacionDto>(
                [],
                query.Pagina,
                query.Tamano,
                pagina.Total);
        }

        Dictionary<Guid, Guid?> rubricasPorConvocatoria = [];

        foreach (var asignacion in pagina.Items)
        {
            if (rubricasPorConvocatoria.ContainsKey(asignacion.ConvocatoriaId))
            {
                continue;
            }

            var comite = await _comiteRepository.ObtenerPorIdAsync(
                asignacion.ComiteEvaluadorId,
                cancellationToken);

            if (comite is null)
            {
                rubricasPorConvocatoria[asignacion.ConvocatoriaId] = null;
                continue;
            }

            var rubrica = await _rubricaRepository.ObtenerPorProgramaYConvocatoriaAsync(
                comite.ProgramaBecaId,
                comite.ConvocatoriaId,
                cancellationToken);

            rubricasPorConvocatoria[asignacion.ConvocatoriaId] = rubrica?.Id;
        }

        var items = pagina.Items
            .Select(asignacion => asignacion.AMiAsignacionDto(
                rubricasPorConvocatoria[asignacion.ConvocatoriaId]))
            .ToArray();

        return new PaginaDto<MiAsignacionDto>(
            items,
            query.Pagina,
            query.Tamano,
            pagina.Total);
    }
}
