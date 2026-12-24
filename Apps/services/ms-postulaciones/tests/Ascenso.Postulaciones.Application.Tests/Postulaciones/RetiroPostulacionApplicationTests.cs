using System.Text.Json;
using Ascenso.Postulaciones.Application.Auditoria.Eventos;
using Ascenso.Postulaciones.Application.Auditoria.Interfaces;
using Ascenso.Postulaciones.Application.IntegracionEventos;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.Postulaciones.Comandos.RetirarPostulacion;
using Ascenso.Postulaciones.Application.Postulaciones.DTOs;
using Ascenso.Postulaciones.Domain.Borradores.Agregados;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using Ascenso.Postulaciones.Domain.Postulaciones.Agregados;
using Ascenso.Postulaciones.Domain.Postulaciones.Eventos;
using Ascenso.Postulaciones.Domain.Postulaciones.Servicios;
using Ascenso.Postulaciones.Domain.Postulantes.Agregados;
using Ascenso.Postulaciones.Domain.Postulantes.ObjetosValor;
using FluentAssertions;
using FluentValidation;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Ascenso.Postulaciones.Application.Tests.Postulaciones;

public sealed class RetiroPostulacionApplicationTests
{
    private static readonly DateTimeOffset _ahoraUtc = new(2026, 12, 15, 18, 20, 0, TimeSpan.Zero);
    private static readonly Guid _usuarioTitularId = Guid.Parse("01900000-0000-7000-8000-000000001201");
    private static readonly Guid _otroUsuarioPostulanteId = Guid.Parse("01900000-0000-7000-8000-000000001202");
    private static readonly Guid _usuarioCoordinadorId = Guid.Parse("01900000-0000-7000-8000-000000001203");
    private static readonly Guid _universidadId = Guid.Parse("01900000-0000-7000-8000-000000001210");
    private static readonly Guid _carreraId = Guid.Parse("01900000-0000-7000-8000-000000001220");
    private static readonly Guid _periodoId = Guid.Parse("01900000-0000-7000-8000-000000001230");
    private static readonly Guid _programaId = Guid.Parse("01900000-0000-7000-8000-000000001240");
    private static readonly Guid _reqId = Guid.Parse("01900000-0000-7000-8000-000000001250");

    [Fact]
    public async Task RetirarPostulacion_TitularEnVerificacionSinMotivoNiOtp_RetornaRetiradaConservaDocumentosYPublicaEventos()
    {
        // Arrange
        var escenario = CrearEscenario(EstadoPostulacion.EnVerificacion);
        var documentoId = escenario.Postulacion.Documentos.Single().Id;

        // Act
        var dto = await escenario.Handler.HandleAsync(new RetirarPostulacionCommand(escenario.Postulacion.Id));

        // Assert
        dto.Estado.Should().Be("RETIRADA");
        dto.PuedeRetirar.Should().BeFalse();
        dto.Documentos.Should().ContainSingle(d => d.Id == documentoId && d.Congelado);
        dto.VerificacionElegibilidad.Should().NotBeNull();
        dto.HistorialEstados.Should().ContainSingle(h =>
            h.EstadoAnterior == "EN_VERIFICACION"
            && h.EstadoNuevo == "RETIRADA"
            && h.Motivo == "Retiro voluntario confirmado por el postulante."
            && h.UsuarioActorId == _usuarioTitularId);

        await escenario.UnitOfWork.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());

        await escenario.PublicadorAuditoria.Received(1).PublicarRevisionDocumentalAsync(
            Arg.Is<EventoAuditoriaRevisionDocumental>(e =>
                e.Accion == "POSTULACION_RETIRADA_VOLUNTARIAMENTE"
                && e.PostulacionId == escenario.Postulacion.Id
                && e.UsuarioActorId == _usuarioTitularId
                && e.EstadoPostulacionResultante == "RETIRADA"),
            Arg.Any<CancellationToken>());

