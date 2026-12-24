using Ascenso.Plataforma.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Calendario;

/// <summary>
/// Adaptador por defecto mientras MS-PRG y MS-BEC exponen consultas de uso por periodo académico.
/// Los periodos VIGENTE y FINALIZADO siempre quedan protegidos en el dominio.
/// </summary>
internal sealed partial class VerificadorUsoPeriodoAcademicoSinOperacion : IVerificadorUsoPeriodoAcademico
{
    private readonly ILogger<VerificadorUsoPeriodoAcademicoSinOperacion>? _logger;

    public VerificadorUsoPeriodoAcademicoSinOperacion(
        ILogger<VerificadorUsoPeriodoAcademicoSinOperacion>? logger = null)
    {
        _logger = logger;
    }

    public Task<bool> TieneRegistrosAsociadosAsync(Guid periodoAcademicoId, CancellationToken ct = default)
    {
        if (_logger is not null)
        {
            LogVerificadorNoConfigurado(_logger, periodoAcademicoId);
        }

        return Task.FromResult(false);
    }

    [LoggerMessage(
        EventId = 3811,
        Level = LogLevel.Warning,
        Message = "No hay verificador remoto configurado para consultar registros asociados del periodo académico {PeriodoAcademicoId}. Se permite continuar solo porque el dominio protege los periodos vigentes y finalizados.")]
    private static partial void LogVerificadorNoConfigurado(ILogger logger, Guid periodoAcademicoId);
}
