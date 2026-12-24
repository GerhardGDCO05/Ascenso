using Ascenso.Plataforma.Application.Auditoria.Interfaces;
using Ascenso.Plataforma.Application.Interfaces;
using Ascenso.Plataforma.Application.Mensajeria.Comandos.CrearConsulta;
using Ascenso.Plataforma.Application.Mensajeria.Comandos.EnviarMensajeConsulta;
using Ascenso.Plataforma.Application.Mensajeria.Consultas.ListarMisConsultas;
using Ascenso.Plataforma.Application.Mensajeria.Consultas.ObtenerConsulta;
using Ascenso.Plataforma.Application.Mensajeria.Consultas.SincronizarMensajesConsulta;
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
using FluentAssertions;
using FluentValidation;

namespace Ascenso.Plataforma.Application.Tests.Mensajeria;

public sealed class MensajeriaConsultasApplicationTests
{
    private static readonly DateTimeOffset _instanteBaseUtc = new(2026, 12, 18, 16, 0, 0, TimeSpan.Zero);
    private static readonly Guid _titularId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid _otroUsuarioId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid _equipoId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
    private static readonly Guid _referenciaId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
    private static readonly Guid _programaClienteId = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");
    private static readonly Guid _programaRealId = Guid.Parse("ffffffff-ffff-ffff-ffff-ffffffffffff");

    [Fact]
    public async Task CrearConsulta_CuandoVerificadorConfirmaTitularidad_PersisteYPublicaEventoSinPii()
    {
        // Arrange
        var repositorio = new FakeConsultaRepository();
        var unitOfWork = new FakeUnitOfWork();
        var verificador = new FakeVerificadorTitularidad(
            new ResultadoVerificacionTitularidad(true, true, _programaRealId));
        var publicador = new SpyPublicadorEventos();
        var fallos = new SpyRegistradorFallos();
        var handler = CrearHandlerCreacion(repositorio, verificador, publicador, unitOfWork, fallos: fallos);

        // Act
        var resultado = await handler.EjecutarAsync(new CrearConsultaCommand(
            "POSTULACION",
            _referenciaId,
            _programaClienteId,
            "Duda sobre promedio",
            "¿El promedio incluye materias optativas?"));

        // Assert
        resultado.Estado.Should().Be("ABIERTA");
        resultado.TipoReferencia.Should().Be("POSTULACION");
        resultado.PostulacionId.Should().Be(_referenciaId);
        resultado.BecaId.Should().BeNull();
        resultado.ProgramaId.Should().Be(_programaRealId);
        resultado.Mensajes.Should().ContainSingle();
        resultado.Mensajes[0].FechaEnvioUtc.Should().Be(new DateTimeOffset(2026, 12, 18, 16, 0, 0, TimeSpan.Zero));
        unitOfWork.VecesConfirmado.Should().Be(1);
        publicador.ConsultasCreadas.Should().ContainSingle();
        publicador.ConsultasCreadas[0].EquipoConectadoEnHilo.Should().BeFalse();
        fallos.Registros.Should().BeEmpty();
    }

    [Theory]
    [InlineData("POSTULACION", "POSTULANTE")]
    [InlineData("BECA", "BECARIO")]
    public async Task CrearConsulta_ConUsuarioQuePoseeAmbosRoles_AsignaRolRemitenteSegunTipoReferencia(
        string tipoReferencia,
        string rolEsperado)
    {
        // Arrange
        var handler = CrearHandlerCreacion(
            new FakeConsultaRepository(),
            new FakeVerificadorTitularidad(new ResultadoVerificacionTitularidad(true, true, _programaRealId)),
            new SpyPublicadorEventos(),
            new FakeUnitOfWork(),
            rolesUsuario: ["POSTULANTE", "BECARIO"]);

        // Act
        var resultado = await handler.EjecutarAsync(new CrearConsultaCommand(
            tipoReferencia,
            _referenciaId,
            _programaClienteId,
            "Consulta contextual",
            "Mensaje inicial válido"));

        // Assert
        resultado.Mensajes.Single().RolRemitente.Should().Be(rolEsperado);
    }

