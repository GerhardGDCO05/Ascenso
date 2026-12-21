using Ascenso.Auditoria.Application.Comun;
using Ascenso.Auditoria.Application.Consentimientos.Comandos.OtorgarConsentimiento;
using Ascenso.Auditoria.Application.Consentimientos.Comandos.RevocarConsentimiento;
using Ascenso.Auditoria.Application.Consentimientos.Consultas;
using Ascenso.Auditoria.Application.Historial.Consultas;
using Ascenso.Auditoria.Application.Historial.Puertos;
using Ascenso.Auditoria.Application.Reportes.Consultas.ObtenerReporteImpactoDonante;
using Ascenso.Auditoria.Application.Reportes.Puertos;
using Ascenso.Auditoria.Domain.Consentimientos.Agregados;
using Ascenso.Auditoria.Domain.Excepciones;
using Ascenso.Auditoria.Domain.Interfaces;
using Ascenso.Auditoria.Domain.Reportes.ObjetosValor;
using NSubstitute;

namespace Ascenso.Auditoria.Application.Tests.Consentimientos;

public sealed class ConsentimientoHandlersTests
{
    private static readonly DateTimeOffset _ahora = new(2026, 12, 21, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid _postulante = Guid.NewGuid();
    private static readonly Guid _usuario = Guid.NewGuid();
    private static readonly Guid _beca = Guid.NewGuid();
    private static readonly Guid _donante = Guid.NewGuid();

    private readonly IConsentimientoDatosBecarioRepository _repositorio = Substitute.For<IConsentimientoDatosBecarioRepository>();
    private readonly IHistorialBecarioLectura _historial = Substitute.For<IHistorialBecarioLectura>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly RelojFijo _reloj = new(_ahora);

    public ConsentimientoHandlersTests()
    {
        _unitOfWork.EjecutarEnTransaccionAsync(Arg.Any<Func<CancellationToken, Task>>(), Arg.Any<CancellationToken>())
            .Returns(llamada => llamada.Arg<Func<CancellationToken, Task>>()(CancellationToken.None));
        _historial.ObtenerEstadosBecasAsync(_postulante, Arg.Any<CancellationToken>())
            .Returns([new EstadoBecaDto(_postulante, _beca, _beca, Guid.NewGuid(), Guid.NewGuid(), "ACTIVA", _ahora)]);
    }

    [Fact]
    public async Task Debe_RegistrarElConsentimiento_Cuando_LaBecaEsDelBecario()
    {
        var id = await Otorgar().HandleAsync(Comando(_beca));

        await _repositorio.Received(1).AgregarAsync(
            Arg.Is<ConsentimientoDatosBecario>(c => c.Id == id && c.BecaId == _beca && c.DonanteId == _donante && c.FechaConsentimiento == _ahora),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Debe_Rechazar_Cuando_LaBecaEsDeOtraPersona()
    {
        await Assert.ThrowsAsync<ConsentimientoAjenoException>(() => Otorgar().HandleAsync(Comando(Guid.NewGuid())));

        await _repositorio.DidNotReceive().AgregarAsync(Arg.Any<ConsentimientoDatosBecario>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Debe_Rechazar_Cuando_YaHayUnConsentimientoVigente()
    {
        _repositorio.ExisteVigenteAsync(_beca, _donante, Arg.Any<CancellationToken>()).Returns(true);

        await Assert.ThrowsAsync<ConsentimientoDuplicadoException>(() => Otorgar().HandleAsync(Comando(_beca)));
    }

    [Fact]
    public async Task Debe_RevocarElConsentimiento_Cuando_ElTitularLoPide()
    {
        var consentimiento = ConsentimientoDatosBecario.Otorgar(_postulante, _beca, _donante, "alcance", _usuario, _ahora.AddDays(-1));
        _repositorio.ObtenerPorIdAsync(consentimiento.Id, Arg.Any<CancellationToken>()).Returns(consentimiento);

        await new RevocarConsentimientoCommandHandler(_repositorio, _unitOfWork, _reloj)
            .HandleAsync(new RevocarConsentimientoCommand(consentimiento.Id, _postulante, _usuario));

        Assert.False(consentimiento.EstaVigente);
        Assert.Equal(_ahora, consentimiento.FechaRevocacion);
    }

    [Fact]
    public async Task Debe_Responder404_Cuando_ElConsentimientoNoExiste()
    {
        await Assert.ThrowsAsync<ConsentimientoNoEncontradoException>(() => new RevocarConsentimientoCommandHandler(_repositorio, _unitOfWork, _reloj)
            .HandleAsync(new RevocarConsentimientoCommand(Guid.NewGuid(), _postulante, _usuario)));
    }

    [Fact]
    public async Task Debe_ListarDelMasRecienteAlMasAntiguo_Cuando_ElBecarioConsultaSusConsentimientos()
    {
        var antiguo = ConsentimientoDatosBecario.Otorgar(_postulante, _beca, _donante, "uno", _usuario, _ahora.AddDays(-2));
        var reciente = ConsentimientoDatosBecario.Otorgar(_postulante, _beca, Guid.NewGuid(), "dos", _usuario, _ahora);
        _repositorio.ListarPorPostulanteAsync(_postulante, Arg.Any<CancellationToken>()).Returns([antiguo, reciente]);

        var lista = await new ObtenerMisConsentimientosQueryHandler(_repositorio).HandleAsync(new ObtenerMisConsentimientosQuery(_postulante));

        Assert.Equal([reciente.Id, antiguo.Id], lista.Select(c => c.Id));
        Assert.All(lista, c => Assert.True(c.Vigente));
    }

    [Fact]
    public async Task Debe_GenerarElReporteConLosConsentimientosDelDonante_Cuando_SeConsultaElImpacto()
    {
        var lectura = Substitute.For<IImpactoDonanteLectura>();
        lectura.ObtenerDatosAsync(_donante, null, null, Arg.Any<CancellationToken>())
            .Returns(new DatosImpactoDonante(_donante, [], [], [], [new BecaFinanciada(_beca, Guid.NewGuid(), null, null, "RANGO_1", 18m, true)]));
        _repositorio.ObtenerBecasConConsentimientoVigenteAsync(_donante, Arg.Any<CancellationToken>()).Returns(new HashSet<Guid> { _beca });

        var reporte = await new ObtenerReporteImpactoDonanteQueryHandler(lectura, _repositorio, _reloj)
            .HandleAsync(new ObtenerReporteImpactoDonanteQuery(_donante));

        Assert.Equal(_beca, Assert.Single(reporte.CasosIndividuales).BecaId);
        Assert.Equal(_ahora, reporte.FechaCorte);
    }

    [Fact]
    public async Task Debe_Rechazar_Cuando_NoSeIndicaElDonante()
    {
        await Assert.ThrowsAsync<ConsultaInvalidaException>(() => new ObtenerReporteImpactoDonanteQueryHandler(
            Substitute.For<IImpactoDonanteLectura>(), _repositorio, _reloj).HandleAsync(new ObtenerReporteImpactoDonanteQuery(Guid.Empty)));
    }

    private OtorgarConsentimientoCommandHandler Otorgar() => new(_repositorio, _historial, _unitOfWork, _reloj);

    private static OtorgarConsentimientoCommand Comando(Guid beca) => new(_postulante, _usuario, beca, _donante, "Mostrar mi caso");

    private sealed class RelojFijo(DateTimeOffset ahora) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => ahora;
    }
}
