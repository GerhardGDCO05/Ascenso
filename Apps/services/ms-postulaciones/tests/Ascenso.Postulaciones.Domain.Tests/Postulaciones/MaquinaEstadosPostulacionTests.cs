using Ascenso.Postulaciones.Domain.Borradores.Agregados;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using Ascenso.Postulaciones.Domain.Postulaciones.Agregados;
using Ascenso.Postulaciones.Domain.Postulaciones.Eventos;
using Ascenso.Postulaciones.Domain.Postulaciones.Politicas;
using Ascenso.Postulaciones.Domain.Postulaciones.Servicios;
using Ascenso.Postulaciones.Domain.Postulantes.Agregados;
using Ascenso.Postulaciones.Domain.Postulantes.ObjetosValor;
using FluentAssertions;

namespace Ascenso.Postulaciones.Domain.Tests.Postulaciones;

public sealed class MaquinaEstadosPostulacionTests
{
    private static readonly DateTimeOffset _baseUtc = new(2026, 12, 10, 14, 0, 0, TimeSpan.Zero);
    private static readonly Guid _programaId = Guid.Parse("01966000-0000-7000-8000-000000000101");
    private static readonly Guid _periodoId = Guid.Parse("01966000-0000-7000-8000-000000000102");
    private static readonly Guid _universidadId = Guid.Parse("01966000-0000-7000-8000-000000000103");
    private static readonly Guid _carreraId = Guid.Parse("01966000-0000-7000-8000-000000000104");
    private static readonly Guid _reqCedulaId = Guid.Parse("01966000-0000-7000-8000-000000000105");
    private static readonly Guid _usuarioPostulanteId = Guid.Parse("01966000-0000-7000-8000-000000000106");
    private static readonly Guid _coordinadorId = Guid.Parse("01966000-0000-7000-8000-000000000107");

    [Theory]
    [InlineData(EstadoPostulacion.Recibida, EstadoPostulacion.EnVerificacion, true)]
    [InlineData(EstadoPostulacion.Recibida, EstadoPostulacion.EnEvaluacion, true)]
    [InlineData(EstadoPostulacion.Recibida, EstadoPostulacion.NoElegible, true)]
    [InlineData(EstadoPostulacion.Recibida, EstadoPostulacion.Retirada, true)]
    [InlineData(EstadoPostulacion.Recibida, EstadoPostulacion.Otorgada, false)]
    [InlineData(EstadoPostulacion.Recibida, EstadoPostulacion.Rechazada, false)]
    [InlineData(EstadoPostulacion.EnVerificacion, EstadoPostulacion.EnEvaluacion, true)]
    [InlineData(EstadoPostulacion.EnVerificacion, EstadoPostulacion.NoElegible, true)]
    [InlineData(EstadoPostulacion.EnVerificacion, EstadoPostulacion.Retirada, true)]
    [InlineData(EstadoPostulacion.EnVerificacion, EstadoPostulacion.Otorgada, false)]
    [InlineData(EstadoPostulacion.NoElegible, EstadoPostulacion.EnVerificacion, true)]
    [InlineData(EstadoPostulacion.NoElegible, EstadoPostulacion.EnEvaluacion, true)]
    [InlineData(EstadoPostulacion.NoElegible, EstadoPostulacion.Otorgada, false)]
    [InlineData(EstadoPostulacion.NoElegible, EstadoPostulacion.Retirada, false)]
    [InlineData(EstadoPostulacion.EnEvaluacion, EstadoPostulacion.Otorgada, true)]
    [InlineData(EstadoPostulacion.EnEvaluacion, EstadoPostulacion.Rechazada, true)]
    [InlineData(EstadoPostulacion.EnEvaluacion, EstadoPostulacion.Retirada, false)]
    [InlineData(EstadoPostulacion.Otorgada, EstadoPostulacion.EnEvaluacion, false)]
    [InlineData(EstadoPostulacion.Rechazada, EstadoPostulacion.EnVerificacion, false)]
    [InlineData(EstadoPostulacion.Retirada, EstadoPostulacion.EnVerificacion, false)]
    public void EsTransicionValida_MatrizEstados_RetornaResultadoEsperado(
        EstadoPostulacion origen,
        EstadoPostulacion destino,
        bool esperado)
    {
        MaquinaEstadosPostulacion.EsTransicionValida(origen, destino).Should().Be(esperado);

        var accion = () => MaquinaEstadosPostulacion.AsegurarTransicionValida(origen, destino);
        if (esperado)
        {
            accion.Should().NotThrow();
        }
        else
        {
            accion.Should().Throw<TransicionPostulacionInvalidaException>()
                .Where(ex => ex.EstadoHttp == 409 && ex.Codigo == "TRANSICION_INVALIDA");
        }
    }

