using Ascenso.Programas.Application.Programas.Abstracciones;
using Ascenso.Programas.Application.Programas.DTOs;
using Ascenso.Programas.Domain.Excepciones;

namespace Ascenso.Programas.Application.Programas.Consultas.ObtenerDisponibilidadProgramaInterno;

public sealed class ObtenerDisponibilidadProgramaInternoQueryHandler
{
    private readonly IProgramaInternoReader _programaInternoReader;

    public ObtenerDisponibilidadProgramaInternoQueryHandler(IProgramaInternoReader programaInternoReader)
    {
        _programaInternoReader = programaInternoReader ?? throw new ArgumentNullException(nameof(programaInternoReader));
    }

    public async Task<DisponibilidadProgramaInternaDto> HandleAsync(
        ObtenerDisponibilidadProgramaInternoQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.ProgramaBecaId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del programa de becas es obligatorio.", nameof(query));
        }

        var datos = await _programaInternoReader.ObtenerDatosDisponibilidadAsync(
            query.ProgramaBecaId,
            cancellationToken)
            ?? throw new ProgramaBecaNoEncontradoException(query.ProgramaBecaId);

        var comprometidoRenovaciones = decimal.Round(
            Math.Max(0.00m, datos.ComprometidoRenovacionesPendientes),
            2,
            MidpointRounding.AwayFromZero);

        // MS-POS (DisponibilidadProgramaRanking) resta comprometidoRenovacionesPendientes al saldo recibido;
        // devolvemos el bruto previo a renovaciones para evitar doble descuento.
        var presupuestoDisponibleBruto = decimal.Round(
            datos.Programa.PresupuestoDisponible + comprometidoRenovaciones,
            2,
            MidpointRounding.AwayFromZero);

        return new DisponibilidadProgramaInternaDto(
            datos.Programa.Id,
            datos.Programa.Moneda,
            presupuestoDisponibleBruto,
            comprometidoRenovaciones,
            datos.Programa.CuposDisponibles);
    }
}
