using System.Security.Cryptography;
using Ascenso.Auditoria.Application.AuditoriaExterna.Comandos;
using Ascenso.Auditoria.Application.AuditoriaExterna.Consultas;
using Ascenso.Auditoria.Application.AuditoriaExterna.Puertos;
using Ascenso.Auditoria.Domain.AuditoriaExterna.Agregados;
using Ascenso.Auditoria.Domain.AuditoriaExterna.ObjetosValor;
using Ascenso.Auditoria.Domain.Comun;
using Ascenso.Auditoria.Domain.Excepciones;
using Ascenso.Auditoria.Domain.Interfaces;
using Ascenso.Auditoria.Domain.Reportes.Enums;
using NSubstitute;

namespace Ascenso.Auditoria.Application.Tests.AuditoriaExterna;

public sealed class GenerarPaqueteAuditoriaHandlerTests
{
    private static readonly DateTimeOffset _ahora = new(2026, 12, 21, 15, 0, 0, TimeSpan.Zero);
    private static readonly byte[] _zip = [1, 2, 3, 4];

    private readonly IPlantillaExportacionRepository _plantillas = Substitute.For<IPlantillaExportacionRepository>();
    private readonly IPaqueteAuditoriaLectura _lectura = Substitute.For<IPaqueteAuditoriaLectura>();
    private readonly IGeneradorPaqueteAuditoria _generador = Substitute.For<IGeneradorPaqueteAuditoria>();
    private readonly IExportacionAuditoriaExternaRepository _exportaciones = Substitute.For<IExportacionAuditoriaExternaRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly PlantillaExportacionAuditoria _plantilla = PlantillaExportacionAuditoria.Crear(
        new ParametrosExportacion("Anual", [Guid.NewGuid()], [], [], [], true, true, false, FormatoExportacion.Excel), Guid.NewGuid(), _ahora);

    private readonly GenerarPaqueteAuditoriaCommandHandler _handler;

    public GenerarPaqueteAuditoriaHandlerTests()
    {
        _unitOfWork.EjecutarEnTransaccionAsync(Arg.Any<Func<CancellationToken, Task>>(), Arg.Any<CancellationToken>())
            .Returns(llamada => llamada.Arg<Func<CancellationToken, Task>>()(CancellationToken.None));
        _plantillas.ObtenerPorIdAsync(_plantilla.Id, Arg.Any<CancellationToken>()).Returns(_plantilla);
        var beca = Guid.NewGuid();
        _lectura.ObtenerDatosAsync(_plantilla, _ahora, Arg.Any<CancellationToken>()).Returns(new DatosPaqueteAuditoria(
            [new MovimientoFondo(Guid.NewGuid(), "ms-prg", TipoHechoReporte.DesembolsoConfirmado, _ahora, _ahora, Guid.NewGuid(), Guid.NewGuid(), null, null, beca, null, 250m, "USD")],
            [new BecaNomina(beca, null, Guid.NewGuid(), Guid.NewGuid(), null, null, _ahora, false)]));
        _handler = new GenerarPaqueteAuditoriaCommandHandler(_plantillas, _lectura, _generador, _exportaciones, _unitOfWork, new RelojFijo(_ahora));
    }

    [Fact]
    public async Task Debe_EntregarElPaqueteYDejarConstancia_Cuando_LasSumasCuadran()
    {
        Generador(netoUsd: 250m, nominaUsd: 250m);
        var usuario = Guid.NewGuid();

        var paquete = await _handler.HandleAsync(new GenerarPaqueteAuditoriaCommand(_plantilla.Id, usuario, true));

        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(_zip)), paquete.HashSha256);
        Assert.Equal("USD=250.00", paquete.NetoDesembolsadoPorMoneda);
        Assert.Equal($"paquete-auditoria-20261221-{ReferenciaPublica.CodigoVerificacion(paquete.CodigoVerificacion).ToLowerInvariant()}.zip", paquete.NombreArchivo);
        await _exportaciones.Received(1).AgregarAsync(
            Arg.Is<ExportacionAuditoriaExterna>(e => e.Id == paquete.CodigoVerificacion && e.UsuarioAutorId == usuario && e.NumeroBecarios == 1 && e.TamanioBytes == 4),
            Arg.Any<CancellationToken>());
        _generador.Received(1).Generar(_plantilla, Arg.Any<DatosPaqueteAuditoria>(), Arg.Any<ResumenPaqueteAuditoria>(), Arg.Is<SelloPaquete>(s => s.CodigoVerificacion == paquete.CodigoVerificacion));
    }

    [Fact]
    public async Task Debe_NoEntregarNiRegistrar_Cuando_LasSumasNoCuadran()
    {
        Generador(netoUsd: 249.99m, nominaUsd: null);

        await Assert.ThrowsAsync<SumatoriaDesembolsosNoCuadraException>(
            () => _handler.HandleAsync(new GenerarPaqueteAuditoriaCommand(_plantilla.Id, Guid.NewGuid(), true)));
        await _exportaciones.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
    }

    [Fact]
    public async Task Debe_RechazarSinLeerDatos_Cuando_NoHuboSegundoFactor()
    {
        await Assert.ThrowsAsync<SegundoFactorNoVerificadoException>(
            () => _handler.HandleAsync(new GenerarPaqueteAuditoriaCommand(_plantilla.Id, Guid.NewGuid(), false)));
        await _lectura.DidNotReceiveWithAnyArgs().ObtenerDatosAsync(default!, default, default);
    }

    [Fact]
    public async Task Debe_Responder404_Cuando_LaPlantillaOElPaqueteNoExisten()
    {
        await Assert.ThrowsAsync<PlantillaExportacionNoEncontradaException>(
            () => _handler.HandleAsync(new GenerarPaqueteAuditoriaCommand(Guid.NewGuid(), Guid.NewGuid(), true)));
        await Assert.ThrowsAsync<PaqueteAuditoriaNoEncontradoException>(
            () => new ObtenerPaqueteAuditoriaQueryHandler(_exportaciones).HandleAsync(new ObtenerPaqueteAuditoriaQuery(Guid.NewGuid())));
    }

    private void Generador(decimal netoUsd, decimal? nominaUsd)
        => _generador.Generar(default!, default!, default!, default!).ReturnsForAnyArgs(new PaqueteGenerado(
            _zip,
            new SumasArchivosPaquete(
                new Dictionary<string, decimal> { ["USD"] = netoUsd },
                1,
                nominaUsd is null ? null : new Dictionary<string, decimal> { ["USD"] = nominaUsd.Value })));

    private sealed class RelojFijo(DateTimeOffset ahora) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => ahora;
    }
}
