using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Comunicaciones.Agregados;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Tests.RF31_ComunicacionComite.ObjectMothers;
using FluentAssertions;

namespace Ascenso.Plataforma.Domain.Tests.RF31_ComunicacionComite;

// RF-31 (HU 31.1 / HU 31.2): Invariantes y ciclo de vida del agregado Notificacion.
public sealed class NotificacionTests
{
    // HU 31.1 (RF-31): Crear una notificación válida inicia en estado pendiente, no leída y canal correo+interna.
    [Fact]
    public void CrearParaComite_ConDatosValidos_CreaNotificacionPendienteYNoLeida()
    {
        // Arrange
        var reloj = new FakeTimeProvider(ComunicacionComiteMother.FechaBaseUtc);
        var id = UuidV7.Nuevo(reloj.GetUtcNow());

        // Act
        var notificacion = ComunicacionComiteMother.CrearNotificacion(id: id, ahoraUtc: reloj.GetUtcNow());

        // Assert
        notificacion.Id.Should().Be(id);
        notificacion.UsuarioDestinatarioId.Should().Be(ComunicacionComiteMother.EvaluadorId);
        notificacion.Canal.Should().Be(CanalNotificacion.CorreoEInterna);
        notificacion.EstadoEnvio.Should().Be(EstadoEnvioNotificacion.Pendiente);
        notificacion.IntentosEnvio.Should().Be(0);
        notificacion.Leida.Should().BeFalse();
        notificacion.FechaEnvio.Should().BeNull();
        notificacion.FechaLectura.Should().BeNull();
    }

    // HU 31.1 (RF-31): Rechaza destinatario o entidad vacíos al crear la notificación.
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void CrearParaComite_ConIdentificadorVacio_LanzaNotificacionComiteInvalida(
        bool destinatarioVacio,
        bool entidadVacia)
    {
        // Arrange
        var reloj = new FakeTimeProvider(ComunicacionComiteMother.FechaBaseUtc);

        // Act
        var accion = () => Notificacion.CrearParaComite(
            UuidV7.Nuevo(reloj.GetUtcNow()),
            destinatarioVacio ? Guid.Empty : ComunicacionComiteMother.EvaluadorId,
            TipoHitoNotificacion.AsignacionComite,
            PrioridadNotificacion.Normal,
            "Título válido",
            "Mensaje válido",
            null,
            null,
            Notificacion.EntidadTipoConvocatoria,
            entidadVacia ? Guid.Empty : ComunicacionComiteMother.ConvocatoriaId,
            UsuarioSistema.Id,
            reloj.GetUtcNow());

        // Assert
        accion.Should().Throw<NotificacionComiteInvalidaException>()
            .Which.Codigo.Should().Be(NotificacionComiteInvalidaException.CodigoError);
    }

    // HU 31.1 (RF-31): Rechaza campos obligatorios vacíos o longitudes por encima del máximo permitido.
    [Theory]
    [InlineData("", "Mensaje", "CONVOCATORIA", null, null)]
    [InlineData("   ", "Mensaje", "CONVOCATORIA", null, null)]
    [InlineData("Título", "", "CONVOCATORIA", null, null)]
    [InlineData("Título", "Mensaje", "", null, null)]
    public void CrearParaComite_ConTextosObligatoriosVacios_LanzaNotificacionComiteInvalida(
        string titulo,
        string mensaje,
        string entidadTipo,
        string? accionEsperada,
        string? urlAccion)
    {
        // Arrange
        var reloj = new FakeTimeProvider(ComunicacionComiteMother.FechaBaseUtc);

        // Act
        var accion = () => Notificacion.CrearParaComite(
            UuidV7.Nuevo(reloj.GetUtcNow()),
            ComunicacionComiteMother.EvaluadorId,
            TipoHitoNotificacion.AsignacionComite,
            PrioridadNotificacion.Normal,
            titulo,
            mensaje,
            accionEsperada,
            urlAccion,
            entidadTipo,
            ComunicacionComiteMother.ConvocatoriaId,
            UsuarioSistema.Id,
            reloj.GetUtcNow());

        // Assert
        accion.Should().Throw<NotificacionComiteInvalidaException>();
    }

    // HU 31.1 (RF-31): Rechaza textos que excedan los límites máximos de columna.
    [Fact]
    public void CrearParaComite_ConTextosQueExcedenLongitudMaxima_LanzaNotificacionComiteInvalida()
    {
        // Arrange
        var reloj = new FakeTimeProvider(ComunicacionComiteMother.FechaBaseUtc);
        var urlExcedida = new string('a', Notificacion.LongitudMaximaUrlAccion + 1);
        var tituloExcedido = new string('t', Notificacion.LongitudMaximaTitulo + 1);

        // Act
        var accionTitulo = () => Notificacion.CrearParaComite(
            UuidV7.Nuevo(reloj.GetUtcNow()),
            ComunicacionComiteMother.EvaluadorId,
            TipoHitoNotificacion.AsignacionComite,
            PrioridadNotificacion.Normal,
            tituloExcedido,
            "Mensaje",
            null,
            null,
            Notificacion.EntidadTipoConvocatoria,
            ComunicacionComiteMother.ConvocatoriaId,
            UsuarioSistema.Id,
            reloj.GetUtcNow());

        var accionUrl = () => Notificacion.CrearParaComite(
            UuidV7.Nuevo(reloj.GetUtcNow()),
            ComunicacionComiteMother.EvaluadorId,
            TipoHitoNotificacion.AsignacionComite,
            PrioridadNotificacion.Normal,
            "Título",
            "Mensaje",
            null,
            urlExcedida,
            Notificacion.EntidadTipoConvocatoria,
            ComunicacionComiteMother.ConvocatoriaId,
            UsuarioSistema.Id,
            reloj.GetUtcNow());

        // Assert
        accionTitulo.Should().Throw<NotificacionComiteInvalidaException>();
        accionUrl.Should().Throw<NotificacionComiteInvalidaException>();
    }

