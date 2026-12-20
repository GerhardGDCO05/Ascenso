using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using Ascenso.Postulaciones.Domain.Postulaciones.Servicios;
using Ascenso.Postulaciones.Domain.Postulantes.Agregados;
using Ascenso.Postulaciones.Domain.Postulantes.ObjetosValor;
using FluentAssertions;

namespace Ascenso.Postulaciones.Domain.Tests.Postulaciones;

public sealed class MotorElegibilidadBasicaTests
{
    private static readonly DateTimeOffset _fechaVerificacion = new(2026, 12, 15, 16, 0, 0, TimeSpan.Zero); // 2026-12-15 12:00 UTC-4
    private static readonly Guid _postulacionId = Guid.Parse("01900000-0000-7000-8000-000000000501");
    private static readonly Guid _usuarioSistemaId = Guid.Parse("01900000-0000-7000-8000-000000000599");
    private static readonly Guid _universidadId = Guid.Parse("01900000-0000-7000-8000-000000000510");
    private static readonly Guid _carreraId = Guid.Parse("01900000-0000-7000-8000-000000000520");
    private static readonly Guid _periodoId = Guid.Parse("01900000-0000-7000-8000-000000000530");
    private static readonly Guid _programaId = Guid.Parse("01900000-0000-7000-8000-000000000540");

    [Fact]
    public void Evaluar_CuandoCumpleTodasLasReglas_RetornaElegibleConSieteDetallesCumplidos()
    {
        var postulante = CrearPostulante(promedio: 16.00m, ingreso: 800m, fechaNacimiento: new DateOnly(2004, 6, 10));
        var convocatoria = CrearConvocatoria();
        var universidad = CrearUniversidad();

        var dictamen = MotorElegibilidadBasica.Evaluar(
            _postulacionId,
            postulante,
            convocatoria,
            universidad,
            new ProgramaBecaPolitica(_programaId, ModalidadCobertura.Parcial, false),
            [],
            _usuarioSistemaId,
            _fechaVerificacion);

        dictamen.EsElegible.Should().BeTrue();
        dictamen.Resultado.Should().Be(ResultadoElegibilidad.Elegible);
        dictamen.MotivoNoElegibilidad.Should().BeNull();
        dictamen.ReglasEvaluadas.Should().HaveCount(7);
        dictamen.ReglasEvaluadas.Should().OnlyContain(r => r.Cumple && r.EsExcluyente);
    }

    [Fact]
    public void Evaluar_CuandoUniversidadNoTieneConvenioVigente_FallaUniversidadConvenioVigente()
    {
        var postulante = CrearPostulante();
        var convocatoria = CrearConvocatoria();
        var universidad = CrearUniversidad(tieneConvenioVigente: false);

        var dictamen = MotorElegibilidadBasica.Evaluar(
            _postulacionId,
            postulante,
            convocatoria,
            universidad,
            new ProgramaBecaPolitica(_programaId, ModalidadCobertura.Parcial, false),
            [],
            _usuarioSistemaId,
            _fechaVerificacion);

        dictamen.EsElegible.Should().BeFalse();
        dictamen.Resultado.Should().Be(ResultadoElegibilidad.NoElegible);
        dictamen.ReglasEvaluadas.Single(r => r.Codigo == CodigoReglaElegibilidad.UniversidadConvenioVigente)
            .Cumple.Should().BeFalse();
        dictamen.MotivoNoElegibilidad.Should().Contain("convenio vigente");
    }

