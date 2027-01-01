using Ascenso.Plataforma.Application.Auditoria.Interfaces;
using Ascenso.Plataforma.Application.Comunicaciones.Opciones;
using Ascenso.Plataforma.Application.Interfaces;
using Ascenso.Plataforma.Application.Mensajeria.Comandos.CerrarConsulta;
using Ascenso.Plataforma.Application.Mensajeria.Comandos.ResponderConsultaEquipo;
using Ascenso.Plataforma.Application.Mensajeria.Consultas.ListarBandejaConsultasEquipo;
using Ascenso.Plataforma.Application.Mensajeria.Consultas.ObtenerConsultaEquipo;
using Ascenso.Plataforma.Application.Mensajeria.DTOs;
using Ascenso.Plataforma.Application.Mensajeria.Interfaces;
using Ascenso.Plataforma.Application.Mensajeria.Opciones;
using Ascenso.Plataforma.Domain.Calendario.Eventos;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Identidad.Eventos;
using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Domain.Mensajeria.Agregados;
using Ascenso.Plataforma.Domain.Mensajeria.Entidades;
using Ascenso.Plataforma.Domain.Mensajeria.Enums;
using Ascenso.Plataforma.Domain.Mensajeria.Eventos;
using Ascenso.Plataforma.Domain.Rbac.Eventos;
using Ascenso.Plataforma.Domain.Rbac.Servicios;
using FluentAssertions;
using FluentValidation;

namespace Ascenso.Plataforma.Application.Tests.Mensajeria;

public sealed class BandejaEquipoConsultasApplicationTests
{
    private static readonly DateTimeOffset _instanteBaseUtc = new(2026, 12, 18, 17, 0, 0, TimeSpan.Zero);
    private static readonly Guid _solicitanteAId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid _solicitanteBId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid _operadorId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Guid _programaP1Id = Guid.Parse("44444444-4444-4444-4444-444444444444");
    private static readonly Guid _programaP2Id = Guid.Parse("55555555-5555-5555-5555-555555555555");
    private static readonly Guid _referenciaP1Id = Guid.Parse("66666666-6666-6666-6666-666666666666");
    private static readonly Guid _referenciaP2Id = Guid.Parse("77777777-7777-7777-7777-777777777777");
    private static readonly Guid _referenciaBecaId = Guid.Parse("88888888-8888-8888-8888-888888888888");
    private static readonly string[] _permisosAmbos =
    [
        CatalogoRbacSistema.PermisoMensajeriaAtenderPostulaciones,
        CatalogoRbacSistema.PermisoMensajeriaAtenderBecas
    ];

    private static readonly string[] _permisoSoloBecas =
    [
        CatalogoRbacSistema.PermisoMensajeriaAtenderBecas
    ];

    [Fact]
    public async Task ListarBandejaEquipo_CoordinadorConAlcanceP1_SoloRetornaConsultasDeP1ConEnlaceYNombre()
    {
        // Arrange
        var consultaP1 = CrearConsulta(_solicitanteAId, TipoReferenciaConsulta.Postulacion, _referenciaP1Id, _programaP1Id, "Duda P1", _instanteBaseUtc);
        var consultaP2 = CrearConsulta(_solicitanteBId, TipoReferenciaConsulta.Postulacion, _referenciaP2Id, _programaP2Id, "Duda P2", new DateTimeOffset(2026, 12, 18, 17, 5, 0, TimeSpan.Zero));
        var repo = new FakeConsultaRepository(
            [consultaP1, consultaP2],
            new Dictionary<Guid, string> { [_solicitanteAId] = "María López" });

        var usuario = new FakeUsuarioActual(
            _operadorId,
            [CatalogoRbacSistema.RolCoordinadorPrograma],
            _permisosAmbos,
            [_programaP1Id]);

        var handler = CrearHandlerListar(repo, usuario);

        // Act
        var resultado = await handler.EjecutarAsync(new ListarBandejaConsultasEquipoQuery());

        // Assert
        resultado.TotalRegistros.Should().Be(1);
        resultado.Elementos.Should().ContainSingle();
        resultado.Elementos[0].Id.Should().Be(consultaP1.Id);
        resultado.Elementos[0].NombreSolicitante.Should().Be("María López");
        resultado.Elementos[0].UrlEntidadAsociada.Should().Be($"https://portal.ascenso.edu/postulaciones/{_referenciaP1Id:D}");
    }

    [Fact]
    public async Task ListarBandejaEquipo_CoordinadorSinProgramasAsignados_RetornaListaVaciaSinError()
    {
        // Arrange
        var consultaP1 = CrearConsulta(_solicitanteAId, TipoReferenciaConsulta.Postulacion, _referenciaP1Id, _programaP1Id, "Duda P1", _instanteBaseUtc);
        var repo = new FakeConsultaRepository([consultaP1]);
        var usuario = new FakeUsuarioActual(
            _operadorId,
            [CatalogoRbacSistema.RolCoordinadorPrograma],
            _permisosAmbos,
            []);

        var handler = CrearHandlerListar(repo, usuario);

        // Act
        var resultado = await handler.EjecutarAsync(new ListarBandejaConsultasEquipoQuery());

        // Assert
        resultado.TotalRegistros.Should().Be(0);
        resultado.TotalPaginas.Should().Be(0);
        resultado.Elementos.Should().BeEmpty();
    }

    [Fact]
    public async Task ListarBandejaEquipo_FinanzasSoloPermisoBecas_SoloRetornaConsultasDeBeca()
    {
        // Arrange
        var consultaPostulacion = CrearConsulta(_solicitanteAId, TipoReferenciaConsulta.Postulacion, _referenciaP1Id, _programaP1Id, "Duda postulación", _instanteBaseUtc);
        var consultaBeca = CrearConsulta(_solicitanteBId, TipoReferenciaConsulta.Beca, _referenciaBecaId, _programaP2Id, "Duda beca", new DateTimeOffset(2026, 12, 18, 17, 10, 0, TimeSpan.Zero));
        var repo = new FakeConsultaRepository([consultaPostulacion, consultaBeca]);
        var usuario = new FakeUsuarioActual(
            _operadorId,
            [CatalogoRbacSistema.RolAdminFinanciero],
            _permisoSoloBecas,
            [_programaP2Id]);

        var handler = CrearHandlerListar(repo, usuario);

        // Act
        var resultado = await handler.EjecutarAsync(new ListarBandejaConsultasEquipoQuery());

        // Assert
        resultado.TotalRegistros.Should().Be(1);
        resultado.Elementos[0].TipoReferencia.Should().Be("BECA");
        resultado.Elementos[0].UrlEntidadAsociada.Should().Be("https://portal.ascenso.edu/becas/otorgadas");
    }

    [Fact]
    public async Task ListarBandejaEquipo_AdminFinancieroSinProgramasAsignados_FallaCerradoSinAlcanceGlobal()
    {
        // Arrange
        var consultaBeca = CrearConsulta(_solicitanteBId, TipoReferenciaConsulta.Beca, _referenciaBecaId, _programaP2Id, "Duda beca", _instanteBaseUtc);
        var repo = new FakeConsultaRepository([consultaBeca]);
        var usuario = new FakeUsuarioActual(
            _operadorId,
            [CatalogoRbacSistema.RolAdminFinanciero],
            _permisoSoloBecas,
            []);

        var handler = CrearHandlerListar(repo, usuario);

        // Act
        var resultado = await handler.EjecutarAsync(new ListarBandejaConsultasEquipoQuery());

        // Assert
        resultado.TotalRegistros.Should().Be(0);
        resultado.Elementos.Should().BeEmpty();
    }

