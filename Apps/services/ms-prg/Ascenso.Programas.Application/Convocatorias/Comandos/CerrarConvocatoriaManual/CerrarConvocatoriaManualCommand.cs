namespace Ascenso.Programas.Application.Convocatorias.Comandos.CerrarConvocatoriaManual;

public sealed record CerrarConvocatoriaManualCommand(
    Guid ConvocatoriaId,
    Guid UsuarioModificacionId,
    int? VersionEsperada = null,
    bool EsAccesoGlobal = true,
    IReadOnlyCollection<Guid>? ProgramasAutorizados = null);
