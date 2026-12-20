namespace Ascenso.Programas.Application.Convocatorias.Comandos.EditarDocumentoRequerido;

public sealed record EditarDocumentoRequeridoCommand(
    Guid ConvocatoriaId,
    Guid DocumentoId,
    string TipoDocumento,
    string Nombre,
    string? Descripcion,
    bool Obligatorio,
    IReadOnlyList<string> TiposMimePermitidos,
    int TamanioMaximoMb,
    Guid UsuarioModificacionId);