    [Fact]
    public async Task CrearConsulta_CuandoNoEsTitularDeReferencia_LanzaAccesoDenegado403SinPersistir()
    {
        // Arrange
        var repositorio = new FakeConsultaRepository();
        var publicador = new SpyPublicadorEventos();
        var verificador = new FakeVerificadorTitularidad(
            new ResultadoVerificacionTitularidad(true, false, _programaRealId));
        var handler = CrearHandlerCreacion(repositorio, verificador, publicador, new FakeUnitOfWork());

        // Act
        var accion = () => handler.EjecutarAsync(new CrearConsultaCommand(
            "POSTULACION",
            _referenciaId,
            _programaClienteId,
            "Asunto válido",
            "Mensaje válido"));

        // Assert
        await accion.Should().ThrowAsync<AccesoConsultaDenegadoException>()
            .Where(ex => ex.EstadoHttp == 403 && ex.Codigo == AccesoConsultaDenegadoException.CodigoError);
        repositorio.Consultas.Should().BeEmpty();
        publicador.ConsultasCreadas.Should().BeEmpty();
    }

    [Fact]
    public async Task CrearConsulta_CuandoReferenciaNoExiste_LanzaReferenciaNoEncontrada404()
    {
        // Arrange
        var verificador = new FakeVerificadorTitularidad(
            new ResultadoVerificacionTitularidad(false, false, Guid.Empty));
        var handler = CrearHandlerCreacion(
            new FakeConsultaRepository(),
            verificador,
            new SpyPublicadorEventos(),
            new FakeUnitOfWork());

        // Act
        var accion = () => handler.EjecutarAsync(new CrearConsultaCommand(
            "BECA",
            _referenciaId,
            _programaClienteId,
            "Asunto válido",
            "Mensaje válido"));

        // Assert
        await accion.Should().ThrowAsync<ReferenciaConsultaNoEncontradaException>()
            .Where(ex => ex.EstadoHttp == 404 && ex.Codigo == ReferenciaConsultaNoEncontradaException.CodigoError);
    }

    [Fact]
    public async Task CrearConsulta_CuandoServicioReferenciasNoResponde_Propaga503FailClosed()
    {
        // Arrange
        var verificador = new FakeVerificadorTitularidad(
            excepcion: new ServicioReferenciasNoDisponibleException("Servicio MS-POS caído."));
        var handler = CrearHandlerCreacion(
            new FakeConsultaRepository(),
            verificador,
            new SpyPublicadorEventos(),
            new FakeUnitOfWork());

        // Act
        var accion = () => handler.EjecutarAsync(new CrearConsultaCommand(
            "POSTULACION",
            _referenciaId,
            _programaClienteId,
            "Asunto válido",
            "Mensaje válido"));

        // Assert
        await accion.Should().ThrowAsync<ServicioReferenciasNoDisponibleException>()
            .Where(ex => ex.EstadoHttp == 503 && ex.Codigo == ServicioReferenciasNoDisponibleException.CodigoError);
    }

    [Fact]
    public async Task CrearConsulta_CuandoFallaPublicacionPostCommit_RetornaConsultaPersistidaYRegistraFallo()
    {
        // Arrange
        var repositorio = new FakeConsultaRepository();
        var publicador = new SpyPublicadorEventos { LanzarAlPublicar = true };
        var fallos = new SpyRegistradorFallos();
        var handler = CrearHandlerCreacion(
            repositorio,
            new FakeVerificadorTitularidad(new ResultadoVerificacionTitularidad(true, true, _programaRealId)),
            publicador,
            new FakeUnitOfWork(),
            rolesUsuario: ["BECARIO"],
            fallos: fallos);

        // Act
        var resultado = await handler.EjecutarAsync(new CrearConsultaCommand(
            "BECA",
            _referenciaId,
            _programaClienteId,
            "Consulta beca",
            "¿Cuándo se acredita el pago?"));

        // Assert
        resultado.Id.Should().NotBeEmpty();
        repositorio.Consultas.Should().ContainSingle();
        fallos.Registros.Should().ContainSingle(r => r.Accion == "CONSULTA_CREADA");
    }

