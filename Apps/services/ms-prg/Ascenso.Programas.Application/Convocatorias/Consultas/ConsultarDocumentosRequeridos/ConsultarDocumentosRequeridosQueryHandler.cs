using Ascenso.Programas.Application.Convocatorias.DTOs;
using Ascenso.Programas.Application.Convocatorias.Servicios;
using Ascenso.Programas.Domain.Excepciones;
using Ascenso.Programas.Domain.Interfaces;

namespace Ascenso.Programas.Application.Convocatorias.Consultas.ConsultarDocumentosRequeridos;

public sealed class ConsultarDocumentosRequeridosQueryHandler
{
    private readonly IConvocatoriaRepository _convocatoriaRepository;

    public ConsultarDocumentosRequeridosQueryHandler(IConvocatoriaRepository convocatoriaRepository)
    {
        _convocatoriaRepository = convocatoriaRepository ?? throw new ArgumentNullException(nameof(convocatoriaRepository));
    }

    public async Task<IReadOnlyList<DocumentoRequeridoDto>> HandleAsync(
        ConsultarDocumentosRequeridosQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.ConvocatoriaId == Guid.Empty)
        {
            throw new ArgumentException("El identificador de la convocatoria es obligatorio.", nameof(query));
        }

        var convocatoria = await _convocatoriaRepository.ObtenerPorIdAsync(query.ConvocatoriaId, cancellationToken)
            ?? throw new ConvocatoriaNoEncontradaException(query.ConvocatoriaId);

        VerificadorAlcancePrograma.AsegurarAcceso(
            convocatoria.ProgramaBecaId,
            query.EsAccesoGlobal,
            query.ProgramasAutorizados);

        return convocatoria.DocumentosRequeridos
            .OrderBy(documento => documento.Nombre, StringComparer.OrdinalIgnoreCase)
            .Select(ConvocatoriaMapeador.ADto)
            .ToArray();
    }
}
