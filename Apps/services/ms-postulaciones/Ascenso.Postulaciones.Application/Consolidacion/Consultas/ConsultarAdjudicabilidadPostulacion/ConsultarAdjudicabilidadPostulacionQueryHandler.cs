using Ascenso.Postulaciones.Application.Consolidacion.DTOs;
using Ascenso.Postulaciones.Domain.Consolidacion.Servicios;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.ListaEspera.Agregados;
using Ascenso.Postulaciones.Domain.Postulantes.Agregados;
using FluentValidation;

namespace Ascenso.Postulaciones.Application.Consolidacion.Consultas.ConsultarAdjudicabilidadPostulacion;

public sealed class ConsultarAdjudicabilidadPostulacionQueryHandler
{
    private readonly IResultadoConsolidadoRepository _resultadoRepository;
    private readonly IEntradaListaEsperaRepository _entradaListaEsperaRepository;
    private readonly IPostulacionRepository _postulacionRepository;
    private readonly IPostulanteRepository _postulanteRepository;
    private readonly IValidator<ConsultarAdjudicabilidadPostulacionQuery> _validator;

    public ConsultarAdjudicabilidadPostulacionQueryHandler(
        IResultadoConsolidadoRepository resultadoRepository,
        IEntradaListaEsperaRepository entradaListaEsperaRepository,
        IPostulacionRepository postulacionRepository,
        IPostulanteRepository postulanteRepository,
        IValidator<ConsultarAdjudicabilidadPostulacionQuery> validator)
    {
        _resultadoRepository = resultadoRepository ?? throw new ArgumentNullException(nameof(resultadoRepository));
        _entradaListaEsperaRepository = entradaListaEsperaRepository
            ?? throw new ArgumentNullException(nameof(entradaListaEsperaRepository));
        _postulacionRepository = postulacionRepository
            ?? throw new ArgumentNullException(nameof(postulacionRepository));
        _postulanteRepository = postulanteRepository
            ?? throw new ArgumentNullException(nameof(postulanteRepository));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
    }

    public async Task<AdjudicabilidadPostulacionDto> HandleAsync(
        ConsultarAdjudicabilidadPostulacionQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        await _validator.ValidateAndThrowAsync(query, cancellationToken);

        var resultado = await _resultadoRepository
            .ObtenerPorPostulacionAsync(query.PostulacionId, cancellationToken)
            ?? throw new ResultadoConsolidadoNoEncontradoException();

        EntradaListaEspera? entradaListaEspera = null;
        if (EvaluadorAdjudicabilidad.RequiereConsultarListaEspera(resultado))
        {
            entradaListaEspera = await _entradaListaEsperaRepository
                .ObtenerPorPostulacionAsync(query.PostulacionId, cancellationToken);
        }

        var postulacion = await _postulacionRepository
            .ObtenerPorIdAsync(query.PostulacionId, cancellationToken);
        Postulante? postulante = null;
        if (postulacion is not null)
        {
            postulante = await _postulanteRepository
                .ObtenerPorIdAsync(postulacion.PostulanteId, cancellationToken);
        }

        return resultado.AAdjudicabilidadDto(entradaListaEspera, postulacion, postulante);
    }
}
