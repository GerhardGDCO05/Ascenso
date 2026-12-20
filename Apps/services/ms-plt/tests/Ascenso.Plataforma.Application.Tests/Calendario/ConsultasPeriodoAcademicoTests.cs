using Ascenso.Plataforma.Application.Calendario.Consultas.ListarPeriodosAcademicos;
using Ascenso.Plataforma.Application.Calendario.Consultas.ObtenerPeriodoAcademicoActual;
using Ascenso.Plataforma.Application.Calendario.Consultas.ObtenerPeriodoAcademicoPorId;
using Ascenso.Plataforma.Domain.Calendario.Agregados;
using Ascenso.Plataforma.Domain.Excepciones;
using FluentAssertions;

namespace Ascenso.Plataforma.Application.Tests.Calendario;

public sealed class ConsultasPeriodoAcademicoTests
{
    private static readonly Guid _actorId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid _id1 = Guid.Parse("01950000-0000-7000-8000-000000003801");
    private static readonly Guid _id2 = Guid.Parse("01950000-0000-7000-8000-000000003802");
    private static readonly Guid _id3 = Guid.Parse("01950000-0000-7000-8000-000000003803");

    [Fact]
    public async Task ListarAsync_SinFiltro_DevuelveTodosOrdenadosPorOrdenSecuencia()
    {
        var repo = CrearRepositorioConTresEstados();
        var handler = new ListarPeriodosAcademicosQueryHandler(repo);

        var resultado = await handler.EjecutarAsync(new ListarPeriodosAcademicosQuery());

        resultado.Select(p => p.Codigo).Should().Equal("2025-2", "2026-1", "2026-2");
        resultado.Select(p => p.Estado).Should().Equal("FINALIZADO", "VIGENTE", "PROGRAMADO");
    }

    [Fact]
    public async Task ListarAsync_ConFiltroEstado_FiltraInsensibleAMayusculas()
    {
        var repo = CrearRepositorioConTresEstados();
        var handler = new ListarPeriodosAcademicosQueryHandler(repo);

        var resultado = await handler.EjecutarAsync(new ListarPeriodosAcademicosQuery("  vigente "));

        resultado.Should().ContainSingle(p => p.Codigo == "2026-1" && p.EsActual);
    }

    [Fact]
    public async Task ListarAsync_ConEstadoInvalido_LanzaArgumentException()
    {
        var handler = new ListarPeriodosAcademicosQueryHandler(new PeriodoAcademicoRepositoryFake());

        var accion = () => handler.EjecutarAsync(new ListarPeriodosAcademicosQuery("INEXISTENTE"));

        await accion.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task ObtenerPorIdInternoAsync_Existente_IncluyeIdYPeriodoAcademicoId()
    {
        var repo = CrearRepositorioConTresEstados();
        var handler = new ObtenerPeriodoAcademicoPorIdQueryHandler(repo);

        var dto = await handler.EjecutarInternoAsync(new ObtenerPeriodoAcademicoPorIdQuery(_id2));

        dto.Id.Should().Be(_id2);
        dto.PeriodoAcademicoId.Should().Be(_id2);
        dto.Codigo.Should().Be("2026-1");
        dto.Estado.Should().Be("VIGENTE");
        dto.EsActual.Should().BeTrue();
    }

    [Fact]
    public async Task ObtenerPorIdAsync_Inexistente_LanzaPeriodoAcademicoNoEncontrado()
    {
        var handler = new ObtenerPeriodoAcademicoPorIdQueryHandler(new PeriodoAcademicoRepositoryFake());

        var accion = () => handler.EjecutarAsync(new ObtenerPeriodoAcademicoPorIdQuery(_id1));

        await accion.Should().ThrowAsync<PeriodoAcademicoNoEncontradoException>();
    }

    [Fact]
    public async Task ObtenerActualInternoAsync_ConPeriodoVigente_DevuelvePeriodoActual()
    {
        var repo = CrearRepositorioConTresEstados();
        var handler = new ObtenerPeriodoAcademicoActualQueryHandler(repo);

        var dto = await handler.EjecutarInternoAsync();

        dto.Id.Should().Be(_id2);
        dto.EsActual.Should().BeTrue();
        dto.Estado.Should().Be("VIGENTE");
    }

    [Fact]
    public async Task ObtenerActualAsync_SinPeriodoVigente_LanzaPeriodoAcademicoNoEncontrado()
    {
        var handler = new ObtenerPeriodoAcademicoActualQueryHandler(new PeriodoAcademicoRepositoryFake());

        var accion = () => handler.EjecutarAsync();

        await accion.Should().ThrowAsync<PeriodoAcademicoNoEncontradoException>();
    }

    private static PeriodoAcademicoRepositoryFake CrearRepositorioConTresEstados()
    {
        var p3 = PeriodoAcademico.Crear(_id3, "2026-2", "Segundo Semestre 2026", 3, new DateOnly(2026, 6, 20), new DateOnly(2026, 12, 15), RelojFijo.InstantePorDefecto, _actorId);

        var p1 = PeriodoAcademico.Crear(_id1, "2025-2", "Segundo Semestre 2025", 1, new DateOnly(2025, 7, 1), new DateOnly(2025, 12, 20), RelojFijo.InstantePorDefecto, _actorId);
        p1.MarcarComoVigente(RelojFijo.InstantePorDefecto.AddDays(1), _actorId);
        p1.MarcarComoFinalizado(RelojFijo.InstantePorDefecto.AddDays(2), _actorId);

        var p2 = PeriodoAcademico.Crear(_id2, "2026-1", "Primer Semestre 2026", 2, new DateOnly(2026, 1, 15), new DateOnly(2026, 7, 15), RelojFijo.InstantePorDefecto, _actorId);
        p2.MarcarComoVigente(RelojFijo.InstantePorDefecto.AddDays(3), _actorId);

        var repo = new PeriodoAcademicoRepositoryFake();
        repo.Sembrar(p3, p1, p2);
        return repo;
    }
}
