namespace Ascenso.Plataforma.Application.Mensajeria.Comandos.CrearConsulta;

public sealed record CrearConsultaCommand(
    string TipoReferencia,
    Guid ReferenciaId,
    Guid ProgramaId,
    string Asunto,
    string MensajeInicial);
