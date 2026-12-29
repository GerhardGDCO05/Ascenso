using System.Text.Json;
using Ascenso.Plataforma.Domain.Calendario.Agregados;
using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Identidad.Agregados;
using Ascenso.Plataforma.Domain.Identidad.Entidades;
using Ascenso.Plataforma.Domain.Identidad.Enums;
using Ascenso.Plataforma.Domain.Rbac.Servicios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;

namespace Ascenso.Plataforma.Infrastructure.Persistence.Semilla;

/// <summary>Inicialización aditiva del entorno integrado local, después de la semilla RBAC.</summary>
public static class InicializadorSemillaDesarrollo
{
    private sealed record CuentaLocal(
        Guid Id, string Email, string Nombre, string Apellido, string Rol, Guid[] Programas);

    public static async Task SembrarAsync(
        PlataformaDbContext db,
        IHostEnvironment entorno,
        string? usuariosLocales,
        DateTimeOffset ahoraUtc,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(entorno);
        if (!entorno.IsDevelopment() || string.IsNullOrWhiteSpace(usuariosLocales))
        {
            return;
        }

        var cuentas = JsonSerializer.Deserialize<CuentaLocal[]>(usuariosLocales)
            ?? throw new InvalidOperationException("Desarrollo:UsuariosLocales debe ser una lista de cuentas locales.");

        // Incluso un calendario solo programado es una configuración deliberada del equipo.
        if (!await db.PeriodosAcademicos.AnyAsync(ct))
        {
            var anio = ahoraUtc.Year;
            var periodo = PeriodoAcademico.Crear(
                UuidV7.Nuevo(ahoraUtc), $"{anio}-1", $"Periodo local {anio}-1", 1,
                new DateOnly(anio, 1, 1), new DateOnly(anio, 12, 31), ahoraUtc, UsuarioSistema.Id);
            periodo.MarcarComoVigente(ahoraUtc, UsuarioSistema.Id);
            db.PeriodosAcademicos.Add(periodo);
        }

        var roles = await db.Roles.AsNoTracking().Include(r => r.Permisos)
            .Where(r => r.EsSistema && r.Activo)
            .ToDictionaryAsync(r => r.Codigo, StringComparer.Ordinal, ct);
        var sensibles = await db.Permisos.Where(p => p.EsSensible).Select(p => p.Codigo).ToListAsync(ct);
        var sujetos = new HashSet<Guid>();
        var correos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var cuenta in cuentas)
        {
            // El portal externo usa su propia identidad. Nunca registrar esos perfiles como internos.
            if (cuenta.Id == Guid.Empty || !cuenta.Email.EndsWith(".local@example.invalid", StringComparison.OrdinalIgnoreCase)
                || !roles.TryGetValue(cuenta.Rol, out var rol)
                || cuenta.Rol is CatalogoRbacSistema.RolPostulante or CatalogoRbacSistema.RolBecario
                    or CatalogoRbacSistema.RolEnlaceUniversidad
                || (CatalogoRbacSistema.EsRolConAlcanceProgramaObligatorio(cuenta.Rol)
                    && !cuenta.Programas.Any(id => id != Guid.Empty))
                || !sujetos.Add(cuenta.Id) || !correos.Add(cuenta.Email))
            {
                continue;
            }

            var sujeto = cuenta.Id.ToString("D");
            var correo = Usuario.NormalizarEmail(cuenta.Email);
            if (await db.Usuarios.AnyAsync(u => u.KeycloakSubjectId == sujeto
                    || u.Id == cuenta.Id || u.EmailNormalizado == correo, ct)
                || await db.Personas.AnyAsync(p => p.Email == cuenta.Email, ct))
            {
                continue;
            }

            var persona = Persona.Crear(UuidV7.Nuevo(ahoraUtc), cuenta.Nombre, cuenta.Apellido, cuenta.Email,
                null, null, null, ahoraUtc, UsuarioSistema.Id);
            var usuario = Usuario.RegistrarInterno(UuidV7.Nuevo(ahoraUtc), persona, TipoUsuario.Interno,
                rol.Exige2FA, [new SolicitudAsignacionRol(rol, cuenta.Programas)], sensibles, UsuarioSistema.Id, ahoraUtc);
            usuario.VincularKeycloakSubject(sujeto);
            usuario.Activar(UsuarioSistema.Id, ahoraUtc);
            db.Usuarios.Add(usuario);
        }

        await db.GuardarCambiosAsync(ct);
    }
}
