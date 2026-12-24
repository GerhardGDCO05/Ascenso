using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Rbac.Servicios;
using FluentAssertions;

namespace Ascenso.Plataforma.Domain.Tests.Rbac;

public sealed class ProteccionDireccionRolTests
{
    private static readonly DateTimeOffset _ahoraUtc = new(2026, 12, 23, 18, 0, 0, TimeSpan.Zero);
    private static readonly Guid _actorId = Guid.Parse("01950000-0000-7000-8000-000000008201");

    [Theory]
    [InlineData(CatalogoRbacSistema.PermisoRolesGestionar)]
    [InlineData(CatalogoRbacSistema.PermisoUsuariosAsignarRoles)]
    public void ActualizarDireccion_RemoviendoPermisoCritico_LanzaRolSistemaProtegido(string permisoARemover)
    {
        var permisos = CatalogoRbacSistema.CrearPermisosSemilla();
        var roles = CatalogoRbacSistema.CrearRolesSemilla(permisos);
        var direccion = roles.Single(r => r.Codigo == CatalogoRbacSistema.RolDireccion);
        var sensibles = permisos.Where(p => p.EsSensible).Select(p => p.Codigo).ToArray();

        var nuevosPermisos = permisos
            .Where(p => direccion.Permisos.Any(rp => rp.PermisoId == p.Id) && p.Codigo != permisoARemover)
            .ToArray();

        var accion = () => direccion.Actualizar(
            direccion.Nombre,
            direccion.Descripcion,
            exige2FA: true,
            nuevosPermisos,
            sensibles,
            _actorId,
            _ahoraUtc);

        accion.Should().Throw<RolSistemaProtegidoException>();
    }
}