    [Theory]
    [InlineData(CatalogoRbacSistema.RolPostulante)]
    [InlineData(CatalogoRbacSistema.RolBecario)]
    [InlineData(CatalogoRbacSistema.RolEnlaceUniversidad)]
    public async Task ListarBandejaEquipo_RolNoAdministrativoAunConPermisoBecas_LanzaAccesoConsultaDenegado403(
        string rolExterno)
    {
        // Arrange
        var consultaBeca = CrearConsulta(_solicitanteBId, TipoReferenciaConsulta.Beca, _referenciaBecaId, _programaP2Id, "Duda beca", _instanteBaseUtc);
        var repo = new FakeConsultaRepository([consultaBeca]);
        var usuario = new FakeUsuarioActual(
            _operadorId,
            [rolExterno],
            _permisoSoloBecas,
            [_programaP2Id]);

        var handler = CrearHandlerListar(repo, usuario);

        // Act
        var accion = () => handler.EjecutarAsync(new ListarBandejaConsultasEquipoQuery());

        // Assert
        await accion.Should().ThrowAsync<AccesoConsultaDenegadoException>()
            .Where(ex => ex.EstadoHttp == 403 && ex.Codigo == AccesoConsultaDenegadoException.CodigoError);
    }

    [Fact]
    public async Task ListarBandejaEquipo_DireccionGlobal_VeTodasLasConsultasOrdenadasPorActividad()
    {
        // Arrange
        var consultaAntigua = CrearConsulta(_solicitanteAId, TipoReferenciaConsulta.Postulacion, _referenciaP1Id, _programaP1Id, "Primera", _instanteBaseUtc);
        var consultaReciente = CrearConsulta(_solicitanteBId, TipoReferenciaConsulta.Beca, _referenciaBecaId, _programaP2Id, "Segunda", new DateTimeOffset(2026, 12, 18, 17, 30, 0, TimeSpan.Zero));
        var repo = new FakeConsultaRepository([consultaAntigua, consultaReciente]);
        var usuario = new FakeUsuarioActual(
            _operadorId,
            [CatalogoRbacSistema.RolDireccion],
            _permisosAmbos,
            []);

        var handler = CrearHandlerListar(repo, usuario);

        // Act
        var resultado = await handler.EjecutarAsync(new ListarBandejaConsultasEquipoQuery());

        // Assert
        resultado.TotalRegistros.Should().Be(2);
        resultado.Elementos[0].Id.Should().Be(consultaReciente.Id);
        resultado.Elementos[1].Id.Should().Be(consultaAntigua.Id);
    }

    [Fact]
    public async Task ListarBandejaEquipo_MiembroComiteSinPermisos_LanzaAccesoConsultaDenegado403()
    {
        // Arrange
        var repo = new FakeConsultaRepository();
        var usuario = new FakeUsuarioActual(
            _operadorId,
            [CatalogoRbacSistema.RolMiembroComite],
            [],
            [_programaP1Id]);

        var handler = CrearHandlerListar(repo, usuario);

        // Act
        var accion = () => handler.EjecutarAsync(new ListarBandejaConsultasEquipoQuery());

        // Assert
        await accion.Should().ThrowAsync<AccesoConsultaDenegadoException>()
            .Where(ex => ex.EstadoHttp == 403 && ex.Codigo == AccesoConsultaDenegadoException.CodigoError);
    }

    [Fact]
    public async Task ListarBandejaEquipo_CoordinadorFiltrandoProgramaAjeno_LanzaAccesoConsultaDenegado403()
    {
        // Arrange
        var repo = new FakeConsultaRepository();
        var usuario = new FakeUsuarioActual(
            _operadorId,
            [CatalogoRbacSistema.RolCoordinadorPrograma],
            _permisosAmbos,
            [_programaP1Id]);

        var handler = CrearHandlerListar(repo, usuario);

        // Act
        var accion = () => handler.EjecutarAsync(new ListarBandejaConsultasEquipoQuery(ProgramaId: _programaP2Id));

        // Assert
        await accion.Should().ThrowAsync<AccesoConsultaDenegadoException>()
            .Where(ex => ex.EstadoHttp == 403 && ex.Codigo == AccesoConsultaDenegadoException.CodigoError);
    }

    [Fact]
    public async Task ListarBandejaEquipo_FinanzasFiltrandoPostulacion_LanzaAccesoConsultaDenegado403()
    {
        // Arrange
        var repo = new FakeConsultaRepository();
        var usuario = new FakeUsuarioActual(
            _operadorId,
            [CatalogoRbacSistema.RolAdminFinanciero],
            _permisoSoloBecas,
            []);

        var handler = CrearHandlerListar(repo, usuario);

        // Act
        var accion = () => handler.EjecutarAsync(new ListarBandejaConsultasEquipoQuery(TipoReferencia: "POSTULACION"));

        // Assert
        await accion.Should().ThrowAsync<AccesoConsultaDenegadoException>()
            .Where(ex => ex.EstadoHttp == 403 && ex.Codigo == AccesoConsultaDenegadoException.CodigoError);
    }

    [Fact]
    public async Task ObtenerConsultaEquipo_CuandoEstaCerradaConNotaInterna_RetornaNotaYUrlEntidad()
    {
        // Arrange
        var consulta = CrearConsulta(_solicitanteAId, TipoReferenciaConsulta.Postulacion, _referenciaP1Id, _programaP1Id, "Asunto", _instanteBaseUtc);
        consulta.Cerrar(_operadorId, new DateTimeOffset(2026, 12, 18, 17, 15, 0, TimeSpan.Zero), "Verificado con admisiones.");
        var repo = new FakeConsultaRepository(
            [consulta],
            new Dictionary<Guid, string> { [_solicitanteAId] = "Carlos Ruiz" });

        var usuario = new FakeUsuarioActual(
            _operadorId,
            [CatalogoRbacSistema.RolCoordinadorPrograma],
            _permisosAmbos,
            [_programaP1Id]);

        var handler = CrearHandlerObtener(repo, usuario);

        // Act
        var dto = await handler.EjecutarAsync(new ObtenerConsultaEquipoQuery(consulta.Id));

        // Assert
        dto.NombreSolicitante.Should().Be("Carlos Ruiz");
        dto.NotaInternaCierre.Should().Be("Verificado con admisiones.");
        dto.UsuarioCierreId.Should().Be(_operadorId);
        dto.FechaCierreUtc.Should().Be(new DateTimeOffset(2026, 12, 18, 17, 15, 0, TimeSpan.Zero));
        dto.UrlEntidadAsociada.Should().Be($"https://portal.ascenso.edu/postulaciones/{_referenciaP1Id:D}");
    }

