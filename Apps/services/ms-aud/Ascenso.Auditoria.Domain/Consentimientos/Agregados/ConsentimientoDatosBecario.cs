using Ascenso.Auditoria.Domain.Comun;
using Ascenso.Auditoria.Domain.Excepciones;

namespace Ascenso.Auditoria.Domain.Consentimientos.Agregados;

/// <summary>
/// Autorización explícita de un becario para que su caso aparezca de forma individual
/// en el reporte de impacto de un donante (RF-33, <c>RN-AUD-02</c>). Solo el propio
/// becario la otorga o la revoca, y una vez revocada no vuelve a estar vigente.
/// </summary>
public sealed class ConsentimientoDatosBecario : AggregateRoot
{
    /// <summary>Longitud máxima del texto que describe el alcance aceptado.</summary>
    public const int LongitudMaximaAlcance = 500;

    // Constructor requerido por EF Core.
    private ConsentimientoDatosBecario()
    {
        AlcanceConsentimiento = string.Empty;
    }

    private ConsentimientoDatosBecario(
        Guid id,
        Guid postulanteEstudianteId,
        Guid becaId,
        Guid donanteId,
        string alcanceConsentimiento,
        DateTimeOffset fechaConsentimiento,
        Guid usuarioId)
        : base(id, fechaConsentimiento, usuarioId)
    {
        PostulanteEstudianteId = postulanteEstudianteId;
        BecaId = becaId;
        DonanteId = donanteId;
        PermiteDatosIndividuales = true;
        AlcanceConsentimiento = alcanceConsentimiento;
        FechaConsentimiento = FechaCreacion;
    }

    public Guid PostulanteEstudianteId { get; private set; }

    public Guid BecaId { get; private set; }

    public Guid DonanteId { get; private set; }

    public bool PermiteDatosIndividuales { get; private set; }

    public string AlcanceConsentimiento { get; private set; }

    public DateTimeOffset FechaConsentimiento { get; private set; }

    public bool Revocado { get; private set; }

    public DateTimeOffset? FechaRevocacion { get; private set; }

    /// <summary>Vigente: permite datos individuales y no fue revocado.</summary>
    public bool EstaVigente => PermiteDatosIndividuales && !Revocado;

    /// <summary>
    /// Registra el consentimiento del becario para un donante. El usuario es el
    /// <c>sub</c> de Keycloak de quien lo otorga.
    /// </summary>
    public static ConsentimientoDatosBecario Otorgar(
        Guid postulanteEstudianteId,
        Guid becaId,
        Guid donanteId,
        string? alcanceConsentimiento,
        Guid usuarioId,
        DateTimeOffset fecha)
    {
        Exigir(postulanteEstudianteId != Guid.Empty, "postulanteEstudianteId", "es obligatorio");
        Exigir(becaId != Guid.Empty, "becaId", "es obligatorio");
        Exigir(donanteId != Guid.Empty, "donanteId", "es obligatorio");
        Exigir(usuarioId != Guid.Empty, "usuarioId", "es obligatorio");
        Exigir(!string.IsNullOrWhiteSpace(alcanceConsentimiento), "alcanceConsentimiento", "es obligatorio");
        Exigir(alcanceConsentimiento!.Trim().Length <= LongitudMaximaAlcance, "alcanceConsentimiento", $"no puede superar {LongitudMaximaAlcance} caracteres");

        var momento = Truncar(fecha.ToUniversalTime());

        return new ConsentimientoDatosBecario(
            UuidV7.Nuevo(momento),
            postulanteEstudianteId,
            becaId,
            donanteId,
            alcanceConsentimiento.Trim(),
            momento,
            usuarioId);
    }

    /// <summary>
    /// Revoca el consentimiento. Solo puede hacerlo el becario titular.
    /// </summary>
    public void Revocar(Guid postulanteSolicitanteId, Guid usuarioId, DateTimeOffset fecha)
    {
        if (postulanteSolicitanteId != PostulanteEstudianteId)
        {
            throw new ConsentimientoAjenoException();
        }

        if (Revocado)
        {
            throw new ConsentimientoYaRevocadoException(Id);
        }

        var momento = Truncar(fecha.ToUniversalTime());
        Revocado = true;
        FechaRevocacion = momento;
        ActualizarAuditoria(usuarioId, momento);
    }

    private static void Exigir(bool condicion, string campo, string motivo)
    {
        if (!condicion)
        {
            throw new ConsentimientoInvalidoException(campo, motivo);
        }
    }

    private static DateTimeOffset Truncar(DateTimeOffset fecha)
        => fecha.AddTicks(-(fecha.Ticks % TimeSpan.TicksPerMicrosecond));
}
