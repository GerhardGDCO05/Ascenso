using System.Globalization;
using Ascenso.Postulaciones.Domain.Borradores.Servicios;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using Ascenso.Postulaciones.Domain.Postulaciones.Entidades;
using Ascenso.Postulaciones.Domain.Postulaciones.ObjetosValor;
using Ascenso.Postulaciones.Domain.Postulantes.Agregados;

namespace Ascenso.Postulaciones.Domain.Postulaciones.Servicios;

/// <summary>
/// Motor síncrono y puro de validación automática de reglas básicas de elegibilidad (RF-04 / DEC-05).
/// Evalúa únicamente datos estructurados del perfil del postulante sin OCR.
/// </summary>
public static class MotorElegibilidadBasica
{
    public static VerificacionElegibilidad Evaluar(
        Guid postulacionId,
        Postulante postulante,
        ConvocatoriaInformacion convocatoria,
        UniversidadAliadaCatalogo universidad,
        ProgramaBecaPolitica politicaPrograma,
        IReadOnlyList<BecaActivaInformacion> becasActivas,
        Guid usuarioActorId,
        DateTimeOffset fechaVerificacion)
    {
        ArgumentNullException.ThrowIfNull(postulante);
        ArgumentNullException.ThrowIfNull(convocatoria);
        ArgumentNullException.ThrowIfNull(universidad);
        ArgumentNullException.ThrowIfNull(politicaPrograma);
        ArgumentNullException.ThrowIfNull(becasActivas);

        var criterios = convocatoria.CriteriosElegibilidad;
        var reglas = new List<DetalleReglaEvaluada>(7)
        {
            EvaluarUniversidad(postulante, universidad, criterios),
            EvaluarCarrera(postulante, universidad, criterios),
            EvaluarCondicionAcademica(postulante),
            EvaluarPromedioMinimo(postulante, criterios),
            EvaluarEdad(postulante, criterios, fechaVerificacion),
            EvaluarTopeIngresoFamiliar(postulante, criterios),
            EvaluarNoDobleBeneficio(politicaPrograma, convocatoria.PeriodoAcademicoId, becasActivas)
        };

        return VerificacionElegibilidad.Crear(
            postulacionId,
            reglas,
            usuarioActorId,
            fechaVerificacion);
    }

    private static DetalleReglaEvaluada EvaluarUniversidad(
        Postulante postulante,
        UniversidadAliadaCatalogo universidad,
        CriteriosElegibilidadConvocatoria criterios)
    {
        var coincideYConvenio = universidad.Id == postulante.UniversidadAliadaId
            && universidad.Estado == EstadoUniversidadAliada.Activa
            && universidad.TieneConvenioVigente;

        var permitidaEnConvocatoria = criterios.UniversidadesPermitidasIds.Count == 0
            || criterios.UniversidadesPermitidasIds.Contains(postulante.UniversidadAliadaId);

        var cumple = coincideYConvenio && permitidaEnConvocatoria;

        var valorEsperado = criterios.UniversidadesPermitidasIds.Count == 0
            ? "Universidad aliada activa con convenio vigente"
            : $"Universidad aliada activa con convenio vigente dentro de {criterios.UniversidadesPermitidasIds.Count} permitida(s)";

        var valorObtenido = $"{universidad.Nombre} ({universidad.Estado.ACodigo()}, {(universidad.TieneConvenioVigente ? "convenio vigente" : "sin convenio vigente")})";

        var mensaje = cumple
            ? "La universidad aliada posee convenio vigente y está habilitada para la convocatoria."
            : !coincideYConvenio
                ? "La universidad declarada no está activa o no cuenta con convenio vigente."
                : "La universidad del postulante no se encuentra habilitada para esta convocatoria.";

        return new DetalleReglaEvaluada(
            CodigoReglaElegibilidad.UniversidadConvenioVigente,
            cumple,
            esExcluyente: true,
            valorEsperado,
            valorObtenido,
            mensaje);
    }

