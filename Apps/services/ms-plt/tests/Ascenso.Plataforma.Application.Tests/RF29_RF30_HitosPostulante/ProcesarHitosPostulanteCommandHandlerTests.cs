using Ascenso.Plataforma.Application.Comunicaciones.Comandos.ProcesarHitosPostulante;
using Ascenso.Plataforma.Application.Comunicaciones.DTOs;
using Ascenso.Plataforma.Application.Comunicaciones.Interfaces;
using Ascenso.Plataforma.Application.Comunicaciones.Servicios;
using Ascenso.Plataforma.Domain.Comunicaciones.Agregados;
using Ascenso.Plataforma.Domain.Comunicaciones.Entidades;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using M = Ascenso.Plataforma.Application.Tests.RF29_RF30_HitosPostulante.HitosPostulanteMother;

namespace Ascenso.Plataforma.Application.Tests.RF29_RF30_HitosPostulante;

// RF-29 (HU-29A) y RF-30 (HU-30A): notificaciones de hitos y plazos vigilados del postulante y becario.
public sealed class ProcesarHitosPostulanteCommandHandlerTests
{
    private readonly IEventoIntegracionProcesadoRepository _eventos = Substitute.For<IEventoIntegracionProcesadoRepository>();
    private readonly IExpedienteDestinatarioRepository _expedientes = Substitute.For<IExpedienteDestinatarioRepository>();
    private readonly IPlazoVigiladoRepository _plazos = Substitute.For<IPlazoVigiladoRepository>();
    private readonly INotificacionRepository _notificaciones = Substitute.For<INotificacionRepository>();
    private readonly ICalendarioProgramaClient _calendario = Substitute.For<ICalendarioProgramaClient>();
    private readonly IServicioCorreoElectronico _correo = Substitute.For<IServicioCorreoElectronico>();
    private readonly List<Notificacion> _notificacionesCreadas = [];
    private readonly List<PlazoVigilado> _plazosCreados = [];
    private readonly List<ExpedienteDestinatario> _expedientesCreados = [];
    private readonly List<string> _cuerposCorreo = [];
    private IResolvedorUsuarioPostulante _resolvedor = M.ResolvedorConUsuario();
    private readonly IDirectorioPostulantesClient _directorio = Substitute.For<IDirectorioPostulantesClient>();