    [Fact]
    public async Task ObtenerConsultaEquipo_ConsultaInexistente_LanzaConsultaNoEncontrada404()
    {
        // Arrange
        var usuario = new FakeUsuarioActual(_operadorId, [CatalogoRbacSistema.RolDireccion], _permisosAmbos, []);
        var handler = CrearHandlerObtener(new FakeConsultaRepository(), usuario);

        // Act
        var accion = () => handler.EjecutarAsync(new ObtenerConsultaEquipoQuery(Guid.Parse("99999999-9999-9999-9999-999999999999")));

        // Assert
        await accion.Should().ThrowAsync<ConsultaNoEncontradaException>()
            .Where(ex => ex.EstadoHttp == 404 && ex.Codigo == ConsultaNoEncontradaException.CodigoError);
    }

    [Fact]
    public async Task ObtenerConsultaEquipo_FinanzasConsultandoPostulacion_LanzaAccesoConsultaDenegado403()
    {
        // Arrange
        var consulta = CrearConsulta(_solicitanteAId, TipoReferenciaConsulta.Postulacion, _referenciaP1Id, _programaP1Id, "Asunto", _instanteBaseUtc);
        var usuario = new FakeUsuarioActual(_operadorId, [CatalogoRbacSistema.RolAdminFinanciero], _permisoSoloBecas, []);
        var handler = CrearHandlerObtener(new FakeConsultaRepository([consulta]), usuario);

        // Act
        var accion = () => handler.EjecutarAsync(new ObtenerConsultaEquipoQuery(consulta.Id));

        // Assert
        await accion.Should().ThrowAsync<AccesoConsultaDenegadoException>()
            .Where(ex => ex.EstadoHttp == 403 && ex.Codigo == AccesoConsultaDenegadoException.CodigoError);
    }

    [Fact]
    public async Task ResponderConsultaEquipo_SolicitanteDesconectado_EjecutaOrdenEstrictoYDespachaAvisoOfflineSinPii()
    {
        // Arrange
        var secuencia = new List<string>();
        var consulta = CrearConsulta(_solicitanteAId, TipoReferenciaConsulta.Postulacion, _referenciaP1Id, _programaP1Id, "Duda", _instanteBaseUtc);
        var repo = new FakeConsultaRepository([consulta]);
        var unitOfWork = new FakeUnitOfWork(() => secuencia.Add("PERSISTIDO"));
        var notificador = new SpyNotificadorTiempoReal(() => secuencia.Add("TIEMPO_REAL"));
        var publicador = new SpyPublicadorEventos(() => secuencia.Add("BUS"));
        var despachador = new SpyDespachadorOffline(() => secuencia.Add("AVISO_OFFLINE"));
        var presencia = new FakeRegistroPresencia(solicitanteConectado: false);
        var usuario = new FakeUsuarioActual(_operadorId, [CatalogoRbacSistema.RolCoordinadorPrograma], _permisosAmbos, [_programaP1Id]);

        var handler = CrearHandlerResponder(
            repo,
            unitOfWork,
            usuario,
            notificador,
            presencia,
            publicador,
            despachador,
            ahoraUtc: new DateTimeOffset(2026, 12, 18, 17, 20, 0, TimeSpan.Zero));

        // Act
        var dto = await handler.EjecutarAsync(new ResponderConsultaEquipoCommand(
            consulta.Id,
            "Tu constancia fue recibida correctamente.",
            VersionEsperada: 1));

        // Assert
        secuencia.Should().Equal("PERSISTIDO", "TIEMPO_REAL", "BUS", "AVISO_OFFLINE");
        consulta.Estado.Should().Be(EstadoConsulta.Respondida);
        consulta.Version.Should().Be(2);
        dto.FechaEnvioUtc.Should().Be(new DateTimeOffset(2026, 12, 18, 17, 20, 0, TimeSpan.Zero));
        notificador.MensajesRecibidos.Should().ContainSingle();
        notificador.MensajesRecibidos[0].EstadoAnterior.Should().Be(EstadoConsulta.Abierta);
        notificador.MensajesRecibidos[0].EstadoActual.Should().Be(EstadoConsulta.Respondida);
        publicador.MensajesEnviados.Should().ContainSingle();
        despachador.Solicitudes.Should().ContainSingle();
        despachador.Solicitudes[0].UrlConsulta.Should().Be("https://portal.ascenso.edu/consultas");
        despachador.Solicitudes[0].UsuarioSolicitanteId.Should().Be(_solicitanteAId);
    }

    [Fact]
    public async Task ResponderConsultaEquipo_SolicitanteConectado_NoDespachaAvisoOffline()
    {
        // Arrange
        var consulta = CrearConsulta(_solicitanteAId, TipoReferenciaConsulta.Postulacion, _referenciaP1Id, _programaP1Id, "Duda", _instanteBaseUtc);
        var despachador = new SpyDespachadorOffline();
        var presencia = new FakeRegistroPresencia(solicitanteConectado: true);
        var usuario = new FakeUsuarioActual(_operadorId, [CatalogoRbacSistema.RolCoordinadorPrograma], _permisosAmbos, [_programaP1Id]);
        var handler = CrearHandlerResponder(
            new FakeConsultaRepository([consulta]),
            new FakeUnitOfWork(),
            usuario,
            new SpyNotificadorTiempoReal(),
            presencia,
            new SpyPublicadorEventos(),
            despachador);

        // Act
        await handler.EjecutarAsync(new ResponderConsultaEquipoCommand(consulta.Id, "Respuesta en línea."));

        // Assert
        despachador.Solicitudes.Should().BeEmpty();
    }

    [Fact]
    public async Task ResponderConsultaEquipo_CuandoFallaDespachadorOffline_NoReviertePersistenciaYRegistraFallo()
    {
        // Arrange
        var consulta = CrearConsulta(_solicitanteAId, TipoReferenciaConsulta.Postulacion, _referenciaP1Id, _programaP1Id, "Duda", _instanteBaseUtc);
        var repo = new FakeConsultaRepository([consulta]);
        var fallos = new SpyRegistradorFallos();
        var despachador = new SpyDespachadorOffline { LanzarExcepcion = true };
        var usuario = new FakeUsuarioActual(_operadorId, [CatalogoRbacSistema.RolCoordinadorPrograma], _permisosAmbos, [_programaP1Id]);
        var handler = CrearHandlerResponder(
            repo,
            new FakeUnitOfWork(),
            usuario,
            new SpyNotificadorTiempoReal(),
            new FakeRegistroPresencia(solicitanteConectado: false),
            new SpyPublicadorEventos(),
            despachador,
            fallos);

        // Act
        var dto = await handler.EjecutarAsync(new ResponderConsultaEquipoCommand(consulta.Id, "Respuesta persistida."));

        // Assert
        dto.Contenido.Should().Be("Respuesta persistida.");
        repo.MensajesAgregados.Should().ContainSingle();
        fallos.Registros.Should().ContainSingle(r => r.Accion == "AVISO_RESPUESTA_OFFLINE");
    }

