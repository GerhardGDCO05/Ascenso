using Ascenso.Auditoria.Application.AuditoriaExterna.Comandos;
using Ascenso.Auditoria.Application.AuditoriaExterna.Consultas;
using Ascenso.Auditoria.Domain.AuditoriaExterna.Agregados;
using Ascenso.Auditoria.Domain.Excepciones;
using Ascenso.Auditoria.Domain.Interfaces;
using Ascenso.Auditoria.Domain.Reportes.Enums;
using NSubstitute;

namespace Ascenso.Auditoria.Application.Tests.AuditoriaExterna;

public sealed class PlantillasExportacionHandlersTests
{
    private static readonly DateTimeOffset _ahora = new(2026, 12, 21, 15, 0, 0, TimeSpan.Zero);
    private static readonly Guid _usuario = Guid.NewGuid();

    private readonly IPlantillaExportacionRepository _repositorio = Substitute.For<IPlantillaExportacionRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly PlantillasExportacionCommandHandler _comandos;
    private readonly PlantillasExportacionQueryHandler _consultas;

    public PlantillasExportacionHandlersTests()
    {
        _unitOfWork.EjecutarEnTransaccionAsync(Arg.Any<Func<CancellationToken, Task>>(), Arg.Any<CancellationToken>())
            .Returns(llamada => llamada.Arg<Func<CancellationToken, Task>>()(CancellationToken.None));
        _comandos = new PlantillasExportacionCommandHandler(_repositorio, _unitOfWork, new RelojFijo(_ahora));
        _consultas = new PlantillasExportacionQueryHandler(_repositorio);
    }

    [Fact]
    public async Task Debe_GuardarLaPlantilla_Cuando_ElNombreEstaLibre()
    {
        var dto = await _comandos.HandleAsync(new CrearPlantillaExportacionCommand(Parametros("Anual"), _usuario));

        await _repositorio.Received(1).AgregarAsync(Arg.Is<PlantillaExportacionAuditoria>(p => p.Id == dto.Id), Arg.Any<CancellationToken>());
        Assert.Equal("XLSX", dto.FormatoPreferido);
        Assert.Equal(_usuario, dto.CreadoPorUsuarioId);
        Assert.Equal(_ahora, dto.FechaCreacion);
    }

    [Fact]
    public async Task Debe_RechazarLaCreacion_Cuando_YaExisteUnaActivaConElMismoNombre()
    {
        _repositorio.ExisteActivaConNombreAsync("Anual", null, Arg.Any<CancellationToken>()).Returns(true);

        await Assert.ThrowsAsync<PlantillaExportacionDuplicadaException>(
            () => _comandos.HandleAsync(new CrearPlantillaExportacionCommand(Parametros("Anual"), _usuario)));
        await _repositorio.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
    }

    [Fact]
    public async Task Debe_ActualizarExcluyendoseDeLaValidacionDeNombre_Cuando_SeModifica()
    {
        var plantilla = PlantillaExportacionAuditoria.Crear(Parametros("Anual"), _usuario, _ahora.AddDays(-1));
        _repositorio.ObtenerPorIdAsync(plantilla.Id, Arg.Any<CancellationToken>()).Returns(plantilla);

        var dto = await _comandos.HandleAsync(new ActualizarPlantillaExportacionCommand(plantilla.Id, Parametros("Anual"), _usuario));

        await _repositorio.Received(1).ExisteActivaConNombreAsync("Anual", plantilla.Id, Arg.Any<CancellationToken>());
        Assert.Equal(2, dto.Version);
    }

    [Fact]
    public async Task Debe_Responder404_Cuando_LaPlantillaNoExiste()
    {
        var id = Guid.NewGuid();

        await Assert.ThrowsAsync<PlantillaExportacionNoEncontradaException>(
            () => _comandos.HandleAsync(new DesactivarPlantillaExportacionCommand(id, _usuario)));
        await Assert.ThrowsAsync<PlantillaExportacionNoEncontradaException>(
            () => _consultas.HandleAsync(new ObtenerPlantillaExportacionQuery(id)));
    }

    [Fact]
    public async Task Debe_DesactivarLaPlantilla_Cuando_EstaActiva()
    {
        var plantilla = PlantillaExportacionAuditoria.Crear(Parametros("Anual"), _usuario, _ahora.AddDays(-1));
        _repositorio.ObtenerPorIdAsync(plantilla.Id, Arg.Any<CancellationToken>()).Returns(plantilla);

        await _comandos.HandleAsync(new DesactivarPlantillaExportacionCommand(plantilla.Id, _usuario));

        Assert.False(plantilla.Activa);
    }

    [Fact]
    public async Task Debe_ListarOrdenadoPorNombre_Cuando_SeConsultan()
    {
        _repositorio.ListarAsync(true, Arg.Any<CancellationToken>()).Returns(
        [
            PlantillaExportacionAuditoria.Crear(Parametros("Zeta"), _usuario, _ahora),
            PlantillaExportacionAuditoria.Crear(Parametros("alfa"), _usuario, _ahora),
        ]);

        var lista = await _consultas.HandleAsync(new ListarPlantillasExportacionQuery());

        Assert.Equal(["alfa", "Zeta"], lista.Select(p => p.NombrePlantilla));
    }

    private static ParametrosExportacion Parametros(string nombre)
        => new(nombre, [Guid.NewGuid()], [], [], [], true, false, false, FormatoExportacion.Excel);

    private sealed class RelojFijo(DateTimeOffset ahora) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => ahora;
    }
}
