using Ascenso.Auditoria.Infrastructure.Adapters.Mensajeria;
using MassTransit;

namespace Ascenso.Contratos.Auditoria;

/// <summary>Proyección mínima del contrato de seguridad de MS-PLT. La IP no se registra en la bitácora.</summary>
[MessageUrn(NombresMensajeria.IntercambioSeguridadOtp)]
public sealed record EventoSeguridadOtpMensaje(
    Guid EventId,
    DateTimeOffset OccurredAt,
    Guid CorrelationId,
    string Producer,
    Guid AggregateId,
    int AggregateVersion,
    SeguridadOtpPayload Payload);

public sealed record SeguridadOtpPayload(Guid AutorizacionOtpId, Guid UsuarioId, string MotivoEvento);
