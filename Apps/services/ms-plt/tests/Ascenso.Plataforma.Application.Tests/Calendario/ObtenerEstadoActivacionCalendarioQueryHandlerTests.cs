using Ascenso.Plataforma.Application.Calendario.Consultas.ObtenerEstadoActivacionCalendario;
using Ascenso.Plataforma.Domain.Calendario.Agregados;
using FluentAssertions;

namespace Ascenso.Plataforma.Application.Tests.Calendario;

public sealed class ObtenerEstadoActivacionCalendarioQueryHandlerTests
{
    private static readonly Guid _actorId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid _id1 = Guid.Parse("01950000-0000-7000-8000-000000003831");
    private static readonly Guid _id2 = Guid.Parse("01950000-0000-7000-8000-000000003832");
    private static readonly DateTimeOffset _fechaCreacionUtc = new(2026, 1, 10, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task EjecutarAsync_DespuesDeFechaInicioEnCaracas_DevuelveAlertaPreventivaSinMutarEstado()
    {
        var vigente = CrearVigente(_id1, "2026-1", 1, new DateOnly(2026, 1, 15), new DateOnly(2026, 7, 15));
        var siguiente = CrearProgramado(_id2, "2026-2", 2, new DateOnly(2026, 6, 20), new DateOnly(2026, 12, 15));
        var repo = new PeriodoAcademicoRepositoryFake();
        repo.Sembrar(vigente, siguiente);
        var reloj = new RelojFijo(new DateTimeOffset(2026, 6, 25, 16, 0, 0, TimeSpan.Zero));
        var handler = new ObtenerEstadoActivacionCalendarioQueryHandler(repo, reloj);

        var resultado = await handler.EjecutarAsync(new ObtenerEstadoActivacionCalendarioQuery());

        resultado.PeriodoVigenteActual!.Codigo.Should().Be("2026-1");
        resultado.SiguientePeriodoProgramado!.Codigo.Should().Be("2026-2");
        resultado.RequiereAlertaPreventiva.Should().BeTrue();
        resultado.DiasTranscurridosDesdeFechaInicio.Should().Be(5);
        resultado.FechaReferenciaServidor.Should().Be(new DateOnly(2026, 6, 25));
        vigente.EsActual.Should().BeTrue();
        siguiente.EsActual.Should().BeFalse();
    }

    [Fact]
    public async Task EjecutarAsync_UnDiaAntesEnCaracas_NoActivaAlertaPreventiva()
    {
        var vigente = CrearVigente(_id1, "2026-1", 1, new DateOnly(2026, 1, 15), new DateOnly(2026, 7, 15));
        var siguiente = CrearProgramado(_id2, "2026-2", 2, new DateOnly(2026, 6, 20), new DateOnly(2026, 12, 15));
        var repo = new PeriodoAcademicoRepositoryFake();
        repo.Sembrar(vigente, siguiente);
        var reloj = new RelojFijo(new DateTimeOffset(2026, 6, 20, 3, 59, 59, TimeSpan.Zero));
        var handler = new ObtenerEstadoActivacionCalendarioQueryHandler(repo, reloj);

        var resultado = await handler.EjecutarAsync(new ObtenerEstadoActivacionCalendarioQuery());

        resultado.RequiereAlertaPreventiva.Should().BeFalse();
        resultado.DiasTranscurridosDesdeFechaInicio.Should().Be(0);
        resultado.FechaReferenciaServidor.Should().Be(new DateOnly(2026, 6, 19));
    }

    [Fact]
    public async Task EjecutarAsync_ExactamenteEnMedianocheCaracasDeFechaInicio_ActivaAlertaConCeroDias()
    {
        var vigente = CrearVigente(_id1, "2026-1", 1, new DateOnly(2026, 1, 15), new DateOnly(2026, 7, 15));
        var siguiente = CrearProgramado(_id2, "2026-2", 2, new DateOnly(2026, 6, 20), new DateOnly(2026, 12, 15));
        var repo = new PeriodoAcademicoRepositoryFake();
        repo.Sembrar(vigente, siguiente);
        var reloj = new RelojFijo(new DateTimeOffset(2026, 6, 20, 4, 0, 0, TimeSpan.Zero));
        var handler = new ObtenerEstadoActivacionCalendarioQueryHandler(repo, reloj);

        var resultado = await handler.EjecutarAsync(new ObtenerEstadoActivacionCalendarioQuery());

        resultado.RequiereAlertaPreventiva.Should().BeTrue();
        resultado.DiasTranscurridosDesdeFechaInicio.Should().Be(0);
        resultado.FechaReferenciaServidor.Should().Be(new DateOnly(2026, 6, 20));
    }

    [Fact]
    public async Task EjecutarAsync_SinPeriodosProgramadosPendientes_DevuelveSiguienteNuloSinAlerta()
    {
        var vigente = CrearVigente(_id1, "2026-1", 1, new DateOnly(2026, 1, 15), new DateOnly(2026, 7, 15));
        var repo = new PeriodoAcademicoRepositoryFake();
        repo.Sembrar(vigente);
        var reloj = new RelojFijo(new DateTimeOffset(2026, 8, 1, 12, 0, 0, TimeSpan.Zero));
        var handler = new ObtenerEstadoActivacionCalendarioQueryHandler(repo, reloj);

        var resultado = await handler.EjecutarAsync(new ObtenerEstadoActivacionCalendarioQuery());

        resultado.PeriodoVigenteActual!.Codigo.Should().Be("2026-1");
        resultado.SiguientePeriodoProgramado.Should().BeNull();
        resultado.RequiereAlertaPreventiva.Should().BeFalse();
        resultado.DiasTranscurridosDesdeFechaInicio.Should().Be(0);
    }

    private static PeriodoAcademico CrearProgramado(Guid id, string codigo, int orden, DateOnly inicio, DateOnly fin)
        => PeriodoAcademico.Crear(id, codigo, $"Periodo {codigo}", orden, inicio, fin, _fechaCreacionUtc, _actorId);

    private static PeriodoAcademico CrearVigente(Guid id, string codigo, int orden, DateOnly inicio, DateOnly fin)
    {
        var p = CrearProgramado(id, codigo, orden, inicio, fin);
        p.MarcarComoVigente(_fechaCreacionUtc.AddDays(1), _actorId);
        return p;
    }
}
