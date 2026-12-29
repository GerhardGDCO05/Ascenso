using Ascenso.Becas.Infrastructure.Adapters.Persistence.Consultas;
using FluentAssertions;

namespace Ascenso.Becas.IntegrationTests.Persistencia;

[Collection(ColeccionPostgreSql.Nombre)]
public sealed class UsoPeriodoPostgreSqlTests(PostgreSqlFixture postgres)
{
    [Fact]
    public async Task UnaBecaOtorgadaImpideEliminarSuPeriodo()
    {
        await using var db = postgres.CrearContexto();
        var periodo = Guid.NewGuid();
        var consulta = new ConsultaUsoPeriodo(db);
        (await consulta.EstaEnUsoAsync(periodo, default)).Should().BeFalse();

        db.Becas.Add(DatosPrueba.CrearBecaActiva(
            DatosPrueba.CrearDatosBeca(periodoId: periodo), DatosPrueba.CrearContextoOperacion()));
        await db.SaveChangesAsync();

        (await consulta.EstaEnUsoAsync(periodo, default)).Should().BeTrue();
    }
}
