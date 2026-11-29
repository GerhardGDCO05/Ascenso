using Ascenso.Postulaciones.Application.Auditoria.Eventos;
using Ascenso.Postulaciones.Application.Auditoria.Interfaces;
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

namespace Ascenso.Postulaciones.IntegrationTests.Adapters;

[Collection(ColeccionPostgreSql.Nombre)]
public sealed class VerificadorConflictoInteresDecisorTests
{
    private readonly PostgreSqlFixture _fixture;

    public VerificadorConflictoInteresDecisorTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Debe_ReportarConflictoEnGrupoYNoEnAjenaNiOtraConvocatoria_Cuando_SeConsultaEnPostgreSqlReal()
    {
        var convocatoriaX = Guid.CreateVersion7();
        var convocatoriaY = Guid.CreateVersion7();
        var decisorId = Guid.CreateVersion7();
        var otroUsuarioId = Guid.CreateVersion7();
        var postulacionConConflicto = Guid.CreateVersion7();
        var postulacionAjena = Guid.CreateVersion7();
        var postulacionOtraConvocatoria = Guid.CreateVersion7();
        var ahora = new DateTimeOffset(2026, 11, 29, 10, 0, 0, TimeSpan.Zero);

        var conflicto = ConflictoInteres.Registrar(
            postulacionConConflicto,
            convocatoriaX,
            decisorId,
            RolConflicto.Coordinador,
            "Vínculo familiar directo con el postulante de esta solicitud.",
            "198.51.100.12",
            ahora);

        await using (var contextoSemilla = _fixture.CrearContexto())
        {
            contextoSemilla.ConflictosInteres.Add(conflicto);
            await contextoSemilla.GuardarCambiosAsync();
        }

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

        enGrupo.Should().BeTrue();
        soloAjena.Should().BeFalse();
        otraConvocatoria.Should().BeFalse();
        otroDecisor.Should().BeFalse();
    }

    [Fact]
    public async Task Debe_LanzarExcepcion_Cuando_LosArgumentosSonInvalidos()
    {
        await using var contexto = _fixture.CrearContexto();
        var verificador = new VerificadorConflictoInteresDecisor(contexto);

        var ctorNulo = () => new VerificadorConflictoInteresDecisor(null!);
        var convocatoriaVacia = () => verificador.TieneConflictoEnPostulacionesAsync(
            Guid.Empty,
            Guid.NewGuid(),
            [Guid.NewGuid()]);
        var usuarioVacio = () => verificador.TieneConflictoEnPostulacionesAsync(
            Guid.NewGuid(),
            Guid.Empty,
            [Guid.NewGuid()]);
        var postulacionesNulas = () => verificador.TieneConflictoEnPostulacionesAsync(
            Guid.NewGuid(),
            Guid.NewGuid(),
            null!);
        var postulacionesVacias = () => verificador.TieneConflictoEnPostulacionesAsync(
            Guid.NewGuid(),
            Guid.NewGuid(),
            []);
        var postulacionConGuidEmpty = () => verificador.TieneConflictoEnPostulacionesAsync(
            Guid.NewGuid(),
            Guid.NewGuid(),
            [Guid.Empty]);

        ctorNulo.Should().Throw<ArgumentNullException>();
        await convocatoriaVacia.Should().ThrowAsync<ArgumentException>();
        await usuarioVacio.Should().ThrowAsync<ArgumentException>();
        await postulacionesNulas.Should().ThrowAsync<ArgumentNullException>();
        await postulacionesVacias.Should().ThrowAsync<ArgumentException>();
        await postulacionConGuidEmpty.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task Debe_RegistrarAdaptadoresRealesYAuditoriaEnDi_Cuando_SeConfiguraInfraestructura()
    {
        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AgregarInfraestructuraPostulaciones(
            PostulacionesDbContextFactory.CadenaConexionPorDefecto);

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

        using var proveedor = servicios.BuildServiceProvider();
        using var scope = proveedor.CreateScope();

        scope.ServiceProvider.GetRequiredService<IVerificadorConflictoInteresDecisor>()
            .Should().BeOfType<VerificadorConflictoInteresDecisor>();
        var publicador = scope.ServiceProvider.GetRequiredService<IPublicadorAuditoria>();
        publicador.Should().BeOfType<PublicadorAuditoriaSinOperacion>();

        var registrador = scope.ServiceProvider.GetRequiredService<IRegistradorFalloAuditoria>();
        registrador.Should().BeOfType<RegistradorFalloAuditoriaLogger>();

        // Verificar que PublicadorAuditoriaSinOperacion completa sin error con eventos válidos
        var ahora = new DateTimeOffset(2026, 11, 29, 10, 15, 0, TimeSpan.Zero);
        await publicador.PublicarConflictoInteresRegistradoAsync(new EventoConflictoInteresRegistrado(
            EventoConflictoInteresRegistrado.NombreAccion,
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            "COORDINADOR",
            "Motivo justificado de prueba para auditoría.",
            "203.0.113.10",
            "DELEGACION_PENDIENTE",
            null,
            null,
            ahora));

        await publicador.PublicarDelegadoConflictoAsignadoAsync(new EventoDelegadoConflictoAsignado(
            EventoDelegadoConflictoAsignado.NombreAccion,
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            "COORDINADOR",
            "Motivo justificado de prueba para auditoría.",
            "203.0.113.10",
            "DELEGADO",
            Guid.CreateVersion7(),
            "DIRECCION",
            ahora));

        // Verificar que RegistradorFalloAuditoriaLogger escribe en ILogger con LogLevel.Error
        var loggerCaptura = new LoggerCaptura();
        var registradorConCaptura = new RegistradorFalloAuditoriaLogger(loggerCaptura);
        var conflictoId = Guid.CreateVersion7();
        var falla = new InvalidOperationException("Broker temporalmente caído");

        registradorConCaptura.RegistrarErrorPublicacion("CONFLICTO_INTERES_REGISTRADO", conflictoId, falla);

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
