namespace Ascenso.Plataforma.Application.Mensajeria.Comandos.EnviarMensajeConsulta;

public sealed record EnviarMensajeConsultaCommand(
    Guid ConsultaId,
    string Contenido);
