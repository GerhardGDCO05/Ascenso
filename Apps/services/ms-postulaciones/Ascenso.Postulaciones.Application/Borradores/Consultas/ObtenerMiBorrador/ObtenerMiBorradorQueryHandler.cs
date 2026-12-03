using Ascenso.Postulaciones.Application.Borradores.DTOs;
using Ascenso.Postulaciones.Application.Common;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using FluentValidation;

namespace Ascenso.Postulaciones.Application.Borradores.Consultas.ObtenerMiBorrador;

public sealed class ObtenerMiBorradorQueryHandler
{
    private readonly IUsuarioActual _usuarioActual;
    private readonly IPostulanteRepository _postulanteRepository;
    private readonly IBorradorPostulacionRepository _borradorRepository;
    private readonly IConvocatoriasClient _convocatoriasClient;
    private readonly IValidator<ObtenerMiBorradorQuery> _validator;

    public ObtenerMiBorradorQueryHandler(
        IUsuarioActual usuarioActual,
        IPostulanteRepository postulanteRepository,
        IBorradorPostulacionRepository borradorRepository,
        IConvocatoriasClient convocatoriasClient,
        IValidator<ObtenerMiBorradorQuery> validator)
    {
        _usuarioActual = usuarioActual ?? throw new ArgumentNullException(nameof(usuarioActual));
        _postulanteRepository = postulanteRepository ?? throw new ArgumentNullException(nameof(postulanteRepository));
        _borradorRepository = borradorRepository ?? throw new ArgumentNullException(nameof(borradorRepository));
        _convocatoriasClient = convocatoriasClient ?? throw new ArgumentNullException(nameof(convocatoriasClient));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
    }

    public async Task<BorradorPostulacionDto> HandleAsync(
        ObtenerMiBorradorQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        await _validator.ValidateAndThrowAsync(query, cancellationToken);

        var usuarioId = _usuarioActual.ObtenerUsuarioIdRequerido();

        var postulante = await _postulanteRepository
            .ObtenerPorUsuarioIdAsync(usuarioId, cancellationToken);

        if (postulante is null)
        {
            throw new BorradorNoEncontradoException();
        }

        var borrador = await _borradorRepository
            .ObtenerPorIdAsync(query.BorradorId, cancellationToken);

        if (borrador is null || borrador.PostulanteId != postulante.Id)
        {
            throw new BorradorNoEncontradoException();
        }

        var convocatoria = await _convocatoriasClient
            .ObtenerPorIdAsync(borrador.ConvocatoriaId, cancellationToken);

        return borrador.ADto(convocatoria?.DocumentosRequeridos);
    }
}
