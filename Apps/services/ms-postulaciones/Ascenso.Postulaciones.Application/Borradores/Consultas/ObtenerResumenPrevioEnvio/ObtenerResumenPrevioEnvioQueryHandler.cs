using Ascenso.Postulaciones.Application.Common;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.Postulaciones.DTOs;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using FluentValidation;

namespace Ascenso.Postulaciones.Application.Borradores.Consultas.ObtenerResumenPrevioEnvio;

public sealed class ObtenerResumenPrevioEnvioQueryHandler
{
    private readonly IUsuarioActual _usuarioActual;
    private readonly IPostulanteRepository _postulanteRepository;
    private readonly IBorradorPostulacionRepository _borradorRepository;
    private readonly IConvocatoriasClient _convocatoriasClient;
    private readonly TimeProvider _timeProvider;
    private readonly IValidator<ObtenerResumenPrevioEnvioQuery> _validator;

    public ObtenerResumenPrevioEnvioQueryHandler(
        IUsuarioActual usuarioActual,
        IPostulanteRepository postulanteRepository,
        IBorradorPostulacionRepository borradorRepository,
        IConvocatoriasClient convocatoriasClient,
        TimeProvider timeProvider,
        IValidator<ObtenerResumenPrevioEnvioQuery> validator)
    {
        _usuarioActual = usuarioActual ?? throw new ArgumentNullException(nameof(usuarioActual));
        _postulanteRepository = postulanteRepository ?? throw new ArgumentNullException(nameof(postulanteRepository));
        _borradorRepository = borradorRepository ?? throw new ArgumentNullException(nameof(borradorRepository));
        _convocatoriasClient = convocatoriasClient ?? throw new ArgumentNullException(nameof(convocatoriasClient));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
    }

    public async Task<ResumenPrevioEnvioBorradorDto> HandleAsync(
        ObtenerResumenPrevioEnvioQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        await _validator.ValidateAndThrowAsync(query, cancellationToken);

        var usuarioId = _usuarioActual.ObtenerUsuarioIdRequerido();

        var postulante = await _postulanteRepository.ObtenerPorUsuarioIdAsync(usuarioId, cancellationToken)
            ?? throw new BorradorNoEncontradoException();

        var borrador = await _borradorRepository.ObtenerPorIdAsync(query.BorradorId, cancellationToken);
        if (borrador is null || borrador.PostulanteId != postulante.Id)
        {
            throw new BorradorNoEncontradoException();
        }

        var convocatoria = await _convocatoriasClient.ObtenerPorIdAsync(
            borrador.ConvocatoriaId,
            cancellationToken)
            ?? throw new ConvocatoriaNoEncontradaException();

        return PostulacionMapeador.AResumenPrevioEnvioDto(
            borrador,
            postulante,
            convocatoria,
            _timeProvider.GetUtcNow());
    }
}
