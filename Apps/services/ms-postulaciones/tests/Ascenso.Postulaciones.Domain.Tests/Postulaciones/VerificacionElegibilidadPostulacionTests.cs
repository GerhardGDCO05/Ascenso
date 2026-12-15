using Ascenso.Postulaciones.Domain.Borradores.Agregados;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using Ascenso.Postulaciones.Domain.Postulaciones.Agregados;
using Ascenso.Postulaciones.Domain.Postulaciones.Eventos;
using Ascenso.Postulaciones.Domain.Postulaciones.Servicios;
using Ascenso.Postulaciones.Domain.Postulantes.Agregados;
using Ascenso.Postulaciones.Domain.Postulantes.ObjetosValor;
using FluentAssertions;

namespace Ascenso.Postulaciones.Domain.Tests.Postulaciones;

public sealed class VerificacionElegibilidadPostulacionTests
{
    private static readonly DateTimeOffset _ahora = new(2026, 12, 15, 16, 0, 0, TimeSpan.Zero);
    private static readonly Guid _usuarioId = Guid.Parse("01900000-0000-7000-8000-000000000601");
    private static readonly Guid _sistemaId = Guid.Parse("01900000-0000-7000-8000-000000000699");
    private static readonly Guid _universidadId = Guid.Parse("01900000-0000-7000-8000-000000000610");
    private static readonly Guid _carreraId = Guid.Parse("01900000-0000-7000-8000-000000000620");
    private static readonly Guid _periodoId = Guid.Parse("01900000-0000-7000-8000-000000000630");
    private static readonly Guid _programaId = Guid.Parse("01900000-0000-7000-8000-000000000640");
    private static readonly Guid _reqId = Guid.Parse("01900000-0000-7000-8000-000000000650");

    [Fact]
    public void AplicarVerificacionElegibilidad_ConFalloExcluyente_TransicionaANoElegibleYEmiteEvento()
    {
        var (postulante, convocatoria, postulacion, universidad) = CrearEscenario(promedio: 12.00m, requiereRevisionPrevia: true);
        var verificacion = MotorElegibilidadBasica.Evaluar(
            postulacion.Id,
            postulante,
            convocatoria,
            universidad,
            new ProgramaBecaPolitica(_programaId, ModalidadCobertura.Parcial, false),
            [],
            _sistemaId,
            _ahora);

        postulacion.AplicarVerificacionElegibilidad(verificacion, convocatoria.RequiereRevisionDocumentalPrevia, _sistemaId, _ahora);

        postulacion.Estado.Should().Be(EstadoPostulacion.NoElegible);
        postulacion.EstadoElegibilidadAutomatica.Should().Be(EstadoElegibilidadAutomatica.Rechazada);
        postulacion.CausaNoElegibilidad.Should().Be(CausaNoElegibilidad.ReglaElegibilidad);
        postulacion.UltimaVerificacionElegibilidad.Should().Be(verificacion);

        var evento = postulacion.EventosDominio.OfType<PostulacionDictaminadaNoElegibleEvento>()
            .Should().ContainSingle().Which;
        evento.EventId.Should().NotBeEmpty();
        evento.PostulacionId.Should().Be(postulacion.Id);
        evento.CausaNoElegibilidad.Should().Be(CausaNoElegibilidad.ReglaElegibilidad);
        evento.CodigosReglasIncumplidas.Should().Equal(CodigoReglaElegibilidad.PromedioMinimo);
        evento.UrlAccion.Should().Be($"/postulaciones/{postulacion.Id}/verificacion-elegibilidad");
        evento.PermiteConsultaMensajeria.Should().BeTrue();
        evento.VersionAgregado.Should().Be(postulacion.Version);
    }

    [Fact]
    public void AplicarVerificacionElegibilidad_PorExcesoIngresoFamiliar_EventoNoContieneMontosNiDatosFamiliares()
    {
        var (postulante, convocatoria, postulacion, universidad) = CrearEscenario(
            promedio: 17.50m,
            requiereRevisionPrevia: true,
            ingresoPostulante: 1500.00m);
        var verificacion = MotorElegibilidadBasica.Evaluar(
            postulacion.Id,
            postulante,
            convocatoria,
            universidad,
            new ProgramaBecaPolitica(_programaId, ModalidadCobertura.Parcial, false),
            [],
            _sistemaId,
            _ahora);

        postulacion.AplicarVerificacionElegibilidad(verificacion, convocatoria.RequiereRevisionDocumentalPrevia, _sistemaId, _ahora);

        var evento = postulacion.EventosDominio.OfType<PostulacionDictaminadaNoElegibleEvento>()
            .Should().ContainSingle().Which;
        evento.CodigosReglasIncumplidas.Should().Equal(CodigoReglaElegibilidad.TopeIngresoFamiliar);
        evento.ResumenSinPii.Should().NotContain("1500");
        evento.ResumenSinPii.Should().NotContain("1000");
        evento.UrlAccion.Should().NotContain("1500");
    }

    [Fact]
    public void AccesoVerificacionElegibilidadDenegadoException_ConstructorPorDefecto_Retorna403YCodigoEsperado()
    {
        var excepcion = new AccesoVerificacionElegibilidadDenegadoException();

        excepcion.EstadoHttp.Should().Be(403);
        excepcion.Codigo.Should().Be("ACCESO_VERIFICACION_ELEGIBILIDAD_DENEGADO");
    }

