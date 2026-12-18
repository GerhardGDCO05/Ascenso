using Ascenso.Plataforma.Application.Comunicaciones.Comandos.EnviarRecordatoriosPreventivos;
using Ascenso.Plataforma.Application.Comunicaciones.DTOs;
using Hangfire;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Plataforma.Infrastructure.Trabajos;

/// <summary>
/// Trabajo recurrente de Hangfire (cola <c>background-low</c>) que delega el barrido de recordatorios
/// preventivos al caso de uso de aplicación dentro de un alcance de dependencias propio.
/// </summary>
public sealed class EnviarRecordatoriosPreventivosJob
{
    public const string Cola = "background-low";

    private readonly IServiceScopeFactory _scopeFactory;

    public EnviarRecordatoriosPreventivosJob(IServiceScopeFactory scopeFactory)
    {
        ArgumentNullException.ThrowIfNull(scopeFactory);
        _scopeFactory = scopeFactory;
    }

    [Queue(Cola)]
    [DisableConcurrentExecution(timeoutInSeconds: 300)]
    public async Task<ResumenRecordatoriosPreventivosDto> EjecutarAsync(CancellationToken ct = default)
    {
        using var alcance = _scopeFactory.CreateScope();
        var handler = alcance.ServiceProvider.GetRequiredService<EnviarRecordatoriosPreventivosCommandHandler>();
        return await handler.EjecutarAsync(new EnviarRecordatoriosPreventivosCommand(), ct);
    }
}
