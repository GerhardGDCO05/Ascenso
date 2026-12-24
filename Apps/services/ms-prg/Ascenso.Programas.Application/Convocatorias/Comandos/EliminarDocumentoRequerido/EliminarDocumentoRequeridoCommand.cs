namespace Ascenso.Programas.Application.Convocatorias.Comandos.EliminarDocumentoRequerido;

public sealed record EliminarDocumentoRequeridoCommand(
    Guid ConvocatoriaId,
    Guid DocumentoId,
    Guid UsuarioModificacionId,
    int? VersionEsperada = null,
    bool EsAccesoGlobal = true,
    IReadOnlyCollection<Guid>? ProgramasAutorizados = null);
