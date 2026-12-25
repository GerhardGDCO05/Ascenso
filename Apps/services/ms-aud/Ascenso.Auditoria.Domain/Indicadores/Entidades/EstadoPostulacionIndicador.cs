using System.Security.Cryptography;
using System.Text;
using Ascenso.Auditoria.Domain.Excepciones;

namespace Ascenso.Auditoria.Domain.Indicadores.Entidades;

/// <summary>
/// Estado proyectado de una postulación para deduplicar <c>postulantes_recibidos</c> y
/// <c>postulantes_activos_ciclo</c> en el panel de Dirección (RF-40).
/// </summary>
public sealed class EstadoPostulacionIndicador
{
    public const int LongitudMaximaEstado = 40;

    public const string EstadoRecibida = "RECIBIDA";
    public const string EstadoEnVerificacion = "EN_VERIFICACION";
    public const string EstadoEnEvaluacion = "EN_EVALUACION";
    public const string EstadoOtorgada = "OTORGADA";
    public const string EstadoNoElegible = "NO_ELEGIBLE";
    public const string EstadoRechazada = "RECHAZADA";
    public const string EstadoRetirada = "RETIRADA";

    // Constructor requerido por EF Core.
    private EstadoPostulacionIndicador()
    {
        EstadoActual = string.Empty;
    }

    private EstadoPostulacionIndicador(
        Guid clavePostulacion,
        Guid programaBecaId,
        Guid periodoAcademicoId,
        Guid postulanteEstudianteId,
        string estadoActual,
        bool activa,
        DateTimeOffset fechaUltimoEventoUtc)
    {
        ClavePostulacion = clavePostulacion;
        ProgramaBecaId = programaBecaId;
        PeriodoAcademicoId = periodoAcademicoId;
        PostulanteEstudianteId = postulanteEstudianteId;
        EstadoActual = estadoActual;
        Activa = activa;
        FechaUltimoEventoUtc = fechaUltimoEventoUtc;
    }

    public Guid ClavePostulacion { get; private set; }

    public Guid ProgramaBecaId { get; private set; }

    public Guid PeriodoAcademicoId { get; private set; }

    public Guid PostulanteEstudianteId { get; private set; }

    public string EstadoActual { get; private set; }

    public bool Activa { get; private set; }

    public DateTimeOffset FechaUltimoEventoUtc { get; private set; }

    /// <summary>
    /// Usa <paramref name="aggregateId"/> cuando está informado; en su defecto deriva un UUID
    /// determinista RFC 4122 a partir de <c>(programaBecaId, periodoAcademicoId, postulanteEstudianteId)</c>.
    /// </summary>
    public static Guid ResolverClavePostulacion(
        Guid aggregateId,
        Guid programaBecaId,
        Guid periodoAcademicoId,
        Guid postulanteEstudianteId)
    {
        Exigir(programaBecaId != Guid.Empty, "programaBecaId", "es obligatorio");
        Exigir(periodoAcademicoId != Guid.Empty, "periodoAcademicoId", "es obligatorio");
        Exigir(postulanteEstudianteId != Guid.Empty, "postulanteEstudianteId", "es obligatorio");

        if (aggregateId != Guid.Empty)
        {
            return aggregateId;
        }

        var semilla = $"ascenso:rf40:postulacion:{programaBecaId:N}:{periodoAcademicoId:N}:{postulanteEstudianteId:N}";
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(semilla));
        Span<byte> bytes = stackalloc byte[16];
        hash.AsSpan(0, 16).CopyTo(bytes);

        // Marca versión 5 y variante RFC 4122 para garantizar UUID determinista bien formado.
        bytes[6] = (byte)((bytes[6] & 0x0F) | 0x50);
        bytes[8] = (byte)((bytes[8] & 0x3F) | 0x80);

        return new Guid(bytes, bigEndian: true);
    }

    public static EstadoPostulacionIndicador RegistrarRecibida(
        Guid clavePostulacion,
        Guid programaBecaId,
        Guid periodoAcademicoId,
        Guid postulanteEstudianteId,
        DateTimeOffset fechaEventoUtc)
    {
        Exigir(clavePostulacion != Guid.Empty, "clavePostulacion", "es obligatoria");
        Exigir(programaBecaId != Guid.Empty, "programaBecaId", "es obligatorio");
        Exigir(periodoAcademicoId != Guid.Empty, "periodoAcademicoId", "es obligatorio");
        Exigir(postulanteEstudianteId != Guid.Empty, "postulanteEstudianteId", "es obligatorio");
        Exigir(fechaEventoUtc != default, "fechaEventoUtc", "es obligatoria");

        return new EstadoPostulacionIndicador(
            clavePostulacion,
            programaBecaId,
            periodoAcademicoId,
            postulanteEstudianteId,
            EstadoRecibida,
            activa: true,
            Truncar(fechaEventoUtc.ToUniversalTime()));
    }

    /// <summary>
    /// Actualiza el estado de la postulación y retorna el delta sobre <c>postulantes_activos_ciclo</c>
    /// (<c>-1</c>, <c>+1</c> o <c>0</c>). Ignora eventos con fecha anterior al último estado registrado.
    /// </summary>
    public int ActualizarEstado(string estadoNuevo, DateTimeOffset fechaEventoUtc)
    {
        Exigir(fechaEventoUtc != default, "fechaEventoUtc", "es obligatoria");
        if (string.IsNullOrWhiteSpace(estadoNuevo))
        {
            throw new IndicadorDireccionInvalidoException("estadoNuevo", "es obligatorio");
        }

        var estadoNormalizado = estadoNuevo.Trim().ToUpperInvariant();
        var nuevoActiva = estadoNormalizado switch
        {
            EstadoRecibida or EstadoEnVerificacion or EstadoEnEvaluacion or EstadoOtorgada => true,
            EstadoNoElegible or EstadoRechazada or EstadoRetirada => false,
            _ => throw new IndicadorDireccionInvalidoException("estadoNuevo", $"'{estadoNuevo}' no es un estado válido de postulación"),
        };

        var fecha = Truncar(fechaEventoUtc.ToUniversalTime());
        if (fecha < FechaUltimoEventoUtc)
        {
            return 0;
        }

        var activaAnterior = Activa;
        EstadoActual = estadoNormalizado;
        Activa = nuevoActiva;
        FechaUltimoEventoUtc = fecha;

        if (activaAnterior && !nuevoActiva)
        {
            return -1;
        }

        if (!activaAnterior && nuevoActiva)
        {
            return 1;
        }

        return 0;
    }

    private static void Exigir(bool condicion, string campo, string motivo)
    {
        if (!condicion)
        {
            throw new IndicadorDireccionInvalidoException(campo, motivo);
        }
    }

    private static DateTimeOffset Truncar(DateTimeOffset fecha)
        => fecha.AddTicks(-(fecha.Ticks % TimeSpan.TicksPerMicrosecond));
}
