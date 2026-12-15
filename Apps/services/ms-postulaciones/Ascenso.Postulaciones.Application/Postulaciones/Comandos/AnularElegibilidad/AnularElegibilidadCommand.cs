namespace Ascenso.Postulaciones.Application.Postulaciones.Comandos.AnularElegibilidad;

public sealed record class AnularElegibilidadCommand(
    Guid PostulacionId,
    string Justificacion,
    int? VersionEsperada = null,
    bool EsDireccion = false,
    IReadOnlyCollection<Guid>? ProgramasAutorizados = null);