    [Fact]
    public async Task EnviarMensaje_EnConsultaRespondida_PersisteAntesDeTiempoRealYTransicionaAAbierta()
    {
        // Arrange
        var secuencia = new List<string>();
        var consulta = CrearConsultaBase();
        consulta.RegistrarRespuestaEquipo(
            _equipoId,
            "COORDINADOR_PROGRAMA",
            "Por favor adjuntar constancia.",
            2000,
            new DateTimeOffset(2026, 12, 18, 16, 5, 0, TimeSpan.Zero));

        var notificador = new SpyNotificadorTiempoReal(() => secuencia.Add("TIEMPO_REAL"));
        var publicador = new SpyPublicadorEventos(() => secuencia.Add("BUS"));
        var handler = CrearHandlerEnvio(
            new FakeConsultaRepository([consulta]),
            new FakeUnitOfWork(() => secuencia.Add("PERSISTIDO")),
            _titularId,
            notificador,
            publicador,
            ahoraUtc: new DateTimeOffset(2026, 12, 18, 16, 10, 0, TimeSpan.Zero));

        // Act
        var dto = await handler.EjecutarAsync(new EnviarMensajeConsultaCommand(
            consulta.Id,
            "Entendido, gracias por la respuesta."));

        // Assert
        dto.Contenido.Should().Be("Entendido, gracias por la respuesta.");
        dto.FechaEnvioUtc.Should().Be(new DateTimeOffset(2026, 12, 18, 16, 10, 0, TimeSpan.Zero));
        secuencia.Should().Equal("PERSISTIDO", "TIEMPO_REAL", "BUS");
        notificador.Llamadas.Should().ContainSingle();
        notificador.Llamadas[0].EstadoAnterior.Should().Be(EstadoConsulta.Respondida);
        notificador.Llamadas[0].EstadoActual.Should().Be(EstadoConsulta.Abierta);
        publicador.MensajesEnviados.Should().ContainSingle();
        publicador.MensajesEnviados[0].EquipoConectadoEnHilo.Should().BeFalse();
    }

    [Fact]
    public async Task EnviarMensaje_CuandoFallaNotificadorTiempoReal_NoReviertePersistenciaYPublicaEnBus()
    {
        // Arrange
        var consulta = CrearConsultaBase();
        var unitOfWork = new FakeUnitOfWork();
        var notificador = new SpyNotificadorTiempoReal { LanzarAlNotificar = true };
        var publicador = new SpyPublicadorEventos();
        var fallos = new SpyRegistradorFallos();
        var handler = CrearHandlerEnvio(
            new FakeConsultaRepository([consulta]),
            unitOfWork,
            _titularId,
            notificador,
            publicador,
            fallos: fallos,
            ahoraUtc: new DateTimeOffset(2026, 12, 18, 16, 8, 0, TimeSpan.Zero));

        // Act
        var dto = await handler.EjecutarAsync(new EnviarMensajeConsultaCommand(consulta.Id, "Mensaje resiliente"));

        // Assert
        dto.Contenido.Should().Be("Mensaje resiliente");
        unitOfWork.VecesConfirmado.Should().Be(1);
        fallos.Registros.Should().ContainSingle(r => r.Accion == "MENSAJE_CONSULTA_TIEMPO_REAL");
        publicador.MensajesEnviados.Should().ContainSingle();
    }

    [Fact]
    public async Task EnviarMensaje_PorUsuarioDistintoAlTitular_LanzaAccesoDenegado403SinPersistirNiEmitir()
    {
        // Arrange
        var consulta = CrearConsultaBase();
        var unitOfWork = new FakeUnitOfWork();
        var notificador = new SpyNotificadorTiempoReal();
        var publicador = new SpyPublicadorEventos();
        var handler = CrearHandlerEnvio(
            new FakeConsultaRepository([consulta]),
            unitOfWork,
            _otroUsuarioId,
            notificador,
            publicador);

        // Act
        var accion = () => handler.EjecutarAsync(new EnviarMensajeConsultaCommand(consulta.Id, "Intento ajeno"));

        // Assert
        await accion.Should().ThrowAsync<AccesoConsultaDenegadoException>()
            .Where(ex => ex.EstadoHttp == 403 && ex.Codigo == AccesoConsultaDenegadoException.CodigoError);
        unitOfWork.VecesConfirmado.Should().Be(0);
        notificador.Llamadas.Should().BeEmpty();
        publicador.MensajesEnviados.Should().BeEmpty();
    }

