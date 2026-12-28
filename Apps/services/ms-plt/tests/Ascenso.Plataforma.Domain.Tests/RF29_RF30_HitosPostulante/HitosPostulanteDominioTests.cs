using Ascenso.Plataforma.Domain.Comunicaciones.Agregados;
using Ascenso.Plataforma.Domain.Comunicaciones.Entidades;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;
using Ascenso.Plataforma.Domain.Excepciones;
using FluentAssertions;

namespace Ascenso.Plataforma.Domain.Tests.RF29_RF30_HitosPostulante;

// RF-29 (HU-29A) y RF-30 (HU-30A): invariantes de dominio de notificaciones y plazos del postulante y becario.
public sealed class HitosPostulanteDominioTests
{
    private static readonly DateTimeOffset _ahora = new(2026, 12, 27, 15, 0, 0, TimeSpan.Zero);
    private static readonly Guid _actor = Guid.NewGuid();

    private static Notificacion CrearNotificacion(TipoHitoNotificacion tipo, string accion = "Revisa tu postulación.") =>
        Notificacion.CrearParaPostulante(
            Guid.NewGuid(), Guid.NewGuid(), tipo, PrioridadNotificacion.Normal,
            "Título", "Mensaje", accion, "/mis-postulaciones",
            Notificacion.EntidadTipoPostulacion, Guid.NewGuid(), _actor, _ahora);

    [Theory]
    [InlineData(TipoHitoNotificacion.PostulacionRecibida)]
    [InlineData(TipoHitoNotificacion.OfertaBecaEmitida)]
    [InlineData(TipoHitoNotificacion.DesembolsoConfirmado)]
    [InlineData(TipoHitoNotificacion.BecaSuspendida)]
    [InlineData(TipoHitoNotificacion.RecordatorioPlazoBecario)]
    public void CrearParaPostulante_ConHitoDelPostulante_SeEntregaPorCorreoYBandeja(TipoHitoNotificacion tipo)
    {
        var notificacion = CrearNotificacion(tipo);

        notificacion.Canal.Should().Be(CanalNotificacion.CorreoEInterna);
        notificacion.EstadoEnvio.Should().Be(EstadoEnvioNotificacion.Pendiente);
        notificacion.Leida.Should().BeFalse();
    }

    [Theory]
    [InlineData(TipoHitoNotificacion.AsignacionComite)]
    [InlineData(TipoHitoNotificacion.ReporteAcademicoEntregado)]
    public void CrearParaPostulante_ConHitoDeOtroModulo_Falla(TipoHitoNotificacion tipo)
    {
        var accion = () => CrearNotificacion(tipo);

        accion.Should().Throw<NotificacionComiteInvalidaException>();
    }

    // HU-29A: toda notificación al postulante dice qué acción se espera.
    [Fact]
    public void CrearParaPostulante_SinAccionEsperada_Falla()
    {
        var accion = () => CrearNotificacion(TipoHitoNotificacion.PostulacionRecibida, accion: " ");

        accion.Should().Throw<NotificacionComiteInvalidaException>();
    }

    [Theory]
    [InlineData(TipoPlazoVencimiento.SubsanacionDocumental)]
    [InlineData(TipoPlazoVencimiento.AceptacionOferta)]
    [InlineData(TipoPlazoVencimiento.SolicitudRenovacion)]
    public void RegistrarParaPostulante_ConTipoValido_QuedaPendiente(TipoPlazoVencimiento tipo)
    {
        var plazo = PlazoVigilado.RegistrarParaPostulante(
            Guid.NewGuid(), tipo, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), null, null,
            "POS-1", new DateOnly(2027, 1, 10), _actor, _ahora);

