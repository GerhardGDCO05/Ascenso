using Ascenso.Auditoria.Domain.Excepciones;
using Ascenso.Auditoria.Domain.Historial.Agregados;

namespace Ascenso.Auditoria.Domain.Tests.Historial;

public sealed class EventoHistorialBecarioTests
{
    private static readonly DateTimeOffset _ocurrio = new(2026, 12, 15, 9, 30, 0, TimeSpan.FromHours(-4));
    private static readonly DateTimeOffset _recibido = new(2026, 12, 15, 13, 31, 0, TimeSpan.Zero);

    [Fact]
    public void Debe_ConservarLosDatosDelContrato_Cuando_ElHechoEsValido()
    {
        var eventoId = Guid.NewGuid();
        var otp = Guid.NewGuid();

        var hecho = Crear(eventoId: eventoId, autorizacionOtpId: otp, estadoAnterior: " OTORGADA ");

        Assert.Equal(eventoId, hecho.EventoOrigenId);
        Assert.Equal("BECA", hecho.TipoEntidad);
        Assert.Equal("OTORGADA", hecho.EstadoAnterior);
        Assert.Equal("ACTIVA", hecho.EstadoNuevo);
        Assert.Equal(otp, hecho.AutorizacionOtpId);
        Assert.Equal(_ocurrio.ToUniversalTime(), hecho.FechaHecho);
        Assert.Equal(TimeSpan.Zero, hecho.FechaHecho.Offset);
        Assert.Equal(_recibido, hecho.FechaCreacion);
    }

    [Fact]
    public void Debe_TruncarLaFechaAMicrosegundos_Cuando_TraeMasPrecision()
    {
        var hecho = Crear(fechaHecho: _ocurrio.AddTicks(7));

        Assert.Equal(0, hecho.FechaHecho.Ticks % TimeSpan.TicksPerMicrosecond);
    }

    [Fact]
    public void Debe_PermitirEstadoAnteriorVacio_Cuando_EsElPrimerHechoDeLaEntidad()
    {
        var hecho = Crear(estadoAnterior: "  ");

        Assert.Null(hecho.EstadoAnterior);
    }

    [Theory]
    [InlineData("eventId")]
    [InlineData("postulanteEstudianteId")]
    [InlineData("becaId")]
    [InlineData("periodoAcademicoId")]
    [InlineData("usuarioAutorId")]
    public void Debe_Rechazar_Cuando_FaltaUnIdentificadorObligatorio(string campo)
    {
        var excepcion = Assert.Throws<HechoHistorialInvalidoException>(() => campo switch
        {
            "eventId" => Crear(eventoId: Guid.Empty),
            "postulanteEstudianteId" => Crear(postulanteId: Guid.Empty),
            "becaId" => Crear(becaId: Guid.Empty),
            "periodoAcademicoId" => Crear(periodoId: Guid.Empty),
            _ => Crear(autorId: Guid.Empty),
        });

        Assert.Equal(campo, excepcion.Campo);
        Assert.Equal(HechoHistorialInvalidoException.CodigoError, excepcion.Codigo);
        Assert.Equal(400, excepcion.EstadoHttp);
    }

    [Theory]
    [InlineData("tipoEntidad")]
    [InlineData("estadoNuevo")]
    [InlineData("motivoJustificado")]
    public void Debe_Rechazar_Cuando_FaltaUnCodigoObligatorio(string campo)
    {
        var excepcion = Assert.Throws<HechoHistorialInvalidoException>(() => campo switch
        {
            "tipoEntidad" => Crear(tipoEntidad: " "),
            "estadoNuevo" => Crear(estadoNuevo: ""),
            _ => Crear(motivo: null!),
        });

        Assert.Equal(campo, excepcion.Campo);
    }

    [Fact]
    public void Debe_Rechazar_Cuando_ElMotivoExcedeLaLongitudPermitida()
    {
        var excepcion = Assert.Throws<HechoHistorialInvalidoException>(
            () => Crear(motivo: new string('M', EventoHistorialBecario.LongitudMaximaMotivo + 1)));

        Assert.Equal("motivoJustificado", excepcion.Campo);
    }

    [Fact]
    public void Debe_Rechazar_Cuando_LaAutorizacionOtpEsUnIdentificadorVacio()
    {
        var excepcion = Assert.Throws<HechoHistorialInvalidoException>(() => Crear(autorizacionOtpId: Guid.Empty));

        Assert.Equal("autorizacionOtpId", excepcion.Campo);
    }

    [Fact]
    public void Debe_UsarElEventoComoCorrelacion_Cuando_NoLlegaCorrelacion()
    {
        var eventoId = Guid.NewGuid();

        var hecho = Crear(eventoId: eventoId, correlacionId: Guid.Empty);

        Assert.Equal(eventoId, hecho.CorrelacionId);
    }

    internal static EventoHistorialBecario Crear(
        Guid? eventoId = null,
        Guid? correlacionId = null,
        DateTimeOffset? fechaHecho = null,
        Guid? postulanteId = null,
        Guid? becaId = null,
        Guid? periodoId = null,
        Guid? autorId = null,
        string tipoEntidad = "BECA",
        string? estadoAnterior = "OTORGADA",
        string estadoNuevo = "ACTIVA",
        string motivo = "ACTIVACION_POR_INICIO_DE_PERIODO",
        Guid? autorizacionOtpId = null)
        => EventoHistorialBecario.Registrar(
            eventoId ?? Guid.NewGuid(),
            correlacionId ?? Guid.NewGuid(),
            fechaHecho ?? _ocurrio,
            Guid.NewGuid(),
            postulanteId ?? Guid.NewGuid(),
            Guid.NewGuid(),
            becaId ?? Guid.NewGuid(),
            Guid.NewGuid(),
            periodoId ?? Guid.NewGuid(),
            tipoEntidad,
            Guid.NewGuid(),
            estadoAnterior,
            estadoNuevo,
            autorId ?? Guid.NewGuid(),
            motivo,
            tieneJustificacionDetallada: false,
            autorizacionOtpId,
            estadoTerminalIrreversible: false,
            _recibido);
}