    [Fact]
    public async Task EnviarMensaje_EnConsultaCerrada_LanzaConsultaCerrada409SinEmitirEventos()
    {
        // Arrange
        var consulta = CrearConsultaBase();
        consulta.Cerrar(_equipoId, new DateTimeOffset(2026, 12, 18, 16, 5, 0, TimeSpan.Zero));
        var notificador = new SpyNotificadorTiempoReal();
        var publicador = new SpyPublicadorEventos();
        var handler = CrearHandlerEnvio(
            new FakeConsultaRepository([consulta]),
            new FakeUnitOfWork(),
            _titularId,
            notificador,
            publicador);

        // Act
        var accion = () => handler.EjecutarAsync(new EnviarMensajeConsultaCommand(consulta.Id, "Hola de nuevo"));

        // Assert
        await accion.Should().ThrowAsync<ConsultaCerradaException>()
            .Where(ex => ex.EstadoHttp == 409 && ex.Codigo == ConsultaCerradaException.CodigoError);
        notificador.Llamadas.Should().BeEmpty();
        publicador.MensajesEnviados.Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task EnviarMensaje_ConContenidoVacio_RechazaConValidacionSinPersistirNiEmitir(string contenidoInvalido)
    {
        // Arrange
        var consulta = CrearConsultaBase();
        var unitOfWork = new FakeUnitOfWork();
        var notificador = new SpyNotificadorTiempoReal();
        var handler = CrearHandlerEnvio(
            new FakeConsultaRepository([consulta]),
            unitOfWork,
            _titularId,
            notificador,
            new SpyPublicadorEventos());

        // Act
        var accion = () => handler.EjecutarAsync(new EnviarMensajeConsultaCommand(consulta.Id, contenidoInvalido));

        // Assert
        await accion.Should().ThrowAsync<ValidationException>()
            .Where(ex => ex.Errors.Any(e => e.ErrorCode == MensajeConsultaInvalidoException.CodigoError));
        unitOfWork.VecesConfirmado.Should().Be(0);
        notificador.Llamadas.Should().BeEmpty();
    }

    [Fact]
    public async Task EnviarMensaje_EnElBordeExactoDeLongitudParametrizada_AceptaYPersiste()
    {
        // Arrange
        var consulta = CrearConsultaBase();
        var opciones = new OpcionesMensajeriaConsultas { LongitudMaximaMensaje = 120 };
        var handler = CrearHandlerEnvio(
            new FakeConsultaRepository([consulta]),
            new FakeUnitOfWork(),
            _titularId,
            new SpyNotificadorTiempoReal(),
            new SpyPublicadorEventos(),
            opciones: opciones);

        // Act
        var dto = await handler.EjecutarAsync(new EnviarMensajeConsultaCommand(consulta.Id, new string('x', 120)));

        // Assert
        dto.Contenido.Should().HaveLength(120);
    }

    [Fact]
    public async Task EnviarMensaje_SuperandoLongitudParametrizadaEnUno_RechazaSinPersistirNiEmitir()
    {
        // Arrange
        var consulta = CrearConsultaBase();
        var unitOfWork = new FakeUnitOfWork();
        var notificador = new SpyNotificadorTiempoReal();
        var opciones = new OpcionesMensajeriaConsultas { LongitudMaximaMensaje = 120 };
        var handler = CrearHandlerEnvio(
            new FakeConsultaRepository([consulta]),
            unitOfWork,
            _titularId,
            notificador,
            new SpyPublicadorEventos(),
            opciones: opciones);

        // Act
        var accion = () => handler.EjecutarAsync(new EnviarMensajeConsultaCommand(consulta.Id, new string('x', 121)));

        // Assert
        await accion.Should().ThrowAsync<ValidationException>()
            .Where(ex => ex.Errors.Any(e => e.ErrorCode == MensajeConsultaInvalidoException.CodigoError));
        unitOfWork.VecesConfirmado.Should().Be(0);
        notificador.Llamadas.Should().BeEmpty();
    }

    [Fact]
    public async Task ListarMisConsultas_ConFiltros_RetornaSoloConsultasDelTitularPaginadas()
    {
        // Arrange
        var propia = CrearConsultaBase();
        var ajena = Consulta.Crear(
            _otroUsuarioId,
            "POSTULANTE",
            TipoReferenciaConsulta.Postulacion,
            Guid.CreateVersion7(),
            _programaRealId,
            "Ajena",
            "Mensaje ajeno",
            2000,
            _instanteBaseUtc);
        var handler = new ListarMisConsultasQueryHandler(
            new FakeConsultaRepository([propia, ajena]),
            new FakeUsuarioActual(_titularId, ["POSTULANTE"]),
            new ListarMisConsultasQueryValidator());

        // Act
        var listado = await handler.EjecutarAsync(new ListarMisConsultasQuery("ABIERTA", "POSTULACION", 1, 10));

        // Assert
        listado.TotalRegistros.Should().Be(1);
        listado.TotalPaginas.Should().Be(1);
        listado.Elementos.Should().ContainSingle(c => c.Id == propia.Id);
    }

    [Fact]
    public async Task ObtenerConsulta_PorUsuarioDistintoAlTitular_LanzaAccesoDenegado403()
    {
        // Arrange
        var consulta = CrearConsultaBase();
        var handler = new ObtenerConsultaQueryHandler(
            new FakeConsultaRepository([consulta]),
            new FakeUsuarioActual(_otroUsuarioId, ["POSTULANTE"]),
            new OpcionesMensajeriaConsultas());

        // Act
        var accion = () => handler.EjecutarAsync(new ObtenerConsultaQuery(consulta.Id));

        // Assert
        await accion.Should().ThrowAsync<AccesoConsultaDenegadoException>()
            .Where(ex => ex.EstadoHttp == 403 && ex.Codigo == AccesoConsultaDenegadoException.CodigoError);
    }

    [Fact]
    public async Task SincronizarMensajes_PorDespuesDeMensajeId_RetornaSoloMensajesPosterioresEnOrden()
    {
        // Arrange
        var (consulta, primerMensaje, segundo, tercero) = CrearConsultaConTresMensajes();
        var handler = CrearHandlerSincronizacion(new FakeConsultaRepository([consulta]), _titularId);

        // Act
        var resultado = await handler.EjecutarAsync(
            new SincronizarMensajesConsultaQuery(consulta.Id, DespuesDeMensajeId: primerMensaje.Id));

        // Assert
        resultado.Mensajes.Select(m => m.Id).Should().Equal(segundo.Id, tercero.Id);
    }

    [Fact]
    public async Task SincronizarMensajes_PorDespuesDeFechaUtc_RetornaSoloMensajesEstrictamentePosteriores()
    {
        // Arrange
        var (consulta, _, _, tercero) = CrearConsultaConTresMensajes();
        var handler = CrearHandlerSincronizacion(new FakeConsultaRepository([consulta]), _titularId);

        // Act
        var resultado = await handler.EjecutarAsync(
            new SincronizarMensajesConsultaQuery(
                consulta.Id,
                DespuesDeFechaUtc: new DateTimeOffset(2026, 12, 18, 16, 2, 0, TimeSpan.Zero)));

        // Assert
        resultado.Mensajes.Select(m => m.Id).Should().Equal(tercero.Id);
    }

    [Fact]
    public async Task SincronizarMensajes_PorUsuarioDistintoAlTitular_LanzaAccesoDenegado403()
    {
        // Arrange
        var consulta = CrearConsultaBase();
        var handler = CrearHandlerSincronizacion(new FakeConsultaRepository([consulta]), _otroUsuarioId);

        // Act
        var accion = () => handler.EjecutarAsync(new SincronizarMensajesConsultaQuery(consulta.Id));

        // Assert
        await accion.Should().ThrowAsync<AccesoConsultaDenegadoException>()
            .Where(ex => ex.EstadoHttp == 403 && ex.Codigo == AccesoConsultaDenegadoException.CodigoError);
    }

    [Fact]
    public async Task SincronizarMensajes_ConMensajeDeReferenciaDeOtraConsulta_LanzaConsultaNoEncontrada404()
    {
        // Arrange
        var consultaPropia = CrearConsultaBase();
        var otraConsulta = CrearConsultaBase();
        var mensajeDeOtra = otraConsulta.Mensajes.Single();
        var handler = CrearHandlerSincronizacion(new FakeConsultaRepository([consultaPropia, otraConsulta]), _titularId);

        // Act
        var accion = () => handler.EjecutarAsync(
            new SincronizarMensajesConsultaQuery(consultaPropia.Id, DespuesDeMensajeId: mensajeDeOtra.Id));

        // Assert
        await accion.Should().ThrowAsync<ConsultaNoEncontradaException>()
            .Where(ex => ex.EstadoHttp == 404 && ex.Codigo == ConsultaNoEncontradaException.CodigoError);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(201)]
    public async Task SincronizarMensajes_ConLimiteFueraDeBorde_LanzaValidacion(int limiteInvalido)
    {
        // Arrange
        var consulta = CrearConsultaBase();
        var handler = CrearHandlerSincronizacion(new FakeConsultaRepository([consulta]), _titularId);

        // Act
        var accion = () => handler.EjecutarAsync(
            new SincronizarMensajesConsultaQuery(consulta.Id, Limite: limiteInvalido));

        // Assert
        await accion.Should().ThrowAsync<ValidationException>()
            .Where(ex => ex.Errors.Any(e => e.ErrorCode == MensajeConsultaInvalidoException.CodigoError));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(200)]
    public async Task SincronizarMensajes_ConLimiteEnElBordeExacto_AceptaConsulta(int limiteValido)
    {
        // Arrange
        var consulta = CrearConsultaBase();
        var handler = CrearHandlerSincronizacion(new FakeConsultaRepository([consulta]), _titularId);

        // Act
        var resultado = await handler.EjecutarAsync(
            new SincronizarMensajesConsultaQuery(consulta.Id, Limite: limiteValido));

        // Assert
        resultado.Mensajes.Should().ContainSingle();
    }

    private static CrearConsultaCommandHandler CrearHandlerCreacion(
        FakeConsultaRepository repositorio,
        FakeVerificadorTitularidad verificador,
        SpyPublicadorEventos publicador,
        FakeUnitOfWork unitOfWork,
        IReadOnlyCollection<string>? rolesUsuario = null,
        SpyRegistradorFallos? fallos = null)
    {
        var opciones = new OpcionesMensajeriaConsultas();
        return new CrearConsultaCommandHandler(
            repositorio,
            verificador,
            unitOfWork,
            new FakeUsuarioActual(_titularId, rolesUsuario ?? ["POSTULANTE"]),
            publicador,
            new FakeRegistroPresencia(),
            fallos ?? new SpyRegistradorFallos(),
            new CrearConsultaCommandValidator(opciones),
            opciones,
            new RelojFijo(_instanteBaseUtc));
    }

    private static EnviarMensajeConsultaCommandHandler CrearHandlerEnvio(
        FakeConsultaRepository repositorio,
        FakeUnitOfWork unitOfWork,
        Guid usuarioId,
        SpyNotificadorTiempoReal notificador,
        SpyPublicadorEventos publicador,
        SpyRegistradorFallos? fallos = null,
        OpcionesMensajeriaConsultas? opciones = null,
        DateTimeOffset? ahoraUtc = null)
    {
        var opcionesEfectivas = opciones ?? new OpcionesMensajeriaConsultas();
        return new EnviarMensajeConsultaCommandHandler(
            repositorio,
            unitOfWork,
            new FakeUsuarioActual(usuarioId, ["POSTULANTE"]),
            notificador,
            new FakeRegistroPresencia(),
            publicador,
            fallos ?? new SpyRegistradorFallos(),
            new EnviarMensajeConsultaCommandValidator(opcionesEfectivas),
            opcionesEfectivas,
            new RelojFijo(ahoraUtc ?? new DateTimeOffset(2026, 12, 18, 16, 5, 0, TimeSpan.Zero)));
    }

    private static SincronizarMensajesConsultaQueryHandler CrearHandlerSincronizacion(
        FakeConsultaRepository repositorio,
        Guid usuarioId)
    {
        var opciones = new OpcionesMensajeriaConsultas();
        return new SincronizarMensajesConsultaQueryHandler(
            repositorio,
            new FakeUsuarioActual(usuarioId, ["POSTULANTE"]),
            new SincronizarMensajesConsultaQueryValidator(opciones),
            opciones);
    }

    private static Consulta CrearConsultaBase()
        => Consulta.Crear(
            _titularId,
            "POSTULANTE",
            TipoReferenciaConsulta.Postulacion,
            _referenciaId,
            _programaRealId,
            "Consulta sobre expediente",
            "Mensaje inicial",
            2000,
            _instanteBaseUtc);

    private static (Consulta Consulta, MensajeConsulta Primero, MensajeConsulta Segundo, MensajeConsulta Tercero)
        CrearConsultaConTresMensajes()
    {
        var consulta = CrearConsultaBase();
        var primero = consulta.Mensajes.Single();
        var segundo = consulta.AgregarMensajeSolicitante(
            _titularId,
            "POSTULANTE",
            "Segundo mensaje",
            2000,
            new DateTimeOffset(2026, 12, 18, 16, 2, 0, TimeSpan.Zero));
        var tercero = consulta.AgregarMensajeSolicitante(
            _titularId,
            "POSTULANTE",
            "Tercer mensaje",
            2000,
            new DateTimeOffset(2026, 12, 18, 16, 4, 0, TimeSpan.Zero));

        return (consulta, primero, segundo, tercero);
    }

    private sealed class RelojFijo(DateTimeOffset ahoraUtc) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => ahoraUtc;
    }

