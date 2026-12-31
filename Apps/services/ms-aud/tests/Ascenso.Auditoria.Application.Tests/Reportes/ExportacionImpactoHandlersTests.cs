using System.Security.Cryptography;
using Ascenso.Auditoria.Application.Reportes.Comandos.ExportarReporteImpacto;
using Ascenso.Auditoria.Application.Reportes.Consultas.ObtenerExportacion;
using Ascenso.Auditoria.Application.Reportes.Consultas.ObtenerReporteImpactoDonante;
using Ascenso.Auditoria.Application.Reportes.Puertos;
using Ascenso.Auditoria.Domain.Comun;
using Ascenso.Auditoria.Domain.Excepciones;
using Ascenso.Auditoria.Domain.Interfaces;
using Ascenso.Auditoria.Domain.Reportes.Agregados;
using Ascenso.Auditoria.Domain.Reportes.Enums;
using Ascenso.Auditoria.Domain.Reportes.ObjetosValor;
using NSubstitute;

namespace Ascenso.Auditoria.Application.Tests.Reportes;

public sealed class ExportacionImpactoHandlersTests
{
    private static readonly DateTimeOffset _ahora = new(2026, 12, 21, 15, 0, 0, TimeSpan.Zero);
    private static readonly Guid _donante = Guid.NewGuid();
    private static readonly byte[] _archivo = [1, 2, 3, 4];

    private readonly IImpactoDonanteLectura _lectura = Substitute.For<IImpactoDonanteLectura>();
    private readonly IConsentimientoDatosBecarioRepository _consentimientos = Substitute.For<IConsentimientoDatosBecarioRepository>();
    private readonly IGeneradorDocumentoImpacto _generador = Substitute.For<IGeneradorDocumentoImpacto>();
    private readonly IExportacionReporteRepository _repositorio = Substitute.For<IExportacionReporteRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly RelojFijo _reloj = new(_ahora);

    public ExportacionImpactoHandlersTests()
    {
        _unitOfWork.EjecutarEnTransaccionAsync(Arg.Any<Func<CancellationToken, Task>>(), Arg.Any<CancellationToken>())
            .Returns(llamada => llamada.Arg<Func<CancellationToken, Task>>()(CancellationToken.None));
        _lectura.ObtenerDatosAsync(_donante, Arg.Any<Guid?>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(new DatosImpactoDonante(_donante, [], [], [], [new BecaFinanciada(Guid.NewGuid(), Guid.NewGuid(), null, null, null, null, true)]));
        _consentimientos.ObtenerBecasConConsentimientoVigenteAsync(_donante, Arg.Any<CancellationToken>()).Returns(new HashSet<Guid>());
        _generador.Generar(Arg.Any<ReporteImpactoDonante>(), Arg.Any<SelloInstitucional>(), Arg.Any<FormatoExportacion>()).Returns(_archivo);
    }

    [Fact]
    public async Task Debe_DevolverElArchivoYRegistrarSuHuella_Cuando_SeExportaEnPdf()
    {
        var usuario = Guid.NewGuid();
        var periodo = Guid.NewGuid();

        var archivo = await Handler().HandleAsync(new ExportarReporteImpactoCommand(_donante, FormatoExportacion.Pdf, usuario, periodo));

        var hash = Convert.ToHexStringLower(SHA256.HashData(_archivo));
        Assert.Equal(hash, archivo.HashSha256);
        Assert.Equal("application/pdf", archivo.TipoMime);
        Assert.Equal($"impacto-{ReferenciaPublica.Donante(_donante).ToLowerInvariant()}-20261221.pdf", archivo.NombreArchivo);
        _generador.Received(1).Generar(
            Arg.Is<ReporteImpactoDonante>(r => r.FechaCorte == _ahora && r.NumeroBecariosFinanciados == 1),
            Arg.Is<SelloInstitucional>(s => s.CodigoVerificacion == archivo.ExportacionId && s.PeriodoAcademicoId == periodo),
            FormatoExportacion.Pdf);
        await _repositorio.Received(1).AgregarAsync(
            Arg.Is<ExportacionReporteImpacto>(e => e.Id == archivo.ExportacionId && e.HashSha256 == hash && e.UsuarioAutorId == usuario && e.TamanioBytes == 4),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Debe_Responder404_Cuando_ElCodigoDeVerificacionNoExiste()
    {
        await Assert.ThrowsAsync<ExportacionNoEncontradaException>(
            () => new ObtenerExportacionQueryHandler(_repositorio).HandleAsync(new ObtenerExportacionQuery(Guid.NewGuid())));
    }

    [Fact]
    public async Task Debe_DevolverLaConstancia_Cuando_ElCodigoExiste()
    {
        var exportacion = ExportacionReporteImpacto.Registrar(
            Guid.NewGuid(), Guid.NewGuid(), _donante, null, null, FormatoExportacion.Excel, _ahora, new string('b', 64), 10, 2, true, _ahora);
        _repositorio.ObtenerPorIdAsync(exportacion.Id, Arg.Any<CancellationToken>()).Returns(exportacion);

        var dto = await new ObtenerExportacionQueryHandler(_repositorio).HandleAsync(new ObtenerExportacionQuery(exportacion.Id));

        Assert.Equal("XLSX", dto.Formato);
        Assert.True(dto.SelloInstitucionalIncluido);
        Assert.True(dto.IncluyeCasosIndividuales);
    }

    private ExportarReporteImpactoCommandHandler Handler()
        => new(new ObtenerReporteImpactoDonanteQueryHandler(_lectura, _consentimientos, _reloj), _generador, _repositorio, _unitOfWork, _reloj);

    private sealed class RelojFijo(DateTimeOffset ahora) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => ahora;
    }
}
