using Ascenso.Plataforma.Domain.Mensajeria.Enums;

namespace Ascenso.Plataforma.Application.Mensajeria.Interfaces;

/// <summary>
/// Solicitud mínima sin PII ni datos socioeconómicos para notificar al solicitante desconectado
/// que recibió una respuesta en su consulta (RF-32).
/// </summary>
public sealed record SolicitudAvisoRespuestaOffline(
    Guid ConsultaId,
    Guid UsuarioSolicitanteId,
    TipoReferenciaConsulta TipoReferencia,
    Guid ReferenciaId,
    string UrlConsulta,
    DateTimeOffset FechaRespuestaUtc);

/// <summary>
/// Puerto saliente para despachar en segundo plano el aviso por correo electrónico
/// cuando el solicitante no está conectado en tiempo real.
/// </summary>
public interface IDespachadorAvisoRespuestaOffline
{
    Task DespacharAsync(SolicitudAvisoRespuestaOffline solicitud, CancellationToken ct = default);
}