    private sealed class FakeUsuarioActual(Guid usuarioId, IReadOnlyCollection<string> roles) : IUsuarioActual
    {
        public bool EstaAutenticado => usuarioId != Guid.Empty;

        public Guid UsuarioId => usuarioId;

        public IReadOnlyCollection<string> Roles => roles;

        public IReadOnlyCollection<string> Permisos => [];

        public IReadOnlyCollection<Guid> ProgramaIds => [];

        public Guid? PostulanteId => null;
    }

    private sealed class FakeUnitOfWork(Action? alGuardar = null) : IUnitOfWork
    {
        public int VecesConfirmado { get; private set; }

        public Task<int> GuardarCambiosAsync(CancellationToken cancellationToken = default)
        {
            VecesConfirmado++;
            alGuardar?.Invoke();
            return Task.FromResult(1);
        }

        public async Task EjecutarEnTransaccionAsync(
            Func<CancellationToken, Task> operacion,
            CancellationToken cancellationToken = default)
            => await operacion(cancellationToken);
    }

    private sealed class FakeVerificadorTitularidad(
        ResultadoVerificacionTitularidad? resultado = null,
        Exception? excepcion = null) : IVerificadorTitularidadReferenciaClient
    {
        public Task<ResultadoVerificacionTitularidad> VerificarTitularidadAsync(
            TipoReferenciaConsulta tipoReferencia,
            Guid referenciaId,
            Guid usuarioId,
            Guid? postulanteId,
            CancellationToken ct = default)
        {
            if (excepcion is not null)
            {
                throw excepcion;
            }

            return Task.FromResult(resultado ?? new ResultadoVerificacionTitularidad(true, true, Guid.Empty));
        }
    }

