using Ascenso.Programas.Application.Convocatorias.Abstracciones;
using Ascenso.Programas.Application.Programas.Abstracciones;
using Ascenso.Programas.Application.Programas.DTOs;
using Ascenso.Programas.Domain.Enums;
using Ascenso.Programas.Domain.Excepciones;

namespace Ascenso.Programas.Application.Programas.Consultas.ObtenerVinculoProgramaUniversidadInterno;

/// <summary>
/// Evalúa el vínculo institucional entre un programa de becas y una universidad aliada
/// con fecha UTC del servidor para contratos S2S. No registra <c>usuarioEnlaceId</c> en logs.
/// </summary>
public sealed class ObtenerVinculoProgramaUniversidadInternoQueryHandler
{
    private readonly IProgramaInternoReader _programaInternoReader;
    private readonly IRelojConvocatorias _reloj;

    public ObtenerVinculoProgramaUniversidadInternoQueryHandler(
        IProgramaInternoReader programaInternoReader,
        IRelojConvocatorias reloj)
    {
        _programaInternoReader = programaInternoReader ?? throw new ArgumentNullException(nameof(programaInternoReader));
        _reloj = reloj ?? throw new ArgumentNullException(nameof(reloj));
    }

    public async Task<VinculoProgramaUniversidadInternoDto> HandleAsync(
        ObtenerVinculoProgramaUniversidadInternoQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.ProgramaBecaId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del programa de becas es obligatorio.", nameof(query));
        }

        if (query.UniversidadAliadaId == Guid.Empty)
        {
            throw new ArgumentException("El identificador de la universidad aliada es obligatorio.", nameof(query));
        }

        var datos = await _programaInternoReader.ObtenerDatosVinculoUniversidadAsync(
            query.ProgramaBecaId,
            query.UniversidadAliadaId,
            cancellationToken)
            ?? throw new ProgramaBecaNoEncontradoException(query.ProgramaBecaId);

        var universidad = datos.Universidad
            ?? throw UniversidadAliadaNoEncontradaException.ParaVinculoInterno(query.UniversidadAliadaId);

        var programa = datos.Programa;
        var fechaReferenciaUtc = DateOnly.FromDateTime(_reloj.Ahora.UtcDateTime);

        var universidadActiva = universidad.Estado == EstadoUniversidad.Activa;
        var tieneConvenioVigente = universidad.TieneConvenioVigente(fechaReferenciaUtc);
        var vinculadaAlPrograma = programa.CriteriosElegibilidad is not null
            && programa.CriteriosElegibilidad.UniversidadesElegiblesIds.Contains(universidad.Id);

        return new VinculoProgramaUniversidadInternoDto(
            programa.Id,
            universidad.Id,
            programa.Estado.ACodigo(),
            universidadActiva,
            tieneConvenioVigente,
            vinculadaAlPrograma,
            universidad.UsuarioEnlaceId);
    }
}
