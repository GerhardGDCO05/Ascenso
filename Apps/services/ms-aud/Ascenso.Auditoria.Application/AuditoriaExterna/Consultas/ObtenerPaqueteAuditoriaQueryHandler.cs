using Ascenso.Auditoria.Domain.AuditoriaExterna.Agregados;
using Ascenso.Auditoria.Domain.Excepciones;
using Ascenso.Auditoria.Domain.Interfaces;
using Ascenso.Auditoria.Domain.Reportes.Enums;

namespace Ascenso.Auditoria.Application.AuditoriaExterna.Consultas;

/// <summary>
/// Consulta la constancia de un paquete por su código de verificación (HU-36B).
/// </summary>
public sealed record ObtenerPaqueteAuditoriaQuery(Guid CodigoVerificacion);

/// <summary>
/// Constancia del paquete tal como la devuelve la API.
/// </summary>
public sealed record PaqueteAuditoriaDto(
    Guid CodigoVerificacion,
    Guid PlantillaId,
    IReadOnlyList<Guid> PeriodosAcademicosIds,
    string FormatoResumen,
    DateTimeOffset FechaCorteDatos,
    bool Verificado2FAEnSolicitud,
    bool SumatoriaDesembolsosVerificada,
    string NetoDesembolsadoPorMoneda,
    int NumeroMovimientos,
    int NumeroBecarios,
    string HashSha256,
    long TamanioBytes,
    Guid GeneradoPorUsuarioId,
    DateTimeOffset FechaGeneracion)
{
    public static PaqueteAuditoriaDto Desde(ExportacionAuditoriaExterna e)
    {
        ArgumentNullException.ThrowIfNull(e);

        return new PaqueteAuditoriaDto(
            e.Id,
            e.PlantillaId,
            e.PeriodosAcademicosIds,
            e.FormatoResumen.ACodigo(),
            e.FechaCorteDatos,
            e.Verificado2FAEnSolicitud,
            e.SumatoriaDesembolsosVerificada,
            e.NetoDesembolsadoPorMoneda,
            e.NumeroMovimientos,
            e.NumeroBecarios,
            e.HashSha256,
            e.TamanioBytes,
            e.UsuarioAutorId,
            e.FechaCreacion);
    }
}

public sealed class ObtenerPaqueteAuditoriaQueryHandler
{
    private readonly IExportacionAuditoriaExternaRepository _repositorio;

    public ObtenerPaqueteAuditoriaQueryHandler(IExportacionAuditoriaExternaRepository repositorio)
    {
        _repositorio = repositorio ?? throw new ArgumentNullException(nameof(repositorio));
    }

    public async Task<PaqueteAuditoriaDto> HandleAsync(ObtenerPaqueteAuditoriaQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var exportacion = await _repositorio.ObtenerPorIdAsync(query.CodigoVerificacion, cancellationToken)
            ?? throw new PaqueteAuditoriaNoEncontradoException(query.CodigoVerificacion);
        return PaqueteAuditoriaDto.Desde(exportacion);
    }
}
