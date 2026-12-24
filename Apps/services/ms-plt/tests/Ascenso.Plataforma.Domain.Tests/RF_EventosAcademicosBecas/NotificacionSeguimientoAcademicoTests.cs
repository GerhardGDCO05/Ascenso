using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Comunicaciones.Agregados;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Tests.RF_EventosAcademicosBecas.ObjectMothers;
using FluentAssertions;

namespace Ascenso.Plataforma.Domain.Tests.RF_EventosAcademicosBecas;

// RN-BEC-05 / RN-PLT-06: Fábrica aditiva Notificacion.CrearParaSeguimientoAcademico e invariantes.
public sealed class NotificacionSeguimientoAcademicoTests
{
    // RN-BEC-05: Acepta los 4 hitos académicos y las constantes de entidad de seguimiento sin alterar CrearParaComite.
    [Theory]
    [InlineData(TipoHitoNotificacion.ReporteAcademicoEntregado, Notificacion.EntidadTipoReporteAcademico, PrioridadNotificacion.Normal)]
    [InlineData(TipoHitoNotificacion.AlertaReporteAcademicoTardio, Notificacion.EntidadTipoReporteAcademico, PrioridadNotificacion.Alta)]
    [InlineData(TipoHitoNotificacion.EvaluacionPermanenciaIncumplimiento, Notificacion.EntidadTipoEvaluacionPermanencia, PrioridadNotificacion.Alta)]
    [InlineData(TipoHitoNotificacion.ConsecuenciaPermanenciaAplicada, Notificacion.EntidadTipoBeca, PrioridadNotificacion.Alta)]
    public void CrearParaSeguimientoAcademico_ConHitosAcademicosValidos_CreaNotificacionPendiente(
        TipoHitoNotificacion tipoHito,
        string entidadTipo,
        PrioridadNotificacion prioridad)
    {
        // Arrange & Act
        var notificacion = EventosAcademicosMother.CrearNotificacionSeguimiento(
            tipoHito: tipoHito,
            prioridad: prioridad,
            entidadTipo: entidadTipo);

        // Assert
        notificacion.TipoHito.Should().Be(tipoHito);
        notificacion.EntidadTipo.Should().Be(entidadTipo);
        notificacion.Prioridad.Should().Be(prioridad);
        notificacion.Canal.Should().Be(CanalNotificacion.CorreoEInterna);
        notificacion.EstadoEnvio.Should().Be(EstadoEnvioNotificacion.Pendiente);
        notificacion.Leida.Should().BeFalse();
    }

    // RN-BEC-05: CrearParaSeguimientoAcademico rechaza hitos exclusivos del comité evaluador.
    [Theory]
    [InlineData(TipoHitoNotificacion.AsignacionComite)]
    [InlineData(TipoHitoNotificacion.RecordatorioEvaluacionComite)]
    public void CrearParaSeguimientoAcademico_ConHitoDeComite_LanzaNotificacionComiteInvalidaException(
        TipoHitoNotificacion tipoHitoInvalido)
    {
        // Arrange & Act
        var accion = () => EventosAcademicosMother.CrearNotificacionSeguimiento(tipoHito: tipoHitoInvalido);

        // Assert
        accion.Should().Throw<NotificacionComiteInvalidaException>();
    }

    // RN-BEC-05: CrearParaSeguimientoAcademico valida destinatario, entidad y textos obligatorios.
    [Theory]
    [InlineData(true, false, "Titulo", "Mensaje", "BECA")]
    [InlineData(false, true, "Titulo", "Mensaje", "BECA")]
    [InlineData(false, false, "   ", "Mensaje", "BECA")]
    [InlineData(false, false, "Titulo", "   ", "BECA")]
    [InlineData(false, false, "Titulo", "Mensaje", "   ")]
    public void CrearParaSeguimientoAcademico_ConDatosObligatoriosInvalidos_LanzaNotificacionComiteInvalidaException(
        bool destinatarioVacio,
        bool entidadVacia,
        string titulo,
        string mensaje,
        string entidadTipo)
    {
        // Arrange & Act
        var accion = () => Notificacion.CrearParaSeguimientoAcademico(
            Guid.Parse("01950000-0000-7000-8000-000000007210"),
            destinatarioVacio ? Guid.Empty : EventosAcademicosMother.UsuarioDestinatarioIdDefecto,
            TipoHitoNotificacion.AlertaReporteAcademicoTardio,
            PrioridadNotificacion.Alta,
            titulo,
            mensaje,
            null,
            null,
            entidadTipo,
            entidadVacia ? Guid.Empty : EventosAcademicosMother.ReporteAcademicoIdDefecto,
            UsuarioSistema.Id,
            EventosAcademicosMother.FechaBaseUtc);

        // Assert
        accion.Should().Throw<NotificacionComiteInvalidaException>();
    }
}
