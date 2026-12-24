using Ascenso.Programas.Domain.Comun;
using Ascenso.Programas.Domain.Enums;
using Ascenso.Programas.Domain.Excepciones;

namespace Ascenso.Programas.Domain.Programas.Entidades;

/// <summary>
/// Definición inmutable de una cuota a configurar dentro de un <see cref="PlanDesembolsoPrograma"/>.
/// </summary>
public readonly record struct DefinicionCuotaPlanDesembolso(
    int NumeroCuota,
    DateOnly FechaProgramada,
    decimal Monto);

/// <summary>
/// Plan oficial de desembolsos configurado para un programa de becas en un período académico específico.
/// </summary>
public sealed class PlanDesembolsoPrograma : EntidadAuditable<Guid>
{
    private readonly List<CuotaPlanDesembolso> _cuotas = [];

    private PlanDesembolsoPrograma()
    {
    }

    private PlanDesembolsoPrograma(
        Guid id,
        Guid programaBecaId,
        Guid periodoAcademicoId,
        FrecuenciaDesembolso frecuencia,
        DestinatarioPago destinatario,
        DateOnly fechaInicio,
        DateOnly fechaFin,
        Guid? costoMatriculaReferenciaId,
        bool requiereNuevaFirma,
        string? urlPlantillaCompromiso,
        bool activo,
        DateTimeOffset fechaCreacion,
        Guid usuarioCreacionId)
        : base(id, fechaCreacion, usuarioCreacionId)
    {
        ProgramaBecaId = programaBecaId;
        PeriodoAcademicoId = periodoAcademicoId;
        Frecuencia = frecuencia;
        Destinatario = destinatario;
        FechaInicio = fechaInicio;
        FechaFin = fechaFin;
        CostoMatriculaReferenciaId = costoMatriculaReferenciaId;
        RequiereNuevaFirma = requiereNuevaFirma;
        UrlPlantillaCompromiso = urlPlantillaCompromiso;
        Activo = activo;
    }

    public Guid ProgramaBecaId { get; private set; }

    public Guid PeriodoAcademicoId { get; private set; }

    public FrecuenciaDesembolso Frecuencia { get; private set; }

    public DestinatarioPago Destinatario { get; private set; }

    public DateOnly FechaInicio { get; private set; }

    public DateOnly FechaFin { get; private set; }

    public Guid? CostoMatriculaReferenciaId { get; private set; }

    public bool RequiereNuevaFirma { get; private set; }

    public string? UrlPlantillaCompromiso { get; private set; }

    public bool Activo { get; private set; }

    public IReadOnlyCollection<CuotaPlanDesembolso> Cuotas => _cuotas.AsReadOnly();

    internal static PlanDesembolsoPrograma Crear(
        Guid programaBecaId,
        Guid periodoAcademicoId,
        FrecuenciaDesembolso frecuencia,
        DestinatarioPago destinatario,
        DateOnly fechaInicio,
        DateOnly fechaFin,
        IReadOnlyList<DefinicionCuotaPlanDesembolso> cuotas,
        bool activo,
        Guid usuarioCreacionId,
        DateTimeOffset fechaCreacion,
        Guid? costoMatriculaReferenciaId = null,
        bool requiereNuevaFirma = false,
        string? urlPlantillaCompromiso = null)
    {
        if (programaBecaId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del programa de becas es obligatorio.", nameof(programaBecaId));
        }

        if (periodoAcademicoId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del período académico es obligatorio.", nameof(periodoAcademicoId));
        }

        if (usuarioCreacionId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del usuario creador es obligatorio.", nameof(usuarioCreacionId));
        }

        ValidarParametrosYCuotas(frecuencia, destinatario, fechaInicio, fechaFin, cuotas);
        var urlNormalizada = ValidarYNormalizarMetadatosRenovacion(costoMatriculaReferenciaId, urlPlantillaCompromiso);

        var fechaUtc = fechaCreacion.ToUniversalTime();
        var plan = new PlanDesembolsoPrograma(
            UuidV7.Nuevo(fechaUtc),
            programaBecaId,
            periodoAcademicoId,
            frecuencia,
            destinatario,
            fechaInicio,
            fechaFin,
            costoMatriculaReferenciaId,
            requiereNuevaFirma,
            urlNormalizada,
            activo,
            fechaUtc,
            usuarioCreacionId);

        foreach (var cuota in cuotas)
        {
            plan._cuotas.Add(CuotaPlanDesembolso.Crear(
                plan.Id,
                cuota.NumeroCuota,
                cuota.FechaProgramada,
                cuota.Monto,
                usuarioCreacionId,
                fechaUtc));
        }

        return plan;
    }

