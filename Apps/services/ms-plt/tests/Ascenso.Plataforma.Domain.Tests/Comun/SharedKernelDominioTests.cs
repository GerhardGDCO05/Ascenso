using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Excepciones;
using FluentAssertions;

namespace Ascenso.Plataforma.Domain.Tests.Comun;

public sealed class SharedKernelDominioTests
{
    private static readonly DateTimeOffset _ahoraUtc = new(2026, 12, 15, 21, 40, 0, TimeSpan.Zero);
    private static readonly Guid _actorId = Guid.Parse("01900000-0000-7000-8000-000000000101");

    [Fact]
    public void UuidV7_Nuevo_GeneraIdentificadorVersion7Valido()
    {
        // Arrange & Act
        var id = UuidV7.Nuevo(_ahoraUtc);

        // Assert
        id.Should().NotBe(Guid.Empty);
        UuidV7.EsVersion7(id).Should().BeTrue();
    }

    [Fact]
    public void AgregadoPrueba_AlCrearseYActualizarse_InicializaEIncrementaVersionEnUtc()
    {
        // Arrange
        var agregado = new AgregadoEjemplo(UuidV7.Nuevo(_ahoraUtc), _ahoraUtc, _actorId);
        var fechaModificacion = _ahoraUtc.ToOffset(TimeSpan.FromHours(-4)).AddHours(2);
        var modificadorId = Guid.Parse("01900000-0000-7000-8000-000000000102");

        // Act
        agregado.RegistrarCambio(modificadorId, fechaModificacion);

        // Assert
        agregado.Version.Should().Be(2);
        agregado.UsuarioCreacionId.Should().Be(_actorId);
        agregado.UsuarioModificacionId.Should().Be(modificadorId);
        agregado.FechaUltimaModificacion.Should().Be(fechaModificacion.ToUniversalTime());
        agregado.EventosDominio.Should().ContainSingle(e =>
            e.CorrelationId == agregado.Id
            && UuidV7.EsVersion7(e.EventId));
    }

    [Fact]
    public void AggregateRoot_LimpiarEventosDominio_VaciaColeccionDeEventos()
    {
        // Arrange
        var agregado = new AgregadoEjemplo(UuidV7.Nuevo(_ahoraUtc), _ahoraUtc, _actorId);
        agregado.RegistrarCambio(_actorId, _ahoraUtc.AddMinutes(5));

        // Act
        agregado.VaciarEventos();

        // Assert
        agregado.EventosDominio.Should().BeEmpty();
    }

    [Fact]
    public void EntidadInmutable_AlCrearse_ConservaAutorFechaUtcYCorrelacion()
    {
        // Arrange
        var correlacionId = UuidV7.Nuevo(_ahoraUtc);
        var id = UuidV7.Nuevo(_ahoraUtc);
        var fechaLocal = new DateTimeOffset(2026, 12, 15, 17, 40, 0, TimeSpan.FromHours(-4));

        // Act
        var registro = new RegistroInmutableEjemplo(id, fechaLocal, _actorId, correlacionId);

        // Assert
        registro.Id.Should().Be(id);
        registro.UsuarioAutorId.Should().Be(_actorId);
        registro.CorrelacionId.Should().Be(correlacionId);
        registro.FechaCreacion.Should().Be(fechaLocal.ToUniversalTime());
    }

    [Fact]
    public void ExcepcionesBase_CodigosYEstadosHttp_CumplenContrato()
    {
        // Arrange & Act
        var concurrencia = new ExcepcionConflictoConcurrencia();
        var permiso = new PermisoDenegadoException();
        var dosFa = new SegundoFactorRequeridoException();
        var noAutenticado = new NoAutenticadoException();
        var dependencia = new DependenciaNoDisponibleException();

        // Assert
        concurrencia.EstadoHttp.Should().Be(409);
        concurrencia.Codigo.Should().Be("CONCURRENCY_CONFLICT");

        permiso.EstadoHttp.Should().Be(403);
        permiso.Codigo.Should().Be("PERMISO_DENEGADO");

        dosFa.EstadoHttp.Should().Be(401);
        dosFa.Codigo.Should().Be("SEGUNDO_FACTOR_REQUERIDO");

        noAutenticado.EstadoHttp.Should().Be(401);
        noAutenticado.Codigo.Should().Be("NO_AUTENTICADO");

        dependencia.EstadoHttp.Should().Be(503);
        dependencia.Codigo.Should().Be("DEPENDENCIA_NO_DISPONIBLE");
    }

    private sealed class AgregadoEjemplo : AggregateRoot
    {
        public AgregadoEjemplo(Guid id, DateTimeOffset fechaCreacion, Guid usuarioCreacionId)
            : base(id, fechaCreacion, usuarioCreacionId)
        {
        }

        public void RegistrarCambio(Guid actorId, DateTimeOffset ahora)
        {
            ActualizarAuditoria(actorId, ahora);
            RegistrarEventoDominio(new EventoEjemplo(Id, ahora));
        }

        public void VaciarEventos() => LimpiarEventosDominio();
    }

    private sealed class RegistroInmutableEjemplo : EntidadInmutable
    {
        public RegistroInmutableEjemplo(
            Guid id,
            DateTimeOffset fechaCreacion,
            Guid usuarioAutorId,
            Guid correlacionId)
            : base(id, fechaCreacion, usuarioAutorId, correlacionId)
        {
        }
    }

    private sealed record class EventoEjemplo : EventoDominio
    {
        public EventoEjemplo(Guid correlacionId, DateTimeOffset ocurridoEn)
            : base(correlacionId, ocurridoEn)
        {
        }
    }
}
