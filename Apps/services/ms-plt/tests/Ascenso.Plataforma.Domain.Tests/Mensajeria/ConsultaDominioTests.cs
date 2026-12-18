using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Mensajeria.Agregados;
using Ascenso.Plataforma.Domain.Mensajeria.Enums;
using Ascenso.Plataforma.Domain.Mensajeria.Eventos;
using FluentAssertions;

namespace Ascenso.Plataforma.Domain.Tests.Mensajeria;

public sealed class ConsultaDominioTests
{
    private static readonly DateTimeOffset _instanteBaseUtc = new(2026, 12, 18, 15, 0, 0, TimeSpan.Zero);
    private static readonly Guid _solicitanteId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid _otroUsuarioId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid _equipoId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Guid _referenciaId = Guid.Parse("44444444-4444-4444-4444-444444444444");
    private static readonly Guid _programaId = Guid.Parse("55555555-5555-5555-5555-555555555555");

    [Fact]
    public void Crear_ConPostulacionValida_IniciaAbiertaConMensajeInicialYEvento()
    {
        // Act
        var consulta = Consulta.Crear(
            _solicitanteId,
            "postulante",
            TipoReferenciaConsulta.Postulacion,
            _referenciaId,
            _programaId,
            "  Duda sobre constancia de notas  ",
            "  ¿Cuál es el formato aceptado?  ",
            Consulta.LongitudMaximaMensajePorDefecto,
            _instanteBaseUtc);

        // Assert
        consulta.Id.Should().NotBeEmpty();
        consulta.UsuarioSolicitanteId.Should().Be(_solicitanteId);
        consulta.TipoReferencia.Should().Be(TipoReferenciaConsulta.Postulacion);
        consulta.ReferenciaId.Should().Be(_referenciaId);
        consulta.PostulacionId.Should().Be(_referenciaId);
        consulta.BecaId.Should().BeNull();
        consulta.ProgramaId.Should().Be(_programaId);
        consulta.Asunto.Should().Be("Duda sobre constancia de notas");
        consulta.Estado.Should().Be(EstadoConsulta.Abierta);
        consulta.Version.Should().Be(1);
        consulta.CoordinadorAsignadoId.Should().BeNull();
        consulta.FechaUltimoMensaje.Should().Be(new DateTimeOffset(2026, 12, 18, 15, 0, 0, TimeSpan.Zero));
        consulta.Mensajes.Should().ContainSingle();

        var primerMensaje = consulta.Mensajes.Single();
        primerMensaje.ConsultaId.Should().Be(consulta.Id);
        primerMensaje.UsuarioRemitenteId.Should().Be(_solicitanteId);
        primerMensaje.RolRemitente.Should().Be("POSTULANTE");
        primerMensaje.Contenido.Should().Be("¿Cuál es el formato aceptado?");
        primerMensaje.Leido.Should().BeFalse();
        primerMensaje.FechaEnvio.Should().Be(new DateTimeOffset(2026, 12, 18, 15, 0, 0, TimeSpan.Zero));
        primerMensaje.FechaLectura.Should().BeNull();

        consulta.EventosDominio.Should().ContainSingle()
            .Which.Should().BeOfType<ConsultaCreadaEvento>()
            .Which.MensajeInicialId.Should().Be(primerMensaje.Id);
    }

    [Fact]
    public void Crear_ConBecaValida_AsignaSoloBecaId()
    {
        // Act
        var consulta = Consulta.Crear(
            _solicitanteId,
            "BECARIO",
            TipoReferenciaConsulta.Beca,
            _referenciaId,
            _programaId,
            "Consulta de desembolso",
            "Quisiera confirmar la fecha del próximo desembolso.",
            Consulta.LongitudMaximaMensajePorDefecto,
            _instanteBaseUtc);

        // Assert
        consulta.TipoReferencia.Should().Be(TipoReferenciaConsulta.Beca);
        consulta.BecaId.Should().Be(_referenciaId);
        consulta.PostulacionId.Should().BeNull();
        consulta.Estado.Should().Be(EstadoConsulta.Abierta);
    }

