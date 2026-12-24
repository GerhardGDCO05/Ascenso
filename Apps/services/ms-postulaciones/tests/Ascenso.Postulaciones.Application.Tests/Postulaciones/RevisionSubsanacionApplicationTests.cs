using Ascenso.Postulaciones.Application.Auditoria.Eventos;
using Ascenso.Postulaciones.Application.Auditoria.Interfaces;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.Postulaciones.Comandos.AprobarDocumentoPostulacion;
using Ascenso.Postulaciones.Application.Postulaciones.Comandos.ReabrirSubsanacionDocumental;
using Ascenso.Postulaciones.Application.Postulaciones.Comandos.RechazarDocumentoPostulacion;
using Ascenso.Postulaciones.Application.Postulaciones.Comandos.SubsanarDocumentoPostulacion;
using Ascenso.Postulaciones.Application.Postulaciones.Comandos.VencerSubsanacionDocumentos;
using Ascenso.Postulaciones.Domain.Borradores.Agregados;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using Ascenso.Postulaciones.Domain.Postulaciones.Agregados;
using Ascenso.Postulaciones.Domain.Postulaciones.Eventos;
using Ascenso.Postulaciones.Domain.Postulantes.Agregados;
using Ascenso.Postulaciones.Domain.Postulantes.ObjetosValor;
using FluentAssertions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Ascenso.Postulaciones.Application.Tests.Postulaciones;

public sealed class RevisionSubsanacionApplicationTests
{
    private static readonly DateTimeOffset _fechaCierreGlobal = new(2026, 12, 10, 3, 59, 59, TimeSpan.Zero);
    private static readonly DateTimeOffset _fechaLimiteSubsanacion = new(2026, 12, 15, 3, 59, 59, TimeSpan.Zero);
    private static readonly DateTimeOffset _ahoraPostCierreGlobal = new(2026, 12, 12, 14, 0, 0, TimeSpan.Zero);
    private static readonly Guid _postulanteUsuarioId = Guid.Parse("01900000-0000-7000-8000-000000000401");
    private static readonly Guid _otroUsuarioId = Guid.Parse("01900000-0000-7000-8000-000000000402");
    private static readonly Guid _coordinadorId = Guid.Parse("01900000-0000-7000-8000-000000000403");
    private static readonly Guid _reqCedulaId = Guid.Parse("01900000-0000-7000-8000-000000000410");
    private static readonly Guid _reqNotasId = Guid.Parse("01900000-0000-7000-8000-000000000411");

