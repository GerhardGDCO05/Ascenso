using Ascenso.Becas.Application.Despacho;
using Ascenso.Becas.Application.Otorgamiento.Consultas.ListarBecas;
using Ascenso.Becas.Application.Otorgamiento.Consultas.ListarOfertas;
using Ascenso.Becas.Application.Otorgamiento.Dtos;
using Ascenso.Becas.Application.Tests.Dobles;
using Ascenso.Becas.Domain.Enums;
using FluentAssertions;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Becas.Application.Tests.Otorgamiento.Consultas;

public sealed class ListarOfertasYBecasTests
{
    private static readonly Guid _programaId = Guid.Parse("11111111-1111-4111-8111-111111111111");
    private static readonly Guid _periodoId = Guid.Parse("22222222-2222-4222-8222-222222222222");
    private static readonly Guid _postulanteId = Guid.Parse("33333333-3333-4333-8333-333333333333");
    private static readonly Guid _becaId = Guid.Parse("44444444-4444-4444-8444-444444444444");
    private static readonly Guid _ofertaId = Guid.Parse("55555555-5555-4555-8555-555555555555");
    private static readonly Guid _postulacionId = Guid.Parse("66666666-6666-4666-8666-666666666666");
    private static readonly DateTimeOffset _fechaBase = new(2026, 12, 20, 14, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly _fechaOtorgamiento = new(2026, 12, 20);

    [Theory]
    [InlineData(0, 10, false)]
    [InlineData(1, 10, true)]
    [InlineData(1, 0, false)]
    [InlineData(1, 1, true)]
    [InlineData(1, 50, true)]
    [InlineData(1, 51, false)]
    public void ListarOfertasValidator_CuandoEvaluaLimitesPaginacion_RespetaRango(
        int pagina,
        int tamanoPagina,
        bool esperadoValido)
    {
        var validador = new ListarOfertasValidator();

        var resultado = validador.Validate(new ListarOfertasQuery(Pagina: pagina, TamanoPagina: tamanoPagina));

        resultado.IsValid.Should().Be(esperadoValido);
    }

    [Theory]
    [InlineData(0, 10, false)]
    [InlineData(1, 10, true)]
    [InlineData(1, 0, false)]
    [InlineData(1, 1, true)]
    [InlineData(1, 50, true)]
    [InlineData(1, 51, false)]
    public void ListarBecasValidator_CuandoEvaluaLimitesPaginacion_RespetaRango(
        int pagina,
        int tamanoPagina,
        bool esperadoValido)
    {
        var validador = new ListarBecasValidator();

        var resultado = validador.Validate(new ListarBecasQuery(Pagina: pagina, TamanoPagina: tamanoPagina));

        resultado.IsValid.Should().Be(esperadoValido);
    }

    [Theory]
    [InlineData("PENDIENTE_RESPUESTA", true)]
    [InlineData("  aceptada  ", true)]
    [InlineData("RECHAZADA_POR_POSTULANTE", true)]
    [InlineData("ESTADO_INEXISTENTE", false)]
    [InlineData(null, true)]
    [InlineData("   ", true)]
    public void ListarOfertasValidator_CuandoEvaluaEstado_ValidaCodigoEnum(
        string? estado,
        bool esperadoValido)
    {
        var validador = new ListarOfertasValidator();

        var resultado = validador.Validate(new ListarOfertasQuery(Estado: estado));

        resultado.IsValid.Should().Be(esperadoValido);
    }

    [Theory]
    [InlineData("ACTIVA", "EN_REVISION", true)]
    [InlineData("  otorgada ", "  aprobado ", true)]
    [InlineData("INVALIDA", null, false)]
    [InlineData(null, "INVALIDO", false)]
    public void ListarBecasValidator_CuandoEvaluaEstados_ValidaCodigosEnum(
        string? estado,
        string? estadoCompromiso,
        bool esperadoValido)
    {
        var validador = new ListarBecasValidator();

        var resultado = validador.Validate(new ListarBecasQuery(Estado: estado, EstadoCompromiso: estadoCompromiso));

        resultado.IsValid.Should().Be(esperadoValido);
    }

    [Fact]
    public void ListarOfertasValidator_CuandoIdentificadoresSonVacios_Rechaza()
    {
        var validador = new ListarOfertasValidator();

        var resultado = validador.Validate(new ListarOfertasQuery(
            ProgramaBecaId: Guid.Empty,
            PeriodoAcademicoId: Guid.Empty,
            PostulanteEstudianteId: Guid.Empty));

        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().HaveCount(3);
    }

    [Fact]
    public void ListarBecasValidator_CuandoIdentificadoresSonVaciosOBusquedaExcedeMaximo_Rechaza()
    {
        var validador = new ListarBecasValidator();

        var resultado = validador.Validate(new ListarBecasQuery(
            Busqueda: new string('A', 101),
            ProgramaBecaId: Guid.Empty,
            PeriodoAcademicoId: Guid.Empty,
            PostulanteEstudianteId: Guid.Empty));

        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().HaveCount(4);
    }

    [Fact]
    public async Task ListarOfertasHandler_CuandoRecibeFiltrosYAlcance_NormalizaYReenviaCancellationToken()
    {
        using var cts = new CancellationTokenSource();
        var item = new OfertaResumenDto(
            _ofertaId,
            _becaId,
            "BECA-2026-0001",
            _postulacionId,
            _postulanteId,
            "V-25251772",
            _programaId,
            "Beca Excelencia",
            _periodoId,
            "PENDIENTE_RESPUESTA",
            1200m,
            9600m,
            8,
            new CondicionesPermanenciaDto(16m, 4, 1, 20, "SUSPENSION"),
            "local://cartas/oferta-1.pdf",
            _fechaBase,
            _fechaBase.AddDays(15),
            null,
            null);

        var consultas = new ConsultasBecaFalsas
        {
            OfertasPaginadas = new PaginadoDto<OfertaResumenDto>([item], 2, 15, 16)
        };
        var handler = new ListarOfertasHandler(consultas);

        var resultado = await handler.HandleAsync(
            new ListarOfertasQuery(
                Busqueda: "  BECA-2026  ",
                ProgramaBecaId: _programaId,
                PeriodoAcademicoId: _periodoId,
                Estado: "  pendiente_respuesta ",
                PostulanteEstudianteId: _postulanteId,
                ProgramasPermitidos: [_programaId],
                Pagina: 2,
                TamanoPagina: 15),
            cts.Token);

        resultado.TotalRegistros.Should().Be(16);
        resultado.Items.Should().ContainSingle(o => o.OfertaId == _ofertaId);
        consultas.CancellationTokenRecibido.Should().Be(cts.Token);
        consultas.FiltroOfertasRecibido.Should().NotBeNull();
        consultas.FiltroOfertasRecibido!.Busqueda.Should().Be("BECA-2026");
        consultas.FiltroOfertasRecibido.Estado.Should().Be(EstadoOferta.PendienteRespuesta);
        consultas.FiltroOfertasRecibido.PostulanteEstudianteId.Should().Be(_postulanteId);
        consultas.FiltroOfertasRecibido.ProgramasPermitidos.Should().Equal(_programaId);
        consultas.FiltroOfertasRecibido.Pagina.Should().Be(2);
        consultas.FiltroOfertasRecibido.TamanoPagina.Should().Be(15);
    }

    [Fact]
    public async Task ListarBecasHandler_CuandoBusquedaEsEspacios_NormalizaANullYParseaEnums()
    {
        using var cts = new CancellationTokenSource();
        var item = new BecaResumenDto(
            _becaId,
            "BECA-2026-0002",
            _postulanteId,
            "V-25251772",
            _postulacionId,
            _programaId,
            "Beca Excelencia",
            _periodoId,
            1,
            8,
            "ACTIVA",
            "TOTAL",
            100m,
            1500m,
            0m,
            true,
            false,
            null,
            null,
            false,
            _fechaOtorgamiento,
            _fechaOtorgamiento.AddDays(3),
            null);

        var consultas = new ConsultasBecaFalsas
        {
            BecasPaginadas = new PaginadoDto<BecaResumenDto>([item], 1, 10, 1)
        };
        var handler = new ListarBecasHandler(consultas);

        var resultado = await handler.HandleAsync(
            new ListarBecasQuery(
                Busqueda: "   ",
                Estado: "activa",
                EstadoCompromiso: "en_revision",
                ProgramasPermitidos: [_programaId]),
            cts.Token);

        resultado.TotalRegistros.Should().Be(1);
        resultado.Items.Should().ContainSingle(b => b.BecaId == _becaId);
        consultas.CancellationTokenRecibido.Should().Be(cts.Token);
        consultas.FiltroBecasRecibido.Should().NotBeNull();
        consultas.FiltroBecasRecibido!.Busqueda.Should().BeNull();
        consultas.FiltroBecasRecibido.Estado.Should().Be(EstadoBeca.Activa);
        consultas.FiltroBecasRecibido.EstadoCompromiso.Should().Be(EstadoCompromiso.EnRevision);
        consultas.FiltroBecasRecibido.ProgramasPermitidos.Should().Equal(_programaId);
    }

    [Fact]
    public void RegistroAplicacion_CuandoAgregaAplicacion_RegistraHandlersYValidadoresDeListados()
    {
        var servicios = new ServiceCollection();
        servicios.AgregarAplicacion();

        servicios.Should().Contain(d =>
            d.ServiceType == typeof(IQueryHandler<ListarOfertasQuery, PaginadoDto<OfertaResumenDto>>)
            && d.ImplementationType == typeof(ListarOfertasHandler));
        servicios.Should().Contain(d =>
            d.ServiceType == typeof(IQueryHandler<ListarBecasQuery, PaginadoDto<BecaResumenDto>>)
            && d.ImplementationType == typeof(ListarBecasHandler));
        servicios.Should().Contain(d =>
            d.ServiceType == typeof(IValidator<ListarOfertasQuery>)
            && d.ImplementationType == typeof(ListarOfertasValidator));
        servicios.Should().Contain(d =>
            d.ServiceType == typeof(IValidator<ListarBecasQuery>)
            && d.ImplementationType == typeof(ListarBecasValidator));
    }
}
