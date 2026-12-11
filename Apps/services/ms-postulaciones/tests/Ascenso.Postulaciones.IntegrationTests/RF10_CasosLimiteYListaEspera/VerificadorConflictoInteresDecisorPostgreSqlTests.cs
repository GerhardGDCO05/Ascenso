using Ascenso.Postulaciones.Application.Auditoria.Eventos;
using Ascenso.Postulaciones.Application.Auditoria.Interfaces;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.ConflictosInteres.Agregados;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Infrastructure;
using Ascenso.Postulaciones.Infrastructure.Adapters;
using Ascenso.Postulaciones.Infrastructure.Persistence;
using Ascenso.Postulaciones.IntegrationTests.Persistencia;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Ascenso.Postulaciones.IntegrationTests.RF10_CasosLimiteYListaEspera;

// RF-10 (HU 10.1 / RN-POS-06): Verificación real en PostgreSQL (Testcontainers) de VerificadorConflictoInteresDecisor y adaptadores de infraestructura asociados.
[Collection(ColeccionPostgreSql.Nombre)]
public sealed class VerificadorConflictoInteresDecisorPostgreSqlTests
{
    private static readonly DateTimeOffset _fechaBaseUtc = new(2026, 11, 29, 10, 0, 0, TimeSpan.Zero);

    private readonly PostgreSqlFixture _fixture;

    public VerificadorConflictoInteresDecisorPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    // HU 10.1 (RF-10 / RN-POS-06): VerificadorConflictoInteresDecisor detecta conflicto en el grupo afectado y retorna false para ajena, otra convocatoria u otro decisor con AsNoTracking.
    [Fact]
    public async Task TieneConflictoEnPostulaciones_ContraPostgreSqlReal_ReportaSoloConflictoDelDecisorEnConvocatoriaYGrupo()
    {
        // Arrange
        var convocatoriaX = UuidV7.Nuevo();
        var convocatoriaY = UuidV7.Nuevo();
        var decisorId = UuidV7.Nuevo();
        var otroUsuarioId = UuidV7.Nuevo();
        var postulacionConConflicto = UuidV7.Nuevo();
        var postulacionAjena = UuidV7.Nuevo();
        var postulacionOtraConvocatoria = UuidV7.Nuevo();

        var conflicto = ConflictoInteres.Registrar(
            postulacionConConflicto,
            convocatoriaX,
            decisorId,
            RolConflicto.Coordinador,
            "Vínculo familiar directo con el postulante de esta solicitud.",
            "198.51.100.12",
            _fechaBaseUtc);

        await using (var contextoSemilla = _fixture.CrearContexto())
        {
            contextoSemilla.ConflictosInteres.Add(conflicto);
            await contextoSemilla.GuardarCambiosAsync();
        }

        // Act
        await using var contextoConsulta = _fixture.CrearContexto();
        var verificador = new VerificadorConflictoInteresDecisor(contextoConsulta);

        var enGrupo = await verificador.TieneConflictoEnPostulacionesAsync(
            convocatoriaX,
            decisorId,
            [postulacionAjena, postulacionConConflicto]);
        var soloAjena = await verificador.TieneConflictoEnPostulacionesAsync(
            convocatoriaX,
            decisorId,
            [postulacionAjena]);
        var otraConvocatoria = await verificador.TieneConflictoEnPostulacionesAsync(
            convocatoriaY,
            decisorId,
            [postulacionConConflicto, postulacionOtraConvocatoria]);
        var otroDecisor = await verificador.TieneConflictoEnPostulacionesAsync(
            convocatoriaX,
            otroUsuarioId,
            [postulacionConConflicto]);

        // Assert
        enGrupo.Should().BeTrue();
        soloAjena.Should().BeFalse();
        otraConvocatoria.Should().BeFalse();
        otroDecisor.Should().BeFalse();
        contextoConsulta.ChangeTracker.Entries().Should().BeEmpty();
    }

    // HU 10.1 (RF-10 / RN-POS-06): VerificadorConflictoInteresDecisor rechaza contexto nulo, identificadores vacíos y colecciones nulas, vacías o con Guid.Empty.
    [Fact]
    public async Task TieneConflictoEnPostulaciones_ConArgumentosInvalidos_LanzaExcepcionesDeContrato()
    {
        // Arrange
        var ctorNulo = () => new VerificadorConflictoInteresDecisor(null!);
        await using var contexto = _fixture.CrearContexto();
        var verificador = new VerificadorConflictoInteresDecisor(contexto);

        // Act & Assert
        ctorNulo.Should().Throw<ArgumentNullException>();
        await FluentActions.Awaiting(() => verificador.TieneConflictoEnPostulacionesAsync(Guid.Empty, UuidV7.Nuevo(), [UuidV7.Nuevo()]))
            .Should().ThrowAsync<ArgumentException>();
        await FluentActions.Awaiting(() => verificador.TieneConflictoEnPostulacionesAsync(UuidV7.Nuevo(), Guid.Empty, [UuidV7.Nuevo()]))
            .Should().ThrowAsync<ArgumentException>();
        await FluentActions.Awaiting(() => verificador.TieneConflictoEnPostulacionesAsync(UuidV7.Nuevo(), UuidV7.Nuevo(), null!))
            .Should().ThrowAsync<ArgumentNullException>();
        await FluentActions.Awaiting(() => verificador.TieneConflictoEnPostulacionesAsync(UuidV7.Nuevo(), UuidV7.Nuevo(), []))
            .Should().ThrowAsync<ArgumentException>();
        await FluentActions.Awaiting(() => verificador.TieneConflictoEnPostulacionesAsync(UuidV7.Nuevo(), UuidV7.Nuevo(), [Guid.Empty]))
            .Should().ThrowAsync<ArgumentException>();
    }