    private static DetalleReglaEvaluada EvaluarCarrera(
        Postulante postulante,
        UniversidadAliadaCatalogo universidad,
        CriteriosElegibilidadConvocatoria criterios)
    {
        var carrera = universidad.Carreras.SingleOrDefault(c => c.Id == postulante.CarreraId);
        var carreraActiva = carrera is not null && carrera.Activa;
        var permitidaEnConvocatoria = criterios.CarrerasPermitidasIds.Count == 0
            || criterios.CarrerasPermitidasIds.Contains(postulante.CarreraId);

        var cumple = carreraActiva && permitidaEnConvocatoria;

        var valorEsperado = criterios.CarrerasPermitidasIds.Count == 0
            ? "Carrera activa en la universidad aliada"
            : $"Carrera activa dentro de {criterios.CarrerasPermitidasIds.Count} permitida(s)";

        var valorObtenido = carrera is null
            ? "Carrera no registrada en la universidad"
            : $"{carrera.Nombre} ({(carrera.Activa ? "activa" : "inactiva")})";

        var mensaje = cumple
            ? "La carrera declarada es elegible para la convocatoria."
            : !carreraActiva
                ? "La carrera declarada no pertenece a la universidad aliada o se encuentra inactiva."
                : "La carrera declarada no está incluida entre las carreras elegibles de la convocatoria.";

        return new DetalleReglaEvaluada(
            CodigoReglaElegibilidad.CarreraElegible,
            cumple,
            esExcluyente: true,
            valorEsperado,
            valorObtenido,
            mensaje);
    }

    private static DetalleReglaEvaluada EvaluarCondicionAcademica(Postulante postulante)
    {
        var cumple = postulante.CondicionAcademica is
            CondicionAcademicaIngreso.Admitido or CondicionAcademicaIngreso.Matriculado;

        return new DetalleReglaEvaluada(
            CodigoReglaElegibilidad.CondicionAcademica,
            cumple,
            esExcluyente: true,
            valorEsperado: "ADMITIDO o MATRICULADO",
            valorObtenido: postulante.CondicionAcademica.ACodigo(),
            mensaje: cumple
                ? "La condición académica del postulante cumple el requisito de admisión/matrícula."
                : "La condición académica declarada no corresponde a admitido ni matriculado.");
    }

    private static DetalleReglaEvaluada EvaluarPromedioMinimo(
        Postulante postulante,
        CriteriosElegibilidadConvocatoria criterios)
    {
        var minimo = criterios.PromedioMinimo;
        var obtenido = postulante.PromedioActual;
        var cumple = obtenido.HasValue && obtenido.Value >= minimo;

        var valorEsperado = $">= {minimo.ToString("0.00", CultureInfo.InvariantCulture)}";
        var valorObtenido = obtenido.HasValue
            ? obtenido.Value.ToString("0.00", CultureInfo.InvariantCulture)
            : "SIN_REGISTRO";

        var mensaje = cumple
            ? "El promedio académico cumple el mínimo exigido por la convocatoria."
            : $"El promedio académico ({valorObtenido}) es inferior al mínimo requerido ({minimo.ToString("0.00", CultureInfo.InvariantCulture)}).";

        return new DetalleReglaEvaluada(
            CodigoReglaElegibilidad.PromedioMinimo,
            cumple,
            esExcluyente: true,
            valorEsperado,
            valorObtenido,
            mensaje);
    }