    internal void Actualizar(
        FrecuenciaDesembolso frecuencia,
        DestinatarioPago destinatario,
        DateOnly fechaInicio,
        DateOnly fechaFin,
        IReadOnlyList<DefinicionCuotaPlanDesembolso> cuotas,
        bool activo,
        Guid usuarioModificacionId,
        DateTimeOffset fechaModificacion,
        Guid? costoMatriculaReferenciaId = null,
        bool requiereNuevaFirma = false,
        string? urlPlantillaCompromiso = null)
    {
        if (usuarioModificacionId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del usuario modificador es obligatorio.", nameof(usuarioModificacionId));
        }

        ValidarParametrosYCuotas(frecuencia, destinatario, fechaInicio, fechaFin, cuotas);
        var urlNormalizada = ValidarYNormalizarMetadatosRenovacion(costoMatriculaReferenciaId, urlPlantillaCompromiso);

        var fechaUtc = fechaModificacion.ToUniversalTime();

        Frecuencia = frecuencia;
        Destinatario = destinatario;
        FechaInicio = fechaInicio;
        FechaFin = fechaFin;
        CostoMatriculaReferenciaId = costoMatriculaReferenciaId;
        RequiereNuevaFirma = requiereNuevaFirma;
        UrlPlantillaCompromiso = urlNormalizada;
        Activo = activo;

        // Reconciliación in-place por NumeroCuota para evitar colisiones con el índice único
        // (plan_desembolso_programa_id, numero_cuota) durante el lote SaveChanges de EF Core.
        var existentesPorNumero = _cuotas.ToDictionary(item => item.NumeroCuota);

        foreach (var definicion in cuotas)
        {
            if (existentesPorNumero.TryGetValue(definicion.NumeroCuota, out var existente))
            {
                existente.Actualizar(
                    definicion.FechaProgramada,
                    definicion.Monto,
                    usuarioModificacionId,
                    fechaUtc);
            }
            else
            {
                _cuotas.Add(CuotaPlanDesembolso.Crear(
                    Id,
                    definicion.NumeroCuota,
                    definicion.FechaProgramada,
                    definicion.Monto,
                    usuarioModificacionId,
                    fechaUtc));
            }
        }

        _cuotas.RemoveAll(item => item.NumeroCuota > cuotas.Count);

        ActualizarAuditoria(usuarioModificacionId, fechaUtc);
    }

    private static void ValidarParametrosYCuotas(
        FrecuenciaDesembolso frecuencia,
        DestinatarioPago destinatario,
        DateOnly fechaInicio,
        DateOnly fechaFin,
        IReadOnlyList<DefinicionCuotaPlanDesembolso> cuotas)
    {
        if (!Enum.IsDefined(frecuencia))
        {
            throw new PlanDesembolsosInvalidoException("La frecuencia de desembolso especificada no es válida.");
        }

        if (!Enum.IsDefined(destinatario))
        {
            throw new PlanDesembolsosInvalidoException("El destinatario de pago especificado no es válido.");
        }

        if (fechaInicio == default || fechaFin == default)
        {
            throw new PlanDesembolsosInvalidoException("Las fechas de inicio y fin del plan son obligatorias.");
        }

        if (fechaFin < fechaInicio)
        {
            throw new PlanDesembolsosInvalidoException("La fecha de fin del plan no puede ser anterior a la fecha de inicio.");
        }

        if (cuotas is null || cuotas.Count == 0)
        {
            throw new PlanDesembolsosInvalidoException("El plan de desembolsos debe incluir al menos una cuota.");
        }

        DateOnly? fechaAnterior = null;

        for (var indice = 0; indice < cuotas.Count; indice++)
        {
            var cuota = cuotas[indice];
            var numeroEsperado = indice + 1;

            if (cuota.NumeroCuota != numeroEsperado)
            {
                throw new PlanDesembolsosInvalidoException(
                    $"Las cuotas deben estar numeradas consecutivamente desde 1 (se esperaba {numeroEsperado} y se recibió {cuota.NumeroCuota}).");
            }

            if (cuota.FechaProgramada == default
                || cuota.FechaProgramada < fechaInicio
                || cuota.FechaProgramada > fechaFin)
            {
                throw new PlanDesembolsosInvalidoException(
                    $"La fecha programada de la cuota {cuota.NumeroCuota} debe estar dentro del rango [{fechaInicio:yyyy-MM-dd}, {fechaFin:yyyy-MM-dd}].");
            }

            if (fechaAnterior.HasValue && cuota.FechaProgramada < fechaAnterior.Value)
            {
                throw new PlanDesembolsosInvalidoException(
                    $"Las cuotas deben estar en orden cronológico no decreciente (cuota {cuota.NumeroCuota}).");
            }

            if (cuota.Monto <= 0.00m || decimal.Round(cuota.Monto, 2, MidpointRounding.AwayFromZero) != cuota.Monto)
            {
                throw new PlanDesembolsosInvalidoException(
                    $"El monto de la cuota {cuota.NumeroCuota} debe ser mayor que cero y tener como máximo dos decimales.");
            }

            fechaAnterior = cuota.FechaProgramada;
        }
    }

    private static string? ValidarYNormalizarMetadatosRenovacion(
        Guid? costoMatriculaReferenciaId,
        string? urlPlantillaCompromiso)
    {
        if (costoMatriculaReferenciaId.HasValue && costoMatriculaReferenciaId.Value == Guid.Empty)
        {
            throw new PlanDesembolsosInvalidoException(
                "El identificador del costo de matrícula de referencia no puede ser vacío.");
        }

        if (string.IsNullOrWhiteSpace(urlPlantillaCompromiso))
        {
            return null;
        }

        var normalizada = urlPlantillaCompromiso.Trim();
        if (normalizada.Length > 2048)
        {
            throw new PlanDesembolsosInvalidoException(
                "La URL de plantilla de compromiso no puede superar los 2048 caracteres.");
        }

        return normalizada;
    }
}
