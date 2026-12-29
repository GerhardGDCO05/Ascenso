using System.Text.Json;
using Ascenso.Plataforma.Application.Comunicaciones.Interfaces;
using Ascenso.Plataforma.Domain.Calendario.Agregados;
using Ascenso.Plataforma.Domain.Calendario.Enums;
using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Identidad.Enums;
using Ascenso.Plataforma.Domain.Rbac.Servicios;
using Ascenso.Plataforma.Infrastructure.Persistence.Repositorios;
using Ascenso.Plataforma.Infrastructure.Persistence.Semilla;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using NSubstitute;

namespace Ascenso.Plataforma.IntegrationTests.Persistencia;

public sealed class SemillaDesarrolloTests(PostgreSqlFixture fixture) : IClassFixture<PostgreSqlFixture>
{
    private static readonly DateTimeOffset _ahora = new(2026, 12, 29, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("Production", "[]")]
    [InlineData("Staging", "[]")]
    [InlineData("Development", null)]
    public async Task Requiere_desarrollo_y_configuracion_explicita(string ambiente, string? cuentas)
    {
        await using var db = fixture.CrearContexto();
        await using var tx = await db.Database.BeginTransactionAsync();
        await InicializadorSemillaDesarrollo.SembrarAsync(db, Entorno(ambiente), cuentas, _ahora);

        (await db.PeriodosAcademicos.AnyAsync()).Should().BeFalse();
        (await db.Usuarios.AnyAsync()).Should().BeFalse();
    }

    [Fact]
    public async Task No_reemplaza_ni_activa_un_calendario_existente()
    {
        await using var db = fixture.CrearContexto();
        await using var tx = await db.Database.BeginTransactionAsync();
        var manual = PeriodoAcademico.Crear(UuidV7.Nuevo(_ahora), "2027-1", "Manual", 1,
            new DateOnly(2027, 1, 1), new DateOnly(2027, 5, 31), _ahora, UsuarioSistema.Id);
        db.PeriodosAcademicos.Add(manual);
        await db.GuardarCambiosAsync();

        await InicializadorSemillaDesarrollo.SembrarAsync(db, Entorno(), "[]", _ahora);
        db.ChangeTracker.Clear();
        var periodo = await db.PeriodosAcademicos.SingleAsync();
        periodo.Id.Should().Be(manual.Id);
        periodo.Estado.Should().Be(EstadoPeriodo.Programado);
        periodo.EsActual.Should().BeFalse();
    }

    [Fact]
    public async Task Crea_periodo_y_resuelve_solo_los_usuarios_internos_sin_sobrescribirlos()
    {
        await using var db = fixture.CrearContexto();
        await using var tx = await db.Database.BeginTransactionAsync();
        await InicializadorSemillaRbac.SembrarAsync(db);

        var programa = Guid.NewGuid();
        var sujeto = Guid.NewGuid();
        var coordinador = new
        {
            Id = sujeto,
            Nombre = "Coordinador",
            Apellido = "Local",
            Email = "coordinador.local@example.invalid",
            Rol = CatalogoRbacSistema.RolCoordinadorPrograma,
            Programas = new[] { programa }
        };
        var cuentas = JsonSerializer.Serialize(new[]
        {
            coordinador, coordinador,
            coordinador with { Id = Guid.NewGuid(), Email = "postulante.local@example.invalid", Rol = CatalogoRbacSistema.RolPostulante },
            coordinador with { Id = Guid.NewGuid(), Email = "sin-alcance.local@example.invalid", Programas = [] },
            coordinador with { Id = Guid.NewGuid(), Email = "ajeno@example.org" }
        });
        await InicializadorSemillaDesarrollo.SembrarAsync(db, Entorno(), cuentas, _ahora);
        db.ChangeTracker.Clear();
        var siguiente = JsonSerializer.Serialize(new[]
        {
            coordinador with { Rol = CatalogoRbacSistema.RolDireccion, Programas = [] },
            coordinador with { Id = Guid.NewGuid() }
        });
        await InicializadorSemillaDesarrollo.SembrarAsync(db, Entorno(), siguiente, _ahora.AddYears(1));
        db.ChangeTracker.Clear();

        var periodo = await db.PeriodosAcademicos.SingleAsync();
        periodo.Codigo.Should().Be("2026-1");
        periodo.Estado.Should().Be(EstadoPeriodo.Vigente);
        periodo.EsActual.Should().BeTrue();
        var usuario = await db.Usuarios.SingleAsync();
        usuario.Estado.Should().Be(EstadoUsuario.Activo);
        usuario.Requiere2FA.Should().BeTrue();
        var correo = await new ResolvedorDestinatarioCorreoEf(db).ResolverPorUsuarioIdAsync(sujeto);
        correo.Should().Be(new DestinatarioCorreo(sujeto, coordinador.Email, true));
        var activos = await new ResolvedorCoordinadoresProgramaEf(db).ListarActivosPorProgramaAsync(programa);
        activos.Should().ContainSingle().Which.Should().Be(new CoordinadorProgramaDestinatario(sujeto, coordinador.Email));
    }

    [Fact]
    public async Task Resuelve_el_correo_de_los_seis_perfiles_internos_del_realm()
    {
        await using var db = fixture.CrearContexto();
        await using var tx = await db.Database.BeginTransactionAsync();
        await InicializadorSemillaRbac.SembrarAsync(db);
        var programa = Guid.NewGuid();
        var cuentas = new[]
        {
            CatalogoRbacSistema.RolDireccion, CatalogoRbacSistema.RolCoordinadorPrograma,
            CatalogoRbacSistema.RolAdminFinanciero, CatalogoRbacSistema.RolMiembroComite,
            CatalogoRbacSistema.RolAuditorInterno, CatalogoRbacSistema.RolAuditorExterno
        }.Select(rol => new
        {
            Id = Guid.NewGuid(),
            Nombre = "Cuenta",
            Apellido = "Local",
            Email = $"{rol.ToLowerInvariant()}.local@example.invalid",
            Rol = rol,
            Programas = CatalogoRbacSistema.EsRolConAlcanceProgramaObligatorio(rol) ? new[] { programa } : []
        }).ToArray();
        var json = JsonSerializer.Serialize(cuentas);
        await InicializadorSemillaDesarrollo.SembrarAsync(db, Entorno(), json, _ahora);
        db.ChangeTracker.Clear();
        await InicializadorSemillaDesarrollo.SembrarAsync(db, Entorno(), json, _ahora);
        db.ChangeTracker.Clear();

        var resolvedor = new ResolvedorDestinatarioCorreoEf(db);
        (await db.Usuarios.CountAsync()).Should().Be(cuentas.Length);
        foreach (var cuenta in cuentas)
        {
            var correo = await resolvedor.ResolverPorUsuarioIdAsync(cuenta.Id);
            correo.Should().Be(new DestinatarioCorreo(cuenta.Id, cuenta.Email, true));
        }
    }

    private static IHostEnvironment Entorno(string nombre = "Development")
    {
        var entorno = Substitute.For<IHostEnvironment>();
        entorno.EnvironmentName.Returns(nombre);
        return entorno;
    }
}