    [Fact]
    public void Crear_EnElBordeExactoDeLongitudDeAsuntoYMensaje_AceptaCreacion()
    {
        // Arrange
        var asuntoExacto = new string('a', Consulta.LongitudMaximaAsunto);
        var mensajeExacto = new string('m', Consulta.LongitudMaximaMensajePorDefecto);

        // Act
        var consulta = Consulta.Crear(
            _solicitanteId,
            "POSTULANTE",
            TipoReferenciaConsulta.Postulacion,
            _referenciaId,
            _programaId,
            asuntoExacto,
            mensajeExacto,
            Consulta.LongitudMaximaMensajePorDefecto,
            _instanteBaseUtc);

        // Assert
        consulta.Asunto.Should().HaveLength(200);
        consulta.Mensajes.Single().Contenido.Should().HaveLength(2000);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Crear_ConAsuntoVacioOEspacios_LanzaMensajeConsultaInvalido400(string asuntoInvalido)
    {
        // Act
        var accion = () => Consulta.Crear(
            _solicitanteId,
            "POSTULANTE",
            TipoReferenciaConsulta.Postulacion,
            _referenciaId,
            _programaId,
            asuntoInvalido,
            "Mensaje válido",
            Consulta.LongitudMaximaMensajePorDefecto,
            _instanteBaseUtc);

        // Assert
        accion.Should().Throw<MensajeConsultaInvalidoException>()
            .Where(ex => ex.EstadoHttp == 400 && ex.Codigo == MensajeConsultaInvalidoException.CodigoError);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Crear_ConMensajeInicialVacioOEspacios_LanzaMensajeConsultaInvalido400(string mensajeInvalido)
    {
        // Act
        var accion = () => Consulta.Crear(
            _solicitanteId,
            "POSTULANTE",
            TipoReferenciaConsulta.Postulacion,
            _referenciaId,
            _programaId,
            "Asunto válido",
            mensajeInvalido,
            Consulta.LongitudMaximaMensajePorDefecto,
            _instanteBaseUtc);

        // Assert
        accion.Should().Throw<MensajeConsultaInvalidoException>()
            .Where(ex => ex.EstadoHttp == 400 && ex.Codigo == MensajeConsultaInvalidoException.CodigoError);
    }

    [Fact]
    public void Crear_CuandoAsuntoSuperaLongitudMaxima_LanzaMensajeConsultaInvalido400()
    {
        // Arrange
        var asuntoExcedido = new string('a', Consulta.LongitudMaximaAsunto + 1);

        // Act
        var accion = () => Consulta.Crear(
            _solicitanteId,
            "POSTULANTE",
            TipoReferenciaConsulta.Postulacion,
            _referenciaId,
            _programaId,
            asuntoExcedido,
            "Mensaje válido",
            Consulta.LongitudMaximaMensajePorDefecto,
            _instanteBaseUtc);

        // Assert
        accion.Should().Throw<MensajeConsultaInvalidoException>()
            .Where(ex => ex.EstadoHttp == 400 && ex.Codigo == MensajeConsultaInvalidoException.CodigoError);
    }

    [Fact]
    public void Crear_CuandoMensajeSuperaLongitudMaximaParametrizada_LanzaMensajeConsultaInvalido400()
    {
        // Arrange
        var mensajeExcedido = new string('b', 151);

        // Act
        var accion = () => Consulta.Crear(
            _solicitanteId,
            "POSTULANTE",
            TipoReferenciaConsulta.Postulacion,
            _referenciaId,
            _programaId,
            "Asunto válido",
            mensajeExcedido,
            150,
            _instanteBaseUtc);

        // Assert
        accion.Should().Throw<MensajeConsultaInvalidoException>()
            .Where(ex => ex.EstadoHttp == 400 && ex.Codigo == MensajeConsultaInvalidoException.CodigoError);
    }

    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    public void Crear_ConIdentificadorObligatorioVacio_LanzaMensajeConsultaInvalido400(
        bool solicitanteVacio,
        bool referenciaVacia,
        bool programaVacio)
    {
        // Act
        var accion = () => Consulta.Crear(
            solicitanteVacio ? Guid.Empty : _solicitanteId,
            "POSTULANTE",
            TipoReferenciaConsulta.Postulacion,
            referenciaVacia ? Guid.Empty : _referenciaId,
            programaVacio ? Guid.Empty : _programaId,
            "Asunto",
            "Mensaje",
            2000,
            _instanteBaseUtc);

        // Assert
        accion.Should().Throw<MensajeConsultaInvalidoException>()
            .Where(ex => ex.EstadoHttp == 400 && ex.Codigo == MensajeConsultaInvalidoException.CodigoError);
    }

    [Fact]
    public void ValidarTitularidad_ConOtroUsuario_LanzaAccesoConsultaDenegado403()
    {
        // Arrange
        var consulta = CrearConsultaBase();

        // Act
        var accion = () => consulta.ValidarTitularidad(_otroUsuarioId);

        // Assert
        accion.Should().Throw<AccesoConsultaDenegadoException>()
            .Where(ex => ex.EstadoHttp == 403 && ex.Codigo == AccesoConsultaDenegadoException.CodigoError);
    }

    [Fact]
    public void AgregarMensajeSolicitante_PorUsuarioNoTitularEnConsultaCerrada_PriorizaAccesoDenegado403SobreCerrada409()
    {
        // Arrange
        var consulta = CrearConsultaBase();
        consulta.Cerrar(_equipoId, new DateTimeOffset(2026, 12, 18, 15, 5, 0, TimeSpan.Zero));

        // Act
        var accion = () => consulta.AgregarMensajeSolicitante(
            _otroUsuarioId,
            "POSTULANTE",
            "Intento no autorizado sobre cerrada",
            2000,
            new DateTimeOffset(2026, 12, 18, 15, 10, 0, TimeSpan.Zero));

        // Assert
        accion.Should().Throw<AccesoConsultaDenegadoException>()
            .Where(ex => ex.EstadoHttp == 403 && ex.Codigo == AccesoConsultaDenegadoException.CodigoError);
        consulta.Mensajes.Should().ContainSingle();
    }

    [Fact]
    public void AgregarMensajeSolicitante_EnConsultaAbierta_MantieneAbiertaEIncrementaVersion()
    {
        // Arrange
        var consulta = CrearConsultaBase();
        var instanteSegundo = new DateTimeOffset(2026, 12, 18, 15, 10, 0, TimeSpan.Zero);

        // Act
        var nuevoMensaje = consulta.AgregarMensajeSolicitante(
            _solicitanteId,
            "POSTULANTE",
            "Adjunto detalle adicional en texto.",
            2000,
            instanteSegundo);

        // Assert
        consulta.Estado.Should().Be(EstadoConsulta.Abierta);
        consulta.Version.Should().Be(2);
        consulta.FechaUltimoMensaje.Should().Be(new DateTimeOffset(2026, 12, 18, 15, 10, 0, TimeSpan.Zero));
        consulta.Mensajes.Should().HaveCount(2);

        var evento = consulta.EventosDominio.OfType<MensajeConsultaEnviadoEvento>().Single();
        evento.MensajeId.Should().Be(nuevoMensaje.Id);
        evento.EstadoAnterior.Should().Be(EstadoConsulta.Abierta);
        evento.EstadoActual.Should().Be(EstadoConsulta.Abierta);
        evento.VersionConsulta.Should().Be(2);
    }

    [Fact]
    public void AgregarMensajeSolicitante_EnConsultaRespondida_TransicionaAutomaticamenteAAbierta()
    {
        // Arrange
        var consulta = CrearConsultaBase();
        consulta.RegistrarRespuestaEquipo(
            _equipoId,
            "COORDINADOR_PROGRAMA",
            "Puedes enviarnos la constancia en PDF.",
            2000,
            new DateTimeOffset(2026, 12, 18, 15, 5, 0, TimeSpan.Zero));

        var instanteRespuesta = new DateTimeOffset(2026, 12, 18, 15, 12, 0, TimeSpan.Zero);

        // Act
        consulta.AgregarMensajeSolicitante(
            _solicitanteId,
            "POSTULANTE",
            "Muchas gracias, ¿aceptan firma digital?",
            2000,
            instanteRespuesta);

        // Assert
        consulta.Estado.Should().Be(EstadoConsulta.Abierta);
        consulta.CoordinadorAsignadoId.Should().Be(_equipoId);
        consulta.FechaUltimoMensaje.Should().Be(new DateTimeOffset(2026, 12, 18, 15, 12, 0, TimeSpan.Zero));
        consulta.Mensajes.Should().HaveCount(3);

        var ultimoEvento = consulta.EventosDominio.OfType<MensajeConsultaEnviadoEvento>().Last();
        ultimoEvento.EstadoAnterior.Should().Be(EstadoConsulta.Respondida);
        ultimoEvento.EstadoActual.Should().Be(EstadoConsulta.Abierta);
    }

    [Fact]
    public void AgregarMensajeSolicitante_EnConsultaCerrada_LanzaConsultaCerrada409SinEmitirEvento()
    {
        // Arrange
        var consulta = CrearConsultaBase();
        consulta.Cerrar(_equipoId, new DateTimeOffset(2026, 12, 18, 15, 5, 0, TimeSpan.Zero));
        var cantidadMensajesAntes = consulta.Mensajes.Count;
        var cantidadEventosAntes = consulta.EventosDominio.Count;

        // Act
        var accion = () => consulta.AgregarMensajeSolicitante(
            _solicitanteId,
            "POSTULANTE",
            "Mensaje sobre consulta cerrada",
            2000,
            new DateTimeOffset(2026, 12, 18, 15, 10, 0, TimeSpan.Zero));

        // Assert
        accion.Should().Throw<ConsultaCerradaException>()
            .Where(ex => ex.EstadoHttp == 409 && ex.Codigo == ConsultaCerradaException.CodigoError);
        consulta.Mensajes.Should().HaveCount(cantidadMensajesAntes);
        consulta.EventosDominio.Should().HaveCount(cantidadEventosAntes);
    }

    private static Consulta CrearConsultaBase()
        => Consulta.Crear(
            _solicitanteId,
            "POSTULANTE",
            TipoReferenciaConsulta.Postulacion,
            _referenciaId,
            _programaId,
            "Consulta inicial",
            "Tengo una duda sobre mi expediente.",
            Consulta.LongitudMaximaMensajePorDefecto,
            _instanteBaseUtc);
}
