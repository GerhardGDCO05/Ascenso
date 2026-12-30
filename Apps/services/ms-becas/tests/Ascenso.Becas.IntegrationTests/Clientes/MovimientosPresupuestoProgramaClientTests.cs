using System.Text.Json;
using Ascenso.Becas.Application.Correlacion;
using Ascenso.Becas.Application.Excepciones;
using Ascenso.Becas.Application.Otorgamiento.Puertos;
using Ascenso.Becas.Infrastructure.Adapters.Clientes;
using FluentAssertions;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace Ascenso.Becas.IntegrationTests.Clientes;

[Collection(nameof(ColeccionWireMock))]
public sealed class MovimientosPresupuestoProgramaClientTests
{
    private static readonly string[] _camposMovimiento =
        ["becaId", "periodoAcademicoId", "referenciaId", "monto", "tipoMovimiento"];

    [Fact]
    public async Task RechazaOperacionMientrasElContratoNoEsteConfirmado()
    {
        using var clienteHttp = new HttpClient { BaseAddress = new Uri("http://localhost/") };
        var cliente = new MovimientosPresupuestoProgramaClient(clienteHttp,
            new CorrelacionFija(), false);

        var accion = () => cliente.RegistrarAsync(CrearMovimiento());

        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    [Theory]
    [InlineData(TipoMovimientoPresupuestoPrograma.DesembolsoConfirmado, "DESEMBOLSO_CONFIRMADO")]
    [InlineData(TipoMovimientoPresupuestoPrograma.Revocacion, "REVOCACION")]
    public async Task PublicaMovimientoConClaveEstableYExigeAcuseCoincidente(
        TipoMovimientoPresupuestoPrograma tipo, string codigo)
    {
        using var servidor = WireMockServer.Start();
        var movimiento = CrearMovimiento();
        if (tipo == TipoMovimientoPresupuestoPrograma.Revocacion)
            movimiento = movimiento with
            {
                Tipo = tipo,
                ReferenciaId = movimiento.BecaId,
                ClaveIdempotencia = $"revocacion-{movimiento.BecaId:N}-7"
            };
        servidor.Given(Request.Create()
                .WithPath($"/internal/v1/programas/{movimiento.ProgramaBecaId}/movimientos-presupuesto")
                .UsingPost())
            .RespondWith(Response.Create().WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(JsonSerializer.Serialize(new
                {
                    movimientoId = Guid.CreateVersion7(),
                    movimiento.ReferenciaId,
                    movimiento.ClaveIdempotencia,
                    estado = "REGISTRADO",
                    huellaPayload = HuellaMovimientoPresupuesto.Calcular(movimiento)
                })));

        using var clienteHttp = CrearHttp(servidor.Url);
        var cliente = new MovimientosPresupuestoProgramaClient(clienteHttp,
            new CorrelacionFija(), true);

        await cliente.RegistrarAsync(movimiento);
        await cliente.RegistrarAsync(movimiento);

        servidor.LogEntries.Should().HaveCount(2);
        foreach (var entrada in servidor.LogEntries)
        {
            var peticion = entrada.RequestMessage!;
            peticion.Headers!["Idempotency-Key"]!.Single()
                .Should().Be(movimiento.ClaveIdempotencia);
            peticion.Headers[CorrelacionConstantes.Encabezado]!.Single()
                .Should().Be("correlacion-movimiento");
            using var cuerpo = JsonDocument.Parse(peticion.Body!);
            cuerpo.RootElement.GetProperty("becaId").GetGuid().Should().Be(movimiento.BecaId);
            cuerpo.RootElement.GetProperty("periodoAcademicoId").GetGuid().Should().Be(movimiento.PeriodoAcademicoId);
            cuerpo.RootElement.GetProperty("referenciaId").GetGuid().Should().Be(movimiento.ReferenciaId);
            cuerpo.RootElement.GetProperty("monto").GetDecimal().Should().Be(movimiento.Monto);
            cuerpo.RootElement.GetProperty("tipoMovimiento").GetString().Should().Be(codigo);
            cuerpo.RootElement.EnumerateObject().Select(campo => campo.Name).Should().BeEquivalentTo(
                _camposMovimiento);
        }
    }

    [Theory]
    [InlineData(204, "")]
    [InlineData(200, "")]
    [InlineData(200, "{}")]
    [InlineData(200, "no es json")]
    [InlineData(503, "{}")]
    public async Task FallaCerradoSinAcusePositivo(int estado, string cuerpo)
    {
        using var servidor = WireMockServer.Start();
        servidor.Given(Request.Create().UsingPost())
            .RespondWith(Response.Create().WithStatusCode(estado).WithBody(cuerpo));
        using var clienteHttp = CrearHttp(servidor.Url);
        var cliente = new MovimientosPresupuestoProgramaClient(clienteHttp,
            new CorrelacionFija(), true);

        var accion = () => cliente.RegistrarAsync(CrearMovimiento());

        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    [Fact]
    public async Task RechazaAcuseDeOtraClaveDeIdempotencia()
    {
        using var servidor = WireMockServer.Start();
        var movimiento = CrearMovimiento();
        servidor.Given(Request.Create().UsingPost())
            .RespondWith(Response.Create().WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(JsonSerializer.Serialize(new
                {
                    movimientoId = Guid.CreateVersion7(),
                    movimiento.ReferenciaId,
                    claveIdempotencia = "otra-operacion",
                    estado = "REGISTRADO"
                })));
        using var clienteHttp = CrearHttp(servidor.Url);
        var cliente = new MovimientosPresupuestoProgramaClient(clienteHttp,
            new CorrelacionFija(), true);

        var accion = () => cliente.RegistrarAsync(movimiento);

        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    [Fact]
    public async Task RechazaAcuseConHuellaDePayloadDiferente()
    {
        using var servidor = WireMockServer.Start();
        var movimiento = CrearMovimiento();
        servidor.Given(Request.Create().UsingPost())
            .RespondWith(Response.Create().WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(JsonSerializer.Serialize(new
                {
                    movimientoId = Guid.CreateVersion7(),
                    movimiento.ReferenciaId,
                    movimiento.ClaveIdempotencia,
                    estado = "REGISTRADO",
                    huellaPayload = new string('0', 64)
                })));
        using var clienteHttp = CrearHttp(servidor.Url);
        var cliente = new MovimientosPresupuestoProgramaClient(clienteHttp,
            new CorrelacionFija(), true);

        var accion = () => cliente.RegistrarAsync(movimiento);

        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    [Fact]
    public async Task RechazaClaveReutilizadaConPayloadDiferente()
    {
        using var servidor = WireMockServer.Start();
        servidor.Given(Request.Create().UsingPost())
            .RespondWith(Response.Create().WithStatusCode(409)
                .WithHeader("Content-Type", "application/problem+json")
                .WithBody("{\"code\":\"IDEMPOTENCY_KEY_PAYLOAD_MISMATCH\"}"));
        using var clienteHttp = CrearHttp(servidor.Url);
        var cliente = new MovimientosPresupuestoProgramaClient(clienteHttp,
            new CorrelacionFija(), true);

        var accion = () => cliente.RegistrarAsync(CrearMovimiento());

        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
        servidor.LogEntries.Should().ContainSingle();
    }

    [Fact]
    public async Task ConciliaMovimientoAceptadoTrasRespuestaPerdida()
    {
        using var servidor = WireMockServer.Start();
        var movimiento = CrearMovimiento();
        var movimientoId = Guid.CreateVersion7();
        const string huellaConfirmada = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
        servidor.Given(Request.Create()
                .WithPath($"/internal/v1/programas/{movimiento.ProgramaBecaId}/movimientos-presupuesto/por-clave/{movimiento.ClaveIdempotencia}")
                .UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(JsonSerializer.Serialize(new
                {
                    movimientoId,
                    referenciaId = movimiento.ReferenciaId,
                    movimiento.ClaveIdempotencia,
                    estado = "REGISTRADO",
                    huellaPayload = huellaConfirmada
                })));
        using var clienteHttp = CrearHttp(servidor.Url);
        var cliente = new MovimientosPresupuestoProgramaClient(clienteHttp,
            new CorrelacionFija(), true);

        var resultado = await cliente.ConsultarAsync(movimiento.ProgramaBecaId,
            movimiento.ClaveIdempotencia);

        resultado.Should().NotBeNull();
        resultado!.MovimientoId.Should().Be(movimientoId);
        resultado.ReferenciaId.Should().Be(movimiento.ReferenciaId);
        resultado.ClaveIdempotencia.Should().Be(movimiento.ClaveIdempotencia);
        resultado.Estado.Should().Be("REGISTRADO");
        resultado.HuellaPayload.Should().Be(huellaConfirmada);
    }

    [Fact]
    public async Task RevocacionConAcusePerdidoConsultaLaMismaClaveSinLiberarDosVeces()
    {
        using var servidor = WireMockServer.Start();
        var becaId = Guid.CreateVersion7();
        var movimiento = new MovimientoPresupuestoPrograma(Guid.CreateVersion7(), becaId,
            Guid.CreateVersion7(), becaId, TipoMovimientoPresupuestoPrograma.Revocacion,
            250.75m, $"revocacion-{becaId:N}-2");
        var ruta = $"/internal/v1/programas/{movimiento.ProgramaBecaId}/movimientos-presupuesto";
        servidor.Given(Request.Create().WithPath(ruta).UsingPost())
            .RespondWith(Response.Create().WithStatusCode(503));
        servidor.Given(Request.Create().WithPath($"{ruta}/por-clave/{movimiento.ClaveIdempotencia}").UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(JsonSerializer.Serialize(new
                {
                    movimientoId = Guid.CreateVersion7(),
                    movimiento.ReferenciaId,
                    movimiento.ClaveIdempotencia,
                    estado = "REGISTRADO",
                    huellaPayload = HuellaMovimientoPresupuesto.Calcular(movimiento)
                })));
        using var http = CrearHttp(servidor.Url);
        var cliente = new MovimientosPresupuestoProgramaClient(http, new CorrelacionFija(), true);

        await Assert.ThrowsAsync<DependenciaNoDisponibleException>(() => cliente.RegistrarAsync(movimiento));
        var acuse = await cliente.ConsultarAsync(movimiento.ProgramaBecaId, movimiento.ClaveIdempotencia);
        Assert.NotNull(acuse);
        acuse.ValidarContra(movimiento);
        Assert.Throws<DependenciaNoDisponibleException>(() =>
            acuse.ValidarContra(movimiento with { Monto = 250.74m }));
        Assert.Single(servidor.LogEntries, entrada => entrada.RequestMessage!.Method == "POST");
        Assert.Single(servidor.LogEntries, entrada => entrada.RequestMessage!.Method == "GET");
    }

    [Fact]
    public async Task ConsultaMovimientoAusenteDevuelveNuloSinReintentarElPago()
    {
        using var servidor = WireMockServer.Start();
        var movimiento = CrearMovimiento();
        servidor.Given(Request.Create().UsingGet())
            .RespondWith(Response.Create().WithStatusCode(404));
        using var clienteHttp = CrearHttp(servidor.Url);
        var cliente = new MovimientosPresupuestoProgramaClient(clienteHttp,
            new CorrelacionFija(), true);

        var resultado = await cliente.ConsultarAsync(movimiento.ProgramaBecaId,
            movimiento.ClaveIdempotencia);

        resultado.Should().BeNull();
        servidor.LogEntries.Should().ContainSingle();
        servidor.LogEntries.Single().RequestMessage!.Method.Should().Be("GET");
    }

    [Theory]
    [InlineData(TipoMovimientoPresupuestoPrograma.Suspension, "SUSPENSION")]
    [InlineData(TipoMovimientoPresupuestoPrograma.Revocacion, "REVOCACION")]
    public async Task PermiteMontoCeroParaTrasladarCupoSinSaldoPendiente(
        TipoMovimientoPresupuestoPrograma tipo, string codigo)
    {
        using var servidor = WireMockServer.Start();
        var movimiento = CrearMovimiento() with
        {
            Tipo = tipo,
            Monto = 0m
        };
        servidor.Given(Request.Create().UsingPost())
            .RespondWith(Response.Create().WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(JsonSerializer.Serialize(new
                {
                    movimientoId = Guid.CreateVersion7(),
                    movimiento.ReferenciaId,
                    movimiento.ClaveIdempotencia,
                    estado = "REGISTRADO",
                    huellaPayload = HuellaMovimientoPresupuesto.Calcular(movimiento)
                })));
        using var clienteHttp = CrearHttp(servidor.Url);
        var cliente = new MovimientosPresupuestoProgramaClient(clienteHttp,
            new CorrelacionFija(), true);

        await cliente.RegistrarAsync(movimiento);

        var cuerpo = servidor.LogEntries.Should().ContainSingle().Subject.RequestMessage!.Body!;
        using var json = JsonDocument.Parse(cuerpo);
        json.RootElement.GetProperty("monto").GetDecimal().Should().Be(0m);
        json.RootElement.GetProperty("tipoMovimiento").GetString().Should().Be(codigo);
    }

    [Fact]
    public async Task RevocacionPendienteVinculaLaReservaEnElPostYEnLaConsulta()
    {
        using var servidor = WireMockServer.Start();
        var movimiento = CrearMovimiento() with
        {
            Tipo = TipoMovimientoPresupuestoPrograma.Revocacion,
            ReservaId = Guid.CreateVersion7()
        };
        var huella = HuellaMovimientoPresupuesto.Calcular(movimiento);
        huella.Should().NotBe(HuellaMovimientoPresupuesto.Calcular(
            movimiento with { ReservaId = Guid.CreateVersion7() }));
        var respuesta = JsonSerializer.Serialize(new
        {
            movimientoId = Guid.CreateVersion7(),
            movimiento.ReferenciaId,
            movimiento.ClaveIdempotencia,
            movimiento.ReservaId,
            estado = "REGISTRADO",
            huellaPayload = huella
        });
        servidor.Given(Request.Create().UsingPost())
            .RespondWith(Response.Create().WithStatusCode(200).WithBody(respuesta));
        servidor.Given(Request.Create().UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200).WithBody(respuesta));
        using var http = CrearHttp(servidor.Url);
        var cliente = new MovimientosPresupuestoProgramaClient(http, new CorrelacionFija(), true);

        await cliente.RegistrarAsync(movimiento);
        var acuse = await cliente.ConsultarAsync(movimiento.ProgramaBecaId, movimiento.ClaveIdempotencia);

        using var json = JsonDocument.Parse(servidor.LogEntries.Single(e =>
            e.RequestMessage!.Method == "POST").RequestMessage!.Body!);
        json.RootElement.GetProperty("reservaId").GetGuid().Should().Be(movimiento.ReservaId!.Value);
        json.RootElement.GetProperty("referenciaId").GetGuid().Should().Be(movimiento.ReferenciaId);
        Assert.NotNull(acuse);
        acuse.ValidarContra(movimiento);
    }

    private static HttpClient CrearHttp(string? url)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(url);
        return new HttpClient
        {
            BaseAddress = new Uri(url.TrimEnd('/') + "/"),
            Timeout = ColeccionWireMock.TiempoEsperaContrato
        };
    }

    private static MovimientoPresupuestoPrograma CrearMovimiento()
        => new(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), TipoMovimientoPresupuestoPrograma.DesembolsoConfirmado,
            42m, "desembolso-confirmado-prueba");

    private sealed class CorrelacionFija : ICorrelacionContexto
    {
        public string CorrelationId => "correlacion-movimiento";
    }
}