    // HU 10.1 (RF-10 / RN-POS-06): AgregarInfraestructuraPostulaciones registra VerificadorConflictoInteresDecisor y adaptadores de auditoría como Scoped.
    [Fact]
    public async Task RegistroInfraestructura_AlResolverAdaptadoresDeConflictoYAuditoria_ResuelveScopedYRegistraErroresEnLogger()
    {
        // Arrange
        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AgregarInfraestructuraPostulaciones(PostulacionesDbContextFactory.CadenaConexionPorDefecto);

        using var proveedor = servicios.BuildServiceProvider();
        using var scope = proveedor.CreateScope();

        // Act
        var verificador = scope.ServiceProvider.GetRequiredService<IVerificadorConflictoInteresDecisor>();
        var publicador = scope.ServiceProvider.GetRequiredService<IPublicadorAuditoria>();
        var registrador = scope.ServiceProvider.GetRequiredService<IRegistradorFalloAuditoria>();

        await publicador.PublicarConflictoInteresRegistradoAsync(new EventoConflictoInteresRegistrado(
            EventoConflictoInteresRegistrado.NombreAccion,
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            "COORDINADOR",
            "Motivo justificado de prueba para auditoría.",
            "203.0.113.10",
            "DELEGACION_PENDIENTE",
            null,
            null,
            _fechaBaseUtc.AddMinutes(15)));

        await publicador.PublicarDelegadoConflictoAsignadoAsync(new EventoDelegadoConflictoAsignado(
            EventoDelegadoConflictoAsignado.NombreAccion,
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            "COORDINADOR",
            "Motivo justificado de prueba para auditoría.",
            "203.0.113.10",
            "DELEGADO",
            UuidV7.Nuevo(),
            "DIRECCION",
            _fechaBaseUtc.AddMinutes(15)));

        var loggerCaptura = new LoggerCaptura();
        var registradorConCaptura = new RegistradorFalloAuditoriaLogger(loggerCaptura);
        var conflictoId = UuidV7.Nuevo();
        var falla = new InvalidOperationException("Broker temporalmente caído");
        registradorConCaptura.RegistrarErrorPublicacion("CONFLICTO_INTERES_REGISTRADO", conflictoId, falla);

        // Assert
        servicios.Should().Contain(d =>
            d.ServiceType == typeof(IVerificadorConflictoInteresDecisor)
            && d.ImplementationType == typeof(VerificadorConflictoInteresDecisor)
            && d.Lifetime == ServiceLifetime.Scoped);
        servicios.Should().Contain(d =>
            d.ServiceType == typeof(IPublicadorAuditoria)
            && d.ImplementationType == typeof(PublicadorAuditoriaSinOperacion)
            && d.Lifetime == ServiceLifetime.Scoped);
        servicios.Should().Contain(d =>
            d.ServiceType == typeof(IRegistradorFalloAuditoria)
            && d.ImplementationType == typeof(RegistradorFalloAuditoriaLogger)
            && d.Lifetime == ServiceLifetime.Scoped);

        verificador.Should().BeOfType<VerificadorConflictoInteresDecisor>();
        publicador.Should().BeOfType<PublicadorAuditoriaSinOperacion>();
        registrador.Should().BeOfType<RegistradorFalloAuditoriaLogger>();
        loggerCaptura.Entradas.Should().ContainSingle(entrada =>
            entrada.Nivel == LogLevel.Error
            && entrada.Excepcion == falla
            && entrada.Mensaje.Contains("CONFLICTO_INTERES_REGISTRADO", StringComparison.Ordinal)
            && entrada.Mensaje.Contains(conflictoId.ToString(), StringComparison.Ordinal));
    }

    private sealed class LoggerCaptura : ILogger<RegistradorFalloAuditoriaLogger>
    {
        public List<(LogLevel Nivel, Exception? Excepcion, string Mensaje)> Entradas { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
            => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Entradas.Add((logLevel, exception, formatter(state, exception)));
        }
    }
}