    private sealed class FakeConsultaRepository(IEnumerable<Consulta>? iniciales = null) : IConsultaRepository
    {
        public List<Consulta> Consultas { get; } = iniciales?.ToList() ?? [];

        public List<MensajeConsulta> MensajesAgregados { get; } = [];

        public Task<Consulta?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default)
            => Task.FromResult(Consultas.FirstOrDefault(c => c.Id == id));

        public Task<Consulta?> ObtenerPorIdConMensajesAsync(Guid id, int limiteMensajes, CancellationToken ct = default)
            => Task.FromResult(Consultas.FirstOrDefault(c => c.Id == id));

        public Task<(IReadOnlyList<Consulta> Elementos, int Total)> ListarPorSolicitanteAsync(
            Guid usuarioSolicitanteId,
            EstadoConsulta? estado,
            TipoReferenciaConsulta? tipoReferencia,
            int pagina,
            int tamanoPagina,
            CancellationToken ct = default)
        {
            var filtradas = Consultas
                .Where(c => c.UsuarioSolicitanteId == usuarioSolicitanteId)
                .Where(c => !estado.HasValue || c.Estado == estado.Value)
                .Where(c => !tipoReferencia.HasValue || c.TipoReferencia == tipoReferencia.Value)
                .OrderByDescending(c => c.FechaUltimoMensaje)
                .ThenByDescending(c => c.Id)
                .ToList();

            var paginaItems = filtradas
                .Skip((pagina - 1) * tamanoPagina)
                .Take(tamanoPagina)
                .ToArray();

            return Task.FromResult<(IReadOnlyList<Consulta>, int)>((paginaItems, filtradas.Count));
        }