    [Theory]
    [InlineData(EstadoPostulacion.Otorgada, true)]
    [InlineData(EstadoPostulacion.Rechazada, true)]
    [InlineData(EstadoPostulacion.Retirada, true)]
    [InlineData(EstadoPostulacion.Recibida, false)]
    [InlineData(EstadoPostulacion.EnVerificacion, false)]
    [InlineData(EstadoPostulacion.EnEvaluacion, false)]
    [InlineData(EstadoPostulacion.NoElegible, false)]
    public void EsEstadoTerminal_ClasificaCorrectamenteTodosLosEstados(
        EstadoPostulacion estado,
        bool esTerminal)
    {
        MaquinaEstadosPostulacion.EsEstadoTerminal(estado).Should().Be(esTerminal);
    }

    [Fact]
    public void CicloDeVidaCompleto_VencimientoReaperturaAprobacionYOtorgamiento_MantieneHistorialContinuoYEventos()
    {
        var (postulante, convocatoria, postulacion, universidad) = CrearEscenario(promedio: 17.50m);
        var verificacion = MotorElegibilidadBasica.Evaluar(
            postulacion.Id,
            postulante,
            convocatoria,
            universidad,
            new ProgramaBecaPolitica(_programaId, ModalidadCobertura.Parcial, false),
            [],
            UsuarioSistema.Id,
            _baseUtc);

        postulacion.AplicarVerificacionElegibilidad(
            verificacion,
            requiereRevisionDocumentalPrevia: true,
            UsuarioSistema.Id,
            _baseUtc.AddMinutes(1));

        postulacion.RechazarDocumento(
            _reqCedulaId,
            "Documento cortado.",
            _baseUtc.AddDays(2),
            _coordinadorId,
            _baseUtc.AddMinutes(10));

        postulacion.VencerSubsanacion(_baseUtc.AddDays(3), UsuarioSistema.Id);

        postulacion.ReabrirSubsanacionDocumental(
            "Prórroga excepcional aprobada por fuerza mayor.",
            _baseUtc.AddDays(7),
            _coordinadorId,
            _baseUtc.AddDays(4));

        postulacion.SubsanarDocumento(
            _reqCedulaId,
            "cedula-v2.pdf",
            "application/pdf",
            2048,
            "postulaciones/cedula-v2.pdf",
            new string('b', 64),
            _usuarioPostulanteId,
            _baseUtc.AddDays(5));

        postulacion.AprobarDocumento(
            _reqCedulaId,
            _coordinadorId,
            [_reqCedulaId],
            _baseUtc.AddDays(5).AddHours(1));

        postulacion.Otorgar(
            UsuarioSistema.Id,
            Guid.Parse("01966000-0000-7000-8000-000000000999"),
            "otorgar-ciclo-completo",
            _baseUtc.AddDays(10));

        postulacion.Estado.Should().Be(EstadoPostulacion.Otorgada);
        var historial = postulacion.HistorialEstados.OrderBy(h => h.FechaCambio).ToArray();
        historial.Select(h => (h.EstadoAnterior, h.EstadoNuevo)).Should().Equal(
            (EstadoPostulacion.Recibida, EstadoPostulacion.EnVerificacion),
            (EstadoPostulacion.EnVerificacion, EstadoPostulacion.NoElegible),
            (EstadoPostulacion.NoElegible, EstadoPostulacion.EnVerificacion),
            (EstadoPostulacion.EnVerificacion, EstadoPostulacion.EnEvaluacion),
            (EstadoPostulacion.EnEvaluacion, EstadoPostulacion.Otorgada));

        historial[0].EstadoAnterior.Should().Be(EstadoPostulacion.Recibida);
        historial[1].EstadoAnterior.Should().Be(historial[0].EstadoNuevo);
        historial[2].EstadoAnterior.Should().Be(historial[1].EstadoNuevo);
        historial[3].EstadoAnterior.Should().Be(historial[2].EstadoNuevo);
        historial[4].EstadoAnterior.Should().Be(historial[3].EstadoNuevo);
        historial[^1].EstadoNuevo.Should().Be(postulacion.Estado);

        postulacion.EventosDominio.OfType<PostulacionElegibleParaEvaluacionEvento>()
            .Should().ContainSingle(e => e.PostulacionId == postulacion.Id);
    }

