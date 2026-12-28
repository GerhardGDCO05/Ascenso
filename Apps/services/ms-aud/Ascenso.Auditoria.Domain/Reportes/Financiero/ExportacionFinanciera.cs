namespace Ascenso.Auditoria.Domain.Reportes.Financiero;

public sealed record ExportacionFinanciera(Guid Id, Guid EventoId, Guid GeneradoPorUsuarioId,
    DateTimeOffset GeneradaEn, string HashArchivoSha256);
