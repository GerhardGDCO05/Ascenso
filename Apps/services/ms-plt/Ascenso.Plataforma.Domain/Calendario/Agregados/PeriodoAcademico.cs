using Ascenso.Plataforma.Domain.Calendario.Enums;
using Ascenso.Plataforma.Domain.Calendario.Eventos;
using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Excepciones;

namespace Ascenso.Plataforma.Domain.Calendario.Agregados;

/// <summary>
/// Agregado raíz que representa un periodo académico institucional del calendario de la Fundación (RF-38 / RN-PLT-04).
/// </summary>
public sealed class PeriodoAcademico : AggregateRoot
{
    public const int LongitudMaximaCodigo = 32;
    public const int LongitudMaximaNombre = 120;
    public const int LongitudMaximaMotivo = 500;

    private PeriodoAcademico()
    {
    }

    private PeriodoAcademico(
        Guid id,
        string codigo,
        string nombre,
        int ordenSecuencia,
        DateOnly fechaInicio,
        DateOnly fechaFin,
        DateTimeOffset fechaCreacionUtc,
        Guid usuarioCreacionId)
        : base(id, fechaCreacionUtc, usuarioCreacionId)
    {
        Codigo = codigo;
        Nombre = nombre;
        OrdenSecuencia = ordenSecuencia;
        FechaInicio = fechaInicio;
        FechaFin = fechaFin;
        Estado = EstadoPeriodo.Programado;
        EsActual = false;
        MotivoUltimaExtension = null;
    }

    public string Codigo { get; private set; } = string.Empty;

    public string Nombre { get; private set; } = string.Empty;

    public int OrdenSecuencia { get; private set; }

    public DateOnly FechaInicio { get; private set; }

    public DateOnly FechaFin { get; private set; }

    public EstadoPeriodo Estado { get; private set; }

    public bool EsActual { get; private set; }

    public string? MotivoUltimaExtension { get; private set; }

    public static string NormalizarCodigo(string codigo)
    {
        if (string.IsNullOrWhiteSpace(codigo))
        {
            throw new ArgumentException("El código del periodo académico es obligatorio.", nameof(codigo));
        }

        return codigo.Trim().ToUpperInvariant();
    }

    public static PeriodoAcademico Crear(
        Guid id,
        string codigo,
        string nombre,
        int ordenSecuencia,
        DateOnly fechaInicio,
        DateOnly fechaFin,
        DateTimeOffset fechaCreacionUtc,
        Guid usuarioCreacionId)
    {
        var codigoNormalizado = ValidarCodigo(codigo);
        var nombreNormalizado = ValidarNombre(nombre);
        ValidarOrdenSecuencia(ordenSecuencia);
        ValidarRangoFechas(fechaInicio, fechaFin);

        var periodo = new PeriodoAcademico(
            id,
            codigoNormalizado,
            nombreNormalizado,
            ordenSecuencia,
            fechaInicio,
            fechaFin,
            fechaCreacionUtc,
            usuarioCreacionId);

        periodo.RegistrarEventoDominio(new PeriodoAcademicoCreadoEvento(
            periodo.Id,
            periodo.Codigo,
            periodo.Nombre,
            periodo.OrdenSecuencia,
            periodo.FechaInicio,
            periodo.FechaFin,
            periodo.Estado,
            periodo.EsActual,
            usuarioCreacionId,
            periodo.FechaCreacion));

        return periodo;
    }

