using Ascenso.Programas.Application.Convocatorias.Abstracciones;
using Ascenso.Programas.Application.Universidades.Abstracciones;
using Ascenso.Programas.Application.Universidades.DTOs;
using Ascenso.Programas.Domain.Enums;

namespace Ascenso.Programas.Application.Universidades.Consultas.ConsultarUniversidadesActivasInterno;

public sealed class ConsultarUniversidadesActivasInternoQueryHandler
{
    private readonly IUniversidadInternaReader _universidadInternaReader;
    private readonly IRelojConvocatorias _reloj;

    public ConsultarUniversidadesActivasInternoQueryHandler(
        IUniversidadInternaReader universidadInternaReader,
        IRelojConvocatorias reloj)
    {
        _universidadInternaReader = universidadInternaReader ?? throw new ArgumentNullException(nameof(universidadInternaReader));
        _reloj = reloj ?? throw new ArgumentNullException(nameof(reloj));
    }

    public async Task<IReadOnlyList<UniversidadInternaCatalogoDto>> HandleAsync(
        ConsultarUniversidadesActivasInternoQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var fechaReferencia = DateOnly.FromDateTime(_reloj.Ahora.UtcDateTime);
        var universidades = await _universidadInternaReader.ObtenerActivasConConveniosYCarrerasAsync(cancellationToken);

        return universidades
            .Where(universidad => universidad.Estado == EstadoUniversidad.Activa
                && universidad.TieneConvenioVigente(fechaReferencia))
            .OrderBy(universidad => universidad.Nombre, StringComparer.OrdinalIgnoreCase)
            .ThenBy(universidad => universidad.Id)
            .Select(universidad => new UniversidadInternaCatalogoDto(
                universidad.Id,
                universidad.Nombre,
                universidad.Estado.ACodigo(),
                true,
                universidad.Carreras
                    .Where(carrera => carrera.Activa)
                    .OrderBy(carrera => carrera.Nombre, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(carrera => carrera.Id)
                    .Select(carrera => new CarreraInternaCatalogoDto(
                        carrera.Id,
                        carrera.Nombre,
                        carrera.Activa))
                    .ToArray()))
            .ToArray();
    }
}
