using Ascenso.Plataforma.Application.Identidad.Comandos.ActivarUsuarioInterno;
using Ascenso.Plataforma.Application.Identidad.Comandos.ActualizarAsignacionesUsuario;
using Ascenso.Plataforma.Application.Identidad.Comandos.DesactivarUsuarioInterno;
using Ascenso.Plataforma.Application.Identidad.Comandos.RegistrarUsuarioInterno;
using Ascenso.Plataforma.Application.Identidad.Consultas.ListarUsuariosInternos;
using Ascenso.Plataforma.Application.Identidad.Consultas.ObtenerUsuarioInterno;
using Ascenso.Plataforma.Application.Rbac.Comandos.ActualizarRol;
using Ascenso.Plataforma.Application.Rbac.Comandos.CrearRol;
using Ascenso.Plataforma.Application.Rbac.Comandos.EliminarRol;
using Ascenso.Plataforma.Application.Rbac.Consultas.ListarPermisos;
using Ascenso.Plataforma.Application.Rbac.Consultas.ListarRoles;
using Ascenso.Plataforma.Application.Rbac.Consultas.ObtenerRol;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Ascenso.Plataforma.Application;

public static class DependencyInjection
{
    public static IServiceCollection AgregarAplicacionPlataforma(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);
        services.TryAddSingleton(TimeProvider.System);

        services.AddScoped<ListarPermisosQueryHandler>();
        services.AddScoped<ListarRolesQueryHandler>();
        services.AddScoped<ObtenerRolQueryHandler>();
        services.AddScoped<CrearRolCommandHandler>();
        services.AddScoped<ActualizarRolCommandHandler>();
        services.AddScoped<EliminarRolCommandHandler>();

        services.AddScoped<ListarUsuariosInternosQueryHandler>();
        services.AddScoped<ObtenerUsuarioInternoQueryHandler>();
        services.AddScoped<RegistrarUsuarioInternoCommandHandler>();
        services.AddScoped<ActualizarAsignacionesUsuarioCommandHandler>();
        services.AddScoped<DesactivarUsuarioInternoCommandHandler>();
        services.AddScoped<ActivarUsuarioInternoCommandHandler>();

        return services;
    }
}