    /// <summary>
    /// Actualiza los datos del periodo respetando estrictamente la matriz de mutabilidad por estado (RF-38).
    /// </summary>
    public void Actualizar(
        string codigo,
        string nombre,
        int ordenSecuencia,
        DateOnly fechaInicio,
        DateOnly fechaFin,
        string? motivo,
        DateTimeOffset fechaModificacionUtc,
        Guid usuarioModificacionId)
    {
        if (Estado == EstadoPeriodo.Finalizado)
        {
            throw new PeriodoInmutableException(
                $"El periodo académico '{Codigo}' se encuentra en estado FINALIZADO y no puede modificarse.");
        }

        var snapshotAntes = CrearSnapshot();

        if (Estado == EstadoPeriodo.Vigente)
        {
            var codigoCoincide = !string.IsNullOrWhiteSpace(codigo)
                && string.Equals(NormalizarCodigo(codigo), Codigo, StringComparison.Ordinal);

            if (!codigoCoincide
                || ordenSecuencia != OrdenSecuencia
                || fechaInicio != FechaInicio)
            {
                throw new PeriodoInmutableException(
                    $"En estado VIGENTE los campos codigo, ordenSecuencia y fechaInicio del periodo '{Codigo}' son inmutables.");
            }

            if (string.IsNullOrWhiteSpace(motivo))
            {
                throw new MotivoExtensionPeriodoRequeridoException();
            }

            var motivoNormalizado = motivo.Trim();
            if (motivoNormalizado.Length > LongitudMaximaMotivo)
            {
                throw new ArgumentException(
                    $"El motivo no puede superar {LongitudMaximaMotivo} caracteres.",
                    nameof(motivo));
            }

            var nombreNormalizado = ValidarNombre(nombre);
            ValidarRangoFechas(FechaInicio, fechaFin);

            Nombre = nombreNormalizado;
            FechaFin = fechaFin;
            MotivoUltimaExtension = motivoNormalizado;
            ActualizarAuditoria(usuarioModificacionId, fechaModificacionUtc);

            RegistrarEventoDominio(new PeriodoAcademicoActualizadoEvento(
                Id,
                snapshotAntes,
                CrearSnapshot(),
                MotivoUltimaExtension,
                usuarioModificacionId,
                FechaUltimaModificacion,
                Version));
            return;
        }

        var nuevoCodigo = ValidarCodigo(codigo);
        var nuevoNombre = ValidarNombre(nombre);
        ValidarOrdenSecuencia(ordenSecuencia);
        ValidarRangoFechas(fechaInicio, fechaFin);

        var motivoOpcional = string.IsNullOrWhiteSpace(motivo) ? null : motivo.Trim();
        if (motivoOpcional is not null && motivoOpcional.Length > LongitudMaximaMotivo)
        {
            throw new ArgumentException(
                $"El motivo no puede superar {LongitudMaximaMotivo} caracteres.",
                nameof(motivo));
        }

        Codigo = nuevoCodigo;
        Nombre = nuevoNombre;
        OrdenSecuencia = ordenSecuencia;
        FechaInicio = fechaInicio;
        FechaFin = fechaFin;
        ActualizarAuditoria(usuarioModificacionId, fechaModificacionUtc);

        RegistrarEventoDominio(new PeriodoAcademicoActualizadoEvento(
            Id,
            snapshotAntes,
            CrearSnapshot(),
            motivoOpcional,
            usuarioModificacionId,
            FechaUltimaModificacion,
            Version));
    }

    /// <summary>
    /// Promueve el periodo de PROGRAMADO a VIGENTE marcándolo como actual y registrando el evento de dominio (HU 38.2 / RN-PLT-04).
    /// </summary>
    public void MarcarComoVigente(
        DateTimeOffset fechaUtc,
        Guid usuarioActorId,
        Guid? periodoSalienteId = null,
        string? codigoSaliente = null)
    {
        if (Estado != EstadoPeriodo.Programado)
        {
            throw new TransicionPeriodoInvalidaException(
                $"Solo un periodo en estado PROGRAMADO puede pasar a VIGENTE (estado actual: {Estado.ACodigo()}).");
        }

        ValidarAuditoriaTransicion(fechaUtc, usuarioActorId);

        if (periodoSalienteId.HasValue && periodoSalienteId.Value == Guid.Empty)
        {
            throw new ArgumentException("El identificador del periodo saliente no puede ser vacío.", nameof(periodoSalienteId));
        }

        if (periodoSalienteId.HasValue && string.IsNullOrWhiteSpace(codigoSaliente))
        {
            throw new ArgumentException("El código del periodo saliente es obligatorio cuando existe periodo saliente.", nameof(codigoSaliente));
        }

        if (!periodoSalienteId.HasValue && !string.IsNullOrWhiteSpace(codigoSaliente))
        {
            throw new ArgumentException("No debe indicarse código saliente cuando no existe periodo saliente.", nameof(codigoSaliente));
        }

        Estado = EstadoPeriodo.Vigente;
        EsActual = true;
        ActualizarAuditoria(usuarioActorId, fechaUtc);

        RegistrarEventoDominio(new PeriodoAcademicoActivadoEvento(
            Id,
            Codigo,
            Nombre,
            OrdenSecuencia,
            periodoSalienteId,
            codigoSaliente,
            usuarioActorId,
            FechaUltimaModificacion,
            Version));
    }

