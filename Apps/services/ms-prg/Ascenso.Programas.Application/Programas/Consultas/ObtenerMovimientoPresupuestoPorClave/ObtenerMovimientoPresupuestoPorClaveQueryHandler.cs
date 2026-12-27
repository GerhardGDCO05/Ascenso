using Ascenso.Programas.Application.Programas.Abstracciones;
using Ascenso.Programas.Application.Programas.Comandos.RegistrarMovimientoPresupuestoInterno;
using Ascenso.Programas.Application.Programas.DTOs;
using Ascenso.Programas.Domain.Excepciones;

namespace Ascenso.Programas.Application.Programas.Consultas.ObtenerMovimientoPresupuestoPorClave;

public sealed class ObtenerMovimientoPresupuestoPorClaveQueryHandler
{
    private readonly IIdempotenciaOperacionStore _idempotenciaStore;
    private readonly IProgramaInternoReader _programaInternoReader;

    public ObtenerMovimientoPresupuestoPorClaveQueryHandler(
        IIdempotenciaOperacionStore idempotenciaStore,
        IProgramaInternoReader programaInternoReader)
    {
        _idempotenciaStore = idempotenciaStore ?? throw new ArgumentNullException(nameof(idempotenciaStore));
        _programaInternoReader = programaInternoReader ?? throw new ArgumentNullException(nameof(programaInternoReader));
    }

    public async Task<MovimientoPresupuestoInternoAcuseDto> HandleAsync(
        ObtenerMovimientoPresupuestoPorClaveQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.ProgramaBecaId == Guid.Empty)
        {
            throw new ArgumentException(
                "El identificador del programa de becas es obligatorio.",
                nameof(query));
        }

        var claveNormalizada = HuellaIdempotencia.NormalizarClave(query.ClaveIdempotencia);

        var lectura = await _idempotenciaStore.ObtenerAsync<MovimientoPresupuestoInternoAcuseDto>(
            claveNormalizada,
            RegistrarMovimientoPresupuestoInternoCommandHandler.OperacionIdempotencia,
            cancellationToken);

        if (lectura is null)
        {
            throw new MovimientoPresupuestoNoEncontradoException(query.ProgramaBecaId, claveNormalizada);
        }

        var perteneceAlPrograma = await _programaInternoReader.ExisteMovimientoEnProgramaAsync(
            query.ProgramaBecaId,
            lectura.Respuesta.MovimientoId,
            cancellationToken);

        if (!perteneceAlPrograma)
        {
            throw new MovimientoPresupuestoNoEncontradoException(query.ProgramaBecaId, claveNormalizada);
        }

        var huellaEfectiva = string.IsNullOrWhiteSpace(lectura.Respuesta.HuellaPayload)
            ? lectura.HuellaPayload
            : lectura.Respuesta.HuellaPayload;

        return lectura.Respuesta with { HuellaPayload = huellaEfectiva };
    }
}
