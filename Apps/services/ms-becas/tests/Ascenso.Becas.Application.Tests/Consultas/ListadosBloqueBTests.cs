using Ascenso.Becas.Application.Desembolsos.Consultas.ListarDatosPago;
using Ascenso.Becas.Application.Desembolsos.Consultas.ListarDesembolsos;
using Ascenso.Becas.Application.Desembolsos.Dtos;
using Ascenso.Becas.Application.Pausas.Consultas.ListarPausas;
using Ascenso.Becas.Application.Pausas.Dtos;
using Ascenso.Becas.Application.Renovacion.Consultas.ListarRenovaciones;
using Ascenso.Becas.Application.Renovacion.Dtos;
using Ascenso.Becas.Application.SeguimientoAcademico.Consultas.ListarReportesAcademicos;
using Ascenso.Becas.Application.SeguimientoAcademico.Dtos;
using Ascenso.Becas.Application.Tests.Dobles;
using Ascenso.Becas.Domain.Enums;
using FluentAssertions;

namespace Ascenso.Becas.Application.Tests.Consultas;

public sealed class ListadosBloqueBTests
{
    private static readonly Guid _programaId = Guid.CreateVersion7();
    private static readonly Guid _periodoId = Guid.CreateVersion7();
    private static readonly Guid _becaId = Guid.CreateVersion7();
    private static readonly Guid _postulanteId = Guid.CreateVersion7();

    [Theory]
    [InlineData(0, 10, false)]
    [InlineData(1, 0, false)]
    [InlineData(1, 1, true)]
    [InlineData(1, 50, true)]
    [InlineData(1, 51, false)]
    public void ListarDesembolsosValidator_DebeValidarLimitesPaginacion(
        int pagina,
        int tamanoPagina,
        bool esperadoValido)
    {
        var validador = new ListarDesembolsosValidator();
        var query = new ListarDesembolsosQuery(null, null, null, null, null, null, pagina, tamanoPagina);

        validador.Validate(query).IsValid.Should().Be(esperadoValido);
    }

    [Fact]
    public void ListarDesembolsosValidator_DebeRechazarEstadoInvalido()
    {
        var validador = new ListarDesembolsosValidator();
        var query = new ListarDesembolsosQuery(null, "NO_EXISTE", null, null, null, null);

        validador.Validate(query).IsValid.Should().BeFalse();
    }

    [Fact]
    public async Task ListarDesembolsosHandler_DebePropagarFiltrosYToken()
    {
        var consultas = new ConsultasBecaFalsas
        {
            DesembolsosPaginados = new([], 2, 20, 0)
        };
        var handler = new ListarDesembolsosHandler(consultas);
        using var cts = new CancellationTokenSource();

        var resultado = await handler.HandleAsync(
            new ListarDesembolsosQuery("  BECA-2026  ", "PROGRAMADO", _programaId, _periodoId, _becaId, [_programaId], 2, 20),
            cts.Token);

        resultado.Pagina.Should().Be(2);
        resultado.TamanoPagina.Should().Be(20);
        consultas.FiltroDesembolsosRecibido.Should().BeEquivalentTo(new FiltroListadoDesembolsos(
            "BECA-2026",
            EstadoDesembolso.Programado,
            _programaId,
            _periodoId,
            _becaId,
            [_programaId],
            2,
            20));
        consultas.CancellationTokenRecibido.Should().Be(cts.Token);
    }

    [Fact]
    public async Task ListarDatosPagoValidatorYHandler_DebenValidarYPropagarBecaId()
    {
        var validador = new ListarDatosPagoValidator();
        validador.Validate(new ListarDatosPagoQuery(Guid.Empty)).IsValid.Should().BeFalse();
        validador.Validate(new ListarDatosPagoQuery(_becaId)).IsValid.Should().BeTrue();

        var consultas = new ConsultasBecaFalsas();
        var handler = new ListarDatosPagoHandler(consultas);
        using var cts = new CancellationTokenSource();

        await handler.HandleAsync(new ListarDatosPagoQuery(_becaId), cts.Token);

        consultas.BecaDatosPagoSolicitada.Should().Be(_becaId);
        consultas.CancellationTokenRecibido.Should().Be(cts.Token);
    }

    [Theory]
    [InlineData(0, 10, null, false)]
    [InlineData(1, 51, null, false)]
    [InlineData(1, 50, "SOLICITADA_EN_CURSO", true)]
    [InlineData(1, 10, "INVALIDO", false)]
    public void ListarRenovacionesValidator_DebeValidarLimitesYEstado(
        int pagina,
        int tamanoPagina,
        string? estado,
        bool esperadoValido)
    {
        var validador = new ListarRenovacionesValidator();
        var query = new ListarRenovacionesQuery(null, estado, null, null, null, null, null, pagina, tamanoPagina);

        validador.Validate(query).IsValid.Should().Be(esperadoValido);
    }

