namespace Ascenso.Plataforma.Application.Mensajeria.Consultas.SincronizarMensajesConsulta;

public sealed record SincronizarMensajesConsultaQuery(
    Guid ConsultaId,
    DateTimeOffset? DespuesDeFechaUtc = null,
    Guid? DespuesDeMensajeId = null,
    int? Limite = null);