    [Fact]
    public async Task ResponderConsultaEquipo_ConVersionEsperadaDesactualizada_LanzaConflictoConcurrencia409()
    {
        // Arrange
        var consulta = CrearConsulta(_solicitanteAId, TipoReferenciaConsulta.Postulacion, _referenciaP1Id, _programaP1Id, "Duda", _instanteBaseUtc);
        consulta.RegistrarRespuestaEquipo(_operadorId, "DIRECCION", "Primera respuesta", 2000, new DateTimeOffset(2026, 12, 18, 17, 5, 0, TimeSpan.Zero));
        var notificador = new SpyNotificadorTiempoReal();
        var publicador = new SpyPublicadorEventos();
        var usuario = new FakeUsuarioActual(_operadorId, [CatalogoRbacSistema.RolDireccion], _permisosAmbos, []);
        var handler = CrearHandlerResponder(
            new FakeConsultaRepository([consulta]),
            new FakeUnitOfWork(),
            usuario,
            notificador,
            new FakeRegistroPresencia(solicitanteConectado: true),
            publicador,
            new SpyDespachadorOffline());

        // Act
        var accion = () => handler.EjecutarAsync(new ResponderConsultaEquipoCommand(consulta.Id, "Respuesta con versión vieja", VersionEsperada: 1));

        // Assert
        await accion.Should().ThrowAsync<ExcepcionConflictoConcurrencia>()
            .Where(ex => ex.EstadoHttp == 409 && ex.Codigo == "CONCURRENCY_CONFLICT");
        notificador.MensajesRecibidos.Should().BeEmpty();
        publicador.MensajesEnviados.Should().BeEmpty();
    }

    [Fact]
    public async Task ResponderConsultaEquipo_OperadorSinAlcanceEnConsultaCerrada_Prioriza403Sobre409()
    {
        // Arrange
        var consulta = CrearConsulta(_solicitanteAId, TipoReferenciaConsulta.Postulacion, _referenciaP1Id, _programaP1Id, "Duda", _instanteBaseUtc);
        consulta.Cerrar(_operadorId, new DateTimeOffset(2026, 12, 18, 17, 5, 0, TimeSpan.Zero));
        var usuario = new FakeUsuarioActual(_operadorId, [CatalogoRbacSistema.RolCoordinadorPrograma], _permisosAmbos, [_programaP2Id]);
        var handler = CrearHandlerResponder(
            new FakeConsultaRepository([consulta]),
            new FakeUnitOfWork(),
            usuario,
            new SpyNotificadorTiempoReal(),
            new FakeRegistroPresencia(solicitanteConectado: true),
            new SpyPublicadorEventos(),
            new SpyDespachadorOffline());

        // Act
        var accion = () => handler.EjecutarAsync(new ResponderConsultaEquipoCommand(consulta.Id, "Intento ajeno", VersionEsperada: 1));

        // Assert
        await accion.Should().ThrowAsync<AccesoConsultaDenegadoException>()
            .Where(ex => ex.EstadoHttp == 403 && ex.Codigo == AccesoConsultaDenegadoException.CodigoError);
    }

    [Fact]
    public async Task ResponderConsultaEquipo_EnConsultaCerrada_LanzaConsultaCerrada409()
    {
        // Arrange
        var consulta = CrearConsulta(_solicitanteAId, TipoReferenciaConsulta.Postulacion, _referenciaP1Id, _programaP1Id, "Duda", _instanteBaseUtc);
        consulta.Cerrar(_operadorId, new DateTimeOffset(2026, 12, 18, 17, 5, 0, TimeSpan.Zero));
        var usuario = new FakeUsuarioActual(_operadorId, [CatalogoRbacSistema.RolDireccion], _permisosAmbos, []);
        var handler = CrearHandlerResponder(
            new FakeConsultaRepository([consulta]),
            new FakeUnitOfWork(),
            usuario,
            new SpyNotificadorTiempoReal(),
            new FakeRegistroPresencia(solicitanteConectado: true),
            new SpyPublicadorEventos(),
            new SpyDespachadorOffline());

        // Act
        var accion = () => handler.EjecutarAsync(new ResponderConsultaEquipoCommand(consulta.Id, "Respuesta tardía"));

        // Assert
        await accion.Should().ThrowAsync<ConsultaCerradaException>()
            .Where(ex => ex.EstadoHttp == 409 && ex.Codigo == ConsultaCerradaException.CodigoError);
    }

    [Fact]
    public async Task ResponderConsultaEquipo_ConMensajeDe2000Caracteres_AceptaEnElBordeExacto()
    {
        // Arrange
        var consulta = CrearConsulta(_solicitanteAId, TipoReferenciaConsulta.Postulacion, _referenciaP1Id, _programaP1Id, "Duda", _instanteBaseUtc);
        var usuario = new FakeUsuarioActual(_operadorId, [CatalogoRbacSistema.RolDireccion], _permisosAmbos, []);
        var handler = CrearHandlerResponder(
            new FakeConsultaRepository([consulta]),
            new FakeUnitOfWork(),
            usuario,
            new SpyNotificadorTiempoReal(),
            new FakeRegistroPresencia(solicitanteConectado: true),
            new SpyPublicadorEventos(),
            new SpyDespachadorOffline());

        // Act
        var dto = await handler.EjecutarAsync(new ResponderConsultaEquipoCommand(consulta.Id, new string('r', 2000)));

        // Assert
        dto.Contenido.Should().HaveLength(2000);
    }

    [Fact]
    public async Task ResponderConsultaEquipo_ConMensajeDe2001Caracteres_RechazaConValidationException()
    {
        // Arrange
        var consulta = CrearConsulta(_solicitanteAId, TipoReferenciaConsulta.Postulacion, _referenciaP1Id, _programaP1Id, "Duda", _instanteBaseUtc);
        var usuario = new FakeUsuarioActual(_operadorId, [CatalogoRbacSistema.RolDireccion], _permisosAmbos, []);
        var handler = CrearHandlerResponder(
            new FakeConsultaRepository([consulta]),
            new FakeUnitOfWork(),
            usuario,
            new SpyNotificadorTiempoReal(),
            new FakeRegistroPresencia(solicitanteConectado: true),
            new SpyPublicadorEventos(),
            new SpyDespachadorOffline());

        // Act
        var accion = () => handler.EjecutarAsync(new ResponderConsultaEquipoCommand(consulta.Id, new string('r', 2001)));

        // Assert
        await accion.Should().ThrowAsync<ValidationException>()
            .Where(ex => ex.Errors.Any(e => e.ErrorCode == MensajeConsultaInvalidoException.CodigoError));
    }

