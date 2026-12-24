using Ascenso.Postulaciones.Application.Auditoria.Eventos;
using Ascenso.Postulaciones.Application.Auditoria.Interfaces;
using Ascenso.Postulaciones.Application.Borradores.Consultas.ObtenerResumenPrevioEnvio;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.Postulaciones.Comandos.EnviarPostulacion;
using Ascenso.Postulaciones.Application.Postulaciones.Consultas.ListarMisPostulaciones;
using Ascenso.Postulaciones.Application.Postulaciones.Consultas.ObtenerMiPostulacion;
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

public sealed class EnvioPostulacionTests
{
    private static readonly DateTimeOffset _fechaCierreUtc = new(2026, 12, 11, 3, 59, 59, TimeSpan.Zero); // 2026-12-10 23:59:59 UTC-4
    private static readonly DateTimeOffset _ahora = new(2026, 12, 7, 18, 0, 0, TimeSpan.Zero);
    private static readonly Guid _usuarioId = Guid.Parse("01900000-0000-7000-8000-000000000101");
    private static readonly Guid _otroUsuarioId = Guid.Parse("01900000-0000-7000-8000-000000000102");
    private static readonly Guid _reqCedulaId = Guid.Parse("01900000-0000-7000-8000-000000000201");
    private static readonly Guid _reqNotasId = Guid.Parse("01900000-0000-7000-8000-000000000202");
    private static readonly Guid _reqCartaOpcionalId = Guid.Parse("01900000-0000-7000-8000-000000000203");

    [Fact]
    public async Task ObtenerResumenPrevioEnvio_ConObligatorioFaltante_RetornaPuedeEnviarFalseYListaFaltantes()
    {
        var escenario = CrearEscenario(requisitosCargados: [_reqCedulaId]);

        var resumen = await escenario.HandlerResumen.HandleAsync(
            new ObtenerResumenPrevioEnvioQuery(escenario.Borrador.Id));

        resumen.PuedeEnviar.Should().BeFalse();
        resumen.ObligatoriosCargados.Should().Be(1);
        resumen.TotalObligatorios.Should().Be(2);
        resumen.DocumentosObligatoriosFaltantes.Should().ContainSingle();
        resumen.DocumentosObligatoriosFaltantes[0].DocumentoRequeridoId.Should().Be(_reqNotasId);
        resumen.DocumentosObligatoriosFaltantes[0].Nombre.Should().Be("Certificado de Notas");
        resumen.Postulante.Nombres.Should().Be("Ana");
        resumen.Postulante.EstadoPerfil.Should().Be("COMPLETO");
    }

    [Fact]
    public async Task ObtenerResumenPrevioEnvio_ConObligatoriosCompletosYOpcionalOmitido_RetornaPuedeEnviarTrue()
    {
        var escenario = CrearEscenario(requisitosCargados: [_reqCedulaId, _reqNotasId]);

        var resumen = await escenario.HandlerResumen.HandleAsync(
            new ObtenerResumenPrevioEnvioQuery(escenario.Borrador.Id));

        resumen.PuedeEnviar.Should().BeTrue();
        resumen.ObligatoriosCargados.Should().Be(2);
        resumen.TotalObligatorios.Should().Be(2);
        resumen.DocumentosObligatoriosFaltantes.Should().BeEmpty();
        resumen.DocumentosRequeridos.Should().HaveCount(3);
        resumen.DocumentosCargados.Should().HaveCount(2);
    }

    [Fact]
    public async Task ObtenerResumenPrevioEnvio_ConConvocatoriaCerrada_RetornaPuedeEnviarFalse()
    {
        var escenario = CrearEscenario(
            requisitosCargados: [_reqCedulaId, _reqNotasId],
            ahoraUtc: _fechaCierreUtc.AddSeconds(1));

        var resumen = await escenario.HandlerResumen.HandleAsync(
            new ObtenerResumenPrevioEnvioQuery(escenario.Borrador.Id));

        resumen.PuedeEnviar.Should().BeFalse();
    }