    [Fact]
    public void Evaluar_CuandoUniversidadNoEstaEnPermitidasDeConvocatoria_FallaUniversidadConvenioVigente()
    {
        var postulante = CrearPostulante();
        var convocatoria = CrearConvocatoria(universidadesPermitidas: [Guid.NewGuid()]);

        var dictamen = MotorElegibilidadBasica.Evaluar(
            _postulacionId,
            postulante,
            convocatoria,
            CrearUniversidad(),
            new ProgramaBecaPolitica(_programaId, ModalidadCobertura.Parcial, false),
            [],
            _usuarioSistemaId,
            _fechaVerificacion);

        dictamen.EsElegible.Should().BeFalse();
        dictamen.ReglasEvaluadas.Single(r => r.Codigo == CodigoReglaElegibilidad.UniversidadConvenioVigente)
            .Cumple.Should().BeFalse();
    }

    [Fact]
    public void Evaluar_CuandoCarreraEstaInactiva_FallaCarreraElegible()
    {
        var postulante = CrearPostulante();
        var universidad = CrearUniversidad(carreraActiva: false);

        var dictamen = MotorElegibilidadBasica.Evaluar(
            _postulacionId,
            postulante,
            CrearConvocatoria(),
            universidad,
            new ProgramaBecaPolitica(_programaId, ModalidadCobertura.Parcial, false),
            [],
            _usuarioSistemaId,
            _fechaVerificacion);

        dictamen.EsElegible.Should().BeFalse();
        dictamen.ReglasEvaluadas.Single(r => r.Codigo == CodigoReglaElegibilidad.CarreraElegible)
            .Cumple.Should().BeFalse();
    }

    [Fact]
    public void Evaluar_ConPromedioExactamenteIgualAlMinimo_CumplePromedioMinimo()
    {
        var postulante = CrearPostulante(promedio: 15.00m);

        var dictamen = MotorElegibilidadBasica.Evaluar(
            _postulacionId,
            postulante,
            CrearConvocatoria(promedioMinimo: 15.00m),
            CrearUniversidad(),
            new ProgramaBecaPolitica(_programaId, ModalidadCobertura.Parcial, false),
            [],
            _usuarioSistemaId,
            _fechaVerificacion);

        dictamen.EsElegible.Should().BeTrue();
        dictamen.ReglasEvaluadas.Single(r => r.Codigo == CodigoReglaElegibilidad.PromedioMinimo)
            .Cumple.Should().BeTrue();
    }

    [Fact]
    public void Evaluar_ConPromedioPorDebajoDelMinimoEnUnaCentesima_FallaPromedioMinimo()
    {
        var postulante = CrearPostulante(promedio: 14.99m);

        var dictamen = MotorElegibilidadBasica.Evaluar(
            _postulacionId,
            postulante,
            CrearConvocatoria(promedioMinimo: 15.00m),
            CrearUniversidad(),
            new ProgramaBecaPolitica(_programaId, ModalidadCobertura.Parcial, false),
            [],
            _usuarioSistemaId,
            _fechaVerificacion);

        dictamen.EsElegible.Should().BeFalse();
        var regla = dictamen.ReglasEvaluadas.Single(r => r.Codigo == CodigoReglaElegibilidad.PromedioMinimo);
        regla.Cumple.Should().BeFalse();
        regla.ValorEsperado.Should().Be(">= 15.00");
        regla.ValorObtenido.Should().Be("14.99");
    }

    [Fact]
    public void Evaluar_UnDiaAntesDeCumplirEdadMinima_FallaEdadRango()
    {
        var postulante = CrearPostulante(fechaNacimiento: new DateOnly(2008, 12, 16)); // 17 años el 2026-12-15

        var dictamen = MotorElegibilidadBasica.Evaluar(
            _postulacionId,
            postulante,
            CrearConvocatoria(edadMinima: 18, edadMaxima: 30),
            CrearUniversidad(),
            new ProgramaBecaPolitica(_programaId, ModalidadCobertura.Parcial, false),
            [],
            _usuarioSistemaId,
            _fechaVerificacion);

        dictamen.EsElegible.Should().BeFalse();
        var regla = dictamen.ReglasEvaluadas.Single(r => r.Codigo == CodigoReglaElegibilidad.EdadRango);
        regla.Cumple.Should().BeFalse();
        regla.ValorObtenido.Should().Be("17 años");
    }