    [Fact]
    public async Task CerrarConsulta_ValidaConNotaInterna_CambiaACerradaYEmiteTiempoRealYEvento()
    {
        // Arrange
        var consulta = CrearConsulta(_solicitanteAId, TipoReferenciaConsulta.Postulacion, _referenciaP1Id, _programaP1Id, "Duda", _instanteBaseUtc);
        var notificador = new SpyNotificadorTiempoReal();
        var publicador = new SpyPublicadorEventos();
        var usuario = new FakeUsuarioActual(_operadorId, [CatalogoRbacSistema.RolCoordinadorPrograma], _permisosAmbos, [_programaP1Id]);
        var handler = CrearHandlerCerrar(
            new FakeConsultaRepository([consulta]),
            new FakeUnitOfWork(),
            usuario,
            notificador,
            publicador,
            ahoraUtc: new DateTimeOffset(2026, 12, 18, 17, 40, 0, TimeSpan.Zero));

        // Act
        var dto = await handler.EjecutarAsync(new CerrarConsultaCommand(
            consulta.Id,
            VersionEsperada: 1,
            NotaInterna: "Caso cerrado satisfactoriamente."));

        // Assert
        dto.Estado.Should().Be("CERRADA");
        dto.Version.Should().Be(2);
        dto.UsuarioCierreId.Should().Be(_operadorId);
        dto.FechaCierreUtc.Should().Be(new DateTimeOffset(2026, 12, 18, 17, 40, 0, TimeSpan.Zero));
        dto.NotaInternaCierre.Should().Be("Caso cerrado satisfactoriamente.");
        notificador.CierresNotificados.Should().ContainSingle();
        notificador.CierresNotificados[0].EstadoAnterior.Should().Be(EstadoConsulta.Abierta);
        notificador.CierresNotificados[0].VersionConsulta.Should().Be(2);
        publicador.ConsultasCerradas.Should().ContainSingle();
        publicador.ConsultasCerradas[0].TieneNotaInterna.Should().BeTrue();
    }

    [Fact]
    public async Task CerrarConsulta_ConVersionEsperadaDesactualizada_LanzaConflictoConcurrencia409()
    {
        // Arrange
        var consulta = CrearConsulta(_solicitanteAId, TipoReferenciaConsulta.Postulacion, _referenciaP1Id, _programaP1Id, "Duda", _instanteBaseUtc);
        consulta.Cerrar(_operadorId, new DateTimeOffset(2026, 12, 18, 17, 10, 0, TimeSpan.Zero));
        var notificador = new SpyNotificadorTiempoReal();
        var publicador = new SpyPublicadorEventos();
        var usuario = new FakeUsuarioActual(_operadorId, [CatalogoRbacSistema.RolDireccion], _permisosAmbos, []);
        var handler = CrearHandlerCerrar(
            new FakeConsultaRepository([consulta]),
            new FakeUnitOfWork(),
            usuario,
            notificador,
            publicador);

        // Act
        var accion = () => handler.EjecutarAsync(new CerrarConsultaCommand(consulta.Id, VersionEsperada: 1));

        // Assert
        await accion.Should().ThrowAsync<ExcepcionConflictoConcurrencia>()
            .Where(ex => ex.EstadoHttp == 409 && ex.Codigo == "CONCURRENCY_CONFLICT");
        notificador.CierresNotificados.Should().BeEmpty();
        publicador.ConsultasCerradas.Should().BeEmpty();
    }

    [Fact]
    public async Task CerrarConsulta_OperadorSinAlcanceEnConsultaCerrada_Prioriza403Sobre409()
    {
        // Arrange
        var consulta = CrearConsulta(_solicitanteAId, TipoReferenciaConsulta.Postulacion, _referenciaP1Id, _programaP1Id, "Duda", _instanteBaseUtc);
        consulta.Cerrar(_operadorId, new DateTimeOffset(2026, 12, 18, 17, 10, 0, TimeSpan.Zero));
        var usuario = new FakeUsuarioActual(_operadorId, [CatalogoRbacSistema.RolAdminFinanciero], _permisoSoloBecas, []);
        var handler = CrearHandlerCerrar(
            new FakeConsultaRepository([consulta]),
            new FakeUnitOfWork(),
            usuario,
            new SpyNotificadorTiempoReal(),
            new SpyPublicadorEventos());

        // Act
        var accion = () => handler.EjecutarAsync(new CerrarConsultaCommand(consulta.Id, VersionEsperada: 1));

        // Assert
        await accion.Should().ThrowAsync<AccesoConsultaDenegadoException>()
            .Where(ex => ex.EstadoHttp == 403 && ex.Codigo == AccesoConsultaDenegadoException.CodigoError);
    }

    [Fact]
    public async Task CerrarConsulta_ConNotaInternaDe500Caracteres_AceptaEnElBordeExacto()
    {
        // Arrange
        var consulta = CrearConsulta(_solicitanteAId, TipoReferenciaConsulta.Postulacion, _referenciaP1Id, _programaP1Id, "Duda", _instanteBaseUtc);
        var usuario = new FakeUsuarioActual(_operadorId, [CatalogoRbacSistema.RolDireccion], _permisosAmbos, []);
        var handler = CrearHandlerCerrar(
            new FakeConsultaRepository([consulta]),
            new FakeUnitOfWork(),
            usuario,
            new SpyNotificadorTiempoReal(),
            new SpyPublicadorEventos());

        // Act
        var dto = await handler.EjecutarAsync(new CerrarConsultaCommand(consulta.Id, NotaInterna: new string('c', 500)));

        // Assert
        dto.Estado.Should().Be("CERRADA");
        dto.NotaInternaCierre.Should().HaveLength(500);
    }

    [Fact]
    public async Task CerrarConsulta_ConNotaInternaDe501Caracteres_RechazaConValidationException()
    {
        // Arrange
        var consulta = CrearConsulta(_solicitanteAId, TipoReferenciaConsulta.Postulacion, _referenciaP1Id, _programaP1Id, "Duda", _instanteBaseUtc);
        var usuario = new FakeUsuarioActual(_operadorId, [CatalogoRbacSistema.RolDireccion], _permisosAmbos, []);
        var handler = CrearHandlerCerrar(
            new FakeConsultaRepository([consulta]),
            new FakeUnitOfWork(),
            usuario,
            new SpyNotificadorTiempoReal(),
            new SpyPublicadorEventos());

        // Act
        var accion = () => handler.EjecutarAsync(new CerrarConsultaCommand(consulta.Id, NotaInterna: new string('c', 501)));

        // Assert
        await accion.Should().ThrowAsync<ValidationException>()
            .Where(ex => ex.Errors.Any(e => e.ErrorCode == MensajeConsultaInvalidoException.CodigoError));
    }

