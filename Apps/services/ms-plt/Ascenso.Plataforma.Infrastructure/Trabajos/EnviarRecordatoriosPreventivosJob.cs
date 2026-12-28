using Ascenso.Plataforma.Application.Comunicaciones.Comandos.EnviarRecordatoriosPlazosBecario;
using Ascenso.Plataforma.Application.Comunicaciones.Comandos.EnviarRecordatoriosPreventivos;
using Ascenso.Plataforma.Application.Comunicaciones.DTOs;
using Hangfire;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Plataforma.Infrastructure.Trabajos;

/// <summary>
/// Trabajo recurrente de Hangfire (cola <c>background-low</c>) que delega el barrido de recordatorios
/// preventivos (comité, RF-31, y plazos del postulante y becario, RF-30) a los casos de uso de aplicación,
/// cada uno dentro de un alcance de dependencias propio.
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
        ResumenRecordatoriosPreventivosDto comite;
        using (var alcanceComite = _scopeFactory.CreateScope())
        {
            var handler = alcanceComite.ServiceProvider.GetRequiredService<EnviarRecordatoriosPreventivosCommandHandler>();
            comite = await handler.EjecutarAsync(new EnviarRecordatoriosPreventivosCommand(), ct);
        }

        // RF-30 (HU-30A): plazos del postulante y del becario, en un alcance propio para aislar el DbContext.
        using var alcanceBecario = _scopeFactory.CreateScope();
        var handlerBecario = alcanceBecario.ServiceProvider.GetRequiredService<EnviarRecordatoriosPlazosBecarioCommandHandler>();
        var becario = await handlerBecario.EjecutarAsync(ct);

        return new ResumenRecordatoriosPreventivosDto(
            comite.Enviados + becario.Enviados,
            comite.OmitidosPorIdempotencia + becario.OmitidosPorIdempotencia);
    }
}
