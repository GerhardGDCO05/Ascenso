using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Comunicaciones.Entidades;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Tests.RF_EventosAcademicosBecas.ObjectMothers;
using FluentAssertions;

namespace Ascenso.Plataforma.Domain.Tests.RF_EventosAcademicosBecas;

// RN-PLT-06: Generalización retrocompatible de PlazoVigilado para entregas de reporte académico.
public sealed class PlazoVigiladoAcademicoTests
{
    // RN-PLT-06: RegistrarReporteAcademico crea plazo ENTREGA_REPORTE_ACADEMICO sin campos de comité.
    [Fact]
    public void RegistrarReporteAcademico_ConDatosValidos_CreaPlazoSinCamposDeComite()
    {
        // Arrange
        var plazoId = Guid.Parse("01950000-0000-7000-8000-000000007201");

        // Act
        var plazo = EventosAcademicosMother.CrearPlazoReporteAcademico(id: plazoId);

        // Assert
        plazo.Id.Should().Be(plazoId);
        plazo.TipoPlazo.Should().Be(TipoPlazoVencimiento.EntregaReporteAcademico);
        plazo.ReferenciaId.Should().Be(EventosAcademicosMother.ReferenciaPlazoIdDefecto);
        plazo.BecaId.Should().Be(EventosAcademicosMother.BecaIdDefecto);
        plazo.PeriodoAcademicoId.Should().Be(EventosAcademicosMother.PeriodoAcademicoIdDefecto);
        plazo.ProgramaBecaId.Should().Be(EventosAcademicosMother.ProgramaBecaIdDefecto);
        plazo.UsuarioDestinatarioId.Should().Be(EventosAcademicosMother.UsuarioDestinatarioIdDefecto);
        plazo.ConvocatoriaId.Should().BeNull();
        plazo.CodigoExpediente.Should().BeNull();
        plazo.NombrePrograma.Should().BeNull();
        plazo.FechaLimite.Should().Be(EventosAcademicosMother.FechaLimiteDefecto);
        plazo.Cumplido.Should().BeFalse();
        plazo.FechaCumplimiento.Should().BeNull();
    }

    // RN-PLT-06: RegistrarReporteAcademico rechaza identificadores vacíos o fecha límite por defecto.
    [Theory]
    [InlineData(true, false, false, false, false, false)]
    [InlineData(false, true, false, false, false, false)]
    [InlineData(false, false, true, false, false, false)]
    [InlineData(false, false, false, true, false, false)]
    [InlineData(false, false, false, false, true, false)]
    [InlineData(false, false, false, false, false, true)]
    public void RegistrarReporteAcademico_ConParametrosInvalidos_LanzaNotificacionComiteInvalidaException(
        bool referenciaVacia,
        bool becaVacia,
        bool periodoVacio,
        bool programaVacio,
        bool destinatarioVacio,
        bool fechaVacia)
    {
        // Arrange & Act
        var accion = () => PlazoVigilado.RegistrarReporteAcademico(
            Guid.Parse("01950000-0000-7000-8000-000000007202"),
            referenciaVacia ? Guid.Empty : EventosAcademicosMother.ReferenciaPlazoIdDefecto,
            becaVacia ? Guid.Empty : EventosAcademicosMother.BecaIdDefecto,
            periodoVacio ? Guid.Empty : EventosAcademicosMother.PeriodoAcademicoIdDefecto,
            programaVacio ? Guid.Empty : EventosAcademicosMother.ProgramaBecaIdDefecto,
            destinatarioVacio ? Guid.Empty : EventosAcademicosMother.UsuarioDestinatarioIdDefecto,
            fechaVacia ? default : EventosAcademicosMother.FechaLimiteDefecto,
            UsuarioSistema.Id,
            EventosAcademicosMother.FechaBaseUtc);

        // Assert
        accion.Should().Throw<NotificacionComiteInvalidaException>();
    }

    // RN-PLT-06: La fábrica Registrar del comité rechaza el tipo EntregaReporteAcademico para preservar invariantes CHECK.
    [Fact]
    public void Registrar_ConTipoEntregaReporteAcademico_LanzaNotificacionComiteInvalidaException()
    {
        // Arrange & Act
        var accion = () => PlazoVigilado.Registrar(
            Guid.Parse("01950000-0000-7000-8000-000000007203"),
            TipoPlazoVencimiento.EntregaReporteAcademico,
            EventosAcademicosMother.ReferenciaPlazoIdDefecto,
            EventosAcademicosMother.UsuarioDestinatarioIdDefecto,
            EventosAcademicosMother.ProgramaBecaIdDefecto,
            Guid.Parse("01950000-0000-7000-8000-000000007204"),
            "EXP-001",
            "Programa Test",
            EventosAcademicosMother.FechaLimiteDefecto,
            UsuarioSistema.Id,
            EventosAcademicosMother.FechaBaseUtc);

        // Assert
        accion.Should().Throw<NotificacionComiteInvalidaException>();
    }

    // RN-PLT-06: MarcarCumplido cierra el plazo académico de forma idempotente registrando FechaCumplimiento UTC.
    [Fact]
    public void MarcarCumplido_SobrePlazoReporteAcademico_CierraDeFormaIdempotente()
    {
        // Arrange
        var plazo = EventosAcademicosMother.CrearPlazoReporteAcademico();
        var fechaCumplimiento1 = EventosAcademicosMother.FechaBaseUtc.AddHours(2);
        var fechaCumplimiento2 = EventosAcademicosMother.FechaBaseUtc.AddHours(5);

        // Act
        plazo.MarcarCumplido(fechaCumplimiento1, UsuarioSistema.Id);
        plazo.MarcarCumplido(fechaCumplimiento2, UsuarioSistema.Id);

        // Assert
        plazo.Cumplido.Should().BeTrue();
        plazo.FechaCumplimiento.Should().Be(fechaCumplimiento1);
    }
}