    private static DetalleReglaEvaluada EvaluarEdad(
        Postulante postulante,
        CriteriosElegibilidadConvocatoria criterios,
        DateTimeOffset fechaVerificacion)
    {
        if (criterios.EdadMinima <= 0 && criterios.EdadMaxima <= 0)
        {
            return new DetalleReglaEvaluada(
                CodigoReglaElegibilidad.EdadRango,
                cumple: true,
                esExcluyente: true,
                valorEsperado: "Sin restricción de edad",
                valorObtenido: postulante.CalcularEdadEn(fechaVerificacion)?.ToString(CultureInfo.InvariantCulture) ?? "NO_REQUERIDA",
                mensaje: "La convocatoria no establece restricciones de edad.");
        }

        var edad = postulante.CalcularEdadEn(fechaVerificacion);
        var cumpleMinima = edad.HasValue && edad.Value >= criterios.EdadMinima;
        var cumpleMaxima = edad.HasValue && (criterios.EdadMaxima <= 0 || edad.Value <= criterios.EdadMaxima);
        var cumple = cumpleMinima && cumpleMaxima;

        var valorEsperado = criterios.EdadMaxima > 0
            ? $"{criterios.EdadMinima}..{criterios.EdadMaxima} años"
            : $">= {criterios.EdadMinima} años";

        var valorObtenido = edad.HasValue
            ? $"{edad.Value.ToString(CultureInfo.InvariantCulture)} años"
            : "SIN_REGISTRO";

        var mensaje = cumple
            ? "La edad del postulante se encuentra dentro del rango permitido."
            : !edad.HasValue
                ? "El postulante no tiene fecha de nacimiento registrada para validar el rango de edad."
                : $"La edad del postulante ({valorObtenido}) está fuera del rango permitido ({valorEsperado}).";

        return new DetalleReglaEvaluada(
            CodigoReglaElegibilidad.EdadRango,
            cumple,
            esExcluyente: true,
            valorEsperado,
            valorObtenido,
            mensaje);
    }

    private static DetalleReglaEvaluada EvaluarTopeIngresoFamiliar(
        Postulante postulante,
        CriteriosElegibilidadConvocatoria criterios)
    {
        var tope = criterios.TopeIngresoFamiliar;
        var obtenido = postulante.IngresoFamiliarMensualTotal;
        var cumple = obtenido.HasValue && (tope <= 0m || obtenido.Value <= tope);

        var valorEsperado = tope <= 0m
            ? "Sin tope de ingreso familiar"
            : $"<= {tope.ToString("0.00", CultureInfo.InvariantCulture)}";

        var valorObtenido = obtenido.HasValue
            ? obtenido.Value.ToString("0.00", CultureInfo.InvariantCulture)
            : "SIN_REGISTRO";

        var mensaje = cumple
            ? "El ingreso familiar mensual total cumple el tope socioeconómico establecido."
            : $"El ingreso familiar mensual total ({valorObtenido}) excede el tope máximo permitido ({tope.ToString("0.00", CultureInfo.InvariantCulture)}).";

        return new DetalleReglaEvaluada(
            CodigoReglaElegibilidad.TopeIngresoFamiliar,
            cumple,
            esExcluyente: true,
            valorEsperado,
            valorObtenido,
            mensaje);
    }

    private static DetalleReglaEvaluada EvaluarNoDobleBeneficio(
        ProgramaBecaPolitica politicaPrograma,
        Guid periodoAcademicoId,
        IReadOnlyList<BecaActivaInformacion> becasActivas)
    {
        try
        {
            ValidadorNoDobleBeneficio.Validar(politicaPrograma, periodoAcademicoId, becasActivas);

            return new DetalleReglaEvaluada(
                CodigoReglaElegibilidad.NoDobleBeneficio,
                cumple: true,
                esExcluyente: true,
                valorEsperado: "Sin conflicto de doble beneficio activo (DEC-05)",
                valorObtenido: $"Becas activas evaluadas: {becasActivas.Count.ToString(CultureInfo.InvariantCulture)}",
                mensaje: "El postulante cumple la regla transversal de no doble beneficio.");
        }
        catch (DobleBeneficioException ex)
        {
            return new DetalleReglaEvaluada(
                CodigoReglaElegibilidad.NoDobleBeneficio,
                cumple: false,
                esExcluyente: true,
                valorEsperado: "Sin conflicto de doble beneficio activo (DEC-05)",
                valorObtenido: $"Conflicto detectado ({becasActivas.Count.ToString(CultureInfo.InvariantCulture)} beca(s))",
                mensaje: ex.Message);
        }
    }
}
