using System.Text.Json;
using Ascenso.Becas.Application.IntegracionEventos;
using Ascenso.Becas.Application.Tests.Otorgamiento;
using Ascenso.Becas.Domain.Otorgamiento.Eventos;

namespace Ascenso.Becas.Application.Tests.IntegracionEventos;

public sealed class HechoHistorialBecarioTests
{
    private static readonly JsonSerializerOptions _opcionesJson =
        new(JsonSerializerDefaults.Web);

    [Fact]
    public void CadaFilaLocalTieneUnHechoConCadenaYEstados()
    {
        var beca = CrearBeca();
        var hechos = beca.EventosDominio
            .OfType<HistorialEstadoBecaRegistradoEvento>().ToArray();

        Assert.Equal(beca.Historial.Count, hechos.Length);
        Assert.Equal(hechos.Length,
            hechos.Select(hecho => hecho.EventId).Distinct().Count());
        Assert.All(hechos, hecho =>
        {
            Assert.Equal(beca.CadenaBecaId, hecho.CadenaBecaId);
            Assert.Equal(beca.PostulanteEstudianteId,
                hecho.PostulanteEstudianteId);
            Assert.Equal(beca.ProgramaBecaId, hecho.ProgramaBecaId);
            Assert.Equal(beca.PeriodoVigenteActualId, hecho.PeriodoAcademicoId);
            Assert.NotEqual(Guid.Empty, hecho.HistorialId);
            Assert.False(string.IsNullOrWhiteSpace(hecho.EstadoNuevo));
        });
        Assert.Contains(hechos, hecho => hecho.TipoEntidad == "BECA");
        Assert.Contains(hechos, hecho => hecho.TipoEntidad == "OFERTA_BECA");
    }

    [Fact]
    public void MensajeDeRevocacionIncluyeActorYOtpSinTextoLibreNiIdentidadCivil()
    {
        var beca = CrearBeca();
        var otpId = Guid.CreateVersion7();
        var contexto = DatosAplicacion.Contexto(
            DatosAplicacion.FechaBase.AddDays(3),
            "Detalle libre: Ana Pérez, cédula 12345678", otpId);
        beca.Revocar(contexto);
        var hecho = beca.EventosDominio
            .OfType<HistorialEstadoBecaRegistradoEvento>()
            .Last(evento => evento.TipoEntidad == "BECA");

        var mensaje = Assert.IsType<EventoIntegracion<HechoHistorialBecario>>(
            MapeadorEventosIntegracion.Mapear(hecho, beca.Version));
        var json = JsonSerializer.Serialize(mensaje, _opcionesJson);

        Assert.Equal(beca.CadenaBecaId, mensaje.Payload.CadenaBecaId);
        Assert.Equal(beca.PostulanteEstudianteId,
            mensaje.Payload.PostulanteEstudianteId);
        Assert.Equal("ACTIVA", mensaje.Payload.EstadoAnterior);
        Assert.Equal("REVOCADA", mensaje.Payload.EstadoNuevo);
        Assert.Equal(contexto.UsuarioAutorId, mensaje.Payload.UsuarioAutorId);
        Assert.Equal(otpId, mensaje.Payload.AutorizacionOtpId);
        Assert.True(mensaje.Payload.TieneJustificacionDetallada);
        Assert.Equal(hecho.OccurredAt, mensaje.OccurredAt);
        Assert.DoesNotContain("Ana Pérez", json, StringComparison.Ordinal);
        Assert.DoesNotContain("12345678", json, StringComparison.Ordinal);
        Assert.DoesNotContain("numeroDocumentoEstudiante", json,
            StringComparison.OrdinalIgnoreCase);
    }

    private static Ascenso.Becas.Domain.Otorgamiento.Agregados.Beca CrearBeca()
        => DatosAplicacion.CrearBecaActiva(Guid.CreateVersion7(),
            Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7());

    [Fact]
    public void ContratoPermiteFiltrarPorPersonaProgramaYPeriodoSinIdentidadCivil()
    {
        var estudiante = Guid.CreateVersion7();
        var programa = Guid.CreateVersion7();
        var periodo = Guid.CreateVersion7();
        var beca = DatosAplicacion.CrearBecaActiva(Guid.CreateVersion7(),
            programa, periodo, estudiante);
        var evento = beca.EventosDominio
            .OfType<HistorialEstadoBecaRegistradoEvento>().First();
        var mensaje = Assert.IsType<EventoIntegracion<HechoHistorialBecario>>(
            MapeadorEventosIntegracion.Mapear(evento));

        Assert.Equal(estudiante, mensaje.Payload.PostulanteEstudianteId);
        Assert.Equal(programa, mensaje.Payload.ProgramaBecaId);
        Assert.Equal(periodo, mensaje.Payload.PeriodoAcademicoId);
        Assert.Equal(beca.CadenaBecaId, mensaje.Payload.CadenaBecaId);
        Assert.Equal(beca.Id, mensaje.Payload.BecaId);

        var json = JsonSerializer.Serialize(mensaje, _opcionesJson);
        Assert.Contains("postulanteEstudianteId", json, StringComparison.Ordinal);
        Assert.DoesNotContain("numeroDocumentoEstudiante", json,
            StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ReintentarElMapeoDelMismoHechoMantieneLaClaveDeDeduplicacion()
    {
        var beca = CrearBeca();
        var hecho = beca.EventosDominio
            .OfType<HistorialEstadoBecaRegistradoEvento>().First();

        var primerMensaje = Assert.IsType<EventoIntegracion<HechoHistorialBecario>>(
            MapeadorEventosIntegracion.Mapear(hecho));
        var reintento = Assert.IsType<EventoIntegracion<HechoHistorialBecario>>(
            MapeadorEventosIntegracion.Mapear(hecho));

        Assert.Equal(hecho.EventId, primerMensaje.EventId);
        Assert.Equal(primerMensaje.EventId, reintento.EventId);
        Assert.Equal(primerMensaje.Payload.HistorialId,
            reintento.Payload.HistorialId);
        Assert.Equal(JsonSerializer.Serialize(primerMensaje, _opcionesJson),
            JsonSerializer.Serialize(reintento, _opcionesJson));
    }
}
