namespace Ascenso.Plataforma.Application.Comunicaciones.DTOs;

public sealed record NotificacionDto(
    Guid Id,
    string TipoHito,
    string Canal,
    string Prioridad,
    string EstadoEnvio,
    string Titulo,
    string Mensaje,
    string? AccionEsperada,
    string? UrlAccion,
    string EntidadTipo,
    Guid EntidadId,
    bool Leida,
    DateTimeOffset? FechaEnvio,
    DateTimeOffset? FechaLectura,
    DateTimeOffset FechaCreacion);

public sealed record ConfiguracionRecordatorioDto(
    Guid ProgramaBecaId,
    string TipoPlazo,
    IReadOnlyList<int> DiasAnticipacion,
    bool Activo,
    bool EsPorDefecto,
    DateTimeOffset? FechaUltimaModificacion);

public sealed record ResultadoNotificacionAsignacionDto(
    int NotificacionesCreadas,
    int CorreosEnviados,
    int CorreosFallidos);

public sealed record ResumenRecordatoriosPreventivosDto(
    int Enviados,
    int OmitidosPorIdempotencia);