        await escenario.PublicadorEventos.Received(1).PublicarPostulacionRetiradaVoluntariamenteAsync(
            Arg.Is<PostulacionRetiradaVoluntariamenteEvento>(e =>
                e.PostulacionId == escenario.Postulacion.Id
                && e.PostulanteId == escenario.PostulanteTitular.Id
                && e.ConvocatoriaId == escenario.Postulacion.ConvocatoriaId
                && e.EstadoAnterior == EstadoPostulacion.EnVerificacion
                && e.VersionAgregado == escenario.Postulacion.Version),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RetirarPostulacion_TitularEnRecibidaConMotivoOpcional_RetornaRetiradaYRegistraMotivoEnHistorial()
    {
        // Arrange
        var escenario = CrearEscenario(EstadoPostulacion.Recibida);
        const string motivo = "Obtuve una beca en otra institución académica.";

        // Act
        var dto = await escenario.Handler.HandleAsync(
            new RetirarPostulacionCommand(
                escenario.Postulacion.Id,
                escenario.Postulacion.Version,
                motivo));

        // Assert
        dto.Estado.Should().Be("RETIRADA");
        dto.PuedeRetirar.Should().BeFalse();
        dto.HistorialEstados.Should().ContainSingle(h =>
            h.EstadoAnterior == "RECIBIDA"
            && h.EstadoNuevo == "RETIRADA"
            && h.Motivo == motivo);
    }

    [Fact]
    public async Task RetirarPostulacion_CuandoEsOtroPostulante_LanzaAccesoDenegado403SinModificarNiPublicar()
    {
        // Arrange
        var escenario = CrearEscenario(
            EstadoPostulacion.EnVerificacion,
            usuarioAutenticadoId: _otroUsuarioPostulanteId);

        // Act
        var accion = () => escenario.Handler.HandleAsync(new RetirarPostulacionCommand(escenario.Postulacion.Id));

        // Assert
        await accion.Should()
            .ThrowAsync<AccesoRetiroPostulacionDenegadoException>()
            .Where(ex => ex.EstadoHttp == 403 && ex.Codigo == "ACCESO_RETIRO_POSTULACION_DENEGADO");

        escenario.Postulacion.Estado.Should().Be(EstadoPostulacion.EnVerificacion);
        await escenario.UnitOfWork.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
        await escenario.PublicadorAuditoria.DidNotReceive().PublicarRevisionDocumentalAsync(
            Arg.Any<EventoAuditoriaRevisionDocumental>(),
            Arg.Any<CancellationToken>());
        await escenario.PublicadorEventos.DidNotReceive().PublicarPostulacionRetiradaVoluntariamenteAsync(
            Arg.Any<PostulacionRetiradaVoluntariamenteEvento>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RetirarPostulacion_CuandoUsuarioNoTienePerfilPostulante_LanzaAccesoDenegado403()
    {
        // Arrange
        var escenario = CrearEscenario(
            EstadoPostulacion.EnVerificacion,
            usuarioAutenticadoId: _usuarioCoordinadorId);

        // Act
        var accion = () => escenario.Handler.HandleAsync(new RetirarPostulacionCommand(escenario.Postulacion.Id));

        // Assert
        await accion.Should()
            .ThrowAsync<AccesoRetiroPostulacionDenegadoException>()
            .Where(ex => ex.EstadoHttp == 403 && ex.Codigo == "ACCESO_RETIRO_POSTULACION_DENEGADO");
        escenario.Postulacion.Estado.Should().Be(EstadoPostulacion.EnVerificacion);
    }

    [Fact]
    public async Task RetirarPostulacion_CuandoPostulacionNoExiste_LanzaPostulacionNoEncontrada404()
    {
        // Arrange
        var escenario = CrearEscenario(EstadoPostulacion.EnVerificacion);

        // Act
        var accion = () => escenario.Handler.HandleAsync(
            new RetirarPostulacionCommand(Guid.Parse("01900000-0000-7000-8000-999999999999")));

        // Assert
        await accion.Should()
            .ThrowAsync<PostulacionNoEncontradaException>()
            .Where(ex => ex.EstadoHttp == 404);
    }

    [Fact]
    public async Task RetirarPostulacion_CuandoPostulacionEstaEnEvaluacion_LanzaTransicionInvalida409SinPublicarEventos()
    {
        // Arrange
        var escenario = CrearEscenario(EstadoPostulacion.EnEvaluacion);

        // Act
        var accion = () => escenario.Handler.HandleAsync(new RetirarPostulacionCommand(escenario.Postulacion.Id));

        // Assert
        await accion.Should()
            .ThrowAsync<TransicionPostulacionInvalidaException>()
            .Where(ex => ex.EstadoHttp == 409 && ex.Codigo == "TRANSICION_INVALIDA");
        escenario.Postulacion.Estado.Should().Be(EstadoPostulacion.EnEvaluacion);
        await escenario.UnitOfWork.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
        await escenario.PublicadorEventos.DidNotReceive().PublicarPostulacionRetiradaVoluntariamenteAsync(
            Arg.Any<PostulacionRetiradaVoluntariamenteEvento>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RetirarPostulacion_ConVersionEsperadaObsoleta_LanzaConcurrencyConflict409()
    {
        // Arrange
        var escenario = CrearEscenario(EstadoPostulacion.EnVerificacion);
        var versionObsoleta = escenario.Postulacion.Version - 1;

        // Act
        var accion = () => escenario.Handler.HandleAsync(
            new RetirarPostulacionCommand(escenario.Postulacion.Id, versionObsoleta));

        // Assert
        await accion.Should()
            .ThrowAsync<ExcepcionConflictoConcurrencia>()
            .Where(ex => ex.EstadoHttp == 409 && ex.Codigo == "CONCURRENCY_CONFLICT");
        escenario.Postulacion.Estado.Should().Be(EstadoPostulacion.EnVerificacion);
    }

    [Fact]
    public async Task RetirarPostulacion_CuandoUnitOfWorkDetectaConcurrencia_TraduceAConcurrencyConflict409SinPublicarEventos()
    {
        // Arrange
        var escenario = CrearEscenario(EstadoPostulacion.EnVerificacion);
        escenario.UnitOfWork.GuardarCambiosAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new ExcepcionConflictoConcurrencia());

        // Act
        var accion = () => escenario.Handler.HandleAsync(new RetirarPostulacionCommand(escenario.Postulacion.Id));

        // Assert
        await accion.Should()
            .ThrowAsync<ExcepcionConflictoConcurrencia>()
            .Where(ex => ex.EstadoHttp == 409 && ex.Codigo == "CONCURRENCY_CONFLICT");
        await escenario.PublicadorAuditoria.DidNotReceive().PublicarRevisionDocumentalAsync(
            Arg.Any<EventoAuditoriaRevisionDocumental>(),
            Arg.Any<CancellationToken>());
        await escenario.PublicadorEventos.DidNotReceive().PublicarPostulacionRetiradaVoluntariamenteAsync(
            Arg.Any<PostulacionRetiradaVoluntariamenteEvento>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RetirarPostulacion_ConMotivoMayorA500Caracteres_LanzaValidationException()
    {
        // Arrange
        var escenario = CrearEscenario(EstadoPostulacion.EnVerificacion);
        var motivoExcesivo = new string('Z', Postulacion.LongitudMaximaMotivoRetiro + 1);

        // Act
        var accion = () => escenario.Handler.HandleAsync(
            new RetirarPostulacionCommand(escenario.Postulacion.Id, Motivo: motivoExcesivo));

        // Assert
        await accion.Should().ThrowAsync<ValidationException>();
        escenario.Postulacion.Estado.Should().Be(EstadoPostulacion.EnVerificacion);
    }

    [Theory]
    [InlineData(EstadoPostulacion.Recibida, true)]
    [InlineData(EstadoPostulacion.EnVerificacion, true)]
    [InlineData(EstadoPostulacion.EnEvaluacion, false)]
    [InlineData(EstadoPostulacion.NoElegible, false)]
    [InlineData(EstadoPostulacion.Retirada, false)]
    public void PostulacionADto_PuedeRetirar_SoloHabilitadoEnRecibidaYEnVerificacion(
        EstadoPostulacion estadoObjetivo,
        bool esperadoPuedeRetirar)
    {
        // Arrange
        var escenario = CrearEscenario(estadoObjetivo);

        // Act
        var dto = escenario.Postulacion.ADto(_ahoraUtc.AddMinutes(30));

        // Assert
        dto.PuedeRetirar.Should().Be(esperadoPuedeRetirar);
    }

    [Fact]
    public void CrearSobreIntegracion_PostulacionRetiradaVoluntariamente_IncluyeEventIdCierraPlazosYSinPii()
    {
        // Arrange
        var postulacionId = Guid.Parse("01900000-0000-7000-8000-000000001291");
        var postulanteId = Guid.Parse("01900000-0000-7000-8000-000000001292");
        var convocatoriaId = Guid.Parse("01900000-0000-7000-8000-000000001293");
        var evento = new PostulacionRetiradaVoluntariamenteEvento(
            postulacionId,
            "POST-2026-RET12345",
            postulanteId,
            convocatoriaId,
            EstadoPostulacion.EnVerificacion,
            4,
            _ahoraUtc.AddMinutes(10));

        // Act
        var sobre = PostulacionRetiradaVoluntariamentePayload.CrearSobreIntegracion(evento);
        var json = JsonSerializer.Serialize(sobre);

        // Assert
        sobre.EventId.Should().Be(evento.EventId);
        sobre.Producer.Should().Be("ms-postulaciones");
        sobre.AggregateId.Should().Be(postulacionId);
        sobre.AggregateVersion.Should().Be(4);
        sobre.AccionEsperada.Should().Be("NOTIFICAR_RETIRO_POSTULACION_Y_CERRAR_PLAZOS");
        sobre.Payload.PostulacionId.Should().Be(postulacionId);
        sobre.Payload.CodigoPostulacion.Should().Be("POST-2026-RET12345");
        sobre.Payload.EstadoAnterior.Should().Be("EN_VERIFICACION");
        sobre.Payload.EstadoActual.Should().Be("RETIRADA");
        sobre.Payload.CerrarPlazosVigilados.Should().BeTrue();
        json.Should().Contain("\"eventId\"");
        json.Should().Contain("\"cerrarPlazosVigilados\":true");
        json.Should().NotContainAny("ingreso", "promedio", "nombres", "apellidos", "correo", "documentoIdentidad");
    }

    private static EscenarioRetiro CrearEscenario(
        EstadoPostulacion estadoInicial,
        Guid? usuarioAutenticadoId = null)
    {
        var postulanteTitular = CrearPostulante(_usuarioTitularId, "12345678", "Ana", "Pérez", "ana@example.com");
        var otroPostulante = CrearPostulante(_otroUsuarioPostulanteId, "87654321", "Luis", "Gómez", "luis@example.com");

        var promedio = estadoInicial == EstadoPostulacion.NoElegible ? 13.00m : 17.50m;
        postulanteTitular.RegistrarPerfilSocioeconomico(
            EstadoCivil.Soltero,
            promedio,
            false,
            Ocupacion.Estudiante,
            0m,
            [],
            _usuarioTitularId,
            _ahoraUtc.AddDays(-4));

        var convocatoria = new ConvocatoriaInformacion(
            Guid.NewGuid(),
            _programaId,
            "CONV-2026",
            "Convocatoria Nacional",
            _periodoId,
            EstadoConvocatoria.Publicada,
            _ahoraUtc.AddDays(-10),
            _ahoraUtc.AddDays(5),
            _ahoraUtc.AddDays(8),
            _ahoraUtc.AddDays(9),
            _ahoraUtc.AddDays(15),
            true,
            20,
            new CriteriosElegibilidadConvocatoria(15.00m, 18, 30, 1000.00m, [], []),
            [new DocumentoRequeridoConvocatoria(_reqId, "CEDULA", "Cédula", null, true, ["application/pdf"], 5)],
            _ahoraUtc.AddDays(-11),
            _ahoraUtc.AddDays(-12),
            _ahoraUtc.AddDays(-11));

        var borrador = BorradorPostulacion.Crear(
            postulanteTitular.Id,
            convocatoria.Id,
            _programaId,
            _periodoId,
            _usuarioTitularId,
            _ahoraUtc.AddHours(-2));
        borrador.RegistrarOReemplazarDocumento(
            _reqId,
            "cedula.pdf",
            "application/pdf",
            1024,
            "gs://bucket/cedula.pdf",
            new string('a', 64),
            _usuarioTitularId,
            _ahoraUtc.AddHours(-1));

        var postulacion = Postulacion.CrearDesdeBorrador(
            borrador,
            convocatoria.DocumentosRequeridos,
            _usuarioTitularId,
            _ahoraUtc);

        if (estadoInicial != EstadoPostulacion.Recibida)
        {
            var universidad = new UniversidadAliadaCatalogo(
                _universidadId,
                "Universidad Central",
                EstadoUniversidadAliada.Activa,
                true,
                [new CarreraCatalogo(_carreraId, "Ingeniería", true)]);

            var verificacion = MotorElegibilidadBasica.Evaluar(
                postulacion.Id,
                postulanteTitular,
                convocatoria,
                universidad,
                new ProgramaBecaPolitica(_programaId, ModalidadCobertura.Parcial, false),
                [],
                UsuarioSistema.Id,
                _ahoraUtc);

            postulacion.AplicarVerificacionElegibilidad(verificacion, true, UsuarioSistema.Id, _ahoraUtc);
        }

        if (estadoInicial == EstadoPostulacion.EnEvaluacion)
        {
            postulacion.AprobarDocumento(_reqId, _usuarioCoordinadorId, [_reqId], _ahoraUtc.AddMinutes(5));
        }
        else if (estadoInicial == EstadoPostulacion.Retirada)
        {
            postulacion.RetirarVoluntariamente(_usuarioTitularId, _ahoraUtc.AddMinutes(5));
        }

        var usuarioActual = Substitute.For<IUsuarioActual>();
        usuarioActual.EstaAutenticado.Returns(true);
        usuarioActual.UsuarioId.Returns(usuarioAutenticadoId ?? _usuarioTitularId);

        var postulanteRepo = new FakePostulanteRepository([postulanteTitular, otroPostulante]);
        var postulacionRepo = new FakePostulacionRepository([postulacion]);
        var unitOfWork = Substitute.For<IUnitOfWork>();
        var publicadorAuditoria = Substitute.For<IPublicadorAuditoria>();
        var registradorFallo = Substitute.For<IRegistradorFalloAuditoria>();
        var publicadorEventos = Substitute.For<IPublicadorEventosPostulacion>();

        var handler = new RetirarPostulacionCommandHandler(
            usuarioActual,
            postulanteRepo,
            postulacionRepo,
            unitOfWork,
            publicadorAuditoria,
            registradorFallo,
            publicadorEventos,
            new RelojFijo(_ahoraUtc.AddMinutes(30)),
            new RetirarPostulacionCommandValidator());

        return new EscenarioRetiro(
            postulanteTitular,
            postulacion,
            unitOfWork,
            publicadorAuditoria,
            publicadorEventos,
            handler);
    }

    private static Postulante CrearPostulante(
        Guid usuarioId,
        string documento,
        string nombres,
        string apellidos,
        string correo)
        => Postulante.Crear(
            personaId: null,
            usuarioId,
            documento,
            nombres,
            apellidos,
            new DatosContacto(correo, "+59170000000"),
            _universidadId,
            _carreraId,
            _periodoId,
            CondicionAcademicaIngreso.Admitido,
            aceptaTratamientoDatos: true,
            _ahoraUtc.AddDays(-5),
            new DateOnly(2004, 5, 10));

    private sealed record EscenarioRetiro(
        Postulante PostulanteTitular,
        Postulacion Postulacion,
        IUnitOfWork UnitOfWork,
        IPublicadorAuditoria PublicadorAuditoria,
        IPublicadorEventosPostulacion PublicadorEventos,
        RetirarPostulacionCommandHandler Handler);

    private sealed class FakePostulanteRepository : IPostulanteRepository
    {
        private readonly List<Postulante> _almacen;

        public FakePostulanteRepository(IEnumerable<Postulante> iniciales)
        {
            _almacen = [.. iniciales];
        }

        public Task<Postulante?> ObtenerPorIdAsync(Guid id, CancellationToken cancellationToken = default)
            => Task.FromResult(_almacen.SingleOrDefault(p => p.Id == id));

        public Task<Postulante?> ObtenerPorUsuarioIdAsync(Guid usuarioId, CancellationToken cancellationToken = default)
            => Task.FromResult(_almacen.SingleOrDefault(p => p.UsuarioId == usuarioId));

        public Task<Postulante?> ObtenerParaActualizarPorUsuarioIdAsync(
            Guid usuarioId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(_almacen.SingleOrDefault(p => p.UsuarioId == usuarioId));

        public Task<bool> ExistePorNumeroDocumentoAsync(
            string numeroDocumentoIdentidad,
            CancellationToken cancellationToken = default)
            => Task.FromResult(_almacen.Any(p => p.NumeroDocumentoIdentidad == numeroDocumentoIdentidad));

        public Task AgregarAsync(Postulante postulante, CancellationToken cancellationToken = default)
        {
            _almacen.Add(postulante);
            return Task.CompletedTask;
        }
    }

    private sealed class FakePostulacionRepository : IPostulacionRepository
    {
        private readonly List<Postulacion> _almacen;

        public FakePostulacionRepository(IEnumerable<Postulacion> iniciales)
        {
            _almacen = [.. iniciales];
        }

        public Task<Postulacion?> ObtenerPorIdAsync(Guid postulacionId, CancellationToken cancellationToken = default)
            => Task.FromResult(_almacen.SingleOrDefault(p => p.Id == postulacionId));

        public Task<Postulacion?> ObtenerParaActualizarPorIdAsync(Guid postulacionId, CancellationToken cancellationToken = default)
            => Task.FromResult(_almacen.SingleOrDefault(p => p.Id == postulacionId));

        public Task<Postulacion?> ObtenerPorPostulanteYConvocatoriaAsync(
            Guid postulanteId,
            Guid convocatoriaId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(_almacen.SingleOrDefault(p =>
                p.PostulanteId == postulanteId && p.ConvocatoriaId == convocatoriaId));

        public Task<IReadOnlyList<Postulacion>> ListarPorPostulanteAsync(
            Guid postulanteId,
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Postulacion>>(
                _almacen.Where(p => p.PostulanteId == postulanteId).ToArray());

        public Task<ResultadoListadoPostulacionesEquipo> ListarPaginadoEquipoAsync(
            FiltroListadoPostulacionesEquipo filtro,
            CancellationToken cancellationToken = default)
            => Task.FromResult(new ResultadoListadoPostulacionesEquipo([], 0));

        public Task<IReadOnlyList<Postulacion>> ListarConSubsanacionVencidaAsync(
            DateTimeOffset ahoraUtc,
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Postulacion>>([]);

        public Task AgregarAsync(Postulacion postulacion, CancellationToken cancellationToken = default)
        {
            _almacen.Add(postulacion);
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
