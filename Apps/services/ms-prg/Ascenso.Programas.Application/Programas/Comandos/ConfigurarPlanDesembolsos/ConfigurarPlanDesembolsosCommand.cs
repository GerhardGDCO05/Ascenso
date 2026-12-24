using Ascenso.Programas.Application.Programas.DTOs;

namespace Ascenso.Programas.Application.Programas.Comandos.ConfigurarPlanDesembolsos;

public sealed record ConfigurarPlanDesembolsosCommand(
    Guid ProgramaBecaId,
    Guid PeriodoAcademicoId,
    string Frecuencia,
    string Destinatario,
    DateOnly FechaInicio,
    DateOnly FechaFin,
    bool Activo,
    IReadOnlyList<CuotaPlanDesembolsoInternoDto> Cuotas,
    Guid UsuarioModificacionId,
    Guid? CostoMatriculaReferenciaId = null,
    bool RequiereNuevaFirma = false,
    string? UrlPlantillaCompromiso = null);
