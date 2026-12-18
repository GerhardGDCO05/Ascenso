using System.Globalization;
using Ascenso.Plataforma.Application.Comunicaciones.Opciones;
using Ascenso.Plataforma.Application.IntegracionEventos;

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

        var urlRubrica = ConstruirUrl(_opciones.RutaRubrica, programaBecaId, convocatoriaId);
        var fechaTexto = fechaLimite.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var esReasignacion = string.Equals(
            motivo,
            EvaluadoresAsignadosAPostulacionPayload.MotivoReasignacionConflicto,
            StringComparison.OrdinalIgnoreCase);

        var titulo = esReasignacion
            ? $"Reasignación de evaluación — {nombrePrograma.Trim()}"
            : $"Nuevas postulaciones asignadas — {nombrePrograma.Trim()}";

        var encabezado = esReasignacion
            ? $"Se le han reasignado {codigosOrdenados.Length} expediente(s) en el programa \"{nombrePrograma.Trim()}\"."
            : $"Se le han asignado {codigosOrdenados.Length} expediente(s) para evaluación en el programa \"{nombrePrograma.Trim()}\".";

        var mensaje = $"{encabezado} Expedientes: {string.Join(", ", codigosOrdenados)}. "
            + $"Fecha límite de evaluación: {fechaTexto}. "
            + $"Rúbrica de evaluación: {urlRubrica}";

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
        var urlFormulario = ConstruirUrl(_opciones.RutaFormularioCalificacion, programaBecaId, convocatoriaId);
        var fechaTexto = fechaLimite.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var sufijoDias = diasRestantes == 1 ? "1 día" : $"{diasRestantes} días";

        var titulo = $"Recordatorio de evaluación ({sufijoDias}) — {nombrePrograma.Trim()}";
        var mensaje = $"Tiene {cantidadPendientes} postulación(es) pendiente(s) por evaluar en el programa \"{nombrePrograma.Trim()}\". "
            + $"El periodo de evaluación cierra el {fechaTexto} (faltan {sufijoDias}). "
            + $"Formulario de calificación: {urlFormulario}";

        return new MensajeComiteConstruido(
            titulo,
            mensaje,
            "Completar calificaciones pendientes antes del cierre",
            urlFormulario);
    }

    private string ConstruirUrl(string plantillaRuta, Guid programaBecaId, Guid convocatoriaId)
    {
        var baseUrl = (_opciones.UrlBaseFrontend ?? string.Empty).Trim().TrimEnd('/');
        var ruta = (plantillaRuta ?? string.Empty)
            .Trim()
            .Replace("{programaBecaId}", programaBecaId.ToString("D"), StringComparison.OrdinalIgnoreCase)
            .Replace("{convocatoriaId}", convocatoriaId.ToString("D"), StringComparison.OrdinalIgnoreCase);

        if (!ruta.StartsWith('/'))
        {
            ruta = "/" + ruta;
        }

        return string.IsNullOrEmpty(baseUrl) ? ruta : $"{baseUrl}{ruta}";
    }
}