    [Fact]
    public void Evaluar_ElDiaExactoQueCumpleEdadMinima_CumpleEdadRango()
    {
        var postulante = CrearPostulante(fechaNacimiento: new DateOnly(2008, 12, 15)); // 18 años exactos

        var dictamen = MotorElegibilidadBasica.Evaluar(
            _postulacionId,
            postulante,
            CrearConvocatoria(edadMinima: 18, edadMaxima: 30),
            CrearUniversidad(),
            new ProgramaBecaPolitica(_programaId, ModalidadCobertura.Parcial, false),
            [],
            _usuarioSistemaId,
            _fechaVerificacion);

        dictamen.EsElegible.Should().BeTrue();
        dictamen.ReglasEvaluadas.Single(r => r.Codigo == CodigoReglaElegibilidad.EdadRango)
            .ValorObtenido.Should().Be("18 años");
    }

    [Fact]
    public void Evaluar_SinFechaNacimientoCuandoConvocatoriaExigeEdad_FallaEdadRango()
    {
        var postulante = CrearPostulante(sinFechaNacimiento: true);

        var dictamen = MotorElegibilidadBasica.Evaluar(
            _postulacionId,
            postulante,
            CrearConvocatoria(edadMinima: 18, edadMaxima: 30),
            CrearUniversidad(),
            new ProgramaBecaPolitica(_programaId, ModalidadCobertura.Parcial, false),
            [],
            _usuarioSistemaId,
            _fechaVerificacion);

        dictamen.EsElegible.Should().BeFalse();
        dictamen.ReglasEvaluadas.Single(r => r.Codigo == CodigoReglaElegibilidad.EdadRango)
            .ValorObtenido.Should().Be("SIN_REGISTRO");
    }

    [Fact]
    public void Evaluar_ConIngresoFamiliarSuperiorAlTope_FallaTopeIngresoFamiliar()
    {
        var postulante = CrearPostulante(ingreso: 1000.01m);

        var dictamen = MotorElegibilidadBasica.Evaluar(
            _postulacionId,
            postulante,
            CrearConvocatoria(topeIngreso: 1000.00m),
            CrearUniversidad(),
            new ProgramaBecaPolitica(_programaId, ModalidadCobertura.Parcial, false),
            [],
            _usuarioSistemaId,
            _fechaVerificacion);

        dictamen.EsElegible.Should().BeFalse();
        var regla = dictamen.ReglasEvaluadas.Single(r => r.Codigo == CodigoReglaElegibilidad.TopeIngresoFamiliar);
        regla.Cumple.Should().BeFalse();
        regla.ValorEsperado.Should().Be("<= 1000.00");
        regla.ValorObtenido.Should().Be("1000.01");
    }

    [Fact]
    public void Evaluar_ConBecaTotalActivaSimultanea_FallaNoDobleBeneficio()
    {
        var postulante = CrearPostulante();
        IReadOnlyList<BecaActivaInformacion> becas =
        [
            new BecaActivaInformacion(
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                "ACTIVA",
                ModalidadCobertura.Total,
                false)
        ];

        var dictamen = MotorElegibilidadBasica.Evaluar(
            _postulacionId,
            postulante,
            CrearConvocatoria(),
            CrearUniversidad(),
            new ProgramaBecaPolitica(_programaId, ModalidadCobertura.Total, false),
            becas,
            _usuarioSistemaId,
            _fechaVerificacion);

        dictamen.EsElegible.Should().BeFalse();
        dictamen.ReglasEvaluadas.Single(r => r.Codigo == CodigoReglaElegibilidad.NoDobleBeneficio)
            .Cumple.Should().BeFalse();
    }