        public Task<IReadOnlyList<MensajeConsulta>> ObtenerMensajesSincronizacionAsync(
            Guid consultaId,
            DateTimeOffset? despuesDeFechaUtc,
            Guid? despuesDeMensajeId,
            int limite,
            CancellationToken ct = default)
        {
            var consulta = Consultas.FirstOrDefault(c => c.Id == consultaId);
            if (consulta is null)
            {
                return Task.FromResult<IReadOnlyList<MensajeConsulta>>([]);
            }

            IEnumerable<MensajeConsulta> query = consulta.Mensajes
                .OrderBy(m => m.FechaEnvio)
                .ThenBy(m => m.Id);

            if (despuesDeMensajeId.HasValue && despuesDeMensajeId.Value != Guid.Empty)
            {
                var pivote = consulta.Mensajes.First(m => m.Id == despuesDeMensajeId.Value);
                query = query.Where(m => m.FechaEnvio > pivote.FechaEnvio
                    || (m.FechaEnvio == pivote.FechaEnvio && m.Id.CompareTo(pivote.Id) > 0));
            }
            else if (despuesDeFechaUtc.HasValue)
            {
                query = query.Where(m => m.FechaEnvio > despuesDeFechaUtc.Value);
            }

            return Task.FromResult<IReadOnlyList<MensajeConsulta>>(query.Take(limite).ToArray());
        }

        public Task<bool> ExisteMensajeEnConsultaAsync(
            Guid consultaId,
            Guid mensajeId,
            CancellationToken ct = default)
        {
            var consulta = Consultas.FirstOrDefault(c => c.Id == consultaId);
            var existe = consulta?.Mensajes.Any(m => m.Id == mensajeId) == true;
            return Task.FromResult(existe);
        }

        public Task<(IReadOnlyList<Consulta> Elementos, int Total)> ListarBandejaEquipoAsync(
            IReadOnlyCollection<TipoReferenciaConsulta> tiposPermitidos,
            IReadOnlyCollection<Guid>? programaIdsPermitidos,
            EstadoConsulta? estado,
            Guid? programaIdFiltro,
            int pagina,
            int tamanoPagina,
            CancellationToken ct = default)
            => Task.FromResult<(IReadOnlyList<Consulta>, int)>(([], 0));

