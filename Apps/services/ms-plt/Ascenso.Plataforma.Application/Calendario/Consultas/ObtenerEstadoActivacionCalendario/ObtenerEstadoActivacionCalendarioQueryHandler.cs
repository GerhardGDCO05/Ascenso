using Ascenso.Plataforma.Application.Calendario.DTOs;
using Ascenso.Plataforma.Domain.Calendario.Servicios;
using Ascenso.Plataforma.Domain.Interfaces;

namespace Ascenso.Plataforma.Application.Calendario.Consultas.ObtenerEstadoActivacionCalendario;

public sealed class ObtenerEstadoActivacionCalendarioQueryHandler
{
    private readonly IPeriodoAcademicoRepository _periodoRepository;
    private readonly TimeProvider _timeProvider;

    public ObtenerEstadoActivacionCalendarioQueryHandler(
        IPeriodoAcademicoRepository periodoRepository,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(periodoRepository);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _periodoRepository = periodoRepository;
        _timeProvider = timeProvider;
    }

    public async Task<EstadoActivacionCalendarioDto> EjecutarAsync(
        ObtenerEstadoActivacionCalendarioQuery query,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var periodos = await _periodoRepository.ListarAsync(estado: null, ct);
        var (vigenteActual, siguienteElegible) = PoliticaActivacionCalendario
            .DeterminarSiguienteProgramadoElegible(periodos);

        var fechaLocal = RelojCalendarioInstitucional.ObtenerFechaLocalCaracas(_timeProvider.GetUtcNow());
        var (requiereAlerta, diasTranscurridos) = PoliticaActivacionCalendario
            .CalcularAlertaPreventiva(siguienteElegible, fechaLocal);

        return new EstadoActivacionCalendarioDto(
            vigenteActual is null ? null : PeriodoAcademicoMapeador.ADto(vigenteActual),
            siguienteElegible is null ? null : PeriodoAcademicoMapeador.ADto(siguienteElegible),
            requiereAlerta,
            diasTranscurridos,
            fechaLocal);
    }
}