    [Fact]
    public async Task ListarBandejaEquipo_DireccionQueTambienTieneRolCoordinadorSinProgramas_MantieneAlcanceGlobal()
    {
        // Arrange
        var consultaP1 = CrearConsulta(_solicitanteAId, TipoReferenciaConsulta.Postulacion, _referenciaP1Id, _programaP1Id, "P1", _instanteBaseUtc);
        var consultaP2 = CrearConsulta(_solicitanteBId, TipoReferenciaConsulta.Beca, _referenciaBecaId, _programaP2Id, "P2", new DateTimeOffset(2026, 12, 18, 17, 15, 0, TimeSpan.Zero));
        var usuario = new FakeUsuarioActual(
            _operadorId,
            [CatalogoRbacSistema.RolDireccion, CatalogoRbacSistema.RolCoordinadorPrograma],
            _permisosAmbos,
            []);

        var handler = CrearHandlerListar(new FakeConsultaRepository([consultaP1, consultaP2]), usuario);

        // Act
        var resultado = await handler.EjecutarAsync(new ListarBandejaConsultasEquipoQuery());

        // Assert
        resultado.TotalRegistros.Should().Be(2);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task ResponderConsultaEquipo_ConContenidoVacioOEspacios_RechazaConValidationException(string contenidoInvalido)
    {
        // Arrange
        var consulta = CrearConsulta(_solicitanteAId, TipoReferenciaConsulta.Postulacion, _referenciaP1Id, _programaP1Id, "Duda", _instanteBaseUtc);
        var usuario = new FakeUsuarioActual(_operadorId, [CatalogoRbacSistema.RolDireccion], _permisosAmbos, []);
        var handler = CrearHandlerResponder(
            new FakeConsultaRepository([consulta]),
            new FakeUnitOfWork(),
            usuario,
            new SpyNotificadorTiempoReal(),
            new FakeRegistroPresencia(solicitanteConectado: true),
            new SpyPublicadorEventos(),
            new SpyDespachadorOffline());

        // Act
        var accion = () => handler.EjecutarAsync(new ResponderConsultaEquipoCommand(consulta.Id, contenidoInvalido));

        // Assert
        await accion.Should().ThrowAsync<ValidationException>()
            .Where(ex => ex.Errors.Any(e => e.ErrorCode == MensajeConsultaInvalidoException.CodigoError));
    }

    [Fact]
    public async Task ResponderConsultaEquipo_ConMensajeJustoAntesDelBorde1999Caracteres_AceptaEnvio()
    {
        // Arrange
        var consulta = CrearConsulta(_solicitanteAId, TipoReferenciaConsulta.Postulacion, _referenciaP1Id, _programaP1Id, "Duda", _instanteBaseUtc);
        var usuario = new FakeUsuarioActual(_operadorId, [CatalogoRbacSistema.RolDireccion], _permisosAmbos, []);
        var handler = CrearHandlerResponder(
            new FakeConsultaRepository([consulta]),
            new FakeUnitOfWork(),
            usuario,
            new SpyNotificadorTiempoReal(),
            new FakeRegistroPresencia(solicitanteConectado: true),
            new SpyPublicadorEventos(),
            new SpyDespachadorOffline());

        // Act
        var dto = await handler.EjecutarAsync(new ResponderConsultaEquipoCommand(consulta.Id, new string('r', 1999)));

        // Assert
        dto.Contenido.Should().HaveLength(1999);
    }

    [Fact]
    public async Task ResponderConsultaEquipo_ConsultaInexistente_LanzaConsultaNoEncontrada404()
    {
        // Arrange
        var usuario = new FakeUsuarioActual(_operadorId, [CatalogoRbacSistema.RolDireccion], _permisosAmbos, []);
        var handler = CrearHandlerResponder(
            new FakeConsultaRepository(),
            new FakeUnitOfWork(),
            usuario,
            new SpyNotificadorTiempoReal(),
            new FakeRegistroPresencia(solicitanteConectado: true),
            new SpyPublicadorEventos(),
            new SpyDespachadorOffline());

        // Act
        var accion = () => handler.EjecutarAsync(new ResponderConsultaEquipoCommand(
            Guid.Parse("99999999-9999-9999-9999-999999999999"),
            "Respuesta"));

        // Assert
        await accion.Should().ThrowAsync<ConsultaNoEncontradaException>()
            .Where(ex => ex.EstadoHttp == 404 && ex.Codigo == ConsultaNoEncontradaException.CodigoError);
    }

    [Fact]
    public async Task CerrarConsulta_ConNotaJustoAntesDelBorde499Caracteres_AceptaCierre()
    {
        // Arrange
        var consulta = CrearConsulta(_solicitanteAId, TipoReferenciaConsulta.Postulacion, _referenciaP1Id, _programaP1Id, "Duda", _instanteBaseUtc);
        var usuario = new FakeUsuarioActual(_operadorId, [CatalogoRbacSistema.RolDireccion], _permisosAmbos, []);
        var handler = CrearHandlerCerrar(
            new FakeConsultaRepository([consulta]),
            new FakeUnitOfWork(),
            usuario,
            new SpyNotificadorTiempoReal(),
            new SpyPublicadorEventos());

        // Act
        var dto = await handler.EjecutarAsync(new CerrarConsultaCommand(consulta.Id, NotaInterna: new string('c', 499)));

        // Assert
        dto.Estado.Should().Be("CERRADA");
        dto.NotaInternaCierre.Should().HaveLength(499);
    }

    [Fact]
    public async Task CerrarConsulta_YaCerradaConVersionActual_LanzaConsultaCerrada409()
    {
        // Arrange
        var consulta = CrearConsulta(_solicitanteAId, TipoReferenciaConsulta.Postulacion, _referenciaP1Id, _programaP1Id, "Duda", _instanteBaseUtc);
        consulta.Cerrar(_operadorId, new DateTimeOffset(2026, 12, 18, 17, 10, 0, TimeSpan.Zero));
        var usuario = new FakeUsuarioActual(_operadorId, [CatalogoRbacSistema.RolDireccion], _permisosAmbos, []);
        var handler = CrearHandlerCerrar(
            new FakeConsultaRepository([consulta]),
            new FakeUnitOfWork(),
            usuario,
            new SpyNotificadorTiempoReal(),
            new SpyPublicadorEventos());

        // Act
        var accion = () => handler.EjecutarAsync(new CerrarConsultaCommand(consulta.Id, VersionEsperada: 2));

        // Assert
        await accion.Should().ThrowAsync<ConsultaCerradaException>()
            .Where(ex => ex.EstadoHttp == 409 && ex.Codigo == ConsultaCerradaException.CodigoError);
    }

    [Fact]
    public async Task CerrarConsulta_ConsultaInexistente_LanzaConsultaNoEncontrada404()
    {
        // Arrange
        var usuario = new FakeUsuarioActual(_operadorId, [CatalogoRbacSistema.RolDireccion], _permisosAmbos, []);
        var handler = CrearHandlerCerrar(
            new FakeConsultaRepository(),
            new FakeUnitOfWork(),
            usuario,
            new SpyNotificadorTiempoReal(),
            new SpyPublicadorEventos());

        // Act
        var accion = () => handler.EjecutarAsync(new CerrarConsultaCommand(Guid.Parse("99999999-9999-9999-9999-999999999999")));

        // Assert
        await accion.Should().ThrowAsync<ConsultaNoEncontradaException>()
            .Where(ex => ex.EstadoHttp == 404 && ex.Codigo == ConsultaNoEncontradaException.CodigoError);
    }

    [Fact]
    public async Task CerrarConsulta_CuandoFallaNotificadorYBusPostCommit_NoRevierteCierreYRegistraFallos()
    {
        // Arrange
        var consulta = CrearConsulta(_solicitanteAId, TipoReferenciaConsulta.Postulacion, _referenciaP1Id, _programaP1Id, "Duda", _instanteBaseUtc);
        var fallos = new SpyRegistradorFallos();
        var notificador = new SpyNotificadorTiempoReal { LanzarAlCerrar = true };
        var publicador = new SpyPublicadorEventos { LanzarAlPublicarCierre = true };
        var usuario = new FakeUsuarioActual(_operadorId, [CatalogoRbacSistema.RolDireccion], _permisosAmbos, []);
        var handler = new CerrarConsultaCommandHandler(
            new FakeConsultaRepository([consulta]),
            new FakeUnitOfWork(),
            usuario,
            notificador,
            publicador,
            fallos,
            new CerrarConsultaCommandValidator(),
            new OpcionesMensajeriaConsultas(),
            new OpcionesComunicaciones { UrlBaseFrontend = "https://portal.ascenso.edu/" },
            new RelojFijo(new DateTimeOffset(2026, 12, 18, 17, 45, 0, TimeSpan.Zero)));

        // Act
        var dto = await handler.EjecutarAsync(new CerrarConsultaCommand(consulta.Id, VersionEsperada: 1));

        // Assert
        dto.Estado.Should().Be("CERRADA");
        consulta.Estado.Should().Be(EstadoConsulta.Cerrada);
        fallos.Registros.Select(r => r.Accion).Should().Equal("CONSULTA_CERRADA_TIEMPO_REAL", "CONSULTA_CERRADA");
    }

    private static ListarBandejaConsultasEquipoQueryHandler CrearHandlerListar(
        FakeConsultaRepository repo,
        IUsuarioActual usuario)
        => new(
            repo,
            usuario,
            new ListarBandejaConsultasEquipoQueryValidator(),
            new OpcionesComunicaciones { UrlBaseFrontend = "https://portal.ascenso.edu/" });

    private static ObtenerConsultaEquipoQueryHandler CrearHandlerObtener(
        FakeConsultaRepository repo,
        IUsuarioActual usuario)
        => new(
            repo,
            usuario,
            new OpcionesMensajeriaConsultas(),
            new OpcionesComunicaciones { UrlBaseFrontend = "https://portal.ascenso.edu/" });

    private static ResponderConsultaEquipoCommandHandler CrearHandlerResponder(
        FakeConsultaRepository repo,
        FakeUnitOfWork unitOfWork,
        IUsuarioActual usuario,
        SpyNotificadorTiempoReal notificador,
        FakeRegistroPresencia presencia,
        SpyPublicadorEventos publicador,
        SpyDespachadorOffline despachador,
        SpyRegistradorFallos? fallos = null,
        DateTimeOffset? ahoraUtc = null)
    {
        var opciones = new OpcionesMensajeriaConsultas();
        return new ResponderConsultaEquipoCommandHandler(
            repo,
            unitOfWork,
            usuario,
            notificador,
            presencia,
            publicador,
            despachador,
            fallos ?? new SpyRegistradorFallos(),
            new ResponderConsultaEquipoCommandValidator(opciones),
            opciones,
            new OpcionesComunicaciones { UrlBaseFrontend = "https://portal.ascenso.edu/" },
            new RelojFijo(ahoraUtc ?? new DateTimeOffset(2026, 12, 18, 17, 20, 0, TimeSpan.Zero)));
    }

    private static CerrarConsultaCommandHandler CrearHandlerCerrar(
        FakeConsultaRepository repo,
        FakeUnitOfWork unitOfWork,
        IUsuarioActual usuario,
        SpyNotificadorTiempoReal notificador,
        SpyPublicadorEventos publicador,
        DateTimeOffset? ahoraUtc = null)
        => new(
            repo,
            unitOfWork,
            usuario,
            notificador,
            publicador,
            new SpyRegistradorFallos(),
            new CerrarConsultaCommandValidator(),
            new OpcionesMensajeriaConsultas(),
            new OpcionesComunicaciones { UrlBaseFrontend = "https://portal.ascenso.edu/" },
            new RelojFijo(ahoraUtc ?? new DateTimeOffset(2026, 12, 18, 17, 40, 0, TimeSpan.Zero)));

    private static Consulta CrearConsulta(
        Guid solicitanteId,
        TipoReferenciaConsulta tipo,
        Guid referenciaId,
        Guid programaId,
        string asunto,
        DateTimeOffset ahoraUtc)
        => Consulta.Crear(
            solicitanteId,
            tipo == TipoReferenciaConsulta.Postulacion ? "POSTULANTE" : "BECARIO",
            tipo,
            referenciaId,
            programaId,
            asunto,
            "Mensaje inicial de prueba",
            2000,
            ahoraUtc);

    private sealed class RelojFijo(DateTimeOffset ahoraUtc) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => ahoraUtc;
    }