        public Task<IReadOnlyDictionary<Guid, string>> ObtenerNombresSolicitantesAsync(
            IReadOnlyCollection<Guid> usuarioIds,
            CancellationToken ct = default)
            => Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());

        public Task AgregarAsync(Consulta consulta, CancellationToken ct = default)
        {
            Consultas.Add(consulta);
            return Task.CompletedTask;
        }

        public Task AgregarMensajeAsync(MensajeConsulta mensaje, CancellationToken ct = default)
        {
            MensajesAgregados.Add(mensaje);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeRegistroPresencia(bool hayEquipo = false) : IRegistroPresenciaConsultas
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

        public bool HayEquipoConectadoEnConsulta(Guid consultaId) => hayEquipo;

        public bool HaySolicitanteConectadoEnConsulta(Guid consultaId, Guid usuarioSolicitanteId) => false;
    }

    private sealed class SpyNotificadorTiempoReal(Action? alNotificar = null) : INotificadorTiempoRealConsulta
    {
        public bool LanzarAlNotificar { get; set; }

        public List<(Guid ConsultaId, MensajeConsultaDto Mensaje, EstadoConsulta EstadoAnterior, EstadoConsulta EstadoActual)> Llamadas { get; } = [];

        public Task NotificarMensajeRecibidoAsync(
            Guid consultaId,
            MensajeConsultaDto mensaje,
            EstadoConsulta estadoAnterior,
            EstadoConsulta estadoActual,
            int versionConsulta,
            DateTimeOffset fechaActualizacionUtc,
            CancellationToken ct = default)
        {
            if (LanzarAlNotificar)
            {
                throw new InvalidOperationException("Error simulado en SignalR.");
            }

            alNotificar?.Invoke();
            Llamadas.Add((consultaId, mensaje, estadoAnterior, estadoActual));
            return Task.CompletedTask;
        }

        public Task NotificarConsultaCerradaAsync(
            Guid consultaId,
            EstadoConsulta estadoAnterior,
            int versionConsulta,
            DateTimeOffset fechaCierreUtc,
            CancellationToken ct = default)
            => Task.CompletedTask;
    }

    private sealed class SpyPublicadorEventos(Action? alPublicar = null) : IPublicadorEventosPlataforma
    {
        public bool LanzarAlPublicar { get; set; }

        public List<ConsultaCreadaEvento> ConsultasCreadas { get; } = [];

        public List<MensajeConsultaEnviadoEvento> MensajesEnviados { get; } = [];

        public Task PublicarRolPermisosActualizadoAsync(RolPermisosActualizadoEvento evento, CancellationToken ct = default)
            => Task.CompletedTask;

        public Task PublicarUsuarioInternoCreadoAsync(UsuarioInternoCreadoEvento evento, CancellationToken ct = default)
            => Task.CompletedTask;

        public Task PublicarUsuarioInternoRolesActualizadosAsync(
            UsuarioInternoRolesActualizadosEvento evento,
            CancellationToken ct = default)
            => Task.CompletedTask;

        public Task PublicarUsuarioInternoDesactivadoAsync(UsuarioInternoDesactivadoEvento evento, CancellationToken ct = default)
            => Task.CompletedTask;

        public Task PublicarUsuarioInternoActivadoAsync(UsuarioInternoActivadoEvento evento, CancellationToken ct = default)
            => Task.CompletedTask;

        public Task PublicarConsultaCreadaAsync(ConsultaCreadaEvento evento, CancellationToken ct = default)
        {
            if (LanzarAlPublicar)
            {
                throw new InvalidOperationException("Error simulado en bus.");
            }

            alPublicar?.Invoke();
            ConsultasCreadas.Add(evento);
            return Task.CompletedTask;
        }

        public Task PublicarMensajeConsultaEnviadoAsync(MensajeConsultaEnviadoEvento evento, CancellationToken ct = default)
        {
            if (LanzarAlPublicar)
            {
                throw new InvalidOperationException("Error simulado en bus.");
            }

            alPublicar?.Invoke();
            MensajesEnviados.Add(evento);
            return Task.CompletedTask;
        }

        public Task PublicarConsultaCerradaAsync(ConsultaCerradaEvento evento, CancellationToken ct = default)
            => Task.CompletedTask;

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

    private sealed class SpyRegistradorFallos : IRegistradorFalloAuditoria
    {
        public List<(string Accion, Guid EntidadId, Exception Excepcion)> Registros { get; } = [];

        public void RegistrarErrorPublicacion(string accion, Guid entidadId, Exception excepcion)
            => Registros.Add((accion, entidadId, excepcion));
    }
}