    public ProcesarHitosPostulanteCommandHandlerTests()
    {
        _notificaciones.AgregarAsync(Arg.Do<Notificacion>(_notificacionesCreadas.Add), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        _plazos.AgregarAsync(Arg.Do<PlazoVigilado>(_plazosCreados.Add), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        _expedientes.AgregarAsync(Arg.Do<ExpedienteDestinatario>(_expedientesCreados.Add), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        _correo.EnviarAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Do<string>(_cuerposCorreo.Add), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        _plazos.ListarPendientesPorReferenciaAsync(Arg.Any<TipoPlazoVencimiento>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns([]);
        _plazos.ListarPendientesPorBecaAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns([]);
    }

    private ProcesarHitosPostulanteCommandHandler CrearSut() =>
        new(
            _eventos,
            _expedientes,
            _plazos,
            _notificaciones,
            M.UnitOfWorkTransaccional(),
            _resolvedor,
            _directorio,
            _calendario,
            _correo,
            new RelojFijo(M.AhoraUtc));

    private static ProcesarHechoHistorialBecarioCommand Historial(string tipoEntidad, string estadoNuevo, string? estadoAnterior = null, Guid? referencia = null) =>
        new(M.EventId, M.CorrelationId, M.PostulanteId, M.BecaId, M.ProgramaId, M.PeriodoId,
            tipoEntidad, referencia ?? M.BecaId, estadoAnterior, estadoNuevo);

    // HU-29A: al recibir la postulación se notifica al titular resuelto en Keycloak por bandeja y correo.
    [Fact]
    public async Task PostulacionRecibida_NotificaAlUsuarioResueltoYEnviaCorreoConAccionEsperada()
    {
        var resultado = await CrearSut().EjecutarAsync(new NotificarPostulacionRecibidaCommand(
            M.EventId, M.CorrelationId, M.PostulacionId, M.Codigo, M.PostulanteId, M.ProgramaId, M.PeriodoId));

        resultado.Procesado.Should().BeTrue();
        resultado.NotificacionesGeneradas.Should().Be(1);
        resultado.CodigoAdvertencia.Should().BeNull();

        var notificacion = _notificacionesCreadas.Should().ContainSingle().Subject;
        notificacion.UsuarioDestinatarioId.Should().Be(M.UsuarioSub);
        notificacion.TipoHito.Should().Be(TipoHitoNotificacion.PostulacionRecibida);
        notificacion.Canal.Should().Be(CanalNotificacion.CorreoEInterna);
        notificacion.Mensaje.Should().Contain(M.Codigo);
        notificacion.AccionEsperada.Should().NotBeNullOrWhiteSpace();
        notificacion.UrlAccion.Should().Be($"/mis-postulaciones/{M.PostulacionId:D}");
        notificacion.EstadoEnvio.Should().Be(EstadoEnvioNotificacion.Enviada);

        await _correo.Received(1).EnviarAsync(M.Correo, notificacion.Titulo, Arg.Any<string>(), Arg.Any<CancellationToken>());
        _cuerposCorreo.Single().Should().Contain("Qué debes hacer:").And.Contain("«Mis postulaciones»");

        _expedientesCreados.Should().ContainSingle(e =>
            e.TipoExpediente == TipoExpedienteDestinatario.Postulacion
            && e.ExpedienteId == M.PostulacionId
            && e.PostulanteId == M.PostulanteId
            && e.ProgramaBecaId == M.ProgramaId);
        await _eventos.Received(1).AgregarAsync(
            Arg.Is<EventoIntegracionProcesado>(e => e.EventId == M.EventId), Arg.Any<CancellationToken>());
    }

    // HU-29A: la entrega es idempotente por EventId.
    [Fact]
    public async Task EventoDuplicado_NoCreaNotificacionNiCorreo()
    {
        _eventos.ExistePorEventIdAsync(M.EventId, Arg.Any<CancellationToken>()).Returns(true);

        var resultado = await CrearSut().EjecutarAsync(new NotificarPostulacionRecibidaCommand(
            M.EventId, M.CorrelationId, M.PostulacionId, M.Codigo, M.PostulanteId, M.ProgramaId, M.PeriodoId));

        resultado.OmitidoPorDuplicado.Should().BeTrue();
        _notificacionesCreadas.Should().BeEmpty();
        await _correo.DidNotReceiveWithAnyArgs().EnviarAsync(default!, default!, default!, default);
    }

    // HU-29A: sin proveedor de identidad la notificación queda en bandeja con el id del postulante y el correo falla sin bloquear.
    [Fact]
    public async Task UsuarioNoResuelto_CreaNotificacionConPostulanteIdYMarcaCorreoFallido()
    {
        _resolvedor = Substitute.For<IResolvedorUsuarioPostulante>();

        var resultado = await CrearSut().EjecutarAsync(new NotificarResultadoElegibilidadCommand(
            M.EventId, M.CorrelationId, M.PostulacionId, M.Codigo, M.PostulanteId, Elegible: false, "No cumple el promedio mínimo."));

        resultado.CodigoAdvertencia.Should().Be(ResultadoProcesamientoHitoPostulante.AdvertenciaUsuarioNoResuelto);
        var notificacion = _notificacionesCreadas.Should().ContainSingle().Subject;
        notificacion.UsuarioDestinatarioId.Should().Be(M.PostulanteId);
        notificacion.TipoHito.Should().Be(TipoHitoNotificacion.PostulacionNoElegible);
        notificacion.Prioridad.Should().Be(PrioridadNotificacion.Alta);
        notificacion.EstadoEnvio.Should().Be(EstadoEnvioNotificacion.Fallida);
    }

    // HU-29A: sin postulante_id en Keycloak, MS-POS indica el dueño del expediente, se entrega a su sub y se registra el atributo.
    [Fact]
    public async Task SinAtributoEnKeycloak_ResuelvePorMsPos_EntregaAlUsuarioYRegistraPostulanteId()
    {
        _resolvedor = Substitute.For<IResolvedorUsuarioPostulante>();
        _resolvedor.ResolverPorUsuarioIdAsync(M.UsuarioSub, Arg.Any<CancellationToken>())
            .Returns(new UsuarioPostulanteResuelto(M.UsuarioSub, M.Correo, Activo: true));
        _directorio.ObtenerUsuarioIdAsync(M.PostulanteId, Arg.Any<CancellationToken>()).Returns(M.UsuarioSub);

        var resultado = await CrearSut().EjecutarAsync(new NotificarPostulacionRecibidaCommand(
            M.EventId, M.CorrelationId, M.PostulacionId, M.Codigo, M.PostulanteId, M.ProgramaId, M.PeriodoId));

        resultado.CodigoAdvertencia.Should().BeNull();
        var notificacion = _notificacionesCreadas.Should().ContainSingle().Subject;
        notificacion.UsuarioDestinatarioId.Should().Be(M.UsuarioSub);
        notificacion.EstadoEnvio.Should().Be(EstadoEnvioNotificacion.Enviada);
        await _resolvedor.Received(1).VincularPostulanteIdAsync(M.UsuarioSub, M.PostulanteId, Arg.Any<CancellationToken>());
    }

    // Si Keycloak ya tiene el atributo, no se consulta MS-POS ni se reescribe el usuario.
    [Fact]
    public async Task ConAtributoEnKeycloak_NoConsultaMsPosNiVincula()
    {
        await CrearSut().EjecutarAsync(new NotificarPostulacionRecibidaCommand(
            M.EventId, M.CorrelationId, M.PostulacionId, M.Codigo, M.PostulanteId, M.ProgramaId, M.PeriodoId));

        await _directorio.DidNotReceiveWithAnyArgs().ObtenerUsuarioIdAsync(default, default);
        await _resolvedor.DidNotReceiveWithAnyArgs().VincularPostulanteIdAsync(default, default, default);
        _notificacionesCreadas.Should().ContainSingle().Which.UsuarioDestinatarioId.Should().Be(M.UsuarioSub);
    }

    // MS-POS conoce al dueño pero Keycloak no está disponible localmente: la bandeja usa el sub correcto, sin correo.
    [Fact]
    public async Task MsPosResuelveYKeycloakNoConoce_EntregaAlSubSinCorreo()
    {
        _resolvedor = Substitute.For<IResolvedorUsuarioPostulante>();
        _directorio.ObtenerUsuarioIdAsync(M.PostulanteId, Arg.Any<CancellationToken>()).Returns(M.UsuarioSub);

        var resultado = await CrearSut().EjecutarAsync(new NotificarPostulacionRecibidaCommand(
            M.EventId, M.CorrelationId, M.PostulacionId, M.Codigo, M.PostulanteId, M.ProgramaId, M.PeriodoId));

        resultado.CodigoAdvertencia.Should().Be(ResultadoProcesamientoHitoPostulante.AdvertenciaUsuarioSinCorreo);
        _notificacionesCreadas.Should().ContainSingle().Which.UsuarioDestinatarioId.Should().Be(M.UsuarioSub);
        await _resolvedor.DidNotReceiveWithAnyArgs().VincularPostulanteIdAsync(default, default, default);
    }

    // Si MS-POS no responde, el error se propaga para que el bus reintente y no se registra el evento.
    [Fact]
    public async Task MsPosNoDisponible_PropagaErrorSinRegistrarEvento()
    {
        _resolvedor = Substitute.For<IResolvedorUsuarioPostulante>();
        _directorio.ObtenerUsuarioIdAsync(M.PostulanteId, Arg.Any<CancellationToken>())
            .ThrowsAsync(new DependenciaNoDisponibleException("MS-POS caído"));

        var accion = () => CrearSut().EjecutarAsync(new NotificarPostulacionRecibidaCommand(
            M.EventId, M.CorrelationId, M.PostulacionId, M.Codigo, M.PostulanteId, M.ProgramaId, M.PeriodoId));

        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
        _notificacionesCreadas.Should().BeEmpty();
        await _eventos.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
    }

    // HU-29A: un fallo del servidor de correo no revierte la notificación ni propaga el error.
    [Fact]
    public async Task FalloDeCorreo_NoBloqueaYLaNotificacionQuedaFallida()
    {
        _correo.EnviarAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("SMTP caído"));

        var resultado = await CrearSut().EjecutarAsync(new NotificarResultadoElegibilidadCommand(
            M.EventId, M.CorrelationId, M.PostulacionId, M.Codigo, M.PostulanteId, Elegible: true));

        resultado.Procesado.Should().BeTrue();
        var notificacion = _notificacionesCreadas.Should().ContainSingle().Subject;
        notificacion.TipoHito.Should().Be(TipoHitoNotificacion.PostulacionElegible);
        notificacion.EstadoEnvio.Should().Be(EstadoEnvioNotificacion.Fallida);
    }

    // HU-29A + HU-30A: documento observado notifica y abre el plazo de subsanación en fecha de Caracas.
    [Fact]
    public async Task DocumentoRechazado_NotificaYRegistraPlazoDeSubsanacion()
    {
        _expedientes.ObtenerAsync(TipoExpedienteDestinatario.Postulacion, M.PostulacionId, Arg.Any<CancellationToken>())
            .Returns(M.ExpedientePostulacion());
        // 03/01/2027 02:00 UTC = 02/01/2027 22:00 en Caracas.
        var fechaLimite = new DateTimeOffset(2027, 1, 3, 2, 0, 0, TimeSpan.Zero);

        var resultado = await CrearSut().EjecutarAsync(new NotificarDocumentoRechazadoCommand(
            M.EventId, M.CorrelationId, M.PostulacionId, M.Codigo, M.PostulanteId, M.DocumentoId, "Constancia ilegible", fechaLimite));

        resultado.PlazosRegistrados.Should().Be(1);
        var notificacion = _notificacionesCreadas.Should().ContainSingle().Subject;
        notificacion.TipoHito.Should().Be(TipoHitoNotificacion.DocumentoPostulacionRechazado);
        notificacion.AccionEsperada.Should().Contain("02/01/2027");

        var plazo = _plazosCreados.Should().ContainSingle().Subject;
        plazo.TipoPlazo.Should().Be(TipoPlazoVencimiento.SubsanacionDocumental);
        plazo.ReferenciaId.Should().Be(M.DocumentoId);
        plazo.UsuarioDestinatarioId.Should().Be(M.UsuarioSub);
        plazo.ProgramaBecaId.Should().Be(M.ProgramaId);
        plazo.FechaLimite.Should().Be(new DateOnly(2027, 1, 2));
    }

    // RN-PLT-06: subsanar el documento cierra su plazo para que no reciba más recordatorios.
    [Fact]
    public async Task DocumentoSubsanado_CierraElPlazoPendienteSinNotificar()
    {
        var plazo = M.PlazoPendiente(TipoPlazoVencimiento.SubsanacionDocumental, M.DocumentoId, M.HoyCaracas.AddDays(5));
        _plazos.ListarPendientesPorReferenciaAsync(TipoPlazoVencimiento.SubsanacionDocumental, M.DocumentoId, Arg.Any<CancellationToken>())
            .Returns([plazo]);

        var resultado = await CrearSut().EjecutarAsync(new RegistrarDocumentoSubsanadoCommand(
            M.EventId, M.CorrelationId, M.PostulacionId, M.PostulanteId, M.DocumentoId));

        resultado.PlazosCerrados.Should().Be(1);
        plazo.Cumplido.Should().BeTrue();
        _notificacionesCreadas.Should().BeEmpty();
    }

    // HU-29A + HU-30A: la activación notifica y abre los plazos de reporte académico y renovación del calendario de MS-PRG.
    [Fact]
    public async Task BecaActivada_NotificaYRegistraPlazosDeReporteYRenovacion()
    {
        _calendario.ObtenerFechaLimiteReporteAcademicoAsync(M.ProgramaId, M.PeriodoId, Arg.Any<CancellationToken>())
            .Returns(new DateOnly(2027, 3, 15));
        _calendario.ObtenerFinVentanaRenovacionAsync(M.ProgramaId, M.PeriodoId, Arg.Any<CancellationToken>())
            .Returns(new DateOnly(2027, 4, 30));

        var resultado = await CrearSut().EjecutarAsync(Historial("BECA", "ACTIVA", "OTORGADA"));

        resultado.PlazosRegistrados.Should().Be(2);
        _notificacionesCreadas.Should().ContainSingle(n => n.TipoHito == TipoHitoNotificacion.BecaActivada);
        _plazosCreados.Should().ContainSingle(p =>
            p.TipoPlazo == TipoPlazoVencimiento.EntregaReporteAcademico
            && p.BecaId == M.BecaId
            && p.PeriodoAcademicoId == M.PeriodoId
            && p.FechaLimite == new DateOnly(2027, 3, 15));
        _plazosCreados.Should().ContainSingle(p =>
            p.TipoPlazo == TipoPlazoVencimiento.SolicitudRenovacion
            && p.ReferenciaId == M.BecaId
            && p.FechaLimite == new DateOnly(2027, 4, 30));
        _expedientesCreados.Should().ContainSingle(e => e.TipoExpediente == TipoExpedienteDestinatario.Beca && e.ExpedienteId == M.BecaId);
    }

    // HU-30A: sin calendario en MS-PRG la activación igual notifica, pero no inventa plazos.
    [Fact]
    public async Task BecaActivada_SinCalendario_NotificaSinRegistrarPlazos()
    {
        var resultado = await CrearSut().EjecutarAsync(Historial("BECA", "ACTIVA"));

        resultado.PlazosRegistrados.Should().Be(0);
        _notificacionesCreadas.Should().ContainSingle(n => n.TipoHito == TipoHitoNotificacion.BecaActivada);
        _plazosCreados.Should().BeEmpty();
    }

    [Fact]
    public async Task BecaActivaTrasSuspension_NotificaReactivacion()
    {
        await CrearSut().EjecutarAsync(Historial("BECA", "ACTIVA", "SUSPENDIDA"));

        _notificacionesCreadas.Should().ContainSingle(n => n.TipoHito == TipoHitoNotificacion.BecaReactivada);
    }

    [Fact]
    public async Task BecaSuspendida_NotificaConPrioridadAlta()
    {
        await CrearSut().EjecutarAsync(Historial("BECA", "SUSPENDIDA", "ACTIVA"));

        _notificacionesCreadas.Should().ContainSingle(n =>
            n.TipoHito == TipoHitoNotificacion.BecaSuspendida && n.Prioridad == PrioridadNotificacion.Alta);
    }

    // RN-PLT-06: una beca revocada cierra todos sus plazos pendientes.
    [Fact]
    public async Task BecaRevocada_NotificaYCierraPlazosDeLaBeca()
    {
        var reporte = M.PlazoPendiente(TipoPlazoVencimiento.EntregaReporteAcademico, M.BecaId, M.HoyCaracas.AddDays(10));
        var renovacion = M.PlazoPendiente(TipoPlazoVencimiento.SolicitudRenovacion, M.BecaId, M.HoyCaracas.AddDays(40));
        _plazos.ListarPendientesPorBecaAsync(M.BecaId, Arg.Any<CancellationToken>()).Returns([reporte, renovacion]);

        var resultado = await CrearSut().EjecutarAsync(Historial("BECA", "REVOCADA", "SUSPENDIDA"));

        resultado.PlazosCerrados.Should().Be(2);
        reporte.Cumplido.Should().BeTrue();
        renovacion.Cumplido.Should().BeTrue();
        _notificacionesCreadas.Should().ContainSingle(n =>
            n.TipoHito == TipoHitoNotificacion.BecaFinalizada && n.Prioridad == PrioridadNotificacion.Alta);
    }

    // RN-PLT-06: responder la oferta cierra el plazo de aceptación.
    [Fact]
    public async Task OfertaAceptada_CierraPlazoDeAceptacionSinNotificar()
    {
        var plazo = M.PlazoPendiente(TipoPlazoVencimiento.AceptacionOferta, M.OfertaId, M.HoyCaracas.AddDays(3));
        _plazos.ListarPendientesPorReferenciaAsync(TipoPlazoVencimiento.AceptacionOferta, M.OfertaId, Arg.Any<CancellationToken>())
            .Returns([plazo]);

        var resultado = await CrearSut().EjecutarAsync(Historial("OFERTA_BECA", "ACEPTADA", "PENDIENTE_RESPUESTA", M.OfertaId));

        resultado.PlazosCerrados.Should().Be(1);
        resultado.CodigoAdvertencia.Should().Be(ResultadoProcesamientoHitoPostulante.AdvertenciaHitoSinNotificacion);
        plazo.Cumplido.Should().BeTrue();
        _notificacionesCreadas.Should().BeEmpty();
    }

    [Fact]
    public async Task CompromisoRechazado_NotificaAlBecario()
    {
        var compromisoId = Guid.NewGuid();
        await CrearSut().EjecutarAsync(Historial("COMPROMISO_BECARIO", "RECHAZADO", "EN_REVISION", compromisoId));

        _notificacionesCreadas.Should().ContainSingle(n =>
            n.TipoHito == TipoHitoNotificacion.CompromisoBecarioRechazado && n.EntidadId == compromisoId);
    }

    // HU-29A + HU-30A: la oferta emitida notifica con la fecha límite y abre el plazo de aceptación.
    [Fact]
    public async Task OfertaEmitida_ConTitularProyectado_NotificaYRegistraPlazo()
    {
        _expedientes.ObtenerAsync(TipoExpedienteDestinatario.Postulacion, M.PostulacionId, Arg.Any<CancellationToken>())
            .Returns(M.ExpedientePostulacion());

        var resultado = await CrearSut().EjecutarAsync(new NotificarOfertaBecaEmitidaCommand(
            M.EventId, M.CorrelationId, M.BecaId, M.OfertaId, M.PostulacionId, M.ProgramaId, M.PeriodoId,
            new DateTimeOffset(2027, 1, 10, 23, 59, 0, TimeSpan.FromHours(-4))));

        var notificacion = _notificacionesCreadas.Should().ContainSingle().Subject;
        notificacion.TipoHito.Should().Be(TipoHitoNotificacion.OfertaBecaEmitida);
        notificacion.AccionEsperada.Should().Contain("10/01/2027");
        notificacion.UrlAccion.Should().Be("/mis-ofertas");
        resultado.PlazosRegistrados.Should().Be(1);
        _plazosCreados.Single().TipoPlazo.Should().Be(TipoPlazoVencimiento.AceptacionOferta);
        _plazosCreados.Single().FechaLimite.Should().Be(new DateOnly(2027, 1, 10));
    }

    // Consistencia eventual: si el titular aún no está proyectado, se pide reintento al bus.
    [Fact]
    public async Task OfertaEmitida_SinTitularProyectado_LanzaExcepcionTransitoria()
    {
        var accion = () => CrearSut().EjecutarAsync(new NotificarOfertaBecaEmitidaCommand(
            M.EventId, M.CorrelationId, M.BecaId, M.OfertaId, M.PostulacionId, M.ProgramaId, M.PeriodoId, M.AhoraUtc.AddDays(7)));

        await accion.Should().ThrowAsync<ExpedienteDestinatarioNoProyectadoException>();
        _notificacionesCreadas.Should().BeEmpty();
    }

    [Fact]
    public async Task DesembolsoFallido_NotificaConPrioridadAltaAlTitularDeLaBeca()
    {
        _expedientes.ObtenerAsync(TipoExpedienteDestinatario.Beca, M.BecaId, Arg.Any<CancellationToken>())
            .Returns(M.ExpedienteBeca());

        await CrearSut().EjecutarAsync(new NotificarDesembolsoCommand(
            M.EventId, M.CorrelationId, M.BecaId, M.DesembolsoId, Exitoso: false));

        var notificacion = _notificacionesCreadas.Should().ContainSingle().Subject;
        notificacion.TipoHito.Should().Be(TipoHitoNotificacion.DesembolsoFallido);
        notificacion.Prioridad.Should().Be(PrioridadNotificacion.Alta);
        notificacion.UsuarioDestinatarioId.Should().Be(M.UsuarioSub);
        notificacion.EntidadId.Should().Be(M.DesembolsoId);
    }

    [Fact]
    public async Task DesembolsoConfirmado_NotificaSinExponerMontos()
    {
        _expedientes.ObtenerAsync(TipoExpedienteDestinatario.Beca, M.BecaId, Arg.Any<CancellationToken>())
            .Returns(M.ExpedienteBeca());

        await CrearSut().EjecutarAsync(new NotificarDesembolsoCommand(
            M.EventId, M.CorrelationId, M.BecaId, M.DesembolsoId, Exitoso: true));

        var notificacion = _notificacionesCreadas.Should().ContainSingle().Subject;
        notificacion.TipoHito.Should().Be(TipoHitoNotificacion.DesembolsoConfirmado);
        notificacion.Mensaje.Should().NotContainAny("USD", "VES", "$");
    }

    // RN-PLT-06: solicitar la renovación cierra su plazo.
    [Fact]
    public async Task RenovacionSolicitada_CierraPlazoDeSolicitud()
    {
        var plazo = M.PlazoPendiente(TipoPlazoVencimiento.SolicitudRenovacion, M.BecaId, M.HoyCaracas.AddDays(20));
        _plazos.ListarPendientesPorReferenciaAsync(TipoPlazoVencimiento.SolicitudRenovacion, M.BecaId, Arg.Any<CancellationToken>())
            .Returns([plazo]);

        var resultado = await CrearSut().EjecutarAsync(new RegistrarRenovacionSolicitadaCommand(M.EventId, M.CorrelationId, M.BecaId));

        resultado.PlazosCerrados.Should().Be(1);
        plazo.Cumplido.Should().BeTrue();
    }

    // HU-30A: la reapertura de la subsanación reprograma un plazo ya cumplido.
    [Fact]
    public async Task SubsanacionReabierta_ReprogramaPlazoExistente()
    {
        _expedientes.ObtenerAsync(TipoExpedienteDestinatario.Postulacion, M.PostulacionId, Arg.Any<CancellationToken>())
            .Returns(M.ExpedientePostulacion());
        var plazo = M.PlazoPendiente(TipoPlazoVencimiento.SubsanacionDocumental, M.DocumentoId, M.HoyCaracas.AddDays(1));
        plazo.MarcarCumplido(M.AhoraUtc);
        _plazos.ObtenerPorClaveAsync(TipoPlazoVencimiento.SubsanacionDocumental, M.DocumentoId, M.UsuarioSub, Arg.Any<CancellationToken>())
            .Returns(plazo);

        var resultado = await CrearSut().EjecutarAsync(new NotificarSubsanacionReabiertaCommand(
            M.EventId, M.CorrelationId, M.PostulacionId, M.Codigo, M.PostulanteId,
            new DateTimeOffset(2027, 1, 8, 12, 0, 0, TimeSpan.Zero), [M.DocumentoId]));

        resultado.PlazosRegistrados.Should().Be(1);
        plazo.Cumplido.Should().BeFalse();
        plazo.FechaLimite.Should().Be(new DateOnly(2027, 1, 8));
        _notificacionesCreadas.Should().ContainSingle(n => n.TipoHito == TipoHitoNotificacion.SubsanacionDocumentalReabierta);
    }

    private static ProcesarRevisionSuspensionCommand Revision() =>
        new(M.EventId, M.CorrelationId, M.BecaId, Guid.NewGuid(), M.ProgramaId, M.PeriodoId,
            M.HoyCaracas.AddDays(7), Reanudada: false);

    [Fact]
    public async Task Revision_UsaElSujetoDelTitularSinRepetirElAvisoDelHistorial()
    {
        _expedientes.ObtenerAsync(TipoExpedienteDestinatario.Beca, M.BecaId, Arg.Any<CancellationToken>())
            .Returns(M.ExpedienteBeca());
        var command = Revision();

        var resultado = await CrearSut().EjecutarAsync(command);

        resultado.PlazosRegistrados.Should().Be(1);
        var plazo = _plazosCreados.Should().ContainSingle().Subject;
        plazo.ReferenciaId.Should().Be(command.SuspensionId);
        plazo.UsuarioDestinatarioId.Should().Be(M.UsuarioSub);
        plazo.FechaLimite.Should().Be(command.FechaRevisionProgramada!.Value);
        _notificacionesCreadas.Should().BeEmpty();
        _cuerposCorreo.Should().BeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Revision_SinProyeccionOIdentidad_NoConfirmaElEventoParaPermitirReentrega(bool proyectado)
    {
        if (proyectado)
        {
            _expedientes.ObtenerAsync(TipoExpedienteDestinatario.Beca, M.BecaId, Arg.Any<CancellationToken>())
                .Returns(M.ExpedienteBeca());
        }

        _resolvedor = Substitute.For<IResolvedorUsuarioPostulante>();
        var accion = () => CrearSut().EjecutarAsync(Revision());

        await accion.Should().ThrowAsync<ExpedienteDestinatarioNoProyectadoException>();
        await _eventos.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
        _plazosCreados.Should().BeEmpty();
    }

    [Fact]
    public async Task Revision_ProgramaDistintoAlExpediente_RechazaSinAbrirPlazo()
    {
        _expedientes.ObtenerAsync(TipoExpedienteDestinatario.Beca, M.BecaId, Arg.Any<CancellationToken>())
            .Returns(M.ExpedienteBeca());
        var accion = () => CrearSut().EjecutarAsync(Revision() with { ProgramaBecaId = Guid.NewGuid() });

        await accion.Should().ThrowAsync<NotificacionComiteInvalidaException>();
        await _eventos.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
        _plazosCreados.Should().BeEmpty();
    }

    [Fact]
    public async Task Revision_Indefinida_NoRequiereTitularNiGeneraPlazo()
    {
        var resultado = await CrearSut().EjecutarAsync(Revision() with { FechaRevisionProgramada = null });

        resultado.Procesado.Should().BeTrue();
        _plazosCreados.Should().BeEmpty();
        await _resolvedor.DidNotReceiveWithAnyArgs().ResolverPorPostulanteIdAsync(default, default);
    }
}