    private sealed class FakeUsuarioActual(
        Guid usuarioId,
        IReadOnlyCollection<string> roles,
        IReadOnlyCollection<string> permisos,
        IReadOnlyCollection<Guid> programaIds) : IUsuarioActual
    {
        public bool EstaAutenticado => usuarioId != Guid.Empty;

        public Guid UsuarioId => usuarioId;

        public IReadOnlyCollection<string> Roles => roles;

        public IReadOnlyCollection<string> Permisos => permisos;

        public IReadOnlyCollection<Guid> ProgramaIds => programaIds;

        public Guid? PostulanteId => null;
    }

    private sealed class FakeUnitOfWork(Action? alGuardar = null) : IUnitOfWork
    {
        public Task<int> GuardarCambiosAsync(CancellationToken cancellationToken = default)
        {
            alGuardar?.Invoke();
            return Task.FromResult(1);
        }

        public async Task EjecutarEnTransaccionAsync(
            Func<CancellationToken, Task> operacion,
            CancellationToken cancellationToken = default)
            => await operacion(cancellationToken);
    }

    private sealed class FakeConsultaRepository(
        IEnumerable<Consulta>? iniciales = null,
        IReadOnlyDictionary<Guid, string>? nombres = null) : IConsultaRepository
    {
        private readonly List<Consulta> _consultas = iniciales?.ToList() ?? [];
        private readonly IReadOnlyDictionary<Guid, string> _nombres = nombres ?? new Dictionary<Guid, string>();

        public List<MensajeConsulta> MensajesAgregados { get; } = [];

        public Task<Consulta?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default)
            => Task.FromResult(_consultas.FirstOrDefault(c => c.Id == id));

        public Task<Consulta?> ObtenerPorIdConMensajesAsync(Guid id, int limiteMensajes, CancellationToken ct = default)
            => Task.FromResult(_consultas.FirstOrDefault(c => c.Id == id));

        public Task<(IReadOnlyList<Consulta> Elementos, int Total)> ListarPorSolicitanteAsync(
            Guid usuarioSolicitanteId,
            EstadoConsulta? estado,
            TipoReferenciaConsulta? tipoReferencia,
            int pagina,
            int tamanoPagina,
            CancellationToken ct = default)
            => Task.FromResult<(IReadOnlyList<Consulta>, int)>(([], 0));

        public Task<(IReadOnlyList<Consulta> Elementos, int Total)> ListarBandejaEquipoAsync(
            IReadOnlyCollection<TipoReferenciaConsulta> tiposPermitidos,
            IReadOnlyCollection<Guid>? programaIdsPermitidos,
            EstadoConsulta? estado,
            Guid? programaIdFiltro,
            int pagina,
            int tamanoPagina,
            CancellationToken ct = default)
        {
            var filtradas = _consultas
                .Where(c => tiposPermitidos.Contains(c.TipoReferencia))
                .Where(c => programaIdsPermitidos is null || programaIdsPermitidos.Contains(c.ProgramaId))
                .Where(c => !estado.HasValue || c.Estado == estado.Value)
                .Where(c => !programaIdFiltro.HasValue || c.ProgramaId == programaIdFiltro.Value)
                .OrderByDescending(c => c.FechaUltimoMensaje)
                .ThenByDescending(c => c.Id)
                .ToList();

            var items = filtradas
                .Skip((pagina - 1) * tamanoPagina)
                .Take(tamanoPagina)
                .ToArray();

            return Task.FromResult<(IReadOnlyList<Consulta>, int)>((items, filtradas.Count));
        }

