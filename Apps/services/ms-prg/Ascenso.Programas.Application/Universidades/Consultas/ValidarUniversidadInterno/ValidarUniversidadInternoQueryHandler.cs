using Ascenso.Programas.Application.Convocatorias.Abstracciones;
using Ascenso.Programas.Application.Universidades.Abstracciones;
using Ascenso.Programas.Application.Universidades.DTOs;
using Ascenso.Programas.Domain.Enums;
using Ascenso.Programas.Domain.Excepciones;

namespace Ascenso.Programas.Application.Universidades.Consultas.ValidarUniversidadInterno;

public sealed class ValidarUniversidadInternoQueryHandler
{
    private readonly IUniversidadInternaReader _universidadInternaReader;
    private readonly IRelojConvocatorias _reloj;

    public ValidarUniversidadInternoQueryHandler(
        IUniversidadInternaReader universidadInternaReader,
        IRelojConvocatorias reloj)
    {
        _universidadInternaReader = universidadInternaReader ?? throw new ArgumentNullException(nameof(universidadInternaReader));
        _reloj = reloj ?? throw new ArgumentNullException(nameof(reloj));
    }

    public async Task<UniversidadInternaCatalogoDto> HandleAsync(
        ValidarUniversidadInternoQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.UniversidadAliadaId == Guid.Empty)
        {
            throw new ArgumentException("El identificador de la universidad aliada es obligatorio.", nameof(query));
        }

        var universidad = await _universidadInternaReader.ObtenerPorIdConConveniosYCarrerasAsync(
            query.UniversidadAliadaId,
            cancellationToken)
            ?? throw new UniversidadAliadaNoEncontradaException(query.UniversidadAliadaId);

        var fechaReferencia = DateOnly.FromDateTime(_reloj.Ahora.UtcDateTime);

        return new UniversidadInternaCatalogoDto(
            universidad.Id,
            universidad.Nombre,
            universidad.Estado.ACodigo(),
            universidad.TieneConvenioVigente(fechaReferencia),
            universidad.Carreras
                .OrderBy(carrera => carrera.Nombre, StringComparer.OrdinalIgnoreCase)
                .ThenBy(carrera => carrera.Id)
                .Select(carrera => new CarreraInternaCatalogoDto(
                    carrera.Id,
                    carrera.Nombre,
                    carrera.Activa))
                .ToArray());
    }
}
