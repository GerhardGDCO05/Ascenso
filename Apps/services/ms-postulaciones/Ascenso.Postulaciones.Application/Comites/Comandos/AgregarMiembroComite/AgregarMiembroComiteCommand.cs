namespace Ascenso.Postulaciones.Application.Comites.Comandos.AgregarMiembroComite;

public sealed record class AgregarMiembroComiteCommand(
    Guid ComiteId,
    Guid UsuarioEvaluadorId,
    string Tipo);