    [Fact]
    public async Task ListarRenovacionesHandler_DebePropagarFiltrosYToken()
    {
        var consultas = new ConsultasBecaFalsas
        {
            RenovacionesPaginadas = new([], 1, 15, 0)
        };
        var handler = new ListarRenovacionesHandler(consultas);
        using var cts = new CancellationTokenSource();

        await handler.HandleAsync(
            new ListarRenovacionesQuery(" 2026 ", "APROBADA", _programaId, _periodoId, _becaId, _postulanteId, [_programaId], 1, 15),
            cts.Token);

        consultas.FiltroRenovacionesRecibido.Should().BeEquivalentTo(new FiltroListadoRenovaciones(
            "2026",
            EstadoRenovacion.Aprobada,
            _programaId,
            _periodoId,
            _becaId,
            _postulanteId,
            [_programaId],
            1,
            15));
        consultas.CancellationTokenRecibido.Should().Be(cts.Token);
    }

    [Theory]
    [InlineData(0, 10, null, null, false)]
    [InlineData(1, 51, null, null, false)]
    [InlineData(1, 10, "INVALIDO", null, false)]
    [InlineData(1, 10, null, "INVALIDO", false)]
    [InlineData(1, 50, "SOLICITADA", "APLAZAMIENTO", true)]
    public void ListarPausasValidator_DebeValidarLimitesEstadoYTipo(
        int pagina,
        int tamanoPagina,
        string? estado,
        string? tipoPausa,
        bool esperadoValido)
    {
        var validador = new ListarPausasValidator();
        var query = new ListarPausasQuery(null, estado, tipoPausa, null, null, null, null, pagina, tamanoPagina);

        validador.Validate(query).IsValid.Should().Be(esperadoValido);
    }

    [Fact]
    public async Task ListarPausasHandler_DebePropagarFiltrosYToken()
    {
        var consultas = new ConsultasBecaFalsas
        {
            PausasPaginadas = new([], 1, 10, 0)
        };
        var handler = new ListarPausasHandler(consultas);
        using var cts = new CancellationTokenSource();

        await handler.HandleAsync(
            new ListarPausasQuery(" PAU ", "APROBADA_ACTIVA", "PAUSA", _programaId, _becaId, _postulanteId, [_programaId], 1, 10),
            cts.Token);

        consultas.FiltroPausasRecibido.Should().BeEquivalentTo(new FiltroListadoPausas(
            "PAU",
            EstadoPausa.AprobadaActiva,
            TipoPausa.Pausa,
            _programaId,
            _becaId,
            _postulanteId,
            [_programaId],
            1,
            10));
        consultas.CancellationTokenRecibido.Should().Be(cts.Token);
    }

    [Theory]
    [InlineData(0, 10, null, false)]
    [InlineData(1, 51, null, false)]
    [InlineData(1, 10, "INVALIDO", false)]
    [InlineData(1, 50, "EN_REVISION", true)]
    public void ListarReportesAcademicosValidator_DebeValidarLimitesYEstado(
        int pagina,
        int tamanoPagina,
        string? estado,
        bool esperadoValido)
    {
        var validador = new ListarReportesAcademicosValidator();
        var query = new ListarReportesAcademicosQuery(null, estado, null, null, null, null, null, pagina, tamanoPagina);

        validador.Validate(query).IsValid.Should().Be(esperadoValido);
    }

    [Fact]
    public async Task ListarReportesAcademicosHandler_DebePropagarFiltrosYToken()
    {
        var consultas = new ConsultasBecaFalsas
        {
            ReportesAcademicosPaginados = new([], 1, 25, 0)
        };
        var handler = new ListarReportesAcademicosHandler(consultas);
        using var cts = new CancellationTokenSource();

        await handler.HandleAsync(
            new ListarReportesAcademicosQuery(" V-25 ", "ENTREGADO", _programaId, _periodoId, _becaId, _postulanteId, [_programaId], 1, 25),
            cts.Token);

        consultas.FiltroReportesAcademicosRecibido.Should().BeEquivalentTo(new FiltroListadoReportesAcademicos(
            "V-25",
            EstadoReporteAcademico.Entregado,
            _programaId,
            _periodoId,
            _becaId,
            _postulanteId,
            [_programaId],
            1,
            25));
        consultas.CancellationTokenRecibido.Should().Be(cts.Token);
    }
}
