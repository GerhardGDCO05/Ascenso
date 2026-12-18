using Ascenso.Plataforma.Application.Comunicaciones.Comandos.MarcarNotificacionLeida;
using Ascenso.Plataforma.Application.Comunicaciones.Consultas.ListarMisNotificaciones;
using Ascenso.Plataforma.Application.Tests.RF31_ComunicacionComite.ObjectMothers;
using Ascenso.Plataforma.Domain.Comunicaciones.Agregados;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Ascenso.Plataforma.Application.Tests.RF31_ComunicacionComite;

// RF-31 (HU 31.1): Consulta paginada y lectura de la bandeja interna propia del evaluador.
public sealed class BandejaNotificacionesTests
{
    private static ListarMisNotificacionesQueryHandler CrearListarSut(
        INotificacionRepository? repo = null,
        Guid? usuarioId = null) =>
        new(
            repo ?? Substitute.For<INotificacionRepository>(),
            new UsuarioActualFijo(usuarioId ?? ComunicacionAplicacionMother.EvaluadorAId));

    private static MarcarNotificacionLeidaCommandHandler CrearMarcarLeidaSut(
        INotificacionRepository? repo = null,
        IUnitOfWork? unitOfWork = null,
        Guid? usuarioId = null) =>
        new(
            repo ?? Substitute.For<INotificacionRepository>(),
            unitOfWork ?? Substitute.For<IUnitOfWork>(),
            new UsuarioActualFijo(usuarioId ?? ComunicacionAplicacionMother.EvaluadorAId),
            new FakeTimeProvider(ComunicacionAplicacionMother.FechaBaseUtc));

    // HU 31.1 (RF-31): Lista las notificaciones del usuario autenticado acotando tamanoPagina al máximo de 50.
    [Fact]
    public async Task ListarMisNotificaciones_ConTamanoMayorA50_AcotaA50YRetornaPagina()
    {
        // Arrange
        var notificacionAsignacion = ComunicacionAplicacionMother.CrearNotificacion(ComunicacionAplicacionMother.EvaluadorAId);
        notificacionAsignacion.MarcarEnviada(ComunicacionAplicacionMother.FechaBaseUtc);

        var notificacionRecordatorio = Notificacion.CrearParaComite(
            Guid.Parse("01950000-0000-7000-8000-000000004901"),
            ComunicacionAplicacionMother.EvaluadorAId,
            Domain.Comunicaciones.Enums.TipoHitoNotificacion.RecordatorioEvaluacionComite,
            Domain.Comunicaciones.Enums.PrioridadNotificacion.Alta,
            "Recordatorio urgente",
            "Tiene 2 pendientes.",
            "Calificar",
            "https://plataforma.ascenso.edu/evaluaciones",
            Notificacion.EntidadTipoConvocatoria,
            ComunicacionAplicacionMother.ConvocatoriaId,
            Domain.Comun.UsuarioSistema.Id,
            ComunicacionAplicacionMother.FechaBaseUtc);
        notificacionRecordatorio.MarcarFallida("SMTP_ERROR", ComunicacionAplicacionMother.FechaBaseUtc);

        var repo = Substitute.For<INotificacionRepository>();
        repo.ListarPorUsuarioAsync(ComunicacionAplicacionMother.EvaluadorAId, true, 1, 50, Arg.Any<CancellationToken>())
            .Returns(((IReadOnlyList<Notificacion>)[notificacionRecordatorio, notificacionAsignacion], 2));
        var sut = CrearListarSut(repo);

        // Act
        var resultado = await sut.EjecutarAsync(
            new ListarMisNotificacionesQuery(SoloNoLeidas: true, Pagina: 0, TamanoPagina: 200),
            CancellationToken.None);

        // Assert
        resultado.Pagina.Should().Be(1);
        resultado.TamanoPagina.Should().Be(50);
        resultado.TotalRegistros.Should().Be(2);
        resultado.TotalPaginas.Should().Be(1);
        resultado.Elementos.Should().Contain(e =>
            e.Id == notificacionAsignacion.Id
            && e.TipoHito == "ASIGNACION_COMITE"
            && e.EstadoEnvio == "ENVIADA");
        resultado.Elementos.Should().Contain(e =>
            e.Id == notificacionRecordatorio.Id
            && e.TipoHito == "RECORDATORIO_EVALUACION_COMITE"
            && e.Prioridad == "ALTA"
            && e.EstadoEnvio == "FALLIDA");
    }

    // HU 31.1 (RF-31): Marcar como leída una notificación propia actualiza la entidad y guarda cambios.
    [Fact]
    public async Task MarcarNotificacionLeida_CuandoPerteneceAlUsuario_MarcaLeidaYPersiste()
    {
        // Arrange
        var notificacion = ComunicacionAplicacionMother.CrearNotificacion(ComunicacionAplicacionMother.EvaluadorAId);
        var repo = Substitute.For<INotificacionRepository>();
        repo.ObtenerPorIdAsync(notificacion.Id, Arg.Any<CancellationToken>()).Returns(notificacion);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearMarcarLeidaSut(repo, uow, ComunicacionAplicacionMother.EvaluadorAId);

        // Act
        await sut.EjecutarAsync(new MarcarNotificacionLeidaCommand(notificacion.Id), CancellationToken.None);

        // Assert
        notificacion.Leida.Should().BeTrue();
        notificacion.FechaLectura.Should().Be(ComunicacionAplicacionMother.FechaBaseUtc);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // HU 31.1 (RF-31): Intentar marcar una notificación perteneciente a otro usuario responde 404 sin guardar.
    [Fact]
    public async Task MarcarNotificacionLeida_CuandoPerteneceAOtroUsuario_Lanza404YNoPersiste()
    {
        // Arrange
        var notifAjena = ComunicacionAplicacionMother.CrearNotificacion(ComunicacionAplicacionMother.EvaluadorBId);
        var repo = Substitute.For<INotificacionRepository>();
        repo.ObtenerPorIdAsync(notifAjena.Id, Arg.Any<CancellationToken>()).Returns(notifAjena);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearMarcarLeidaSut(repo, uow, ComunicacionAplicacionMother.EvaluadorAId);

        // Act
        var accion = () => sut.EjecutarAsync(new MarcarNotificacionLeidaCommand(notifAjena.Id), CancellationToken.None);

        // Assert
        var ex = (await accion.Should().ThrowAsync<NotificacionNoEncontradaException>()).Which;
        ex.Codigo.Should().Be(NotificacionNoEncontradaException.CodigoError);
        ex.EstadoHttp.Should().Be(404);
        notifAjena.Leida.Should().BeFalse();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 31.1 (RF-31): Intentar marcar una notificación inexistente responde 404 sin guardar.
    [Fact]
    public async Task MarcarNotificacionLeida_CuandoNoExiste_Lanza404YNoPersiste()
    {
        // Arrange
        var idInexistente = Guid.Parse("01950000-0000-7000-8000-000000009999");
        var repo = Substitute.For<INotificacionRepository>();
        repo.ObtenerPorIdAsync(idInexistente, Arg.Any<CancellationToken>()).Returns((Notificacion?)null);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearMarcarLeidaSut(repo, uow, ComunicacionAplicacionMother.EvaluadorAId);

        // Act
        var accion = () => sut.EjecutarAsync(new MarcarNotificacionLeidaCommand(idInexistente), CancellationToken.None);

        // Assert
        var ex = (await accion.Should().ThrowAsync<NotificacionNoEncontradaException>()).Which;
        ex.Codigo.Should().Be(NotificacionNoEncontradaException.CodigoError);
        ex.EstadoHttp.Should().Be(404);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }
}
