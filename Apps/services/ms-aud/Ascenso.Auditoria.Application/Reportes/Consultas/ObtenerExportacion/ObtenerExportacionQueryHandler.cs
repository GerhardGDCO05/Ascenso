using Ascenso.Auditoria.Domain.Excepciones;
using Ascenso.Auditoria.Domain.Interfaces;
using Ascenso.Auditoria.Domain.Reportes.Enums;

namespace Ascenso.Auditoria.Application.Reportes.Consultas.ObtenerExportacion;

/// <summary>
/// Consulta la constancia de un reporte exportado por su código de verificación (HU-33B).
/// </summary>
public sealed record ObtenerExportacionQuery(Guid ExportacionId);

/// <summary>
/// Constancia de exportación: permite comprobar que un archivo es auténtico comparando su huella.
/// </summary>
public sealed record ExportacionDto(
    Guid CodigoVerificacion,
    Guid DonanteId,
    Guid? PeriodoAcademicoId,
    Guid? ProgramaBecaId,
    string Formato,
    DateTimeOffset FechaGeneracion,
    DateTimeOffset FechaCorteDatos,
    string HashSha256,
    long TamanioBytes,
    long NumeroBecarios,
    bool IncluyeCasosIndividuales,
    bool SelloInstitucionalIncluido,
    Guid GeneradoPorUsuarioId);

/// <summary>
/// Devuelve la constancia o responde <c>404</c> si el código no existe.
/// </summary>
public sealed class ObtenerExportacionQueryHandler
{
    private readonly IExportacionReporteRepository _repositorio;

    public ObtenerExportacionQueryHandler(IExportacionReporteRepository repositorio)
    {
        _repositorio = repositorio ?? throw new ArgumentNullException(nameof(repositorio));
    }

    public async Task<ExportacionDto> HandleAsync(ObtenerExportacionQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var e = await _repositorio.ObtenerPorIdAsync(query.ExportacionId, cancellationToken)
            ?? throw new ExportacionNoEncontradaException(query.ExportacionId);

        return new ExportacionDto(
            e.Id, e.DonanteId, e.PeriodoAcademicoId, e.ProgramaBecaId, e.Formato.ACodigo(), e.FechaCreacion, e.FechaCorteDatos,
            e.HashSha256, e.TamanioBytes, e.NumeroBecarios, e.IncluyeCasosIndividuales, e.SelloInstitucionalIncluido, e.UsuarioAutorId);
    }
}
