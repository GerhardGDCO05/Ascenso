using Ascenso.Postulaciones.Domain.Borradores.Agregados;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using FluentAssertions;

namespace Ascenso.Postulaciones.Domain.Tests.Borradores;

public sealed class BorradorPostulacionTests
{
    [Fact]
    public void Debe_CrearBorradorEnProgreso_Cuando_DatosSonValidos()
    {
        var postulanteId = Guid.NewGuid();
        var convocatoriaId = Guid.NewGuid();
        var programaId = Guid.NewGuid();
        var periodoId = Guid.NewGuid();
        var usuarioId = Guid.NewGuid();
        var ahora = new DateTimeOffset(2026, 12, 2, 16, 0, 0, TimeSpan.Zero);

        var borrador = BorradorPostulacion.Crear(
            postulanteId,
            convocatoriaId,
            programaId,
            periodoId,
            usuarioId,
            ahora);

        borrador.Id.Should().NotBeEmpty();
        borrador.PostulanteId.Should().Be(postulanteId);
        borrador.ConvocatoriaId.Should().Be(convocatoriaId);
        borrador.ProgramaBecaId.Should().Be(programaId);
        borrador.PeriodoAcademicoId.Should().Be(periodoId);
        borrador.Estado.Should().Be(EstadoBorrador.EnProgreso);
        borrador.EstaEnProgreso().Should().BeTrue();
        borrador.FueEnviado().Should().BeFalse();
        borrador.FechaCreacion.Should().Be(ahora);
        borrador.UsuarioCreacionId.Should().Be(usuarioId);
    }

    [Fact]
    public void Debe_LanzarArgumentException_Cuando_AlgunIdentificadorEsVacio()
    {
        var ahora = new DateTimeOffset(2026, 12, 2, 16, 0, 0, TimeSpan.Zero);

        var accionPostulante = () => BorradorPostulacion.Crear(
            Guid.Empty, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), ahora);
        var accionConvocatoria = () => BorradorPostulacion.Crear(
            Guid.NewGuid(), Guid.Empty, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), ahora);
        var accionPrograma = () => BorradorPostulacion.Crear(
            Guid.NewGuid(), Guid.NewGuid(), Guid.Empty, Guid.NewGuid(), Guid.NewGuid(), ahora);
        var accionPeriodo = () => BorradorPostulacion.Crear(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.Empty, Guid.NewGuid(), ahora);
        var accionUsuario = () => BorradorPostulacion.Crear(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.Empty, ahora);

        accionPostulante.Should().Throw<ArgumentException>();
        accionConvocatoria.Should().Throw<ArgumentException>();
        accionPrograma.Should().Throw<ArgumentException>();
        accionPeriodo.Should().Throw<ArgumentException>();
        accionUsuario.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Debe_MarcarComoEnviado_Cuando_EstaEnProgreso_YRechazarSegundoEnvio()
    {
        var usuarioId = Guid.NewGuid();
        var fechaCreacion = new DateTimeOffset(2026, 12, 2, 16, 0, 0, TimeSpan.Zero);
        var fechaEnvio = fechaCreacion.AddHours(2);

        var borrador = BorradorPostulacion.Crear(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            usuarioId,
            fechaCreacion);

        borrador.MarcarComoEnviado(usuarioId, fechaEnvio);

        borrador.Estado.Should().Be(EstadoBorrador.Enviado);
        borrador.FueEnviado().Should().BeTrue();
        borrador.EstaEnProgreso().Should().BeFalse();
        borrador.Version.Should().Be(2);
        borrador.FechaUltimaModificacion.Should().Be(fechaEnvio);

        var segundoEnvio = () => borrador.MarcarComoEnviado(usuarioId, fechaEnvio.AddMinutes(5));
        segundoEnvio.Should().Throw<BorradorNoEditableException>();
    }

    [Fact]
    public void Debe_DescartarBorradorYRetornarRutas_YPermitirReactivar()
    {
        var usuarioId = Guid.NewGuid();
        var fechaCreacion = new DateTimeOffset(2026, 12, 2, 16, 0, 0, TimeSpan.Zero);
        var fechaCarga = fechaCreacion.AddMinutes(30);
        var fechaDescarte = fechaCreacion.AddHours(1);
        var fechaReactivacion = fechaCreacion.AddHours(2);

        var borrador = BorradorPostulacion.Crear(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            usuarioId,
            fechaCreacion);

        borrador.RegistrarOReemplazarDocumento(
            Guid.NewGuid(),
            "cedula.pdf",
            "application/pdf",
            128,
            "borradores/cedula.pdf",
            new string('a', 64),
            usuarioId,
            fechaCarga);

        var rutasEliminadas = borrador.Descartar(usuarioId, fechaDescarte);

        rutasEliminadas.Should().Equal("borradores/cedula.pdf");
        borrador.Documentos.Should().BeEmpty();
        borrador.Estado.Should().Be(EstadoBorrador.Descartado);
        borrador.FueDescartado().Should().BeTrue();
        borrador.EstaEnProgreso().Should().BeFalse();
        borrador.FechaUltimaModificacion.Should().Be(fechaDescarte);

        var segundoDescarte = () => borrador.Descartar(usuarioId, fechaDescarte.AddMinutes(10));
        segundoDescarte.Should().Throw<BorradorNoEditableException>();

        borrador.Reactivar(usuarioId, fechaReactivacion);

        borrador.Estado.Should().Be(EstadoBorrador.EnProgreso);
        borrador.EstaEnProgreso().Should().BeTrue();
        borrador.FueDescartado().Should().BeFalse();
        borrador.FechaUltimaModificacion.Should().Be(fechaReactivacion);

        var reactivarEnProgreso = () => borrador.Reactivar(usuarioId, fechaReactivacion.AddMinutes(5));
        reactivarEnProgreso.Should().Throw<BorradorNoEditableException>();
    }
}
