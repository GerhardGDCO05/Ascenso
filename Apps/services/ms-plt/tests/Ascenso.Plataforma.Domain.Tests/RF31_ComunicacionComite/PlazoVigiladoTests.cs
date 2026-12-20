using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Comunicaciones.Entidades;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Tests.RF31_ComunicacionComite.ObjectMothers;
using FluentAssertions;

namespace Ascenso.Plataforma.Domain.Tests.RF31_ComunicacionComite;

// RF-31 (HU 31.1 / HU 31.2): Registro y cumplimiento idempotente de PlazoVigilado.
public sealed class PlazoVigiladoTests
{
    // HU 31.1 (RF-31): Registrar un plazo válido inicializa el seguimiento en estado pendiente.
    [Fact]
    public void Registrar_ConDatosValidos_CreaPlazoPendiente()
    {
        // Arrange
        var reloj = new FakeTimeProvider(ComunicacionComiteMother.FechaBaseUtc);

        // Act
        var plazo = ComunicacionComiteMother.CrearPlazo(ahoraUtc: reloj.GetUtcNow());

        // Assert
        plazo.TipoPlazo.Should().Be(TipoPlazoVencimiento.EvaluacionComite);
        plazo.ReferenciaId.Should().Be(ComunicacionComiteMother.AsignacionId);
        plazo.UsuarioDestinatarioId.Should().Be(ComunicacionComiteMother.EvaluadorId);
        plazo.CodigoExpediente.Should().Be("EXP-2026-001");
        plazo.FechaLimite.Should().Be(ComunicacionComiteMother.FechaLimiteBase);
        plazo.Cumplido.Should().BeFalse();
        plazo.FechaCumplimiento.Should().BeNull();
    }

    // HU 31.2 (RF-31): MarcarCumplido registra la fecha la primera vez y es idempotente en reejecuciones.
    [Fact]
    public void MarcarCumplido_EnPlazoPendiente_EsIdempotente()
    {
        // Arrange
        var reloj = new FakeTimeProvider(ComunicacionComiteMother.FechaBaseUtc);
        var plazo = ComunicacionComiteMother.CrearPlazo(ahoraUtc: reloj.GetUtcNow());
        reloj.Avanzar(TimeSpan.FromHours(2));
        var fechaCumplimiento = reloj.GetUtcNow();

        // Act
        plazo.MarcarCumplido(fechaCumplimiento);
        var versionTrasCumplir = plazo.Version;
        reloj.Avanzar(TimeSpan.FromHours(4));
        plazo.MarcarCumplido(reloj.GetUtcNow());

        // Assert
        plazo.Cumplido.Should().BeTrue();
        plazo.FechaCumplimiento.Should().Be(fechaCumplimiento);
        plazo.Version.Should().Be(versionTrasCumplir);
    }

    // HU 31.1 (RF-31): Rechaza identificadores vacíos, fecha límite por defecto o textos obligatorios vacíos.
    [Theory]
    [InlineData(true, false, false, false, false, "EXP-1", "Programa")]
    [InlineData(false, true, false, false, false, "EXP-1", "Programa")]
    [InlineData(false, false, true, false, false, "EXP-1", "Programa")]
    [InlineData(false, false, false, true, false, "EXP-1", "Programa")]
    [InlineData(false, false, false, false, true, "EXP-1", "Programa")]
    [InlineData(false, false, false, false, false, "", "Programa")]
    [InlineData(false, false, false, false, false, "EXP-1", "")]
    public void Registrar_ConDatosInvalidos_LanzaNotificacionComiteInvalida(
        bool refVacia,
        bool evalVacio,
        bool progVacio,
        bool convVacia,
        bool fechaDefecto,
        string expediente,
        string programa)
    {
        // Arrange
        var reloj = new FakeTimeProvider(ComunicacionComiteMother.FechaBaseUtc);

        // Act
        var accion = () => PlazoVigilado.Registrar(
            UuidV7.Nuevo(reloj.GetUtcNow()),
            TipoPlazoVencimiento.EvaluacionComite,
            refVacia ? Guid.Empty : ComunicacionComiteMother.AsignacionId,
            evalVacio ? Guid.Empty : ComunicacionComiteMother.EvaluadorId,
            progVacio ? Guid.Empty : ComunicacionComiteMother.ProgramaId,
            convVacia ? Guid.Empty : ComunicacionComiteMother.ConvocatoriaId,
            expediente,
            programa,
            fechaDefecto ? default : ComunicacionComiteMother.FechaLimiteBase,
            UsuarioSistema.Id,
            reloj.GetUtcNow());

        // Assert
        accion.Should().Throw<NotificacionComiteInvalidaException>();
    }

    // HU 31.1 (RF-31): Rechaza código de expediente que supere los 40 caracteres.
    [Fact]
    public void Registrar_ConCodigoExpedienteExcedido_LanzaNotificacionComiteInvalida()
    {
        // Arrange
        var reloj = new FakeTimeProvider(ComunicacionComiteMother.FechaBaseUtc);
        var expedienteLargo = new string('E', PlazoVigilado.LongitudMaximaCodigoExpediente + 1);

        // Act
        var accion = () => PlazoVigilado.Registrar(
            UuidV7.Nuevo(reloj.GetUtcNow()),
            TipoPlazoVencimiento.EvaluacionComite,
            ComunicacionComiteMother.AsignacionId,
            ComunicacionComiteMother.EvaluadorId,
            ComunicacionComiteMother.ProgramaId,
            ComunicacionComiteMother.ConvocatoriaId,
            expedienteLargo,
            "Beca Excelencia",
            ComunicacionComiteMother.FechaLimiteBase,
            UsuarioSistema.Id,
            reloj.GetUtcNow());

        // Assert
        accion.Should().Throw<NotificacionComiteInvalidaException>();
    }
}
