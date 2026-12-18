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
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void CrearParaComite_ConTextoQueExcedeLongitudMaxima_LanzaNotificacionComiteInvalida(
        bool tituloExcedido,
        bool urlExcedida)
    {
        // Arrange
        var reloj = new FakeTimeProvider(ComunicacionComiteMother.FechaBaseUtc);
        var titulo = tituloExcedido ? new string('t', Notificacion.LongitudMaximaTitulo + 1) : "Título";
        var url = urlExcedida ? new string('a', Notificacion.LongitudMaximaUrlAccion + 1) : null;

        // Act
        var accion = () => Notificacion.CrearParaComite(
            UuidV7.Nuevo(reloj.GetUtcNow()),
            ComunicacionComiteMother.EvaluadorId,
            TipoHitoNotificacion.AsignacionComite,
            PrioridadNotificacion.Normal,
            titulo,
            "Mensaje",
            null,
            url,
            Notificacion.EntidadTipoConvocatoria,
            ComunicacionComiteMother.ConvocatoriaId,
            UsuarioSistema.Id,
            reloj.GetUtcNow());

        // Assert
        accion.Should().Throw<NotificacionComiteInvalidaException>();
    }

    // HU 31.2 (RF-31): Recordatorios con 2 días o menos tienen prioridad Alta; mayores a 2 días, Normal.
    [Theory]
    [InlineData(1, PrioridadNotificacion.Alta)]
    [InlineData(2, PrioridadNotificacion.Alta)]
    [InlineData(3, PrioridadNotificacion.Normal)]
    [InlineData(5, PrioridadNotificacion.Normal)]
    public void CalcularPrioridadRecordatorio_SegunDiasRestantes_RetornaPrioridadEsperada(
        int diasRestantes,
        PrioridadNotificacion prioridadEsperada)
    {
        // Arrange & Act
        var prioridad = Notificacion.CalcularPrioridadRecordatorio(diasRestantes);

        // Assert
        prioridad.Should().Be(prioridadEsperada);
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

    // HU 31.1 (RF-31): MarcarFallida trunca el detalle a 500 caracteres e incrementa intentos.
    [Fact]
    public void MarcarFallida_ConErrorExtenso_TruncaDetalleALongitudMaxima()
    {
        // Arrange
        var reloj = new FakeTimeProvider(ComunicacionComiteMother.FechaBaseUtc);
        var notificacion = ComunicacionComiteMother.CrearNotificacion(ahoraUtc: reloj.GetUtcNow());
        var errorExtenso = new string('x', Notificacion.LongitudMaximaDetalleError + 40);

        // Act
        notificacion.MarcarFallida(errorExtenso, reloj.GetUtcNow());

        // Assert
        notificacion.EstadoEnvio.Should().Be(EstadoEnvioNotificacion.Fallida);
        notificacion.IntentosEnvio.Should().Be(1);
        notificacion.DetalleErrorEnvio.Should().HaveLength(Notificacion.LongitudMaximaDetalleError);
    }

    // HU 31.1 (RF-31): MarcarFallida con detalle vacío registra el código genérico por defecto.
    [Fact]
    public void MarcarFallida_ConDetalleVacio_RegistraCodigoErrorPorDefecto()
    {
        // Arrange
        var reloj = new FakeTimeProvider(ComunicacionComiteMother.FechaBaseUtc);
        var notificacion = ComunicacionComiteMother.CrearNotificacion(ahoraUtc: reloj.GetUtcNow());

        // Act
        notificacion.MarcarFallida("   ", reloj.GetUtcNow());

        // Assert
        notificacion.EstadoEnvio.Should().Be(EstadoEnvioNotificacion.Fallida);
        notificacion.DetalleErrorEnvio.Should().Be("ERROR_ENVIO_CORREO");
    }

    // HU 31.1 (RF-31): MarcarFallidaPorDestinatarioSinCorreo deja la notificación con el detalle contractual.
    [Fact]
    public void MarcarFallidaPorDestinatarioSinCorreo_RegistraEstadoFallidaYDetalleContractual()
    {
        // Arrange
        var reloj = new FakeTimeProvider(ComunicacionComiteMother.FechaBaseUtc);
        var notificacion = ComunicacionComiteMother.CrearNotificacion(ahoraUtc: reloj.GetUtcNow());

        // Act
        notificacion.MarcarFallidaPorDestinatarioSinCorreo(reloj.GetUtcNow());

        // Assert
        notificacion.EstadoEnvio.Should().Be(EstadoEnvioNotificacion.Fallida);
        notificacion.DetalleErrorEnvio.Should().Be(Notificacion.DetalleDestinatarioSinCorreo);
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