        plazo.TipoPlazo.Should().Be(tipo);
        plazo.Cumplido.Should().BeFalse();
        plazo.ConvocatoriaId.Should().BeNull();
    }

    [Theory]
    [InlineData(TipoPlazoVencimiento.EvaluacionComite)]
    [InlineData(TipoPlazoVencimiento.EntregaReporteAcademico)]
    public void RegistrarParaPostulante_ConTipoAjeno_Falla(TipoPlazoVencimiento tipo)
    {
        var accion = () => PlazoVigilado.RegistrarParaPostulante(
            Guid.NewGuid(), tipo, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), null, null,
            null, new DateOnly(2027, 1, 10), _actor, _ahora);

        accion.Should().Throw<NotificacionComiteInvalidaException>();
    }

    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    public void RevisionSuspension_ExigeBecaPeriodoYFecha(bool sinBeca, bool sinPeriodo, bool sinFecha)
    {
        var crear = () => PlazoVigilado.RegistrarParaPostulante(
            Guid.NewGuid(), TipoPlazoVencimiento.RevisionSuspension, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            sinBeca ? null : Guid.NewGuid(), sinPeriodo ? Guid.Empty : Guid.NewGuid(), null,
            sinFecha ? default : new DateOnly(2027, 1, 10), _actor, _ahora);

        crear.Should().Throw<NotificacionComiteInvalidaException>();
    }

    [Fact]
    public void RevisionSuspension_ElCierreEsIdempotenteYNoSeReabre()
    {
        var suspensionId = Guid.NewGuid();
        var plazo = PlazoVigilado.RegistrarParaPostulante(
            Guid.NewGuid(), TipoPlazoVencimiento.RevisionSuspension, suspensionId, Guid.NewGuid(), Guid.NewGuid(),
            Guid.NewGuid(), Guid.NewGuid(), null, new DateOnly(2027, 1, 10), _actor, _ahora);

        plazo.MarcarCumplido(_ahora);
        plazo.MarcarCumplido(_ahora.AddHours(1));
        var reabrir = () => plazo.Reprogramar(new DateOnly(2027, 1, 12), _ahora.AddHours(2));

        reabrir.Should().Throw<NotificacionComiteInvalidaException>();
        plazo.Cumplido.Should().BeTrue();
        plazo.FechaCumplimiento.Should().Be(_ahora);
        plazo.ReferenciaId.Should().Be(suspensionId);
    }

    [Fact]
    public void Reprogramar_ReabreUnPlazoCumplidoConNuevaFecha()
    {
        var plazo = PlazoVigilado.RegistrarParaPostulante(
            Guid.NewGuid(), TipoPlazoVencimiento.SubsanacionDocumental, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            null, null, null, new DateOnly(2027, 1, 2), _actor, _ahora);
        plazo.MarcarCumplido(_ahora);

        plazo.Reprogramar(new DateOnly(2027, 1, 9), _ahora.AddDays(1));

        plazo.Cumplido.Should().BeFalse();
        plazo.FechaCumplimiento.Should().BeNull();
        plazo.FechaLimite.Should().Be(new DateOnly(2027, 1, 9));
    }

    [Fact]
    public void DiasPorDefecto_DelBecarioSonSieteYDos_YDelComiteCincoYDos()
    {
        ConfiguracionRecordatorio.ObtenerDiasPorDefecto(TipoPlazoVencimiento.AceptacionOferta).Should().Equal(7, 2);
        ConfiguracionRecordatorio.ObtenerDiasPorDefecto(TipoPlazoVencimiento.EvaluacionComite).Should().Equal(5, 2);
    }

    [Fact]
    public void ExpedienteDestinatario_CompletarNoCambiaElTitularYConservaDatosConocidos()
    {
        var postulante = Guid.NewGuid();
        var programa = Guid.NewGuid();
        var expediente = ExpedienteDestinatario.Registrar(
            Guid.NewGuid(), TipoExpedienteDestinatario.Postulacion, Guid.NewGuid(), postulante,
            programa, null, "POS-1", _actor, _ahora);

        expediente.Completar(null, Guid.NewGuid(), null, _actor, _ahora);

        expediente.PostulanteId.Should().Be(postulante);
        expediente.ProgramaBecaId.Should().Be(programa);
        expediente.PeriodoAcademicoId.Should().NotBeNull();
        expediente.CodigoExpediente.Should().Be("POS-1");
    }

    [Fact]
    public void ExpedienteDestinatario_SinPostulante_Falla()
    {
        var accion = () => ExpedienteDestinatario.Registrar(
            Guid.NewGuid(), TipoExpedienteDestinatario.Beca, Guid.NewGuid(), Guid.Empty, null, null, null, _actor, _ahora);

        accion.Should().Throw<NotificacionComiteInvalidaException>();
    }
}
