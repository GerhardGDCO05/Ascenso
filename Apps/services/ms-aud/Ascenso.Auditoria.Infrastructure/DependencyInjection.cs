using Ascenso.Auditoria.Domain.Interfaces;
using Ascenso.Auditoria.Infrastructure.Persistence;
using Ascenso.Auditoria.Infrastructure.Persistence.Repositorios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Auditoria.Infrastructure;

/// <summary>
/// Registro de los adaptadores de infraestructura de MS-AUD.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AgregarPersistenciaAuditoria(
        this IServiceCollection services,
        string cadenaConexion)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(cadenaConexion);

        services.AddDbContext<AuditoriaDbContext>(opciones => opciones.UseNpgsql(
            cadenaConexion,
            npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", AuditoriaDbContext.Esquema)));
        services.AddScoped<IRegistroAuditoriaRepository, RegistroAuditoriaRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        return services;
    }
}
