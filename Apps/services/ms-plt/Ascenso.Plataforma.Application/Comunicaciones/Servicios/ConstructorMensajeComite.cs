using System.Globalization;
using System.Text;
using Ascenso.Plataforma.Application.Comunicaciones.Opciones;
using Ascenso.Plataforma.Application.IntegracionEventos;
using Ascenso.Plataforma.Domain.Comunicaciones.Agregados;

namespace Ascenso.Plataforma.Application.Comunicaciones.Servicios;

/// <summary>
/// Resultado estructurado de composición de mensajes para el comité evaluador.
/// </summary>
public sealed record MensajeComiteConstruido(
    string Titulo,
    string Mensaje,
    string AccionEsperada,
    string UrlAccion);

/// <summary>
/// Único punto de composición de textos y enlaces para notificaciones del comité evaluador.
/// Garantiza la confidencialidad (RN-PLT-05): solo utiliza código de expediente, nombre del programa,
/// fecha límite, cantidad de pendientes y URLs de evaluación.
/// </summary>
public sealed class ConstructorMensajeComite
{
    private readonly OpcionesComunicaciones _opciones;

    public ConstructorMensajeComite(OpcionesComunicaciones opciones)
    {
        ArgumentNullException.ThrowIfNull(opciones);
        _opciones = opciones;
    }

    public MensajeComiteConstruido ConstruirAsignacion(
        string nombrePrograma,
        Guid programaBecaId,
        Guid convocatoriaId,
        DateOnly fechaLimite,
        string motivo,
        IReadOnlyCollection<string> codigosExpediente)
    {
        var codigosOrdenados = codigosExpediente
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Select(c => c.Trim())
            .Distinct(StringComparer.Ordinal)
            .OrderBy(c => c, StringComparer.Ordinal)
            .ToArray();

        var programaLimpio = nombrePrograma.Trim();
        var urlRubrica = ConstruirUrl(_opciones.RutaRubrica, "/rubricas");
        var fechaTexto = fechaLimite.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var esReasignacion = string.Equals(
            motivo,
            EvaluadoresAsignadosAPostulacionPayload.MotivoReasignacionConflicto,
            StringComparison.OrdinalIgnoreCase);

        var prefijoTitulo = esReasignacion
            ? "Reasignación de evaluación — "
            : "Nuevas postulaciones asignadas — ";
        var titulo = AcotarConElipsis(prefijoTitulo + programaLimpio, Notificacion.LongitudMaximaTitulo);

        var encabezado = esReasignacion
            ? $"Se le han reasignado {codigosOrdenados.Length} expediente(s) en el programa \"{programaLimpio}\"."
            : $"Se le han asignado {codigosOrdenados.Length} expediente(s) para evaluación en el programa \"{programaLimpio}\".";

        var pie = $" Fecha límite de evaluación: {fechaTexto}. Rúbrica de evaluación: {urlRubrica}";
        var prefijoExpedientes = $"{encabezado} Expedientes: ";
        var presupuestoExpedientes = Math.Max(0, Notificacion.LongitudMaximaMensaje - prefijoExpedientes.Length - pie.Length - 1);
        var listadoExpedientes = FormatearExpedientesAcotados(codigosOrdenados, presupuestoExpedientes);
        var mensaje = AcotarConElipsis($"{prefijoExpedientes}{listadoExpedientes}.{pie}", Notificacion.LongitudMaximaMensaje);

        return new MensajeComiteConstruido(
            titulo,
            mensaje,
            "Revisar rúbrica y evaluar expedientes asignados",
            urlRubrica);
    }

    public MensajeComiteConstruido ConstruirRecordatorio(
        string nombrePrograma,
        Guid programaBecaId,
        Guid convocatoriaId,
        DateOnly fechaLimite,
        int cantidadPendientes,
        int diasRestantes)
    {
        var programaLimpio = nombrePrograma.Trim();
        var urlFormulario = ConstruirUrl(_opciones.RutaFormularioCalificacion, "/evaluaciones");
        var fechaTexto = fechaLimite.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var sufijoDias = diasRestantes == 1 ? "1 día" : $"{diasRestantes} días";

        var titulo = AcotarConElipsis(
            $"Recordatorio de evaluación ({sufijoDias}) — {programaLimpio}",
            Notificacion.LongitudMaximaTitulo);

        var mensaje = AcotarConElipsis(
            $"Tiene {cantidadPendientes} postulación(es) pendiente(s) por evaluar en el programa \"{programaLimpio}\". "
                + $"El periodo de evaluación cierra el {fechaTexto} (faltan {sufijoDias}). "
                + $"Formulario de calificación: {urlFormulario}",
            Notificacion.LongitudMaximaMensaje);

        return new MensajeComiteConstruido(
            titulo,
            mensaje,
            "Completar calificaciones pendientes antes del cierre",
            urlFormulario);
    }

    private static string AcotarConElipsis(string texto, int longitudMaxima)
    {
        if (texto.Length <= longitudMaxima)
        {
            return texto;
        }

        const string elipsis = "...";
        return texto[..(longitudMaxima - elipsis.Length)] + elipsis;
    }

    private static string FormatearExpedientesAcotados(string[] codigosOrdenados, int presupuestoCaracteres)
    {
        var completo = string.Join(", ", codigosOrdenados);
        if (completo.Length <= presupuestoCaracteres)
        {
            return completo;
        }

        var constructor = new StringBuilder();
        var incluidos = 0;

        for (var i = 0; i < codigosOrdenados.Length; i++)
        {
            var restantes = codigosOrdenados.Length - (i + 1);
            var sufijoRestantes = restantes > 0 ? $"... (+{restantes} más)" : string.Empty;
            var separador = incluidos > 0 ? ", " : string.Empty;
            var longitudProyectada = constructor.Length + separador.Length + codigosOrdenados[i].Length + sufijoRestantes.Length;

            if (longitudProyectada > presupuestoCaracteres)
            {
                break;
            }

            constructor.Append(separador).Append(codigosOrdenados[i]);
            incluidos++;
        }

        var omitidos = codigosOrdenados.Length - incluidos;
        if (omitidos > 0)
        {
            var sufijo = incluidos > 0 ? $"... (+{omitidos} más)" : $"+{omitidos} expedientes";
            constructor.Append(sufijo);
        }

        return constructor.ToString();
    }

    private string ConstruirUrl(string? plantillaRuta, string rutaPorDefecto)
    {
        var baseUrl = (_opciones.UrlBaseFrontend ?? string.Empty).Trim().TrimEnd('/');
        var ruta = (plantillaRuta ?? string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(ruta)
            || ruta.Contains('{', StringComparison.Ordinal)
            || ruta.Contains("/evaluaciones/convocatorias/", StringComparison.OrdinalIgnoreCase)
            || ruta.StartsWith("evaluaciones/convocatorias/", StringComparison.OrdinalIgnoreCase))
        {
            ruta = rutaPorDefecto;
        }

        if (!ruta.StartsWith('/'))
        {
            ruta = "/" + ruta;
        }

        return string.IsNullOrEmpty(baseUrl) ? ruta : $"{baseUrl}{ruta}";
    }
}