    [Fact]
    public async Task RechazarDocumento_SinFechaExplicita_UsaFechaLimiteDeConvocatoriaAuditaYPublicaEvento()
    {
        var esc = CrearEscenario(usuarioActualId: _coordinadorId);

        var dto = await esc.HandlerRechazar.HandleAsync(
            new RechazarDocumentoPostulacionCommand(
                esc.Postulacion.Id,
                _reqCedulaId,
                "Falta reverso de la cédula.",
                EsAccesoGlobal: false,
                ProgramasAutorizados: [esc.Postulacion.ProgramaBecaId]));

        dto.Estado.Should().Be("RECHAZADO");
        dto.MotivoRechazo.Should().Be("Falta reverso de la cédula.");
        dto.FechaLimiteCorreccion.Should().Be(_fechaLimiteSubsanacion);
        dto.PuedeSubsanar.Should().BeTrue();

        await esc.Auditoria.Received(1).PublicarRevisionDocumentalAsync(
            Arg.Is<EventoAuditoriaRevisionDocumental>(e =>
                e.Accion == EventoAuditoriaRevisionDocumental.AccionDocumentoRechazado
                && e.DocumentoRequeridoId == _reqCedulaId),
            Arg.Any<CancellationToken>());
        await esc.Eventos.Received(1).PublicarDocumentoRechazadoAsync(
            Arg.Is<DocumentoPostulacionRechazadoEvento>(e =>
                e.PostulacionId == esc.Postulacion.Id
                && e.FechaLimiteCorreccion == _fechaLimiteSubsanacion),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RechazarDocumento_ConFechaPosteriorALaConvocatoria_LanzaMotivoRechazoInvalido()
    {
        var esc = CrearEscenario(usuarioActualId: _coordinadorId);
        var fechaExcedida = _fechaLimiteSubsanacion.AddDays(1);

        var accion = () => esc.HandlerRechazar.HandleAsync(
            new RechazarDocumentoPostulacionCommand(
                esc.Postulacion.Id,
                _reqCedulaId,
                "Falta sello institucional.",
                fechaExcedida,
                EsAccesoGlobal: false,
                ProgramasAutorizados: [esc.Postulacion.ProgramaBecaId]));

        await accion.Should()
            .ThrowAsync<MotivoRechazoInvalidoException>()
            .Where(ex => ex.EstadoHttp == 422);
    }

    [Fact]
    public async Task RechazarDocumento_CuandoCoordinadorTieneConflictoInteres_LanzaCoordinadorConConflictoInteres()
    {
        var esc = CrearEscenario(usuarioActualId: _coordinadorId, coordinadorConConflicto: true);

        var accion = () => esc.HandlerRechazar.HandleAsync(
            new RechazarDocumentoPostulacionCommand(
                esc.Postulacion.Id,
                _reqCedulaId,
                "Motivo válido.",
                EsAccesoGlobal: false,
                ProgramasAutorizados: [esc.Postulacion.ProgramaBecaId]));

        await accion.Should()
            .ThrowAsync<CoordinadorConConflictoInteresException>()
            .Where(ex => ex.Codigo == "COORDINADOR_CON_CONFLICTO_INTERES" && ex.EstadoHttp == 409);
    }

    [Fact]
    public async Task SubsanarDocumento_ConConvocatoriaGlobalCerradaYPlazoVigente_CreaVersion2SinBorrarVersion1YPublicaEvento()
    {
        var esc = CrearEscenario(usuarioActualId: _postulanteUsuarioId, ahoraUtc: _ahoraPostCierreGlobal);
        esc.Postulacion.RechazarDocumento(
            _reqCedulaId,
            "Documento borroso.",
            _fechaLimiteSubsanacion,
            _coordinadorId,
            _ahoraPostCierreGlobal.AddHours(-2));

        using var stream = new MemoryStream("%PDF-1.7 corregido"u8.ToArray());
        var dto = await esc.HandlerSubsanar.HandleAsync(
            new SubsanarDocumentoPostulacionCommand(
                esc.Postulacion.Id,
                _reqCedulaId,
                "cedula_corregida.pdf",
                "application/pdf",
                stream));

        dto.Estado.Should().Be("CORREGIDO");
        dto.Congelado.Should().BeTrue();
        dto.VersionActual.Should().Be(2);
        dto.Historial.Should().HaveCount(2);
        dto.Historial.Select(h => h.NumeroVersion).Should().Equal(1, 2);

        esc.Almacenamiento.RutasEliminadas.Should().BeEmpty();
        esc.Almacenamiento.RutasSubidas.Should().ContainSingle(r => r.Contains("/v2/"));

        await esc.Eventos.Received(1).PublicarDocumentoSubsanadoAsync(
            Arg.Is<DocumentoPostulacionSubsanadoEvento>(e =>
                e.PostulacionId == esc.Postulacion.Id
                && e.NuevaVersion == 2),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SubsanarDocumento_ConPlazoVencido_LanzaPlazoSubsanacionVencidoSinSubirArchivo()
    {
        var esc = CrearEscenario(
            usuarioActualId: _postulanteUsuarioId,
            ahoraUtc: _fechaLimiteSubsanacion.AddSeconds(1));
        esc.Postulacion.RechazarDocumento(
            _reqCedulaId,
            "Documento borroso.",
            _fechaLimiteSubsanacion,
            _coordinadorId,
            _ahoraPostCierreGlobal);

        using var stream = new MemoryStream("%PDF-1.7 tardio"u8.ToArray());
        var accion = () => esc.HandlerSubsanar.HandleAsync(
            new SubsanarDocumentoPostulacionCommand(
                esc.Postulacion.Id,
                _reqCedulaId,
                "cedula_tardia.pdf",
                "application/pdf",
                stream));

        await accion.Should()
            .ThrowAsync<PlazoSubsanacionVencidoException>()
            .Where(ex => ex.Codigo == "PLAZO_SUBSANACION_VENCIDO" && ex.EstadoHttp == 409);
        esc.Almacenamiento.RutasSubidas.Should().BeEmpty();
    }

    [Fact]
    public async Task SubsanarDocumento_ConArchivoMayorA5Mb_LanzaDocumentoSoporteInvalidoSinSubirArchivo()
    {
        var esc = CrearEscenario(usuarioActualId: _postulanteUsuarioId, ahoraUtc: _ahoraPostCierreGlobal);
        esc.Postulacion.RechazarDocumento(
            _reqCedulaId,
            "Documento borroso.",
            _fechaLimiteSubsanacion,
            _coordinadorId,
            _ahoraPostCierreGlobal.AddHours(-1));

        var bytesExcedidos = new byte[(5 * 1024 * 1024) + 1];
        "%PDF-1.7\n"u8.ToArray().CopyTo(bytesExcedidos, 0);
        using var stream = new MemoryStream(bytesExcedidos);

        var accion = () => esc.HandlerSubsanar.HandleAsync(
            new SubsanarDocumentoPostulacionCommand(
                esc.Postulacion.Id,
                _reqCedulaId,
                "pesado.pdf",
                "application/pdf",
                stream));

        await accion.Should()
            .ThrowAsync<DocumentoSoporteInvalidoException>()
            .Where(ex => ex.EstadoHttp == 422);
        esc.Almacenamiento.RutasSubidas.Should().BeEmpty();
    }

    [Fact]
    public async Task SubsanarDocumento_CuandoFallaCommitPorConcurrencia_EliminaArchivoHuerfanoNuevoYPropagaConflicto()
    {
        var esc = CrearEscenario(usuarioActualId: _postulanteUsuarioId, ahoraUtc: _ahoraPostCierreGlobal);
        esc.Postulacion.RechazarDocumento(
            _reqCedulaId,
            "Documento borroso.",
            _fechaLimiteSubsanacion,
            _coordinadorId,
            _ahoraPostCierreGlobal.AddHours(-1));
        esc.UnitOfWork.GuardarCambiosAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new ExcepcionConflictoConcurrencia("Conflicto concurrente."));

        using var stream = new MemoryStream("%PDF-1.7 v2"u8.ToArray());
        var accion = () => esc.HandlerSubsanar.HandleAsync(
            new SubsanarDocumentoPostulacionCommand(
                esc.Postulacion.Id,
                _reqCedulaId,
                "cedula_v2.pdf",
                "application/pdf",
                stream));

        await accion.Should().ThrowAsync<ExcepcionConflictoConcurrencia>();
        esc.Almacenamiento.RutasEliminadas.Should().ContainSingle();
    }

    [Fact]
    public async Task SubsanarDocumento_CuandoPostulacionPerteneceAOtroPostulante_LanzaPostulacionNoEncontrada()
    {
        var esc = CrearEscenario(usuarioActualId: _otroUsuarioId, ahoraUtc: _ahoraPostCierreGlobal);
        var otroPostulante = CrearPostulanteCompleto(_otroUsuarioId);
        esc.PostulanteRepo.ObtenerPorUsuarioIdAsync(_otroUsuarioId, Arg.Any<CancellationToken>())
            .Returns(otroPostulante);

        using var stream = new MemoryStream("%PDF-1.7 v2"u8.ToArray());
        var accion = () => esc.HandlerSubsanar.HandleAsync(
            new SubsanarDocumentoPostulacionCommand(
                esc.Postulacion.Id,
                _reqCedulaId,
                "cedula.pdf",
                "application/pdf",
                stream));

        await accion.Should().ThrowAsync<PostulacionNoEncontradaException>();
    }

    [Fact]
    public async Task VencerSubsanacionDocumentos_ConDocumentoVencido_TransicionaANoElegiblePorCausaDocumental()
    {
        var esc = CrearEscenario(
            usuarioActualId: _coordinadorId,
            ahoraUtc: _fechaLimiteSubsanacion.AddMinutes(1));
        esc.Postulacion.RechazarDocumento(
            _reqCedulaId,
            "Documento borroso.",
            _fechaLimiteSubsanacion,
            _coordinadorId,
            _ahoraPostCierreGlobal);

        var vencidas = await esc.HandlerVencer.HandleAsync(new VencerSubsanacionDocumentosCommand());

        vencidas.Should().Be(1);
        esc.Postulacion.Estado.Should().Be(EstadoPostulacion.NoElegible);
        esc.Postulacion.CausaNoElegibilidad.Should().Be(CausaNoElegibilidad.DocumentacionNoSubsanada);
        await esc.Auditoria.Received(1).PublicarRevisionDocumentalAsync(
            Arg.Is<EventoAuditoriaRevisionDocumental>(e =>
                e.Accion == EventoAuditoriaRevisionDocumental.AccionSubsanacionVencida),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task VencerSubsanacionDocumentos_ConConflictoDeConcurrencia_OmiteSinFalloYRetornaCero()
    {
        var esc = CrearEscenario(
            usuarioActualId: _coordinadorId,
            ahoraUtc: _fechaLimiteSubsanacion.AddMinutes(1));
        esc.Postulacion.RechazarDocumento(
            _reqCedulaId,
            "Documento borroso.",
            _fechaLimiteSubsanacion,
            _coordinadorId,
            _ahoraPostCierreGlobal);
        esc.UnitOfWork.GuardarCambiosAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new ExcepcionConflictoConcurrencia("Concurrencia"));

        var vencidas = await esc.HandlerVencer.HandleAsync(new VencerSubsanacionDocumentosCommand());

        vencidas.Should().Be(0);
    }

    [Fact]
    public async Task ReabrirSubsanacionDocumental_ConFechaPosteriorAlCierreEvaluacion_LanzaReaperturaSubsanacionInvalida()
    {
        var nuevaFechaExcedida = _fechaLimiteSubsanacion.AddDays(10);
        var esc = CrearEscenario(usuarioActualId: _coordinadorId, ahoraUtc: _fechaLimiteSubsanacion.AddHours(2));
        esc.Postulacion.RechazarDocumento(
            _reqCedulaId,
            "Documento borroso.",
            _fechaLimiteSubsanacion,
            _coordinadorId,
            _ahoraPostCierreGlobal);
        esc.Postulacion.VencerSubsanacion(_fechaLimiteSubsanacion.AddHours(1), Guid.NewGuid());

        var accion = () => esc.HandlerReabrir.HandleAsync(
            new ReabrirSubsanacionDocumentalCommand(
                esc.Postulacion.Id,
                "Incidencia técnica verificada durante la ventana de carga.",
                nuevaFechaExcedida,
                EsAccesoGlobal: false,
                ProgramasAutorizados: [esc.Postulacion.ProgramaBecaId]));

        await accion.Should()
            .ThrowAsync<ReaperturaSubsanacionInvalidaException>()
            .Where(ex => ex.EstadoHttp == 422);
    }

    [Fact]
    public async Task ReabrirSubsanacionDocumental_SobreNoElegibleDocumental_DevuelveAEnVerificacionAuditaYPublicaEvento()
    {
        var instanteReapertura = _fechaLimiteSubsanacion.AddHours(2);
        var nuevaFecha = _fechaLimiteSubsanacion.AddDays(3);
        var esc = CrearEscenario(usuarioActualId: _coordinadorId, ahoraUtc: instanteReapertura);
        esc.Postulacion.RechazarDocumento(
            _reqCedulaId,
            "Documento borroso.",
            _fechaLimiteSubsanacion,
            _coordinadorId,
            _ahoraPostCierreGlobal);
        esc.Postulacion.VencerSubsanacion(_fechaLimiteSubsanacion.AddHours(1), Guid.NewGuid());

        var dto = await esc.HandlerReabrir.HandleAsync(
            new ReabrirSubsanacionDocumentalCommand(
                esc.Postulacion.Id,
                "Incidencia técnica verificada durante la ventana de carga.",
                nuevaFecha,
                EsAccesoGlobal: false,
                ProgramasAutorizados: [esc.Postulacion.ProgramaBecaId]));

        dto.Estado.Should().Be("EN_VERIFICACION");
        dto.CausaNoElegibilidad.Should().BeNull();
        dto.Documentos.Single(d => d.DocumentoRequeridoId == _reqCedulaId).PuedeSubsanar.Should().BeTrue();
        dto.Documentos.Single(d => d.DocumentoRequeridoId == _reqNotasId).PuedeSubsanar.Should().BeFalse();

        await esc.Auditoria.Received(1).PublicarRevisionDocumentalAsync(
            Arg.Is<EventoAuditoriaRevisionDocumental>(e =>
                e.Accion == EventoAuditoriaRevisionDocumental.AccionSubsanacionReabierta),
            Arg.Any<CancellationToken>());
        await esc.Eventos.Received(1).PublicarSubsanacionReabiertaAsync(
            Arg.Is<SubsanacionDocumentalReabiertaEvento>(e =>
                e.PostulacionId == esc.Postulacion.Id
                && e.NuevaFechaLimiteCorreccion == nuevaFecha),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ReabrirSubsanacionDocumental_CuandoCoordinadorTieneConflictoInteres_LanzaCoordinadorConConflictoInteres()
    {
        var esc = CrearEscenario(
            usuarioActualId: _coordinadorId,
            ahoraUtc: _fechaLimiteSubsanacion.AddHours(2),
            coordinadorConConflicto: true);

        var accion = () => esc.HandlerReabrir.HandleAsync(
            new ReabrirSubsanacionDocumentalCommand(
                esc.Postulacion.Id,
                "Justificación suficiente de al menos diez caracteres.",
                _fechaLimiteSubsanacion.AddDays(2),
                EsAccesoGlobal: false,
                ProgramasAutorizados: [esc.Postulacion.ProgramaBecaId]));

        await accion.Should().ThrowAsync<CoordinadorConConflictoInteresException>();
    }

    [Fact]
    public async Task AprobarDocumento_AlAprobarUltimoObligatorio_TransicionaAutomaticamenteAEnEvaluacion()
    {
        var esc = CrearEscenario(usuarioActualId: _coordinadorId);

        var trasPrimero = await esc.HandlerAprobar.HandleAsync(
            new AprobarDocumentoPostulacionCommand(
                esc.Postulacion.Id,
                _reqCedulaId,
                EsAccesoGlobal: false,
                ProgramasAutorizados: [esc.Postulacion.ProgramaBecaId]));
        trasPrimero.Estado.Should().Be("EN_VERIFICACION");
        await esc.Eventos.DidNotReceive().PublicarPostulacionElegibleParaEvaluacionAsync(
            Arg.Any<PostulacionElegibleParaEvaluacionEvento>(),
            Arg.Any<CancellationToken>());

        var trasSegundo = await esc.HandlerAprobar.HandleAsync(
            new AprobarDocumentoPostulacionCommand(
                esc.Postulacion.Id,
                _reqNotasId,
                EsAccesoGlobal: false,
                ProgramasAutorizados: [esc.Postulacion.ProgramaBecaId]));
        trasSegundo.Estado.Should().Be("EN_EVALUACION");
        trasSegundo.HistorialEstados.Should().Contain(h =>
            h.EstadoAnterior == "EN_VERIFICACION"
            && h.EstadoNuevo == "EN_EVALUACION");
        await esc.Eventos.Received(1).PublicarPostulacionElegibleParaEvaluacionAsync(
            Arg.Is<PostulacionElegibleParaEvaluacionEvento>(e =>
                e.PostulacionId == esc.Postulacion.Id),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AprobarDocumento_CoordinadorFueraDeAlcancePrograma_LanzaProgramaNoAutorizado403()
    {
        var esc = CrearEscenario(usuarioActualId: _coordinadorId);

        var accion = () => esc.HandlerAprobar.HandleAsync(
            new AprobarDocumentoPostulacionCommand(
                esc.Postulacion.Id,
                _reqCedulaId,
                EsAccesoGlobal: false,
                ProgramasAutorizados: [Guid.NewGuid()]));

        await accion.Should().ThrowAsync<ProgramaNoAutorizadoAnulacionException>();
    }

    [Fact]
    public async Task RechazarDocumento_CoordinadorFueraDeAlcancePrograma_LanzaProgramaNoAutorizado403()
    {
        var esc = CrearEscenario(usuarioActualId: _coordinadorId);

        var accion = () => esc.HandlerRechazar.HandleAsync(
            new RechazarDocumentoPostulacionCommand(
                esc.Postulacion.Id,
                _reqCedulaId,
                "Documento ilegible.",
                _ahoraPostCierreGlobal.AddDays(2),
                EsAccesoGlobal: false,
                ProgramasAutorizados: [Guid.NewGuid()]));

        await accion.Should().ThrowAsync<ProgramaNoAutorizadoAnulacionException>();
    }

    [Fact]
    public async Task ReabrirSubsanacion_CoordinadorFueraDeAlcancePrograma_LanzaProgramaNoAutorizado403()
    {
        var esc = CrearEscenario(usuarioActualId: _coordinadorId);

        var accion = () => esc.HandlerReabrir.HandleAsync(
            new ReabrirSubsanacionDocumentalCommand(
                esc.Postulacion.Id,
                "Prórroga excepcional justificada.",
                _ahoraPostCierreGlobal.AddDays(3),
                EsAccesoGlobal: false,
                ProgramasAutorizados: [Guid.NewGuid()]));

        await accion.Should().ThrowAsync<ProgramaNoAutorizadoAnulacionException>();
    }

    [Fact]
    public async Task AprobarDocumento_CuandoCoordinadorTieneConflictoInteres_LanzaCoordinadorConConflictoInteres()
    {
        var esc = CrearEscenario(usuarioActualId: _coordinadorId, coordinadorConConflicto: true);

        var accion = () => esc.HandlerAprobar.HandleAsync(
            new AprobarDocumentoPostulacionCommand(
                esc.Postulacion.Id,
                _reqCedulaId,
                EsAccesoGlobal: false,
                ProgramasAutorizados: [esc.Postulacion.ProgramaBecaId]));

        await accion.Should().ThrowAsync<CoordinadorConConflictoInteresException>();
    }

    private static EscenarioRevision CrearEscenario(
        Guid usuarioActualId,
        DateTimeOffset? ahoraUtc = null,
        bool coordinadorConConflicto = false)
    {
        var instante = ahoraUtc ?? _ahoraPostCierreGlobal;
        var postulante = CrearPostulanteCompleto(_postulanteUsuarioId);
        var convocatoria = CrearConvocatoria();
        var borrador = BorradorPostulacion.Crear(
            postulante.Id,
            convocatoria.Id,
            convocatoria.ProgramaBecaId,
            convocatoria.PeriodoAcademicoId,
            _postulanteUsuarioId,
            _fechaCierreGlobal.AddDays(-2));

        foreach (var reqId in new[] { _reqCedulaId, _reqNotasId })
        {
            borrador.RegistrarOReemplazarDocumento(
                reqId,
                $"doc-{reqId:N}.pdf",
                "application/pdf",
                1024,
                $"gs://bucket/borradores/{reqId:N}.pdf",
                new string('a', 64),
                _postulanteUsuarioId,
                _fechaCierreGlobal.AddDays(-1));
        }

        var postulacion = Postulacion.CrearDesdeBorrador(
            borrador,
            convocatoria.DocumentosRequeridos,
            _postulanteUsuarioId,
            _fechaCierreGlobal.AddHours(-1));
        postulacion.HabilitarVerificacionDocumental(
            EstadoElegibilidadAutomatica.Aprobada,
            Guid.NewGuid(),
            _fechaCierreGlobal);

        var usuarioActual = Substitute.For<IUsuarioActual>();
        usuarioActual.EstaAutenticado.Returns(true);
        usuarioActual.UsuarioId.Returns(usuarioActualId);

        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        postulanteRepo.ObtenerPorUsuarioIdAsync(_postulanteUsuarioId, Arg.Any<CancellationToken>())
            .Returns(postulante);

        var postulacionRepo = new FakePostulacionRepository();
        postulacionRepo.AgregarAsync(postulacion).GetAwaiter().GetResult();

        var convocatoriasClient = Substitute.For<IConvocatoriasClient>();
        convocatoriasClient.ObtenerPorIdAsync(convocatoria.Id, Arg.Any<CancellationToken>())
            .Returns(convocatoria);

        var verificadorConflicto = Substitute.For<IVerificadorConflictoInteresDecisor>();
        verificadorConflicto.TieneConflictoEnPostulacionesAsync(
                convocatoria.Id,
                _coordinadorId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>())
            .Returns(coordinadorConConflicto);

        var almacenamiento = new FakeAlmacenamientoArchivosBorrador();
        var unitOfWork = Substitute.For<IUnitOfWork>();
        var auditoria = Substitute.For<IPublicadorAuditoria>();
        var registradorFallo = Substitute.For<IRegistradorFalloAuditoria>();
        var eventos = Substitute.For<IPublicadorEventosPostulacion>();
        var reloj = new RelojFijo(instante);

        return new EscenarioRevision(
            postulacion,
            postulanteRepo,
            almacenamiento,
            unitOfWork,
            auditoria,
            eventos,
            new AprobarDocumentoPostulacionCommandHandler(
                usuarioActual,
                postulacionRepo,
                convocatoriasClient,
                verificadorConflicto,
                unitOfWork,
                auditoria,
                registradorFallo,
                eventos,
                reloj,
                new AprobarDocumentoPostulacionCommandValidator()),
            new RechazarDocumentoPostulacionCommandHandler(
                usuarioActual,
                postulacionRepo,
                convocatoriasClient,
                verificadorConflicto,
                unitOfWork,
                auditoria,
                registradorFallo,
                eventos,
                reloj,
                new RechazarDocumentoPostulacionCommandValidator()),
            new SubsanarDocumentoPostulacionCommandHandler(
                usuarioActual,
                postulanteRepo,
                postulacionRepo,
                convocatoriasClient,
                almacenamiento,
                unitOfWork,
                auditoria,
                registradorFallo,
                eventos,
                reloj,
                new SubsanarDocumentoPostulacionCommandValidator()),
            new ReabrirSubsanacionDocumentalCommandHandler(
                usuarioActual,
                postulacionRepo,
                convocatoriasClient,
                verificadorConflicto,
                unitOfWork,
                auditoria,
                registradorFallo,
                eventos,
                reloj,
                new ReabrirSubsanacionDocumentalCommandValidator()),
            new VencerSubsanacionDocumentosCommandHandler(
                postulacionRepo,
                unitOfWork,
                auditoria,
                registradorFallo,
                reloj));
    }

    private static Postulante CrearPostulanteCompleto(Guid usuarioId)
    {
        var postulante = Postulante.Crear(
            personaId: null,
            usuarioId,
            "12345678",
            "Ana",
            "Pérez",
            new DatosContacto("ana@example.com", "+59170000000"),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            CondicionAcademicaIngreso.Admitido,
            aceptaTratamientoDatos: true,
            _fechaCierreGlobal.AddDays(-10));

        postulante.RegistrarPerfilSocioeconomico(
            EstadoCivil.Soltero,
            17.5m,
            false,
            Ocupacion.Estudiante,
            0m,
            [],
            usuarioId,
            _fechaCierreGlobal.AddDays(-9));

        return postulante;
    }

    private static ConvocatoriaInformacion CrearConvocatoria()
    {
        var apertura = _fechaCierreGlobal.AddDays(-10);
        return new ConvocatoriaInformacion(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "CONV-2026-01",
            "Convocatoria Nacional 2026",
            Guid.NewGuid(),
            EstadoConvocatoria.Cerrada,
            apertura,
            _fechaCierreGlobal,
            _fechaLimiteSubsanacion,
            _fechaLimiteSubsanacion.AddDays(1),
            _fechaLimiteSubsanacion.AddDays(7),
            true,
            15,
            new CriteriosElegibilidadConvocatoria(15m, 18, 30, 1000m, [], []),
            [
                new DocumentoRequeridoConvocatoria(_reqCedulaId, "CEDULA", "Cédula", null, true, ["application/pdf"], 5),
                new DocumentoRequeridoConvocatoria(_reqNotasId, "NOTAS", "Notas", null, true, ["application/pdf"], 5)
            ],
            apertura.AddDays(-1),
            apertura.AddDays(-2),
            apertura.AddDays(-1));
    }

    private sealed record EscenarioRevision(
        Postulacion Postulacion,
        IPostulanteRepository PostulanteRepo,
        FakeAlmacenamientoArchivosBorrador Almacenamiento,
        IUnitOfWork UnitOfWork,
        IPublicadorAuditoria Auditoria,
        IPublicadorEventosPostulacion Eventos,
        AprobarDocumentoPostulacionCommandHandler HandlerAprobar,
        RechazarDocumentoPostulacionCommandHandler HandlerRechazar,
        SubsanarDocumentoPostulacionCommandHandler HandlerSubsanar,
        ReabrirSubsanacionDocumentalCommandHandler HandlerReabrir,
        VencerSubsanacionDocumentosCommandHandler HandlerVencer);

    private sealed class FakePostulacionRepository : IPostulacionRepository
    {
        private readonly List<Postulacion> _almacen = [];

        public Task<Postulacion?> ObtenerPorIdAsync(Guid postulacionId, CancellationToken cancellationToken = default)
            => Task.FromResult(_almacen.SingleOrDefault(p => p.Id == postulacionId));

        public Task<Postulacion?> ObtenerParaActualizarPorIdAsync(Guid postulacionId, CancellationToken cancellationToken = default)
            => Task.FromResult(_almacen.SingleOrDefault(p => p.Id == postulacionId));

        public Task<Postulacion?> ObtenerPorPostulanteYConvocatoriaAsync(Guid postulanteId, Guid convocatoriaId, CancellationToken cancellationToken = default)
            => Task.FromResult(_almacen.SingleOrDefault(p => p.PostulanteId == postulanteId && p.ConvocatoriaId == convocatoriaId));

        public Task<IReadOnlyList<Postulacion>> ListarPorPostulanteAsync(Guid postulanteId, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Postulacion>>(_almacen.Where(p => p.PostulanteId == postulanteId).ToArray());

        public Task<ResultadoListadoPostulacionesEquipo> ListarPaginadoEquipoAsync(
            FiltroListadoPostulacionesEquipo filtro,
            CancellationToken cancellationToken = default)
            => Task.FromResult(new ResultadoListadoPostulacionesEquipo([], 0));

        public Task<IReadOnlyList<Postulacion>> ListarConSubsanacionVencidaAsync(DateTimeOffset ahoraUtc, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Postulacion>>(
                _almacen.Where(p => p.Estado == EstadoPostulacion.EnVerificacion
                    && p.Documentos.Any(d => d.TienePlazoVencidoEn(ahoraUtc))).ToArray());

        public Task AgregarAsync(Postulacion postulacion, CancellationToken cancellationToken = default)
        {
            _almacen.Add(postulacion);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeAlmacenamientoArchivosBorrador : IAlmacenamientoArchivosBorrador
    {
        public List<string> RutasSubidas { get; } = [];
        public List<string> RutasEliminadas { get; } = [];

        public Task<ResultadoArchivoAlmacenado> SubirAsync(
            Stream contenido,
            string tipoMime,
            string rutaLogica,
            CancellationToken cancellationToken = default)
        {
            var ruta = $"gs://ascenso/{rutaLogica}";
            RutasSubidas.Add(ruta);
            return Task.FromResult(new ResultadoArchivoAlmacenado(ruta, new string('f', 64), contenido.Length));
        }

        public Task<UrlPrevisualizacionDocumento> GenerarUrlFirmadaLecturaAsync(
            string rutaAlmacenamiento,
            TimeSpan vigencia,
            CancellationToken cancellationToken = default)
            => Task.FromResult(new UrlPrevisualizacionDocumento("https://storage.test/signed", DateTimeOffset.UtcNow.Add(vigencia)));

        public Task<ResultadoLecturaArchivo?> AbrirLecturaAsync(
            string rutaAlmacenamiento,
            CancellationToken cancellationToken = default)
            => Task.FromResult<ResultadoLecturaArchivo?>(null);

        public Task EliminarAsync(string rutaAlmacenamiento, CancellationToken cancellationToken = default)
        {
            RutasEliminadas.Add(rutaAlmacenamiento);
            return Task.CompletedTask;
        }
    }

    private sealed class RelojFijo : TimeProvider
    {
        private readonly DateTimeOffset _instanteUtc;

        public RelojFijo(DateTimeOffset instanteUtc)
        {
            _instanteUtc = instanteUtc;
        }

        public override DateTimeOffset GetUtcNow() => _instanteUtc;
    }
}
