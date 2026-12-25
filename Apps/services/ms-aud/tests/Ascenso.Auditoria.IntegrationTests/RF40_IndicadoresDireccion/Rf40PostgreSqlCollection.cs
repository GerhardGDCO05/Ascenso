using Ascenso.Auditoria.IntegrationTests.Persistencia;

namespace Ascenso.Auditoria.IntegrationTests.RF40_IndicadoresDireccion;

/// <summary>
/// Comparte un único contenedor PostgreSQL (Testcontainers) entre las suites de integración de RF-40
/// para reducir contención de CPU durante la ejecución paralela de la solución.
/// </summary>
[CollectionDefinition(Nombre)]
public sealed class Rf40PostgreSqlCollection : ICollectionFixture<PostgreSqlAuditoriaFixture>
{
    public const string Nombre = "RF40_IndicadoresDireccion_PostgreSql";
}
