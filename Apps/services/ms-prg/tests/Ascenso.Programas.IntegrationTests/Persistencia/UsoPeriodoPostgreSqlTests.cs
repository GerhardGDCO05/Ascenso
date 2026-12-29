using Ascenso.Programas.Domain.Enums;
using Ascenso.Programas.Domain.Programas.Agregados;
using Ascenso.Programas.Domain.Programas.ObjetosValor;
using Ascenso.Programas.Infrastructure.Adapters.Consultas;
using Ascenso.Programas.Infrastructure.Persistence;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace Ascenso.Programas.IntegrationTests.Persistencia;

public sealed class UsoPeriodoPostgreSqlTests
{
    [Fact]
    public async Task DetectaProgramasPorCodigoOIdSinInterpretarComodines()
    {
        await using var postgres = new PostgreSqlBuilder("postgres:16-alpine").Build();
        await postgres.StartAsync();
        var opciones = new DbContextOptionsBuilder<ProgramasDbContext>().UseNpgsql(postgres.GetConnectionString()).Options;
        await using var db = new ProgramasDbContext(opciones);
        await db.Database.MigrateAsync();
        var id = Guid.NewGuid();
        var lector = new ProgramaInternoReader(db);

        var programa = Crear("PRG-PER-1", "2027-1");
        programa.ConfigurarCalendarioAcademico(id, new DateOnly(2027, 6, 30), null, null, true, Guid.NewGuid());
        db.ProgramasBeca.Add(programa);
        await db.SaveChangesAsync();

        (await lector.PeriodoEnUsoAsync(Guid.NewGuid(), "2027-1", default)).Should().BeTrue();
        (await lector.PeriodoEnUsoAsync(id, "2028-1", default)).Should().BeTrue();
        (await lector.PeriodoEnUsoAsync(Guid.NewGuid(), "2027_%", default)).Should().BeFalse();
    }

    private static ProgramaBeca Crear(string codigo, string periodo) => ProgramaBeca.Crear(
        codigo, $"Beca {codigo}", "Prueba de referencias",
        new PoliticaCobertura(ModalidadCobertura.Total, 100m, 0m, "USD"), 5, 8, periodo,
        new DateOnly(2027, 1, 1), new DateOnly(2027, 12, 31), false, true, null,
        Guid.NewGuid(), new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero));
}