        public Task<IReadOnlyDictionary<Guid, string>> ObtenerNombresSolicitantesAsync(
            IReadOnlyCollection<Guid> usuarioIds,
            CancellationToken ct = default)
        {
            IReadOnlyDictionary<Guid, string> resultado = usuarioIds
                .Where(id => _nombres.ContainsKey(id))
                .ToDictionary(id => id, id => _nombres[id]);

            return Task.FromResult(resultado);
        }

        public Task<IReadOnlyList<MensajeConsulta>> ObtenerMensajesSincronizacionAsync(
            Guid consultaId,
            DateTimeOffset? despuesDeFechaUtc,
            Guid? despuesDeMensajeId,
            int limite,
            CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<MensajeConsulta>>([]);

        public Task<bool> ExisteMensajeEnConsultaAsync(Guid consultaId, Guid mensajeId, CancellationToken ct = default)
            => Task.FromResult(false);

        public Task AgregarAsync(Consulta consulta, CancellationToken ct = default)
        {
            _consultas.Add(consulta);
            return Task.CompletedTask;
        }

        public Task AgregarMensajeAsync(MensajeConsulta mensaje, CancellationToken ct = default)
        {
            MensajesAgregados.Add(mensaje);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeRegistroPresencia(bool solicitanteConectado) : IRegistroPresenciaConsultas
    {
        public void RegistrarConexion(string connectionId, Guid consultaId, Guid usuarioId, bool esEquipoFundacion)
        {
        }

        public void DesregistrarConexionDeConsulta(string connectionId, Guid consultaId)
        {
        }

        public void DesregistrarConexion(string connectionId)
        {
        }

        public bool HayEquipoConectadoEnConsulta(Guid consultaId) => true;

        public bool HaySolicitanteConectadoEnConsulta(Guid consultaId, Guid usuarioSolicitanteId) => solicitanteConectado;
    }

    private sealed class SpyNotificadorTiempoReal(Action? alNotificar = null) : INotificadorTiempoRealConsulta
    {
        public bool LanzarAlCerrar { get; set; }

        public List<(Guid ConsultaId, EstadoConsulta EstadoAnterior, EstadoConsulta EstadoActual)> MensajesRecibidos { get; } = [];

        public List<(Guid ConsultaId, EstadoConsulta EstadoAnterior, int VersionConsulta, DateTimeOffset FechaCierreUtc)> CierresNotificados { get; } = [];

        public Task NotificarMensajeRecibidoAsync(
            Guid consultaId,
            MensajeConsultaDto mensaje,
            EstadoConsulta estadoAnterior,
            EstadoConsulta estadoActual,
            int versionConsulta,
            DateTimeOffset fechaActualizacionUtc,
            CancellationToken ct = default)
        {
            alNotificar?.Invoke();
            MensajesRecibidos.Add((consultaId, estadoAnterior, estadoActual));
            return Task.CompletedTask;
        }

        public Task NotificarConsultaCerradaAsync(
            Guid consultaId,
            EstadoConsulta estadoAnterior,
            int versionConsulta,
            DateTimeOffset fechaCierreUtc,
            CancellationToken ct = default)
        {
            if (LanzarAlCerrar)
            {
                throw new InvalidOperationException("Error simulado al notificar cierre.");
            }

            CierresNotificados.Add((consultaId, estadoAnterior, versionConsulta, fechaCierreUtc));
            return Task.CompletedTask;
        }
    }

    private sealed class SpyPublicadorEventos(Action? alPublicar = null) : IPublicadorEventosPlataforma
    {
        public bool LanzarAlPublicarCierre { get; set; }

        public List<MensajeConsultaEnviadoEvento> MensajesEnviados { get; } = [];

        public List<ConsultaCerradaEvento> ConsultasCerradas { get; } = [];

        public Task PublicarRolPermisosActualizadoAsync(RolPermisosActualizadoEvento evento, CancellationToken ct = default)
            => Task.CompletedTask;

        public Task PublicarUsuarioInternoCreadoAsync(UsuarioInternoCreadoEvento evento, CancellationToken ct = default)
            => Task.CompletedTask;

        public Task PublicarUsuarioInternoRolesActualizadosAsync(UsuarioInternoRolesActualizadosEvento evento, CancellationToken ct = default)
            => Task.CompletedTask;

        public Task PublicarUsuarioInternoDesactivadoAsync(UsuarioInternoDesactivadoEvento evento, CancellationToken ct = default)
            => Task.CompletedTask;

        public Task PublicarUsuarioInternoActivadoAsync(UsuarioInternoActivadoEvento evento, CancellationToken ct = default)
            => Task.CompletedTask;

        public Task PublicarConsultaCreadaAsync(ConsultaCreadaEvento evento, CancellationToken ct = default)
            => Task.CompletedTask;

        public Task PublicarMensajeConsultaEnviadoAsync(MensajeConsultaEnviadoEvento evento, CancellationToken ct = default)
        {
            alPublicar?.Invoke();
            MensajesEnviados.Add(evento);
            return Task.CompletedTask;
        }

        public Task PublicarConsultaCerradaAsync(ConsultaCerradaEvento evento, CancellationToken ct = default)
        {
            if (LanzarAlPublicarCierre)
            {
                throw new InvalidOperationException("Error simulado al publicar cierre.");
            }

            ConsultasCerradas.Add(evento);
            return Task.CompletedTask;
        }

        public Task PublicarPeriodoAcademicoCreadoAsync(
            PeriodoAcademicoCreadoEvento evento,
            CancellationToken ct = default)
            => Task.CompletedTask;

        public Task PublicarPeriodoAcademicoActualizadoAsync(
            PeriodoAcademicoActualizadoEvento evento,
            CancellationToken ct = default)
            => Task.CompletedTask;

        public Task PublicarPeriodoAcademicoActivadoAsync(
            PeriodoAcademicoActivadoEvento evento,
            CancellationToken ct = default)
            => Task.CompletedTask;
    }

    private sealed class SpyDespachadorOffline(Action? alDespachar = null) : IDespachadorAvisoRespuestaOffline
    {
        public bool LanzarExcepcion { get; set; }

        public List<SolicitudAvisoRespuestaOffline> Solicitudes { get; } = [];

        public Task DespacharAsync(SolicitudAvisoRespuestaOffline solicitud, CancellationToken ct = default)
        {
            if (LanzarExcepcion)
            {
                throw new InvalidOperationException("Error simulado en correo offline.");
            }

            alDespachar?.Invoke();
            Solicitudes.Add(solicitud);
            return Task.CompletedTask;
        }
    }

    private sealed class SpyRegistradorFallos : IRegistradorFalloAuditoria
    {
        public List<(string Accion, Guid EntidadId, Exception Excepcion)> Registros { get; } = [];

        public void RegistrarErrorPublicacion(string accion, Guid entidadId, Exception excepcion)
            => Registros.Add((accion, entidadId, excepcion));
    }
}
