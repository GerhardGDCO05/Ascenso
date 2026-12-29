using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using Ascenso.Programas.Application.Convocatorias.Abstracciones;
using Ascenso.Programas.Application.Programas.Abstracciones;
using Ascenso.Programas.Domain.Enums;
using Ascenso.Programas.Domain.Programas.Agregados;
using Ascenso.Programas.Domain.Programas.Entidades;
using Ascenso.Programas.Domain.Programas.ObjetosValor;
using Ascenso.Programas.Domain.Universidades.Agregados;
using Ascenso.Programas.Domain.Universidades.ObjetosValor;
using Ascenso.Programas.Infrastructure.Adapters.Consultas;
using Ascenso.Programas.Infrastructure.Adapters.Seguridad;
using Ascenso.Programas.Infrastructure.Persistence;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Testcontainers.PostgreSql;

namespace Ascenso.Programas.IntegrationTests.Api;

public sealed class CuentaInstitucionalInternaApiTests
{
    private static readonly Guid _actorId = Guid.CreateVersion7();
    private static readonly DateTimeOffset _ahoraFijo = new(2026, 6, 15, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Debe_EntregarSoloLaCuentaDeLaMatriculaInstitucionalAutorizada()
    {
        await using var postgres = new PostgreSqlBuilder("postgres:16-alpine").Build();
        await postgres.StartAsync();
        var opciones = new DbContextOptionsBuilder<ProgramasDbContext>().UseNpgsql(postgres.GetConnectionString()).Options;
        await using var db = new ProgramasDbContext(opciones);
        await db.Database.MigrateAsync();
        var reloj = new Reloj();
        using var factory = new WebApplicationFactory<global::Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:Programas", string.Empty);
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Programas"] = string.Empty,
                ["Keycloak:Authority"] = string.Empty,
                ["Keycloak:Audience"] = string.Empty,
                ["Mensajeria:Transporte"] = "InMemory"
            }));
            builder.ConfigureTestServices(services =>
            {
                services.AddScoped(_ => new ProgramasDbContext(opciones));
                services.AddScoped<IProgramaInternoReader, ProgramaInternoReader>();
                services.AddSingleton<IRelojConvocatorias>(reloj);
                services.AddAuthentication(o =>
                {
                    o.DefaultAuthenticateScheme = o.DefaultChallengeScheme = o.DefaultForbidScheme = "Prueba";
                }).AddScheme<AuthenticationSchemeOptions, Autenticacion>("Prueba", _ => { });
            });
        });
        using var cliente = factory.CreateClient();
        var cifrador = new CifradorCuentaInstitucionalAesGcm(Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
        var sobre = cifrador.CifrarSiEsNecesario("09990000000000000001");
        var ruta = await SembrarAsync(db, sobre, DestinatarioPago.Institucion);
        (await cliente.GetAsync(ruta.Url)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        foreach (var caso in new[] { "otro", "sin-permiso", "otra-audiencia" })
        {
            using var solicitud = new HttpRequestMessage(HttpMethod.Get, ruta.Url);
            solicitud.Headers.Add("X-Prueba", caso);
            (await cliente.SendAsync(solicitud)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        cliente.DefaultRequestHeaders.Add("X-Prueba", "autorizado");
        var resultado = await cliente.GetAsync(ruta.Url);
        resultado.StatusCode.Should().Be(HttpStatusCode.OK);
        resultado.Headers.CacheControl!.NoStore.Should().BeTrue();
        using var json = JsonDocument.Parse(await resultado.Content.ReadAsStringAsync());
        var dto = json.RootElement;
        dto.EnumerateObject().Count().Should().Be(6);
        dto.GetProperty("programaBecaId").GetGuid().Should().Be(ruta.Programa);
        dto.GetProperty("periodoAcademicoId").GetGuid().Should().Be(ruta.Periodo);
        dto.GetProperty("costoMatriculaReferenciaId").GetGuid().Should().Be(ruta.Costo);
        dto.GetProperty("universidadAliadaId").GetGuid().Should().Be(ruta.Universidad);
        dto.GetProperty("vigente").GetBoolean().Should().BeTrue();
        dto.GetProperty("numeroCuentaCifrado").GetString().Should().Be(sobre);

        (await cliente.GetAsync((ruta with { Costo = Guid.Empty }).Url)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var otra = await SembrarAsync(db, sobre, DestinatarioPago.Becario);
        var ausente = await SembrarAsync(db, null, DestinatarioPago.Institucion);
        var invalida = await SembrarAsync(db, "incompatible", DestinatarioPago.Institucion);
        foreach (var caso in new[] { otra, ausente, invalida, ruta with { Costo = otra.Costo }, ruta with { Periodo = otra.Periodo } })
        {
            var error = await cliente.GetAsync(caso.Url);
            error.StatusCode.Should().Be(HttpStatusCode.NotFound);
            (await error.Content.ReadAsStringAsync()).Should().NotContain(sobre);
        }

        reloj.Ahora = _ahoraFijo.AddYears(3);
        (await cliente.GetAsync(ruta.Url)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private static async Task<Ruta> SembrarAsync(ProgramasDbContext db, string? sobre, DestinatarioPago destino)
    {
        var periodo = Guid.CreateVersion7();
        var codigo = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        var cuenta = sobre is null ? null : new CuentaBancariaInstitucional("Banco", "CORRIENTE", sobre, "J-12345678-9");
        var universidad = UniversidadAliada.CrearConConvenioInicial(
            "U-" + codigo,
            "Universidad Católica Andrés Bello",
            "Caracas",
            new ContactoEnlace("Laura", "laura@ucab.edu.ve", "+58 212 4074111"),
            cuenta,
            Guid.CreateVersion7(),
            "C-" + codigo,
            "Convenio vigente PostgreSQL",
            new DateOnly(2025, 1, 1),
            new DateOnly(2028, 12, 31),
            "/convenios/ucab-pg.pdf",
            permiteIntercambioAutomaticoDatos: true,
            _actorId,
            _ahoraFijo);
        var carrera = universidad.AgregarCarreraElegible("I-" + codigo, "Ingeniería", 10, _actorId, _ahoraFijo);

        var programa = ProgramaBeca.Crear(
            "B-" + codigo,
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

        var costo = universidad.ActualizarCostoMatricula(carrera.Id, periodo.ToString("D"), 2200m, "USD", _actorId, _ahoraFijo);
        programa.ConfigurarPlanDesembolsos(periodo, FrecuenciaDesembolso.Mensual, destino,
            new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31),
            [new DefinicionCuotaPlanDesembolso(1, new DateOnly(2026, 6, 15), 100m)], true, _actorId, _ahoraFijo, costo.Id);
        db.UniversidadesAliadas.Add(universidad);
        db.ProgramasBeca.Add(programa);
        await db.SaveChangesAsync();
        return new Ruta(programa.Id, periodo, costo.Id, universidad.Id);
    }

    private sealed record Ruta(Guid Programa, Guid Periodo, Guid Costo, Guid Universidad)
    {
        public string Url => $"/internal/v1/programas/{Programa}/periodos/{Periodo}/cuenta-institucional?costoMatriculaReferenciaId={Costo}";
    }

    private sealed class Reloj : IRelojConvocatorias
    {
        public DateTimeOffset Ahora { get; set; } = _ahoraFijo;
    }

    private sealed class Autenticacion(IOptionsMonitor<AuthenticationSchemeOptions> opciones, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(opciones, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue("X-Prueba", out var caso))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var identidad = new ClaimsIdentity(Scheme.Name);
            identidad.AddClaim(new Claim("client_id", caso == "otro" ? "ms-pos-internal" : "ms-bec-internal"));
            identidad.AddClaim(new Claim("aud", caso == "otra-audiencia" ? "ms-bec" : "ascenso-api"));
            if (caso != "sin-permiso")
            {
                identidad.AddClaim(new Claim("permissions", "programas:leer"));
            }

            var ticket = new AuthenticationTicket(new ClaimsPrincipal(identidad), Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(ticket));
        }
    }
}
