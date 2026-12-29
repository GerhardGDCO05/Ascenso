using Ascenso.Contratos.Auditoria;
using Ascenso.Plataforma.Application.Auditoria.Eventos;
using Ascenso.Plataforma.Application.Auditoria.Interfaces;
using Ascenso.Plataforma.Application.Interfaces;
using MassTransit;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Auditoria;

/// <summary>
/// Publica las decisiones administrativas después del commit. No reenvía Detalle,
/// que puede contener correo, datos de perfil y asignaciones de programas.
/// </summary>
public sealed class PublicadorAuditoriaMassTransit(
    IPublishEndpoint bus,
    IUsuarioActual usuario) : IPublicadorAuditoria
{
    public Task PublicarEventoAsync(
        EventoAuditoriaPlataforma evento,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(evento);

        var esAutor = usuario.UsuarioId == evento.UsuarioActorId;
        var rol = esAutor ? usuario.Roles.FirstOrDefault(r => r != "EXIGE_2FA" && r.Length is > 0 and <= 60) : null;
        var nombre = esAutor ? usuario.NombreAuditoria?.Trim() : null;
        var motivo = evento.Accion switch
        {
            "ROL_PERMISOS_ACTUALIZADO" => "Actualización de los permisos del rol.",
            "USUARIO_INTERNO_CREADO" => "Alta de usuario interno pendiente de activación.",
            "USUARIO_INTERNO_ROLES_ACTUALIZADOS" => "Actualización de asignaciones de roles del usuario.",
            "USUARIO_INTERNO_ACTIVADO" => "Activación de cuenta interna.",
            "USUARIO_INTERNO_DESACTIVADO" => "Desactivación de cuenta interna.",
            "PERIODO_ACADEMICO_CREADO" => "Alta de periodo académico programado.",
            "PERIODO_ACADEMICO_ACTUALIZADO" => "Actualización del periodo académico.",
            "PERIODO_ACADEMICO_ACTIVADO" => "Activación del periodo académico vigente.",
            "PERIODO_ACADEMICO_ELIMINADO" => "Eliminación del periodo académico.",
            _ => throw new ArgumentException("Acción administrativa no reconocida.", nameof(evento))
        };

        return bus.Publish(new EventoIntegracion<DecisionAuditable>
        {
            EventId = evento.EventId,
            OccurredAt = evento.FechaUtc,
            CorrelationId = evento.CorrelationId ?? evento.EventId,
            Producer = "ms-plt",
            AggregateId = evento.EntidadId,
            AggregateVersion = evento.VersionAgregado,
            Version = 1,
            Payload = new DecisionAuditable
            {
                TipoAccion = "ADMINISTRACION",
                FechaHoraDecision = evento.FechaUtc,
                UsuarioAutorId = evento.UsuarioActorId,
                RolAutor = rol ?? "NO_INFORMADO",
                NombreAutor = nombre is { Length: > 0 and <= 200 } ? nombre : "Nombre no informado",
                EntidadAfectada = evento.EntidadTipo,
                IdEntidadAfectada = evento.EntidadId,
                EstadoNuevo = evento.Accion,
                MotivoJustificado = string.IsNullOrWhiteSpace(evento.Motivo) ? motivo : evento.Motivo
            }
        }, cancellationToken);
    }
}
