using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;
using Ascenso.Plataforma.Domain.Excepciones;

namespace Ascenso.Plataforma.Domain.Comunicaciones.Agregados;

/// <summary>
/// Agregado raíz que define los días de anticipación para los recordatorios preventivos
/// de un programa de becas y tipo de plazo específico (RF-31 / HU 31.2).
/// </summary>
public sealed class ConfiguracionRecordatorio : AggregateRoot
{
    public const int DiasMinimo = 1;
    public const int DiasMaximo = 30;

    public static readonly IReadOnlyList<int> DiasAnticipacionPorDefecto = Array.AsReadOnly([5, 2]);

    /// <summary>Días por defecto de los plazos del postulante y becario (RF-30 / HU-30A: 7 y 2 días antes).</summary>
    public static readonly IReadOnlyList<int> DiasAnticipacionPorDefectoBecario = Array.AsReadOnly([7, 2]);

    /// <summary>Devuelve los días de anticipación por defecto según el tipo de plazo.</summary>
    public static IReadOnlyList<int> ObtenerDiasPorDefecto(TipoPlazoVencimiento tipoPlazo) =>
        tipoPlazo == TipoPlazoVencimiento.EvaluacionComite
            ? DiasAnticipacionPorDefecto
            : DiasAnticipacionPorDefectoBecario;

    private int[] _diasAnticipacion = [];

    private ConfiguracionRecordatorio()
    {
    }

    private ConfiguracionRecordatorio(
        Guid id,
        Guid programaBecaId,
        TipoPlazoVencimiento tipoPlazo,
        int[] diasAnticipacion,
        bool activo,
        Guid actorId,
        DateTimeOffset ahoraUtc)
        : base(id, ahoraUtc, actorId)
    {
        ProgramaBecaId = programaBecaId;
        TipoPlazo = tipoPlazo;
        _diasAnticipacion = diasAnticipacion;
        Canal = CanalNotificacion.CorreoEInterna;
        ExcluirSiCumplido = true;
        Activo = activo;
    }

    public Guid ProgramaBecaId { get; private set; }

    public TipoPlazoVencimiento TipoPlazo { get; private set; }

    public IReadOnlyList<int> DiasAnticipacion => Array.AsReadOnly(_diasAnticipacion);

    public CanalNotificacion Canal { get; private set; }

    public bool ExcluirSiCumplido { get; private set; }

    public bool Activo { get; private set; }

    public static ConfiguracionRecordatorio Crear(
        Guid id,
        Guid programaBecaId,
        TipoPlazoVencimiento tipoPlazo,
        IReadOnlyCollection<int> diasAnticipacion,
        bool activo,
        Guid actorId,
        DateTimeOffset ahoraUtc)
    {
        if (programaBecaId == Guid.Empty)
        {
            throw new NotificacionComiteInvalidaException("El identificador del programa de beca es obligatorio.");
        }

        var diasValidados = ValidarYNormalizarDias(diasAnticipacion);

        return new ConfiguracionRecordatorio(
            id,
            programaBecaId,
            tipoPlazo,
            diasValidados,
            activo,
            actorId,
            ahoraUtc);
    }

    public bool CorrespondeEnviarRecordatorio(int diasRestantes) =>
        Activo && _diasAnticipacion.Contains(diasRestantes);

    public void ActualizarDias(
        IReadOnlyCollection<int> diasAnticipacion,
        bool activo,
        Guid actorId,
        DateTimeOffset ahoraUtc)
    {
        var diasValidados = ValidarYNormalizarDias(diasAnticipacion);

        _diasAnticipacion = diasValidados;
        Activo = activo;
        ExcluirSiCumplido = true;
        ActualizarAuditoria(actorId, ahoraUtc);
    }

    public static int[] ValidarYNormalizarDias(IReadOnlyCollection<int>? diasAnticipacion)
    {
        if (diasAnticipacion is null || diasAnticipacion.Count == 0)
        {
            throw new DiasAnticipacionInvalidosException(
                "Debe indicar al menos un día de anticipación entre 1 y 30.");
        }

        var vistos = new HashSet<int>();
        foreach (var dia in diasAnticipacion)
        {
            if (dia is < DiasMinimo or > DiasMaximo)
            {
                throw new DiasAnticipacionInvalidosException(
                    $"Cada día de anticipación debe estar comprendido entre {DiasMinimo} y {DiasMaximo}.");
            }

            if (!vistos.Add(dia))
            {
                throw new DiasAnticipacionInvalidosException(
                    $"Los días de anticipación no pueden contener valores duplicados (duplicado: {dia}).");
            }
        }

        return [.. vistos.OrderByDescending(d => d)];
    }
}