    /// <summary>
    /// Cierra el periodo vigente pasándolo a FINALIZADO (HU 38.2 / RN-PLT-04).
    /// </summary>
    public void MarcarComoFinalizado(DateTimeOffset fechaUtc, Guid usuarioActorId)
    {
        if (Estado != EstadoPeriodo.Vigente)
        {
            throw new TransicionPeriodoInvalidaException(
                $"Solo un periodo en estado VIGENTE puede pasar a FINALIZADO (estado actual: {Estado.ACodigo()}).");
        }

        ValidarAuditoriaTransicion(fechaUtc, usuarioActorId);

        Estado = EstadoPeriodo.Finalizado;
        EsActual = false;
        ActualizarAuditoria(usuarioActorId, fechaUtc);
    }

    private static void ValidarAuditoriaTransicion(DateTimeOffset fechaUtc, Guid usuarioActorId)
    {
        if (usuarioActorId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del usuario actor es obligatorio.", nameof(usuarioActorId));
        }

        if (fechaUtc == default)
        {
            throw new ArgumentException("La fecha de transición es obligatoria.", nameof(fechaUtc));
        }
    }

    /// <summary>
    /// Garantiza que solo un periodo PROGRAMADO no actual pueda considerarse para eliminación física.
    /// </summary>
    public void AsegurarEliminable()
    {
        if (Estado != EstadoPeriodo.Programado || EsActual)
        {
            throw new PeriodoEnUsoException(
                $"No se puede eliminar el periodo académico '{Codigo}' porque se encuentra en estado {Estado.ACodigo()}.");
        }
    }

    public SnapshotPeriodoAcademico CrearSnapshot() => new(
        Codigo,
        Nombre,
        OrdenSecuencia,
        FechaInicio,
        FechaFin,
        Estado,
        EsActual);

    private static string ValidarCodigo(string codigo)
    {
        var normalizado = NormalizarCodigo(codigo);
        if (normalizado.Length > LongitudMaximaCodigo)
        {
            throw new ArgumentException(
                $"El código del periodo académico no puede superar {LongitudMaximaCodigo} caracteres.",
                nameof(codigo));
        }

        if (normalizado.Any(char.IsControl))
        {
            throw new ArgumentException(
                "El código del periodo académico no puede contener caracteres de control.",
                nameof(codigo));
        }

        return normalizado;
    }

    private static string ValidarNombre(string nombre)
    {
        if (string.IsNullOrWhiteSpace(nombre))
        {
            throw new ArgumentException("El nombre del periodo académico es obligatorio.", nameof(nombre));
        }

        var normalizado = nombre.Trim();
        if (normalizado.Length > LongitudMaximaNombre)
        {
            throw new ArgumentException(
                $"El nombre del periodo académico no puede superar {LongitudMaximaNombre} caracteres.",
                nameof(nombre));
        }

        return normalizado;
    }

    private static void ValidarOrdenSecuencia(int ordenSecuencia)
    {
        if (ordenSecuencia < 1)
        {
            throw new ArgumentException(
                "El orden de secuencia del periodo académico debe ser un entero positivo mayor o igual a 1.",
                nameof(ordenSecuencia));
        }
    }

    private static void ValidarRangoFechas(DateOnly fechaInicio, DateOnly fechaFin)
    {
        if (fechaInicio >= fechaFin)
        {
            throw new RangoFechasPeriodoInvalidoException();
        }
    }
}