    [Fact]
    public void AplicarVerificacionElegibilidad_RegistraTransicionInicialEnHistorial()
    {
        var (postulante, convocatoria, postulacion, universidad) = CrearEscenario(promedio: 12.00m);
        var verificacion = MotorElegibilidadBasica.Evaluar(
            postulacion.Id,
            postulante,
            convocatoria,
            universidad,
            new ProgramaBecaPolitica(_programaId, ModalidadCobertura.Parcial, false),
            [],
            UsuarioSistema.Id,
            _baseUtc);

        postulacion.AplicarVerificacionElegibilidad(
            verificacion,
            requiereRevisionDocumentalPrevia: true,
            UsuarioSistema.Id,
            _baseUtc.AddMinutes(1));

        postulacion.Estado.Should().Be(EstadoPostulacion.NoElegible);
        postulacion.HistorialEstados.Should().ContainSingle(h =>
            h.EstadoAnterior == EstadoPostulacion.Recibida
            && h.EstadoNuevo == EstadoPostulacion.NoElegible);
    }

    private static (
        Postulante Postulante,
        ConvocatoriaInformacion Convocatoria,
        Postulacion Postulacion,
        UniversidadAliadaCatalogo Universidad) CrearEscenario(decimal promedio)
    {
        var postulante = Postulante.Crear(
            personaId: null,
            _usuarioPostulanteId,
            "12345678",
            "Ana",
            "Pérez",
            new DatosContacto("ana@example.com", "+584121234567"),
            _universidadId,
            _carreraId,
            _periodoId,
            CondicionAcademicaIngreso.Admitido,
            aceptaTratamientoDatos: true,
            _baseUtc.AddDays(-5),
            new DateOnly(2004, 5, 10));

        postulante.RegistrarPerfilSocioeconomico(
            EstadoCivil.Soltero,
            promedio,
            false,
            Ocupacion.Estudiante,
            0m,
            [],
            _usuarioPostulanteId,
            _baseUtc.AddDays(-4));

        var convocatoria = new ConvocatoriaInformacion(
            Guid.Parse("01966000-0000-7000-8000-000000000201"),
            _programaId,
            "CONV-2026",
            "Convocatoria Nacional",
            _periodoId,
            EstadoConvocatoria.Publicada,
            _baseUtc.AddDays(-10),
            _baseUtc.AddDays(5),
            _baseUtc.AddDays(8),
            _baseUtc.AddDays(9),
            _baseUtc.AddDays(20),
            true,
            20,
            new CriteriosElegibilidadConvocatoria(15.00m, 18, 30, 1000.00m, [], []),
            [new DocumentoRequeridoConvocatoria(_reqCedulaId, "CEDULA", "Cédula", null, true, ["application/pdf"], 5)],
            _baseUtc.AddDays(-11),
            _baseUtc.AddDays(-12),
            _baseUtc.AddDays(-11));

        var borrador = BorradorPostulacion.Crear(
            postulante.Id,
            convocatoria.Id,
            _programaId,
            _periodoId,
            _usuarioPostulanteId,
            _baseUtc.AddHours(-2));
        borrador.RegistrarOReemplazarDocumento(
            _reqCedulaId,
            "cedula.pdf",
            "application/pdf",
            1024,
            "borradores/cedula.pdf",
            new string('a', 64),
            _usuarioPostulanteId,
            _baseUtc.AddHours(-1));

        var postulacion = Postulacion.CrearDesdeBorrador(
            borrador,
            convocatoria.DocumentosRequeridos,
            _usuarioPostulanteId,
            _baseUtc);

        var universidad = new UniversidadAliadaCatalogo(
            _universidadId,
            "Universidad Central",
            EstadoUniversidadAliada.Activa,
            true,
            [new CarreraCatalogo(_carreraId, "Ingeniería", true)]);

        return (postulante, convocatoria, postulacion, universidad);
    }
}
