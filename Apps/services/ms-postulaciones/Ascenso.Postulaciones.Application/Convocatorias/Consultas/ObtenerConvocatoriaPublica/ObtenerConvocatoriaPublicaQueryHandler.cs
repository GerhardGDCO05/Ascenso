using Ascenso.Postulaciones.Application.Convocatorias.DTOs;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using FluentValidation;

namespace Ascenso.Postulaciones.Application.Convocatorias.Consultas.ObtenerConvocatoriaPublica;

public sealed class ObtenerConvocatoriaPublicaQueryHandler
{
    private readonly IConvocatoriasClient _convocatoriasClient;
    private readonly IValidator<ObtenerConvocatoriaPublicaQuery> _validator;
    private readonly TimeProvider _timeProvider;

    public ObtenerConvocatoriaPublicaQueryHandler(
        IConvocatoriasClient convocatoriasClient,
        IValidator<ObtenerConvocatoriaPublicaQuery> validator,
        TimeProvider timeProvider)
    {
        _convocatoriasClient = convocatoriasClient ?? throw new ArgumentNullException(nameof(convocatoriasClient));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task<ConvocatoriaPublicaDto> HandleAsync(
        ObtenerConvocatoriaPublicaQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        await _validator.ValidateAndThrowAsync(query, cancellationToken);

        var convocatoria = await _convocatoriasClient.ObtenerPorIdAsync(
            query.ConvocatoriaId,
            cancellationToken);

        if (convocatoria is null || !convocatoria.EsVisibleParaPostulantes())
        {
            throw new ConvocatoriaNoEncontradaException();
        }

        return convocatoria.ADtoPublico(_timeProvider.GetUtcNow());
    }
}