    [Fact]
    public void CodigoEnum_CodigoReglaElegibilidadYResultado_TraducenCodigosExactos()
    {
        CodigoReglaElegibilidad.UniversidadConvenioVigente.ACodigo().Should().Be("UNIVERSIDAD_CONVENIO_VIGENTE");
        CodigoReglaElegibilidad.CarreraElegible.ACodigo().Should().Be("CARRERA_ELEGIBLE");
        CodigoReglaElegibilidad.CondicionAcademica.ACodigo().Should().Be("CONDICION_ACADEMICA");
        CodigoReglaElegibilidad.PromedioMinimo.ACodigo().Should().Be("PROMEDIO_MINIMO");
        CodigoReglaElegibilidad.EdadRango.ACodigo().Should().Be("EDAD_RANGO");
        CodigoReglaElegibilidad.TopeIngresoFamiliar.ACodigo().Should().Be("TOPE_INGRESO_FAMILIAR");
        CodigoReglaElegibilidad.NoDobleBeneficio.ACodigo().Should().Be("NO_DOBLE_BENEFICIO");
        ResultadoElegibilidad.Elegible.ACodigo().Should().Be("ELEGIBLE");
        ResultadoElegibilidad.NoElegible.ACodigo().Should().Be("NO_ELEGIBLE");
    }

    private static Postulante CrearPostulante(
        decimal promedio = 17.50m,
        decimal ingreso = 500m,
        DateOnly? fechaNacimiento = null,
        bool sinFechaNacimiento = false)
    {
        DateOnly? fecha = sinFechaNacimiento ? null : (fechaNacimiento ?? new DateOnly(2004, 6, 10));
        var trabaja = ingreso > 0m;
        var postulante = Postulante.Crear(
            personaId: null,
            Guid.NewGuid(),
            "12345678",
            "Ana",
            "Pérez",
            new DatosContacto("ana@example.com", "+59170000000"),
            _universidadId,
            _carreraId,
            _periodoId,
            CondicionAcademicaIngreso.Admitido,
            aceptaTratamientoDatos: true,
            _fechaVerificacion.AddDays(-5),
            fecha);

        postulante.RegistrarPerfilSocioeconomico(
            EstadoCivil.Soltero,
            promedio,
            trabaja: trabaja,
            trabaja ? Ocupacion.Empleado : Ocupacion.Estudiante,
            ingreso,
            [],
            postulante.UsuarioId,
            _fechaVerificacion.AddDays(-4));

        return postulante;
    }

    private static UniversidadAliadaCatalogo CrearUniversidad(
        bool tieneConvenioVigente = true,
        bool carreraActiva = true)
        => new(
            _universidadId,
            "Universidad Aliada Central",
            EstadoUniversidadAliada.Activa,
            tieneConvenioVigente,
            [new CarreraCatalogo(_carreraId, "Ingeniería de Sistemas", carreraActiva)]);

    private static ConvocatoriaInformacion CrearConvocatoria(
        decimal promedioMinimo = 15.00m,
        int edadMinima = 18,
        int edadMaxima = 30,
        decimal topeIngreso = 1000.00m,
        IReadOnlyList<Guid>? universidadesPermitidas = null,
        IReadOnlyList<Guid>? carrerasPermitidas = null)
        => new(
            Guid.NewGuid(),
            _programaId,
            "CONV-2026",
            "Convocatoria Nacional",
            _periodoId,
            EstadoConvocatoria.Publicada,
            _fechaVerificacion.AddDays(-10),
            _fechaVerificacion.AddDays(5),
            _fechaVerificacion.AddDays(8),
            _fechaVerificacion.AddDays(9),
            _fechaVerificacion.AddDays(15),
            true,
            20,
            new CriteriosElegibilidadConvocatoria(
                promedioMinimo,
                edadMinima,
                edadMaxima,
                topeIngreso,
                universidadesPermitidas ?? [],
                carrerasPermitidas ?? []),
            [],
            _fechaVerificacion.AddDays(-11),
            _fechaVerificacion.AddDays(-12),
            _fechaVerificacion.AddDays(-11));
}
