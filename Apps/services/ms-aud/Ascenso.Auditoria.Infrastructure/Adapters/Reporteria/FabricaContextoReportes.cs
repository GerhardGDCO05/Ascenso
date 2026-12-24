using Ascenso.Auditoria.Infrastructure.Adapters.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Reporteria;

/// <summary>
/// Crea contextos de EF Core exclusivos para la reportería (HU-34B): pool de conexiones
/// propio y limitado, transacciones de solo lectura, tiempo máximo por consulta y sin
/// seguimiento de cambios. Así una consulta pesada no ocupa las conexiones de la proyección.
/// </summary>
public sealed class FabricaContextoReportes
{
    /// <summary>Nombre con el que las conexiones aparecen en <c>pg_stat_activity</c>.</summary>
    public const string NombreAplicacion = "ms-aud-reporteria";

    private readonly DbContextOptions<AuditoriaDbContext> _opciones;

    public FabricaContextoReportes(string cadenaConexion, OpcionesReporteria opciones)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(cadenaConexion);
        ArgumentNullException.ThrowIfNull(opciones);
        opciones.Validar();

        CadenaConexion = CrearCadenaConexion(cadenaConexion, opciones);
        _opciones = new DbContextOptionsBuilder<AuditoriaDbContext>()
            .UseNpgsql(CadenaConexion, npgsql => npgsql
                .CommandTimeout(opciones.TiempoMaximoConsultaSegundos + 5)
                .MigrationsHistoryTable("__ef_migrations_history", AuditoriaDbContext.Esquema))
            .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking)
            .Options;
    }

    /// <summary>Cadena de conexión final, con las restricciones de reportería aplicadas.</summary>
    public string CadenaConexion { get; }

    public AuditoriaDbContext Crear() => new(_opciones);

    private static string CrearCadenaConexion(string cadenaConexion, OpcionesReporteria opciones)
    {
        var constructor = new NpgsqlConnectionStringBuilder(cadenaConexion)
        {
            ApplicationName = NombreAplicacion,
            MaxPoolSize = opciones.ConsultasSimultaneasMaximas,
        };
        var restricciones = string.Create(
            System.Globalization.CultureInfo.InvariantCulture,
            $"-c default_transaction_read_only=on -c statement_timeout={opciones.TiempoMaximoConsultaSegundos * 1000}");
        constructor.Options = string.IsNullOrWhiteSpace(constructor.Options)
            ? restricciones
            : $"{constructor.Options} {restricciones}";

        return constructor.ConnectionString;
    }
}
