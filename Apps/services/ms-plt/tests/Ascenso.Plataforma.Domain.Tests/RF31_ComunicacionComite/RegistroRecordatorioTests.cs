using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Comunicaciones.Entidades;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Tests.RF31_ComunicacionComite.ObjectMothers;
using FluentAssertions;

namespace Ascenso.Plataforma.Domain.Tests.RF31_ComunicacionComite;

// RF-31 (HU 31.2 / RN-PLT-06): Invariantes de la entidad inmutable RegistroRecordatorio.
public sealed class RegistroRecordatorioTests
{
    // HU 31.2 (RF-31 / RN-PLT-06): Crea un registro inmutable válido con la huella completa del recordatorio.
    [Fact]
    public void Crear_ConDatosValidos_CreaRegistroInmutable()
    {
        // Arrange
        var reloj = new FakeTimeProvider(ComunicacionComiteMother.FechaBaseUtc);
        var notificacionId = UuidV7.Nuevo(reloj.GetUtcNow());

        // Act
        var registro = ComunicacionComiteMother.CrearRegistro(
            diasAnticipacion: 2,
            notificacionId: notificacionId,
            ahoraUtc: reloj.GetUtcNow());

        // Assert
        registro.TipoPlazo.Should().Be(TipoPlazoVencimiento.EvaluacionComite);
        registro.ReferenciaId.Should().Be(ComunicacionComiteMother.ConvocatoriaId);
        registro.UsuarioDestinatarioId.Should().Be(ComunicacionComiteMother.EvaluadorId);
        registro.DiasAnticipacion.Should().Be(2);
        registro.NotificacionId.Should().Be(notificacionId);
        registro.FechaCreacion.Should().Be(ComunicacionComiteMother.FechaBaseUtc);
    }

    // HU 31.2 (RF-31 / RN-PLT-06): Rechaza días fuera del rango 1–30.
    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(31)]
    public void Crear_ConDiasFueraDeRango_LanzaDiasAnticipacionInvalidos(int dias)
    {
        // Arrange
        var reloj = new FakeTimeProvider(ComunicacionComiteMother.FechaBaseUtc);

        // Act
        var accion = () => ComunicacionComiteMother.CrearRegistro(diasAnticipacion: dias, ahoraUtc: reloj.GetUtcNow());

        // Assert
        accion.Should().Throw<DiasAnticipacionInvalidosException>();
    }

    // HU 31.2 (RF-31): Rechaza referencia, destinatario o notificación vacíos.
    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    public void Crear_ConIdentificadorVacio_LanzaNotificacionComiteInvalida(
        bool refVacia,
        bool evalVacio,
        bool notifVacia)
    {
        // Arrange
        var reloj = new FakeTimeProvider(ComunicacionComiteMother.FechaBaseUtc);

        // Act
        var accion = () => RegistroRecordatorio.Crear(
            UuidV7.Nuevo(reloj.GetUtcNow()),
            TipoPlazoVencimiento.EvaluacionComite,
            refVacia ? Guid.Empty : ComunicacionComiteMother.ConvocatoriaId,
            evalVacio ? Guid.Empty : ComunicacionComiteMother.EvaluadorId,
            5,
            notifVacia ? Guid.Empty : UuidV7.Nuevo(reloj.GetUtcNow()),
            UsuarioSistema.Id,
            UuidV7.Nuevo(reloj.GetUtcNow()),
            reloj.GetUtcNow());

        // Assert
        accion.Should().Throw<NotificacionComiteInvalidaException>();
    }
}