    // HU 31.1 (RF-31): MarcarEnviada actualiza estado, intentos, fecha de envío y limpia error previo.
    [Fact]
    public void MarcarEnviada_DesdePendiente_RegistraEnvioExitosoEIncrementaIntentos()
    {
        // Arrange
        var reloj = new FakeTimeProvider(ComunicacionComiteMother.FechaBaseUtc);
        var notificacion = ComunicacionComiteMother.CrearNotificacion(ahoraUtc: reloj.GetUtcNow());
        reloj.Avanzar(TimeSpan.FromMinutes(1));
        var fechaEnvio = reloj.GetUtcNow();

        // Act
        notificacion.MarcarEnviada(fechaEnvio);

        // Assert
        notificacion.EstadoEnvio.Should().Be(EstadoEnvioNotificacion.Enviada);
        notificacion.IntentosEnvio.Should().Be(1);
        notificacion.FechaEnvio.Should().Be(fechaEnvio);
        notificacion.DetalleErrorEnvio.Should().BeNull();
    }

    // HU 31.1 (RF-31): MarcarFallida conserva el detalle truncado a 500 caracteres y usa código por defecto si viene vacío.
    [Fact]
    public void MarcarFallida_ConErrorExtensoOVacio_RegistraFallidaConDetalleAcotado()
    {
        // Arrange
        var reloj = new FakeTimeProvider(ComunicacionComiteMother.FechaBaseUtc);
        var notificacionA = ComunicacionComiteMother.CrearNotificacion(ahoraUtc: reloj.GetUtcNow());
        var notificacionB = ComunicacionComiteMother.CrearNotificacion(ahoraUtc: reloj.GetUtcNow());
        var errorExtenso = new string('x', Notificacion.LongitudMaximaDetalleError + 40);

        // Act
        notificacionA.MarcarFallida(errorExtenso, reloj.GetUtcNow());
        notificacionB.MarcarFallida("   ", reloj.GetUtcNow());

        // Assert
        notificacionA.EstadoEnvio.Should().Be(EstadoEnvioNotificacion.Fallida);
        notificacionA.IntentosEnvio.Should().Be(1);
        notificacionA.DetalleErrorEnvio.Should().HaveLength(Notificacion.LongitudMaximaDetalleError);
        notificacionB.DetalleErrorEnvio.Should().Be("ERROR_ENVIO_CORREO");
    }

    // HU 31.1 (RF-31): El propietario puede marcar su notificación como leída de forma idempotente.
    [Fact]
    public void MarcarLeida_PorDestinatarioPropio_MarcaLeidaYEsIdempotente()
    {
        // Arrange
        var reloj = new FakeTimeProvider(ComunicacionComiteMother.FechaBaseUtc);
        var notificacion = ComunicacionComiteMother.CrearNotificacion(ahoraUtc: reloj.GetUtcNow());
        reloj.Avanzar(TimeSpan.FromMinutes(5));
        var primeraLectura = reloj.GetUtcNow();

        // Act
        notificacion.MarcarLeida(ComunicacionComiteMother.EvaluadorId, primeraLectura);
        var versionTrasPrimeraLectura = notificacion.Version;
        reloj.Avanzar(TimeSpan.FromMinutes(10));
        notificacion.MarcarLeida(ComunicacionComiteMother.EvaluadorId, reloj.GetUtcNow());

        // Assert
        notificacion.Leida.Should().BeTrue();
        notificacion.FechaLectura.Should().Be(primeraLectura);
        notificacion.Version.Should().Be(versionTrasPrimeraLectura);
    }

    // HU 31.1 (RF-31): Marcar una notificación ajena lanza NotificacionNoEncontradaException sin modificar estado.
    [Fact]
    public void MarcarLeida_PorUsuarioAjeno_LanzaNotificacionNoEncontradaSinModificarEstado()
    {
        // Arrange
        var reloj = new FakeTimeProvider(ComunicacionComiteMother.FechaBaseUtc);
        var notificacion = ComunicacionComiteMother.CrearNotificacion(ahoraUtc: reloj.GetUtcNow());

        // Act
        var accion = () => notificacion.MarcarLeida(ComunicacionComiteMother.OtroEvaluadorId, reloj.GetUtcNow());

        // Assert
        var ex = accion.Should().Throw<NotificacionNoEncontradaException>().Which;
        ex.Codigo.Should().Be(NotificacionNoEncontradaException.CodigoError);
        ex.EstadoHttp.Should().Be(404);
        ex.NotificacionId.Should().Be(notificacion.Id);
        notificacion.Leida.Should().BeFalse();
        notificacion.FechaLectura.Should().BeNull();
    }
}
