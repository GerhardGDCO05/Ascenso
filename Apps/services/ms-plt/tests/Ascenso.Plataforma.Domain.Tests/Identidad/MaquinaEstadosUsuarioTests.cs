using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Identidad.Agregados;
using Ascenso.Plataforma.Domain.Identidad.Entidades;
using Ascenso.Plataforma.Domain.Identidad.Enums;
using Ascenso.Plataforma.Domain.Identidad.Eventos;
using Ascenso.Plataforma.Domain.Identidad.Servicios;
using Ascenso.Plataforma.Domain.Rbac.Servicios;
using FluentAssertions;

namespace Ascenso.Plataforma.Domain.Tests.Identidad;

public sealed class MaquinaEstadosUsuarioTests
{
    private static readonly DateTimeOffset _ahoraUtc = new(2026, 12, 23, 18, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(EstadoUsuario.PendienteActivacion, EstadoUsuario.Activo, true)]
    [InlineData(EstadoUsuario.PendienteActivacion, EstadoUsuario.Inactivo, true)]
    [InlineData(EstadoUsuario.Activo, EstadoUsuario.Inactivo, true)]
    [InlineData(EstadoUsuario.Inactivo, EstadoUsuario.Activo, true)]
    [InlineData(EstadoUsuario.Activo, EstadoUsuario.Activo, false)]
    [InlineData(EstadoUsuario.Inactivo, EstadoUsuario.Inactivo, false)]
    [InlineData(EstadoUsuario.Activo, EstadoUsuario.PendienteActivacion, false)]
    [InlineData(EstadoUsuario.Inactivo, EstadoUsuario.PendienteActivacion, false)]
    public void MatrizTransiciones_ValidaTodosLosPares(
        EstadoUsuario origen,
        EstadoUsuario destino,
        bool esperadoValido)
    {
        MaquinaEstadosUsuario.EsTransicionValida(origen, destino)
            .Should().Be(esperadoValido);

        var accion = () => MaquinaEstadosUsuario.ValidarTransicion(origen, destino);
        if (esperadoValido)
        {
            accion.Should().NotThrow();
        }
        else
        {
            accion.Should().Throw<TransicionEstadoUsuarioInvalidaException>();
        }
    }

    [Fact]
    public void Desactivar_CuandoKeycloakSubjectIdCoincideConActor_BloqueaAutoDesactivacion()
    {
        var permisos = CatalogoRbacSistema.CrearPermisosSemilla();
        var roles = CatalogoRbacSistema.CrearRolesSemilla(permisos);
        var direccion = roles.Single(r => r.Codigo == CatalogoRbacSistema.RolDireccion);
        var actorId = Guid.Parse("01950000-0000-7000-8000-000000008101");
        var usuarioId = Guid.Parse("01950000-0000-7000-8000-000000008102");

        var persona = Persona.Crear(
            Guid.Parse("01950000-0000-7000-8000-000000008103"),
            "Elena",
            "Gómez",
            "elena@ascenso.edu",
            null,
            null,
            null,
            _ahoraUtc,
            actorId);

        var usuario = Usuario.RegistrarInterno(
            usuarioId,
            persona,
            TipoUsuario.Interno,
            solicitar2FA: true,
            [new SolicitudAsignacionRol(direccion)],
            permisos.Where(p => p.EsSensible).Select(p => p.Codigo).ToArray(),
            actorId,
            _ahoraUtc);

        usuario.VincularKeycloakSubject(actorId.ToString().ToUpperInvariant());
        var eventoActivacion = usuario.Activar(actorId, _ahoraUtc.AddMinutes(1));
        eventoActivacion.Should().BeOfType<UsuarioInternoActivadoEvento>();
        eventoActivacion.EstadoAnterior.Should().Be(EstadoUsuario.PendienteActivacion);

        var accion = () => usuario.Desactivar(actorId, "Auto", _ahoraUtc.AddMinutes(2));
        accion.Should().Throw<AutoDesactivacionNoPermitidaException>();
    }
}
