using Ascenso.Plataforma.Application.Auditoria.Interfaces;
using Ascenso.Plataforma.Application.Identidad.Comandos.ActivarUsuarioInterno;
using Ascenso.Plataforma.Application.Identidad.Comandos.ActualizarAsignacionesUsuario;
using Ascenso.Plataforma.Application.Identidad.Comandos.DesactivarUsuarioInterno;
using Ascenso.Plataforma.Application.Identidad.Comandos.RegistrarUsuarioInterno;
using Ascenso.Plataforma.Application.Identidad.Consultas.ListarUsuariosInternos;
using Ascenso.Plataforma.Application.Identidad.Consultas.ObtenerUsuarioInterno;
using Ascenso.Plataforma.Application.Interfaces;
using Ascenso.Plataforma.Application.Rbac.Comandos.ActualizarRol;
using Ascenso.Plataforma.Application.Rbac.Comandos.CrearRol;
using Ascenso.Plataforma.Application.Rbac.Comandos.EliminarRol;
using Ascenso.Plataforma.Application.Rbac.Consultas.ListarPermisos;
using Ascenso.Plataforma.Application.Rbac.Consultas.ListarRoles;
using Ascenso.Plataforma.Application.Rbac.Consultas.ObtenerRol;
using Ascenso.Plataforma.Domain.Interfaces;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Ascenso.Plataforma.Application.Tests.Configuracion;

public sealed class InyeccionDependenciasTests
{
    [Fact]
    public void AgregarAplicacionPlataforma_RetornaColeccionDeServiciosValida()
    {
        // Arrange
        var servicios = new ServiceCollection();

        // Act
        var resultado = servicios.AgregarAplicacionPlataforma();
        using var proveedor = resultado.BuildServiceProvider();

        // Assert
        resultado.Should().BeSameAs(servicios);
        proveedor.Should().NotBeNull();
    }

    [Fact]
    public void AgregarAplicacionPlataforma_ConPuertosRegistrados_ResuelveTodosLosHandlersRbacEIdentidad()
    {
        // Arrange
        var servicios = new ServiceCollection();
        servicios.AddScoped(_ => Substitute.For<IRolRepository>());
        servicios.AddScoped(_ => Substitute.For<IPermisoRepository>());
        servicios.AddScoped(_ => Substitute.For<IUsuarioRepository>());
        servicios.AddScoped(_ => Substitute.For<ISincronizadorRolesKeycloak>());
        servicios.AddScoped(_ => Substitute.For<ISincronizadorUsuariosKeycloak>());
        servicios.AddScoped(_ => Substitute.For<IValidadorProgramasClient>());
        servicios.AddScoped(_ => Substitute.For<IUnitOfWork>());
        servicios.AddScoped(_ => Substitute.For<IUsuarioActual>());
        servicios.AddScoped(_ => Substitute.For<IPublicadorAuditoria>());
        servicios.AddScoped(_ => Substitute.For<IPublicadorEventosPlataforma>());
        servicios.AddScoped(_ => Substitute.For<IRegistradorFalloAuditoria>());

        servicios.AgregarAplicacionPlataforma();
        using var proveedor = servicios.BuildServiceProvider();
        using var alcance = proveedor.CreateScope();

        // Act & Assert
        alcance.ServiceProvider.GetRequiredService<ListarPermisosQueryHandler>().Should().NotBeNull();
        alcance.ServiceProvider.GetRequiredService<ListarRolesQueryHandler>().Should().NotBeNull();
        alcance.ServiceProvider.GetRequiredService<ObtenerRolQueryHandler>().Should().NotBeNull();
        alcance.ServiceProvider.GetRequiredService<CrearRolCommandHandler>().Should().NotBeNull();
        alcance.ServiceProvider.GetRequiredService<ActualizarRolCommandHandler>().Should().NotBeNull();
        alcance.ServiceProvider.GetRequiredService<EliminarRolCommandHandler>().Should().NotBeNull();

        alcance.ServiceProvider.GetRequiredService<ListarUsuariosInternosQueryHandler>().Should().NotBeNull();
        alcance.ServiceProvider.GetRequiredService<ObtenerUsuarioInternoQueryHandler>().Should().NotBeNull();
        alcance.ServiceProvider.GetRequiredService<RegistrarUsuarioInternoCommandHandler>().Should().NotBeNull();
        alcance.ServiceProvider.GetRequiredService<ActualizarAsignacionesUsuarioCommandHandler>().Should().NotBeNull();
        alcance.ServiceProvider.GetRequiredService<DesactivarUsuarioInternoCommandHandler>().Should().NotBeNull();
        alcance.ServiceProvider.GetRequiredService<ActivarUsuarioInternoCommandHandler>().Should().NotBeNull();
    }
}
