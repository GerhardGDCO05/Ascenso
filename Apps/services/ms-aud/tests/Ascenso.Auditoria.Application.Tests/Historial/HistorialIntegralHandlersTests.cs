using Ascenso.Auditoria.Application.Comun;
using Ascenso.Auditoria.Application.Historial.Consultas;
using Ascenso.Auditoria.Application.Historial.Consultas.BuscarBecarios;
using Ascenso.Auditoria.Application.Historial.Consultas.ObtenerHistorialIntegral;
using Ascenso.Auditoria.Application.Historial.Puertos;
using Ascenso.Auditoria.Domain.Historial.Agregados;
using Ascenso.Auditoria.Domain.Interfaces;
using NSubstitute;

namespace Ascenso.Auditoria.Application.Tests.Historial;

public sealed class HistorialIntegralHandlersTests
{
    private static readonly DateTimeOffset _ahora = new(2026, 12, 20, 18, 0, 0, TimeSpan.Zero);

    private readonly IHistorialBecarioLectura _lectura = Substitute.For<IHistorialBecarioLectura>();
    private readonly IRegistroAccesoConsultaRepository _accesos = Substitute.For<IRegistroAccesoConsultaRepository>();
    private readonly UnidadDeTrabajoEnMemoria _unidadDeTrabajo = new();
    private readonly Guid _consultor = Guid.NewGuid();

    public HistorialIntegralHandlersTests()
    {
        _lectura.ObtenerPorPostulanteAsync(Arg.Any<Guid>(), Arg.Any<Guid?>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(new PaginaResultado<HechoHistorialDto>([], 1, 50, 0));
    }

    [Fact]
    public async Task Debe_AlertarDobleBeneficioYRegistrarLaConsulta_Cuando_LaPersonaTieneDosBecasActivasEnUnPeriodo()
    {
        var postulante = Guid.NewGuid();
        var periodo = Guid.NewGuid();
        _lectura.ObtenerEstadosBecasAsync(postulante, Arg.Any<CancellationToken>()).Returns(
        [
            Beca(postulante, periodo, "ACTIVA"),
            Beca(postulante, periodo, "ACTIVA"),
            Beca(postulante, Guid.NewGuid(), "CONCLUIDA"),
        ]);

        var ficha = await CrearHandlerFicha().HandleAsync(
            new ObtenerHistorialIntegralQuery(postulante, _consultor, ["COORDINADOR_PROGRAMA"]));

        Assert.True(ficha.TieneConflictoDobleBeneficio);
        var alerta = Assert.Single(ficha.AlertasDobleBeneficio);
        Assert.Equal(periodo, alerta.PeriodoAcademicoId);
        Assert.Equal(3, ficha.Becas.Count);
        Assert.Equal(1, _unidadDeTrabajo.Transacciones);
        await _accesos.Received(1).AgregarAsync(
            Arg.Is<RegistroAccesoConsulta>(r =>
                r.UsuarioAutorId == _consultor
                && r.PostulanteConsultadoId == postulante
                && r.RolesConsultor == "COORDINADOR_PROGRAMA"
                && r.FechaCreacion == _ahora),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Debe_FiltrarLosHechosPorPeriodo_Cuando_SeSeleccionaUnPeriodoHistorico()
    {
        var postulante = Guid.NewGuid();
        var periodo = Guid.NewGuid();
        _lectura.ObtenerEstadosBecasAsync(postulante, Arg.Any<CancellationToken>()).Returns([]);

        var ficha = await CrearHandlerFicha().HandleAsync(
            new ObtenerHistorialIntegralQuery(postulante, _consultor, ["DIRECCION"], periodo, 2, 10));

        Assert.False(ficha.TieneConflictoDobleBeneficio);
        await _lectura.Received(1).ObtenerPorPostulanteAsync(postulante, periodo, 2, 10, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Debe_RechazarSinRegistrarAcceso_Cuando_LaPaginacionEsInvalida()
    {
        await Assert.ThrowsAsync<ConsultaInvalidaException>(() => CrearHandlerFicha().HandleAsync(
            new ObtenerHistorialIntegralQuery(Guid.NewGuid(), _consultor, [], Pagina: 0)));

        await _accesos.DidNotReceive().AgregarAsync(Arg.Any<RegistroAccesoConsulta>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Debe_Rechazar_Cuando_NoSeIdentificaAlConsultor()
    {
        await Assert.ThrowsAsync<ConsultaInvalidaException>(() => CrearHandlerFicha().HandleAsync(
            new ObtenerHistorialIntegralQuery(Guid.NewGuid(), Guid.Empty, [])));
    }

    [Fact]
    public async Task Debe_BuscarPorProgramaYRegistrarLaConsulta_Cuando_SeIndicaElPrograma()
    {
        var programa = Guid.NewGuid();
        var esperado = new PaginaResultado<EstadoBecaDto>([], 1, 20, 0);
        _lectura.BuscarBecasAsync(programa, null, 1, 20, Arg.Any<CancellationToken>()).Returns(esperado);
        var handler = new BuscarBecariosQueryHandler(_lectura, _accesos, _unidadDeTrabajo, new RelojFijo(_ahora));

        var pagina = await handler.HandleAsync(new BuscarBecariosQuery(programa, null, _consultor, ["ADMIN_FINANCIERO"]));

        Assert.Same(esperado, pagina);
        await _accesos.Received(1).AgregarAsync(
            Arg.Is<RegistroAccesoConsulta>(r => r.PostulanteConsultadoId == null && r.Filtros.Contains(programa.ToString())),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Debe_Rechazar_Cuando_NoSeIndicaProgramaNiPeriodo()
    {
        var handler = new BuscarBecariosQueryHandler(_lectura, _accesos, _unidadDeTrabajo, new RelojFijo(_ahora));

        await Assert.ThrowsAsync<ConsultaInvalidaException>(
            () => handler.HandleAsync(new BuscarBecariosQuery(null, null, _consultor, [])));
    }

    private ObtenerHistorialIntegralQueryHandler CrearHandlerFicha()
        => new(_lectura, _accesos, _unidadDeTrabajo, new RelojFijo(_ahora));

    private static EstadoBecaDto Beca(Guid postulante, Guid periodo, string estado)
        => new(postulante, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), periodo, estado, _ahora.AddDays(-10));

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
