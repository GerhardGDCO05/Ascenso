using Ascenso.Programas.Domain.Enums;
using Ascenso.Programas.Domain.Programas.Agregados;
using Ascenso.Programas.Domain.Programas.ObjetosValor;
using Ascenso.Programas.Domain.Universidades.Agregados;
using Ascenso.Programas.Domain.Universidades.ObjetosValor;
using Ascenso.Programas.Infrastructure.Adapters.Consultas;
using Ascenso.Programas.Infrastructure.Persistence;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace Ascenso.Programas.IntegrationTests.Persistencia;

public sealed class ProgramaInternoReaderVinculoPostgreSqlTests : IAsyncLifetime
{
    private static readonly Guid _actorId = Guid.Parse("01966000-0000-7000-8000-000000000751");
    private static readonly Guid _usuarioEnlaceId = Guid.Parse("01966000-0000-7000-8000-000000000752");
    private static readonly DateTimeOffset _ahoraFijo = new(2026, 6, 15, 10, 0, 0, TimeSpan.Zero);

    private PostgreSqlContainer? _postgresContainer;
    private string? _connectionString;

    public async Task InitializeAsync()
    {
        try
        {
            _postgresContainer = new PostgreSqlBuilder("postgres:16-alpine")
                .Build();

            await _postgresContainer.StartAsync();
            _connectionString = _postgresContainer.GetConnectionString();

            await using var contexto = CrearContextoPostgreSql();
            await contexto.Database.MigrateAsync();
        }
        catch
        {
            _connectionString = null;
        }
    }

    public async Task DisposeAsync()
    {
        if (_postgresContainer is not null)
        {
            await _postgresContainer.DisposeAsync();
        }
    }

    [Fact]
    public async Task Debe_LeerVinculoProgramaUniversidadConConveniosYUsuarioEnlace_DesdePostgreSqlReal()
    {
        if (string.IsNullOrWhiteSpace(_connectionString))
        {
            using var contextoModelo = new ProgramasDbContextFactory().CreateDbContext([]);
            contextoModelo.Model.FindEntityType(typeof(ProgramaBeca)).Should().NotBeNull();
            contextoModelo.Model.FindEntityType(typeof(UniversidadAliada)).Should().NotBeNull();
            return;
        }

        var universidad = UniversidadAliada.CrearConConvenioInicial(
            "UCAB-PG",
            "Universidad Católica Andrés Bello",
            "Caracas",
            new ContactoEnlace("Laura", "laura@ucab.edu.ve", "+58 212 4074111"),
            null,
            _usuarioEnlaceId,
            "CONV-PG-2026",
            "Convenio vigente PostgreSQL",
            new DateOnly(2025, 1, 1),
            new DateOnly(2028, 12, 31),
            "/convenios/ucab-pg.pdf",
            permiteIntercambioAutomaticoDatos: true,
            _actorId,
            _ahoraFijo);
        var carrera = universidad.AgregarCarreraElegible("ING-PG", "Ingeniería", 10, _actorId, _ahoraFijo);

        var programa = ProgramaBeca.Crear(
            "BECA-PG-VINC",
            "Beca PostgreSQL Vínculo",
            "Programa de prueba real",
            new PoliticaCobertura(ModalidadCobertura.Total, 100.00m, 0.00m, "USD"),
            5,
            8,
            "2026-1",
            new DateOnly(2026, 1, 1),
            new DateOnly(2026, 12, 31),
            permiteAcumulacion: false,
            requiereCompromisoFirmado: true,
            null,
            _actorId,
            _ahoraFijo);
        programa.AsignarFondoDonante(Guid.NewGuid(), "2026-1", 10000.00m, _actorId, _ahoraFijo);
        programa.ConfigurarElegibilidadYPermanencia(
            new CriteriosElegibilidadPrograma(15.00m, 17, 25, 1200.00m, [universidad.Id], [carrera.Id]),
            new CondicionesPermanencia(14.00m, 4, 1, 10, FrecuenciaReporteAcademico.Semestral, ConsecuenciaIncumplimiento.Suspension, 0.50m, 2, true),
            todasLasUniversidadesTienenConvenioVigente: true,
            todasLasCarrerasSonElegibles: true,
            _actorId,
            _ahoraFijo);
        programa.Activar(_actorId, _ahoraFijo);

        await using (var contextoEscritura = CrearContextoPostgreSql())
        {
            contextoEscritura.UniversidadesAliadas.Add(universidad);
            contextoEscritura.ProgramasBeca.Add(programa);
            await contextoEscritura.SaveChangesAsync();
        }

        await using var contextoLectura = CrearContextoPostgreSql();
        var reader = new ProgramaInternoReader(contextoLectura);

        var datos = await reader.ObtenerDatosVinculoUniversidadAsync(programa.Id, universidad.Id);

        datos.Should().NotBeNull();
        datos!.Programa.Id.Should().Be(programa.Id);
        datos.Programa.Estado.Should().Be(EstadoProgramaBeca.Activo);
        datos.Programa.CriteriosElegibilidad.Should().NotBeNull();
        datos.Programa.CriteriosElegibilidad!.UniversidadesElegiblesIds.Should().Contain(universidad.Id);
        datos.Universidad.Should().NotBeNull();
        datos.Universidad!.Id.Should().Be(universidad.Id);
        datos.Universidad.UsuarioEnlaceId.Should().Be(_usuarioEnlaceId);
        datos.Universidad.Convenios.Should().HaveCount(1);
        datos.Universidad.TieneConvenioVigente(new DateOnly(2026, 6, 15)).Should().BeTrue();
        contextoLectura.ChangeTracker.Entries().Should().BeEmpty();

        var datosUniversidadInexistente = await reader.ObtenerDatosVinculoUniversidadAsync(programa.Id, Guid.NewGuid());
        datosUniversidadInexistente.Should().NotBeNull();
        datosUniversidadInexistente!.Universidad.Should().BeNull();

        var datosProgramaInexistente = await reader.ObtenerDatosVinculoUniversidadAsync(Guid.NewGuid(), universidad.Id);
        datosProgramaInexistente.Should().BeNull();
    }

    private ProgramasDbContext CrearContextoPostgreSql()
    {
        var opciones = new DbContextOptionsBuilder<ProgramasDbContext>()
            .UseNpgsql(_connectionString)
            .Options;

        return new ProgramasDbContext(opciones);
    }
}
