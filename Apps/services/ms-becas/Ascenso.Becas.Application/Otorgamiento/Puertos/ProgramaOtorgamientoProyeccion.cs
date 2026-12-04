using Ascenso.Becas.Domain.ValueObjects;

namespace Ascenso.Becas.Application.Otorgamiento.Puertos;

/// <summary>
/// Configuración vigente de un programa recibida de MS-PRG.
/// </summary>
public sealed record ProgramaOtorgamientoProyeccion(
    Guid ProgramaBecaId,
    string Codigo,
    string Nombre,
    PoliticaCobertura PoliticaCobertura,
    CondicionesPermanencia CondicionesPermanencia,
    bool PermiteAcumulacion,
    bool RequiereCompromisoFirmado,
    int DuracionPeriodos,
    string Estado);
