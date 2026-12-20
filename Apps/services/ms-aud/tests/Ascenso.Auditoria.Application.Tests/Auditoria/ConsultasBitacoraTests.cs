using Ascenso.Auditoria.Application.Auditoria.Consultas.ObtenerRegistrosAuditoria;
using Ascenso.Auditoria.Application.Auditoria.Consultas.VerificarIntegridadCadena;
using Ascenso.Auditoria.Application.Auditoria.Puertos;
using Ascenso.Auditoria.Application.Comun;
using Ascenso.Auditoria.Domain.Auditoria.Agregados;
using Ascenso.Auditoria.Domain.Auditoria.Enums;
using Ascenso.Auditoria.Domain.Auditoria.ObjetosValor;
using NSubstitute;

namespace Ascenso.Auditoria.Application.Tests.Auditoria;

public sealed class ConsultasBitacoraTests
{
    private static readonly DateTimeOffset _ahora = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

    private readonly IRegistroAuditoriaLectura _lectura = Substitute.For<IRegistroAuditoriaLectura>();

    [Theory]
    [InlineData(0, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    public async Task Debe_RechazarLaBusqueda_Cuando_LaPaginacionEsInvalida(int pagina, int tamano)
    {
        var handler = new ObtenerRegistrosAuditoriaQueryHandler(_lectura);

        await Assert.ThrowsAsync<ConsultaInvalidaException>(
            () => handler.HandleAsync(new ObtenerRegistrosAuditoriaQuery(Pagina: pagina, TamanoPagina: tamano)));
    }

    [Fact]
    public async Task Debe_RechazarLaBusqueda_Cuando_ElRangoDeFechasEstaInvertido()
    {
        var handler = new ObtenerRegistrosAuditoriaQueryHandler(_lectura);

        await Assert.ThrowsAsync<ConsultaInvalidaException>(
            () => handler.HandleAsync(new ObtenerRegistrosAuditoriaQuery(Desde: _ahora, Hasta: _ahora.AddDays(-1))));
    }

    [Fact]
    public async Task Debe_DelegarLosFiltrosEnUtc_Cuando_LaBusquedaEsValida()
    {
        var handler = new ObtenerRegistrosAuditoriaQueryHandler(_lectura);
        var autor = Guid.NewGuid();
        var desde = new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.FromHours(-4));

        await handler.HandleAsync(new ObtenerRegistrosAuditoriaQuery(Desde: desde, UsuarioAutorId: autor, Pagina: 2, TamanoPagina: 10));

        await _lectura.Received(1).BuscarAsync(
            Arg.Is<FiltroRegistrosAuditoria>(f => f.UsuarioAutorId == autor && f.Desde == desde.ToUniversalTime() && f.Desde!.Value.Offset == TimeSpan.Zero),
            2,
            10,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Debe_RecorrerLaCadenaPorTramos_Cuando_HayMasRegistrosQueElTamanoDelTramo()
    {
        var cadena = CrearCadena(VerificarIntegridadCadenaQueryHandler.TamanoTramo + 3);
        _lectura.ObtenerTramoAsync(Arg.Any<long>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(llamada =>
            {
                var desde = llamada.ArgAt<long>(0);
                var cantidad = llamada.ArgAt<int>(1);
                return (IReadOnlyList<RegistroAuditoria>)cadena.Where(r => r.Secuencia >= desde).Take(cantidad).ToList();
            });
        var handler = new VerificarIntegridadCadenaQueryHandler(_lectura, new RelojFijo(_ahora));

        var resultado = await handler.HandleAsync(new VerificarIntegridadCadenaQuery());

        Assert.True(resultado.EsIntegra);
        Assert.Equal(cadena.Count, resultado.RegistrosVerificados);
        Assert.Equal(_ahora, resultado.FechaVerificacion);
        await _lectura.Received(2).ObtenerTramoAsync(Arg.Any<long>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Debe_InformarCadenaIntegraYVacia_Cuando_NoHayRegistros()
    {
        _lectura.ObtenerTramoAsync(Arg.Any<long>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(Array.Empty<RegistroAuditoria>());
        var handler = new VerificarIntegridadCadenaQueryHandler(_lectura, new RelojFijo(_ahora));

        var resultado = await handler.HandleAsync(new VerificarIntegridadCadenaQuery());

        Assert.True(resultado.EsIntegra);
        Assert.Equal(0, resultado.RegistrosVerificados);
    }

    private static List<RegistroAuditoria> CrearCadena(int cantidad)
    {
        var cadena = new List<RegistroAuditoria>();
        RegistroAuditoria? anterior = null;
        for (var i = 0; i < cantidad; i++)
        {
            var datos = new DatosDecisionAuditada(
                Guid.NewGuid(),
                Guid.NewGuid(),
                "ms-bec",
                _ahora.AddMinutes(-cantidad + i),
                Guid.NewGuid(),
                "COORDINADOR_PROGRAMA",
                "Coordinador de Prueba",
                TipoAccionAuditoria.Aprobacion,
                "Postulacion",
                Guid.NewGuid(),
                "EN_EVALUACION",
                "OTORGADA",
                "Puntaje dentro de la línea de corte.");
            anterior = RegistroAuditoria.Registrar(datos, anterior, _ahora);
            cadena.Add(anterior);
        }

        return cadena;
    }

    private sealed class RelojFijo(DateTimeOffset ahora) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => ahora;
    }
}
