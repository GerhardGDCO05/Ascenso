using Ascenso.Auditoria.Application.Auditoria.Comandos.RegistrarDecisionAuditada;
using Ascenso.Auditoria.Domain.Auditoria.Agregados;
using Ascenso.Auditoria.Domain.Auditoria.Enums;
using Ascenso.Auditoria.Domain.Auditoria.ObjetosValor;
using Ascenso.Auditoria.Domain.Auditoria.Servicios;
using Ascenso.Auditoria.Domain.Excepciones;
using Ascenso.Auditoria.Domain.Interfaces;
using NSubstitute;

namespace Ascenso.Auditoria.Application.Tests.Auditoria;

public sealed class RegistrarDecisionAuditadaCommandHandlerTests
{
    private static readonly DateTimeOffset _ahora = new(2026, 11, 30, 14, 0, 0, TimeSpan.Zero);

    private readonly IRegistroAuditoriaRepository _repositorio = Substitute.For<IRegistroAuditoriaRepository>();
    private readonly UnidadDeTrabajoEnMemoria _unidadDeTrabajo = new();
    private readonly RegistrarDecisionAuditadaCommandHandler _handler;

    public RegistrarDecisionAuditadaCommandHandlerTests()
    {
        _handler = new RegistrarDecisionAuditadaCommandHandler(_repositorio, _unidadDeTrabajo, new RelojFijo(_ahora));
    }

    [Fact]
    public async Task Debe_RegistrarElPrimerEslabon_Cuando_LaBitacoraEstaVacia()
    {
        _repositorio.ObtenerUltimoEslabonAsync(Arg.Any<CancellationToken>()).Returns((RegistroAuditoria?)null);

        var respuesta = await _handler.HandleAsync(CrearComando());

        Assert.False(respuesta.EsDuplicado);
        Assert.Equal(1, respuesta.Secuencia);
        Assert.Equal(1, _unidadDeTrabajo.Transacciones);
        await _repositorio.Received(1).BloquearCadenaAsync(Arg.Any<CancellationToken>());
        await _repositorio.Received(1).AgregarAsync(
            Arg.Is<RegistroAuditoria>(r =>
                r.Secuencia == 1
                && r.HashAnterior == CalculadoraHashAuditoria.HashGenesis
                && r.FechaCreacion == _ahora),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Debe_EncadenarConElUltimoEslabon_Cuando_YaExistenRegistros()
    {
        var anterior = RegistroAuditoria.Registrar(CrearDatos(), null, _ahora.AddMinutes(-5));
        _repositorio.ObtenerUltimoEslabonAsync(Arg.Any<CancellationToken>()).Returns(anterior);

        var respuesta = await _handler.HandleAsync(CrearComando());

        Assert.Equal(2, respuesta.Secuencia);
        await _repositorio.Received(1).AgregarAsync(
            Arg.Is<RegistroAuditoria>(r => r.Secuencia == 2 && r.HashAnterior == anterior.HashRegistro),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Debe_NoCrearUnSegundoRegistro_Cuando_ElEventoYaFueRegistrado()
    {
        _repositorio.ExistePorEventoOrigenAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(true);

        var respuesta = await _handler.HandleAsync(CrearComando());

        Assert.True(respuesta.EsDuplicado);
        Assert.Null(respuesta.Secuencia);
        await _repositorio.DidNotReceive().AgregarAsync(Arg.Any<RegistroAuditoria>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Debe_RechazarLaDecisionSinAbrirTransaccion_Cuando_NoTieneJustificacion()
    {
        var comando = CrearComando() with { MotivoJustificado = " " };

        await Assert.ThrowsAsync<DecisionAuditadaInvalidaException>(() => _handler.HandleAsync(comando));

        Assert.Equal(0, _unidadDeTrabajo.Transacciones);
        await _repositorio.DidNotReceive().AgregarAsync(Arg.Any<RegistroAuditoria>(), Arg.Any<CancellationToken>());
    }

    private static RegistrarDecisionAuditadaCommand CrearComando()
        => new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "ms-bec",
            _ahora.AddMinutes(-1),
            Guid.NewGuid(),
            "COORDINADOR_PROGRAMA",
            "Coordinador de Prueba",
            TipoAccionAuditoria.Revocacion,
            "Beca",
            Guid.NewGuid(),
            "SUSPENDIDA",
            "REVOCADA",
            "Incumplimiento reiterado de las condiciones de permanencia.",
            BecaId: Guid.NewGuid());

    private static DatosDecisionAuditada CrearDatos()
        => new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "ms-bec",
            _ahora.AddMinutes(-10),
            Guid.NewGuid(),
            "COORDINADOR_PROGRAMA",
            "Coordinador de Prueba",
            TipoAccionAuditoria.Activacion,
            "Beca",
            Guid.NewGuid(),
            "OTORGADA",
            "ACTIVA",
            "Compromiso firmado y aprobado.");

    private sealed class UnidadDeTrabajoEnMemoria : IUnitOfWork
    {
        public int Transacciones { get; private set; }

        public async Task EjecutarEnTransaccionAsync(
            Func<CancellationToken, Task> operacion,
            CancellationToken cancellationToken = default)
        {
            Transacciones++;
            await operacion(cancellationToken);
        }
    }

    private sealed class RelojFijo(DateTimeOffset ahora) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => ahora;
    }
}
