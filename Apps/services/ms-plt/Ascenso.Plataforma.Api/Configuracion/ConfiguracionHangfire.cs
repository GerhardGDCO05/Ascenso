using Ascenso.Plataforma.Infrastructure.Trabajos;
using Hangfire;
using Hangfire.PostgreSql;

namespace Ascenso.Plataforma.Api.Configuracion;

/// <summary>
/// Registro de Hangfire sobre PostgreSQL (cola <c>background-low</c>) y del job recurrente
/// de recordatorios preventivos del comité evaluador (HU 31.2).
/// </summary>
public static class ConfiguracionHangfire
{
    public const string IdJobRecordatoriosPreventivos = "enviar-recordatorios-preventivos";
    public const string CronRecordatoriosPorDefecto = "0 12 * * *";

    public static IServiceCollection AgregarHangfirePlataforma(
        this IServiceCollection services,
        string? cadenaConexion,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var habilitado = configuration.GetValue("Hangfire:Habilitado", false);
        if (!habilitado || string.IsNullOrWhiteSpace(cadenaConexion))
        {
            return services;
        }

        services.AddHangfire(configuracion => configuracion
            .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
            .UseSimpleAssemblyNameTypeSerializer()
            .UseRecommendedSerializerSettings()
            .UsePostgreSqlStorage(opciones => opciones.UseNpgsqlConnection(cadenaConexion)));

        services.AddHangfireServer(opciones =>
        {
            opciones.Queues = [EnviarRecordatoriosPreventivosJob.Cola];
            opciones.WorkerCount = 1;
        });

        return services;
    }

    public static WebApplication UsarHangfirePlataforma(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        if (app.Services.GetService<IGlobalConfiguration>() is null)
        {
            return app;
        }

        var cron = app.Configuration["Hangfire:CronRecordatoriosPreventivos"];
        if (string.IsNullOrWhiteSpace(cron))
        {
            cron = CronRecordatoriosPorDefecto;
        }

        app.Services
            .GetRequiredService<IRecurringJobManager>()
            .AddOrUpdate<EnviarRecordatoriosPreventivosJob>(
                IdJobRecordatoriosPreventivos,
                EnviarRecordatoriosPreventivosJob.Cola,
                trabajo => trabajo.EjecutarAsync(CancellationToken.None),
                cron,
                new RecurringJobOptions { TimeZone = TimeZoneInfo.Utc });

        return app;
    }
}