    [Fact]
    public void AplicarVerificacionElegibilidad_ElegibleConRevisionPrevia_PermaneceEnVerificacionAprobada()
    {
        var (postulante, convocatoria, postulacion, universidad) = CrearEscenario(promedio: 17.50m, requiereRevisionPrevia: true);
        var verificacion = MotorElegibilidadBasica.Evaluar(
            postulacion.Id,
            postulante,
            convocatoria,
            universidad,
            new ProgramaBecaPolitica(_programaId, ModalidadCobertura.Parcial, false),
            [],
            _sistemaId,
            _ahora);

        postulacion.AplicarVerificacionElegibilidad(verificacion, convocatoria.RequiereRevisionDocumentalPrevia, _sistemaId, _ahora);

        postulacion.Estado.Should().Be(EstadoPostulacion.EnVerificacion);
        postulacion.EstadoElegibilidadAutomatica.Should().Be(EstadoElegibilidadAutomatica.Aprobada);
        postulacion.CausaNoElegibilidad.Should().BeNull();
        postulacion.EventosDominio.OfType<PostulacionElegibleParaEvaluacionEvento>().Should().BeEmpty();
    }

    [Fact]
    public void AplicarVerificacionElegibilidad_ElegibleSinRevisionPrevia_TransicionaAEnEvaluacionYEmiteEvento()
    {
        var (postulante, convocatoria, postulacion, universidad) = CrearEscenario(promedio: 17.50m, requiereRevisionPrevia: false);
        var verificacion = MotorElegibilidadBasica.Evaluar(
            postulacion.Id,
            postulante,
            convocatoria,
            universidad,
            new ProgramaBecaPolitica(_programaId, ModalidadCobertura.Parcial, false),
            [],
            _sistemaId,
            _ahora);

        postulacion.AplicarVerificacionElegibilidad(verificacion, convocatoria.RequiereRevisionDocumentalPrevia, _sistemaId, _ahora);

        postulacion.Estado.Should().Be(EstadoPostulacion.EnEvaluacion);
        postulacion.EstadoElegibilidadAutomatica.Should().Be(EstadoElegibilidadAutomatica.Aprobada);
        postulacion.EventosDominio.OfType<PostulacionElegibleParaEvaluacionEvento>()
            .Should().ContainSingle(e =>
                e.PostulacionId == postulacion.Id
                && e.ConvocatoriaId == convocatoria.Id);
    }

    [Fact]
    public void AplicarVerificacionElegibilidad_CuandoPostulacionYaNoEstaRecibida_LanzaPostulacionNoEnVerificacion()
    {
        var (postulante, convocatoria, postulacion, universidad) = CrearEscenario(promedio: 17.50m, requiereRevisionPrevia: true);
        var verificacion = MotorElegibilidadBasica.Evaluar(
            postulacion.Id,
            postulante,
            convocatoria,
            universidad,
            new ProgramaBecaPolitica(_programaId, ModalidadCobertura.Parcial, false),
            [],
            _sistemaId,
            _ahora);

        postulacion.AplicarVerificacionElegibilidad(verificacion, true, _sistemaId, _ahora);

        var accion = () => postulacion.AplicarVerificacionElegibilidad(verificacion, true, _sistemaId, _ahora.AddMinutes(1));

        accion.Should().Throw<PostulacionNoEnVerificacionException>();
    }

    private static (Postulante Postulante, ConvocatoriaInformacion Convocatoria, Postulacion Postulacion, UniversidadAliadaCatalogo Universidad)
        CrearEscenario(decimal promedio, bool requiereRevisionPrevia, decimal ingresoPostulante = 0m)
    {
        var postulante = Postulante.Crear(
            personaId: null,
            _usuarioId,
            "12345678",
            "Ana",
            "Pérez",
            new DatosContacto("ana@example.com", "+59170000000"),
            _universidadId,
            _carreraId,
            _periodoId,
            CondicionAcademicaIngreso.Admitido,
            aceptaTratamientoDatos: true,
            _ahora.AddDays(-5),
            new DateOnly(2004, 5, 10));

        postulante.RegistrarPerfilSocioeconomico(
            EstadoCivil.Soltero,
            promedio,
            ingresoPostulante > 0m,
            ingresoPostulante > 0m ? Ocupacion.Empleado : Ocupacion.Estudiante,
            ingresoPostulante,
            [],
            _usuarioId,
            _ahora.AddDays(-4));

        var convocatoria = new ConvocatoriaInformacion(
            Guid.NewGuid(),
            _programaId,
            "CONV-2026",
            "Convocatoria Nacional",
            _periodoId,
            EstadoConvocatoria.Publicada,
            _ahora.AddDays(-10),
            _ahora.AddDays(5),
            _ahora.AddDays(8),
            _ahora.AddDays(9),
            _ahora.AddDays(15),
            requiereRevisionPrevia,
            20,
            new CriteriosElegibilidadConvocatoria(15.00m, 18, 30, 1000.00m, [], []),
            [new DocumentoRequeridoConvocatoria(_reqId, "CEDULA", "Cédula", null, true, ["application/pdf"], 5)],
            _ahora.AddDays(-11),
            _ahora.AddDays(-12),
            _ahora.AddDays(-11));

        var borrador = BorradorPostulacion.Crear(
            postulante.Id,
            convocatoria.Id,
            _programaId,
            _periodoId,
            _usuarioId,
            _ahora.AddHours(-2));
        borrador.RegistrarOReemplazarDocumento(
            _reqId,
            "cedula.pdf",
            "application/pdf",
            1024,
            "gs://bucket/cedula.pdf",
            new string('a', 64),
            _usuarioId,
            _ahora.AddHours(-1));

        var postulacion = Postulacion.CrearDesdeBorrador(borrador, convocatoria.DocumentosRequeridos, _usuarioId, _ahora);
        var universidad = new UniversidadAliadaCatalogo(
            _universidadId,
            "Universidad Central",
            EstadoUniversidadAliada.Activa,
            true,
            [new CarreraCatalogo(_carreraId, "Ingeniería", true)]);

        return (postulante, convocatoria, postulacion, universidad);
    }
}