    [Fact]
    public async Task ObtenerResumenPrevioEnvio_CuandoBorradorPerteneceAOtroPostulante_LanzaBorradorNoEncontradoException()
    {
        var escenario = CrearEscenario(requisitosCargados: [_reqCedulaId, _reqNotasId]);
        var otroPostulante = CrearPostulanteCompleto(_otroUsuarioId);
        escenario.UsuarioActual.UsuarioId.Returns(_otroUsuarioId);
        escenario.PostulanteRepository.ObtenerPorUsuarioIdAsync(_otroUsuarioId, Arg.Any<CancellationToken>())
            .Returns(otroPostulante);

        var accion = () => escenario.HandlerResumen.HandleAsync(
            new ObtenerResumenPrevioEnvioQuery(escenario.Borrador.Id));

        await accion.Should().ThrowAsync<BorradorNoEncontradoException>();
    }

    [Fact]
    public async Task EnviarPostulacion_ConRequisitosCumplidos_CreaPostulacionRecibidaCierraBorradorYCongelaDocumentos()
    {
        var escenario = CrearEscenario(requisitosCargados: [_reqCedulaId, _reqNotasId, _reqCartaOpcionalId]);

        var dto = await escenario.HandlerEnviar.HandleAsync(
            new EnviarPostulacionCommand(escenario.Borrador.Id));

        dto.Estado.Should().Be("EN_VERIFICACION");
        dto.EstadoElegibilidadAutomatica.Should().Be("APROBADA");
        dto.VerificacionElegibilidad.Should().NotBeNull();
        dto.VerificacionElegibilidad!.EsElegible.Should().BeTrue();
        dto.CodigoPostulacion.Should().MatchRegex("^POST-2026-[0-9A-F]{8}$");
        dto.BorradorPostulacionId.Should().Be(escenario.Borrador.Id);
        dto.FechaEnvio.Should().Be(new DateTimeOffset(2026, 12, 7, 18, 0, 0, TimeSpan.Zero));
        dto.Documentos.Should().HaveCount(3);
        dto.Documentos.Should().OnlyContain(d => d.Congelado && d.Estado == "CARGADO" && d.VersionActual == 1);

        escenario.Borrador.Estado.Should().Be(EstadoBorrador.Enviado);
        escenario.PostulacionRepository.Almacen.Should().ContainSingle(p => p.Id == dto.Id);
        await escenario.UnitOfWork.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EnviarPostulacion_EnSegundoExacto235959UtcMenos4_PermiteEnvioExitoso()
    {
        var escenario = CrearEscenario(
            requisitosCargados: [_reqCedulaId, _reqNotasId],
            ahoraUtc: _fechaCierreUtc);

        var dto = await escenario.HandlerEnviar.HandleAsync(
            new EnviarPostulacionCommand(escenario.Borrador.Id));

        dto.Estado.Should().Be("EN_VERIFICACION");
        dto.FechaEnvio.Should().Be(new DateTimeOffset(2026, 12, 11, 3, 59, 59, TimeSpan.Zero));
    }

    [Fact]
    public async Task EnviarPostulacion_UnSegundoDespuesDelCierre000000UtcMenos4_LanzaConvocatoriaCerradaSinCrearPostulacion()
    {
        var escenario = CrearEscenario(
            requisitosCargados: [_reqCedulaId, _reqNotasId],
            ahoraUtc: _fechaCierreUtc.AddSeconds(1));

        var accion = () => escenario.HandlerEnviar.HandleAsync(
            new EnviarPostulacionCommand(escenario.Borrador.Id));

        await accion.Should()
            .ThrowAsync<ConvocatoriaCerradaException>()
            .Where(ex => ex.Codigo == "CONVOCATORIA_CERRADA" && ex.EstadoHttp == 422);
        escenario.PostulacionRepository.Almacen.Should().BeEmpty();
        escenario.Borrador.Estado.Should().Be(EstadoBorrador.EnProgreso);
    }

    [Fact]
    public async Task EnviarPostulacion_ConDocumentoObligatorioFaltante_LanzaDocumentosObligatoriosIncompletosSinModificarBorrador()
    {
        var escenario = CrearEscenario(requisitosCargados: [_reqCedulaId]);

        var accion = () => escenario.HandlerEnviar.HandleAsync(
            new EnviarPostulacionCommand(escenario.Borrador.Id));

        var ex = (await accion.Should()
            .ThrowAsync<DocumentosObligatoriosIncompletosException>()).Which;
        ex.Codigo.Should().Be("DOCUMENTOS_OBLIGATORIOS_INCOMPLETOS");
        ex.EstadoHttp.Should().Be(422);
        ex.DocumentosFaltantes.Should().Equal("Certificado de Notas");
        escenario.PostulacionRepository.Almacen.Should().BeEmpty();
        escenario.Borrador.Estado.Should().Be(EstadoBorrador.EnProgreso);
    }

    [Fact]
    public async Task EnviarPostulacion_ConOpcionalOmitido_PermiteEnvioYCongelaSoloObligatorios()
    {
        var escenario = CrearEscenario(requisitosCargados: [_reqCedulaId, _reqNotasId]);

        var dto = await escenario.HandlerEnviar.HandleAsync(
            new EnviarPostulacionCommand(escenario.Borrador.Id));

        dto.Documentos.Select(d => d.DocumentoRequeridoId)
            .Should().BeEquivalentTo([_reqCedulaId, _reqNotasId]);
    }

    [Fact]
    public async Task EnviarPostulacion_CuandoPerfilPasoAIncompleto_LanzaPerfilIncompletoSinCrearPostulacion()
    {
        var escenario = CrearEscenario(
            requisitosCargados: [_reqCedulaId, _reqNotasId],
            perfilCompleto: false);

        var accion = () => escenario.HandlerEnviar.HandleAsync(
            new EnviarPostulacionCommand(escenario.Borrador.Id));

        await accion.Should()
            .ThrowAsync<PerfilIncompletoException>()
            .Where(ex => ex.Codigo == "PERFIL_INCOMPLETO" && ex.EstadoHttp == 422);
        escenario.PostulacionRepository.Almacen.Should().BeEmpty();
        escenario.Borrador.Estado.Should().Be(EstadoBorrador.EnProgreso);
    }

    [Fact]
    public async Task EnviarPostulacion_ConBecaTotalActiva_LanzaDobleBeneficioSinCrearPostulacion()
    {
        var escenario = CrearEscenario(
            requisitosCargados: [_reqCedulaId, _reqNotasId],
            modalidadDestino: ModalidadCobertura.Total,
            becasActivas:
            [
                new BecaActivaInformacion(
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    "ACTIVA",
                    ModalidadCobertura.Total,
                    false)
            ]);

        var accion = () => escenario.HandlerEnviar.HandleAsync(
            new EnviarPostulacionCommand(escenario.Borrador.Id));

        await accion.Should()
            .ThrowAsync<DobleBeneficioException>()
            .Where(ex => ex.Codigo == "DOBLE_BENEFICIO" && ex.EstadoHttp == 422);
        escenario.PostulacionRepository.Almacen.Should().BeEmpty();
        escenario.Borrador.Estado.Should().Be(EstadoBorrador.EnProgreso);
    }

    [Fact]
    public async Task EnviarPostulacion_CuandoBorradorYaFueEnviado_LanzaBorradorNoEditableSinDuplicar()
    {
        var escenario = CrearEscenario(requisitosCargados: [_reqCedulaId, _reqNotasId]);
        escenario.Borrador.MarcarComoEnviado(_usuarioId, _ahora.AddMinutes(-1));

        var accion = () => escenario.HandlerEnviar.HandleAsync(
            new EnviarPostulacionCommand(escenario.Borrador.Id));

        await accion.Should()
            .ThrowAsync<BorradorNoEditableException>()
            .Where(ex => ex.Codigo == "BORRADOR_NO_EDITABLE" && ex.EstadoHttp == 409);
        escenario.PostulacionRepository.Almacen.Should().BeEmpty();
    }

    [Fact]
    public async Task EnviarPostulacion_CuandoYaExistePostulacionEnConvocatoria_LanzaPostulacionDuplicada()
    {
        var escenario = CrearEscenario(requisitosCargados: [_reqCedulaId, _reqNotasId]);
        var previa = Postulacion.CrearDesdeBorrador(
            escenario.Borrador,
            escenario.Convocatoria.DocumentosRequeridos,
            _usuarioId,
            _ahora.AddMinutes(-10));
        await escenario.PostulacionRepository.AgregarAsync(previa);

        var accion = () => escenario.HandlerEnviar.HandleAsync(
            new EnviarPostulacionCommand(escenario.Borrador.Id));

        await accion.Should()
            .ThrowAsync<PostulacionDuplicadaException>()
            .Where(ex => ex.Codigo == "POSTULACION_DUPLICADA" && ex.EstadoHttp == 409);
        escenario.PostulacionRepository.Almacen.Should().ContainSingle();
    }

    [Fact]
    public async Task EnviarPostulacion_CuandoBorradorPerteneceAOtroPostulante_LanzaBorradorNoEncontrado()
    {
        var escenario = CrearEscenario(requisitosCargados: [_reqCedulaId, _reqNotasId]);
        var otroPostulante = CrearPostulanteCompleto(_otroUsuarioId);
        escenario.UsuarioActual.UsuarioId.Returns(_otroUsuarioId);
        escenario.PostulanteRepository.ObtenerPorUsuarioIdAsync(_otroUsuarioId, Arg.Any<CancellationToken>())
            .Returns(otroPostulante);

        var accion = () => escenario.HandlerEnviar.HandleAsync(
            new EnviarPostulacionCommand(escenario.Borrador.Id));

        await accion.Should().ThrowAsync<BorradorNoEncontradoException>();
    }

    [Fact]
    public async Task EnviarPostulacion_Exitoso_RegistraAuditoriaYPublicaEventoPostulacionRecibida()
    {
        var escenario = CrearEscenario(requisitosCargados: [_reqCedulaId, _reqNotasId]);

        var dto = await escenario.HandlerEnviar.HandleAsync(
            new EnviarPostulacionCommand(escenario.Borrador.Id));

        await escenario.PublicadorAuditoria.Received(1).PublicarPostulacionRecibidaAsync(
            Arg.Is<EventoAuditoriaPostulacionRecibida>(e =>
                e.Accion == "POSTULACION_RECIBIDA"
                && e.PostulacionId == dto.Id
                && e.CodigoPostulacion == dto.CodigoPostulacion
                && e.CantidadDocumentosCongelados == 2
                && e.FechaEnvioUtc == new DateTimeOffset(2026, 12, 7, 18, 0, 0, TimeSpan.Zero)),
            Arg.Any<CancellationToken>());

        await escenario.PublicadorEventos.Received(1).PublicarPostulacionRecibidaAsync(
            Arg.Is<PostulacionRecibidaEvento>(e =>
                e.PostulacionId == dto.Id
                && e.CodigoPostulacion == dto.CodigoPostulacion
                && e.ConvocatoriaId == escenario.Convocatoria.Id),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EnviarPostulacion_CuandoFallaPublicadorDeEventos_RetornaComprobanteYRegistraFalloSinRevertir()
    {
        var escenario = CrearEscenario(requisitosCargados: [_reqCedulaId, _reqNotasId]);
        escenario.PublicadorEventos.PublicarPostulacionRecibidaAsync(
                Arg.Any<PostulacionRecibidaEvento>(),
                Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("Broker temporalmente caído"));

        var dto = await escenario.HandlerEnviar.HandleAsync(
            new EnviarPostulacionCommand(escenario.Borrador.Id));

        dto.Estado.Should().Be("EN_VERIFICACION");
        escenario.PostulacionRepository.Almacen.Should().ContainSingle(p => p.Id == dto.Id);
        escenario.RegistradorFalloAuditoria.Received(1).RegistrarErrorPublicacion(
            nameof(PostulacionRecibidaEvento),
            dto.Id,
            Arg.Any<InvalidOperationException>());
    }

    [Fact]
    public async Task ListarMisPostulaciones_ConVariasPostulaciones_RetornaSoloLasDelPostulanteOrdenadasPorFechaEnvioDesc()
    {
        var escenario = CrearEscenario(requisitosCargados: [_reqCedulaId, _reqNotasId]);
        var primera = Postulacion.CrearDesdeBorrador(
            escenario.Borrador,
            escenario.Convocatoria.DocumentosRequeridos,
            _usuarioId,
            _ahora.AddHours(-2));
        var borrador2 = CrearBorradorConDocumentos(
            escenario.Postulante.Id,
            Guid.NewGuid(),
            escenario.Convocatoria.ProgramaBecaId,
            escenario.Convocatoria.PeriodoAcademicoId,
            _usuarioId,
            [_reqCedulaId, _reqNotasId]);
        var segunda = Postulacion.CrearDesdeBorrador(
            borrador2,
            escenario.Convocatoria.DocumentosRequeridos,
            _usuarioId,
            _ahora.AddHours(-1));
        var borradorAjeno = CrearBorradorConDocumentos(
            Guid.NewGuid(),
            Guid.NewGuid(),
            escenario.Convocatoria.ProgramaBecaId,
            escenario.Convocatoria.PeriodoAcademicoId,
            _otroUsuarioId,
            [_reqCedulaId, _reqNotasId]);
        var ajena = Postulacion.CrearDesdeBorrador(
            borradorAjeno,
            escenario.Convocatoria.DocumentosRequeridos,
            _otroUsuarioId,
            _ahora);

        await escenario.PostulacionRepository.AgregarAsync(primera);
        await escenario.PostulacionRepository.AgregarAsync(segunda);
        await escenario.PostulacionRepository.AgregarAsync(ajena);

        var listado = await escenario.HandlerListar.HandleAsync(new ListarMisPostulacionesQuery());

        listado.Select(p => p.Id).Should().Equal(segunda.Id, primera.Id);
    }

    [Fact]
    public async Task ObtenerMiPostulacion_CuandoPerteneceAOtroPostulante_LanzaPostulacionNoEncontrada()
    {
        var escenario = CrearEscenario(requisitosCargados: [_reqCedulaId, _reqNotasId]);
        var borradorAjeno = CrearBorradorConDocumentos(
            Guid.NewGuid(),
            escenario.Convocatoria.Id,
            escenario.Convocatoria.ProgramaBecaId,
            escenario.Convocatoria.PeriodoAcademicoId,
            _otroUsuarioId,
            [_reqCedulaId, _reqNotasId]);
        var ajena = Postulacion.CrearDesdeBorrador(
            borradorAjeno,
            escenario.Convocatoria.DocumentosRequeridos,
            _otroUsuarioId,
            _ahora);
        await escenario.PostulacionRepository.AgregarAsync(ajena);

        var accion = () => escenario.HandlerObtener.HandleAsync(new ObtenerMiPostulacionQuery(ajena.Id));

        await accion.Should()
            .ThrowAsync<PostulacionNoEncontradaException>()
            .Where(ex => ex.Codigo == "POSTULACION_NO_ENCONTRADA" && ex.EstadoHttp == 404);
    }

    private static EscenarioEnvio CrearEscenario(
        Guid[] requisitosCargados,
        DateTimeOffset? ahoraUtc = null,
        bool perfilCompleto = true,
        ModalidadCobertura modalidadDestino = ModalidadCobertura.Parcial,
        IReadOnlyList<BecaActivaInformacion>? becasActivas = null)
    {
        var instante = ahoraUtc ?? _ahora;
        var postulante = perfilCompleto
            ? CrearPostulanteCompleto(_usuarioId)
            : CrearPostulanteIncompleto(_usuarioId);
        var convocatoria = CrearConvocatoria();
        var borrador = CrearBorradorConDocumentos(
            postulante.Id,
            convocatoria.Id,
            convocatoria.ProgramaBecaId,
            convocatoria.PeriodoAcademicoId,
            _usuarioId,
            requisitosCargados);

        var usuarioActual = Substitute.For<IUsuarioActual>();
        usuarioActual.EstaAutenticado.Returns(true);
        usuarioActual.UsuarioId.Returns(_usuarioId);

        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        postulanteRepo.ObtenerPorUsuarioIdAsync(_usuarioId, Arg.Any<CancellationToken>())
            .Returns(postulante);

        var borradorRepo = new FakeBorradorPostulacionRepository();
        borradorRepo.AgregarAsync(borrador).GetAwaiter().GetResult();

        var postulacionRepo = new FakePostulacionRepository();

        var convocatoriasClient = Substitute.For<IConvocatoriasClient>();
        convocatoriasClient.ObtenerPorIdAsync(convocatoria.Id, Arg.Any<CancellationToken>())
            .Returns(convocatoria);

        var programasClient = Substitute.For<IProgramasClient>();
        programasClient.ObtenerPoliticaPorIdAsync(convocatoria.ProgramaBecaId, Arg.Any<CancellationToken>())
            .Returns(new ProgramaBecaPolitica(convocatoria.ProgramaBecaId, modalidadDestino, false));

        var becasClient = Substitute.For<IBecasActivasClient>();
        becasClient.ConsultarActivasAsync(postulante.Id, convocatoria.PeriodoAcademicoId, Arg.Any<CancellationToken>())
            .Returns(becasActivas ?? Array.Empty<BecaActivaInformacion>());

        var catalogoAcademicoClient = Substitute.For<ICatalogoAcademicoClient>();
        catalogoAcademicoClient.ObtenerUniversidadAsync(postulante.UniversidadAliadaId, Arg.Any<CancellationToken>())
            .Returns(new UniversidadAliadaCatalogo(
                postulante.UniversidadAliadaId,
                "Universidad Mayor",
                EstadoUniversidadAliada.Activa,
                TieneConvenioVigente: true,
                [new CarreraCatalogo(postulante.CarreraId, "Ingeniería de Sistemas", Activa: true)]));

        var unitOfWork = Substitute.For<IUnitOfWork>();
        var publicadorAuditoria = Substitute.For<IPublicadorAuditoria>();
        var registradorFallo = Substitute.For<IRegistradorFalloAuditoria>();
        var publicadorEventos = Substitute.For<IPublicadorEventosPostulacion>();
        var reloj = new RelojFijo(instante);

        var handlerResumen = new ObtenerResumenPrevioEnvioQueryHandler(
            usuarioActual,
            postulanteRepo,
            borradorRepo,
            convocatoriasClient,
            reloj,
            new ObtenerResumenPrevioEnvioQueryValidator());

        var handlerEnviar = new EnviarPostulacionCommandHandler(
            usuarioActual,
            postulanteRepo,
            borradorRepo,
            postulacionRepo,
            convocatoriasClient,
            programasClient,
            becasClient,
            catalogoAcademicoClient,
            unitOfWork,
            publicadorAuditoria,
            registradorFallo,
            publicadorEventos,
            reloj,
            new EnviarPostulacionCommandValidator());

        var handlerListar = new ListarMisPostulacionesQueryHandler(
            usuarioActual,
            postulanteRepo,
            postulacionRepo);

        var handlerObtener = new ObtenerMiPostulacionQueryHandler(
            usuarioActual,
            postulanteRepo,
            postulacionRepo,
            reloj,
            new ObtenerMiPostulacionQueryValidator());

        return new EscenarioEnvio(
            postulante,
            convocatoria,
            borrador,
            usuarioActual,
            postulanteRepo,
            postulacionRepo,
            unitOfWork,
            publicadorAuditoria,
            registradorFallo,
            publicadorEventos,
            handlerResumen,
            handlerEnviar,
            handlerListar,
            handlerObtener);
    }

    private static BorradorPostulacion CrearBorradorConDocumentos(
        Guid postulanteId,
        Guid convocatoriaId,
        Guid programaId,
        Guid periodoId,
        Guid usuarioId,
        Guid[] requisitosCargados)
    {
        var borrador = BorradorPostulacion.Crear(
            postulanteId,
            convocatoriaId,
            programaId,
            periodoId,
            usuarioId,
            _ahora.AddDays(-1));

        foreach (var reqId in requisitosCargados)
        {
            borrador.RegistrarOReemplazarDocumento(
                reqId,
                $"doc-{reqId:N}.pdf",
                "application/pdf",
                1024,
                $"gs://bucket/borradores/{reqId:N}.pdf",
                new string('a', 64),
                usuarioId,
                _ahora.AddHours(-2));
        }

        return borrador;
    }

    private static Postulante CrearPostulanteIncompleto(Guid usuarioId)
        => Postulante.Crear(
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
            _ahora.AddDays(-5),
            fechaNacimiento: new DateOnly(2005, 5, 10));

    private static Postulante CrearPostulanteCompleto(Guid usuarioId)
    {
        var postulante = CrearPostulanteIncompleto(usuarioId);
        postulante.RegistrarPerfilSocioeconomico(
            EstadoCivil.Soltero,
            17.5m,
            false,
            Ocupacion.Estudiante,
            0m,
            [],
            usuarioId,
            _ahora.AddDays(-4));
        return postulante;
    }

    private static ConvocatoriaInformacion CrearConvocatoria()
    {
        var apertura = _ahora.AddDays(-5);
        return new ConvocatoriaInformacion(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "CONV-2026-01",
            "Convocatoria Nacional 2026",
            Guid.NewGuid(),
            EstadoConvocatoria.Publicada,
            apertura,
            _fechaCierreUtc,
            _fechaCierreUtc.AddDays(1),
            _fechaCierreUtc.AddDays(2),
            _fechaCierreUtc.AddDays(8),
            true,
            15,
            new CriteriosElegibilidadConvocatoria(15m, 18, 30, 1000m, [], []),
            [
                new DocumentoRequeridoConvocatoria(_reqCedulaId, "CEDULA", "Cédula de Identidad", null, true, ["application/pdf"], 5),
                new DocumentoRequeridoConvocatoria(_reqNotasId, "NOTAS", "Certificado de Notas", null, true, ["application/pdf"], 5),
                new DocumentoRequeridoConvocatoria(_reqCartaOpcionalId, "CARTA", "Carta de Recomendación", null, false, ["application/pdf"], 5)
            ],
            apertura.AddDays(-1),
            apertura.AddDays(-2),
            apertura.AddDays(-1));
    }

    private sealed record EscenarioEnvio(
        Postulante Postulante,
        ConvocatoriaInformacion Convocatoria,
        BorradorPostulacion Borrador,
        IUsuarioActual UsuarioActual,
        IPostulanteRepository PostulanteRepository,
        FakePostulacionRepository PostulacionRepository,
        IUnitOfWork UnitOfWork,
        IPublicadorAuditoria PublicadorAuditoria,
        IRegistradorFalloAuditoria RegistradorFalloAuditoria,
        IPublicadorEventosPostulacion PublicadorEventos,
        ObtenerResumenPrevioEnvioQueryHandler HandlerResumen,
        EnviarPostulacionCommandHandler HandlerEnviar,
        ListarMisPostulacionesQueryHandler HandlerListar,
        ObtenerMiPostulacionQueryHandler HandlerObtener);

    private sealed class FakeBorradorPostulacionRepository : IBorradorPostulacionRepository
    {
        private readonly List<BorradorPostulacion> _almacen = [];

        public Task<BorradorPostulacion?> ObtenerPorIdAsync(Guid borradorId, CancellationToken cancellationToken = default)
            => Task.FromResult(_almacen.SingleOrDefault(b => b.Id == borradorId));

        public Task<BorradorPostulacion?> ObtenerParaActualizarPorIdAsync(Guid borradorId, CancellationToken cancellationToken = default)
            => Task.FromResult(_almacen.SingleOrDefault(b => b.Id == borradorId));

        public Task<BorradorPostulacion?> ObtenerPorPostulanteYConvocatoriaAsync(
            Guid postulanteId,
            Guid convocatoriaId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(_almacen.SingleOrDefault(b =>
                b.PostulanteId == postulanteId && b.ConvocatoriaId == convocatoriaId));

        public Task<IReadOnlyList<BorradorPostulacion>> ListarPorPostulanteAsync(
            Guid postulanteId,
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<BorradorPostulacion>>(
                _almacen.Where(b => b.PostulanteId == postulanteId).ToArray());

        public Task AgregarAsync(BorradorPostulacion borrador, CancellationToken cancellationToken = default)
        {
            _almacen.Add(borrador);
            return Task.CompletedTask;
        }
    }

    private sealed class FakePostulacionRepository : IPostulacionRepository
    {
        public List<Postulacion> Almacen { get; } = [];

        public Task<Postulacion?> ObtenerPorIdAsync(Guid postulacionId, CancellationToken cancellationToken = default)
            => Task.FromResult(Almacen.SingleOrDefault(p => p.Id == postulacionId));

        public Task<Postulacion?> ObtenerParaActualizarPorIdAsync(Guid postulacionId, CancellationToken cancellationToken = default)
            => Task.FromResult(Almacen.SingleOrDefault(p => p.Id == postulacionId));

        public Task<Postulacion?> ObtenerPorPostulanteYConvocatoriaAsync(
            Guid postulanteId,
            Guid convocatoriaId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(Almacen.SingleOrDefault(p =>
                p.PostulanteId == postulanteId && p.ConvocatoriaId == convocatoriaId));

        public Task<IReadOnlyList<Postulacion>> ListarPorPostulanteAsync(
            Guid postulanteId,
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Postulacion>>(
                Almacen.Where(p => p.PostulanteId == postulanteId).ToArray());

        public Task<ResultadoListadoPostulacionesEquipo> ListarPaginadoEquipoAsync(
            FiltroListadoPostulacionesEquipo filtro,
            CancellationToken cancellationToken = default)
            => Task.FromResult(new ResultadoListadoPostulacionesEquipo([], 0));

        public Task<IReadOnlyList<Postulacion>> ListarConSubsanacionVencidaAsync(
            DateTimeOffset ahoraUtc,
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Postulacion>>(
                Almacen.Where(p => p.Estado == EstadoPostulacion.EnVerificacion
                    && p.Documentos.Any(d => d.TienePlazoVencidoEn(ahoraUtc))).ToArray());

        public Task AgregarAsync(Postulacion postulacion, CancellationToken cancellationToken = default)
        {
            Almacen.Add(postulacion);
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
