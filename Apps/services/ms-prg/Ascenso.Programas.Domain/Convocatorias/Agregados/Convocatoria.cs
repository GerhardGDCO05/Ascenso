using Ascenso.Programas.Domain.Comun;
using Ascenso.Programas.Domain.Convocatorias.Entidades;
using Ascenso.Programas.Domain.Convocatorias.Eventos;
using Ascenso.Programas.Domain.Convocatorias.ObjetosValor;
using Ascenso.Programas.Domain.Convocatorias.Politicas;
using Ascenso.Programas.Domain.Enums;
using Ascenso.Programas.Domain.Excepciones;

namespace Ascenso.Programas.Domain.Convocatorias.Agregados;

/// <summary>
/// Raíz del agregado de convocatorias. Encapsula el ciclo borrador, publicada y cerrada,
/// los criterios de elegibilidad del ciclo y los documentos requeridos.
/// </summary>
public sealed class Convocatoria : AggregateRoot
{
    private readonly List<DocumentoRequerido> _documentosRequeridos = [];

    private Convocatoria()
    {
    }

    private Convocatoria(
        Guid id,
        Guid programaBecaId,
        string periodoAcademicoId,
        string codigo,
        string nombre,
        DateTimeOffset fechaApertura,
        DateTimeOffset fechaCierre,
        DateTimeOffset fechaLimiteSubsanacionDocumentos,
        DateTimeOffset fechaInicioEvaluacion,
        DateTimeOffset fechaCierreEvaluacion,
        bool requiereRevisionDocumentalPrevia,
        int cuposAsignados,
        CriteriosElegibilidadCiclo criteriosElegibilidad,
        DateTimeOffset fechaCreacion,
        Guid usuarioCreacionId)
        : base(id, fechaCreacion, usuarioCreacionId)
    {
        ProgramaBecaId = programaBecaId;
        PeriodoAcademicoId = periodoAcademicoId;
        Codigo = codigo;
        Nombre = nombre;
        FechaApertura = fechaApertura;
        FechaCierre = fechaCierre;
        FechaLimiteSubsanacionDocumentos = fechaLimiteSubsanacionDocumentos;
        FechaInicioEvaluacion = fechaInicioEvaluacion;
        FechaCierreEvaluacion = fechaCierreEvaluacion;
        RequiereRevisionDocumentalPrevia = requiereRevisionDocumentalPrevia;
        CuposAsignados = cuposAsignados;
        CriteriosElegibilidad = criteriosElegibilidad;
        Estado = EstadoConvocatoria.Borrador;
    }

    public Guid ProgramaBecaId { get; private set; }

    public string PeriodoAcademicoId { get; private set; } = string.Empty;

    public string Codigo { get; private set; } = string.Empty;

    public string Nombre { get; private set; } = string.Empty;

    public DateTimeOffset FechaApertura { get; private set; }

    public DateTimeOffset FechaCierre { get; private set; }

    public DateTimeOffset FechaLimiteSubsanacionDocumentos { get; private set; }

    public DateTimeOffset FechaInicioEvaluacion { get; private set; }

    public DateTimeOffset FechaCierreEvaluacion { get; private set; }

    public bool RequiereRevisionDocumentalPrevia { get; private set; }

    public int CuposAsignados { get; private set; }

    public CriteriosElegibilidadCiclo CriteriosElegibilidad { get; private set; } = null!;

    public EstadoConvocatoria Estado { get; private set; }

    public DateTimeOffset? FechaPublicacion { get; private set; }

    public IReadOnlyCollection<DocumentoRequerido> DocumentosRequeridos => _documentosRequeridos.AsReadOnly();

    public static Convocatoria CrearBorrador(
        Guid programaBecaId,
        string periodoAcademicoId,
        string codigo,
        string nombre,
        DateTimeOffset fechaApertura,
        DateTimeOffset fechaCierre,
        DateTimeOffset fechaLimiteSubsanacionDocumentos,
        DateTimeOffset fechaInicioEvaluacion,
        DateTimeOffset fechaCierreEvaluacion,
        bool requiereRevisionDocumentalPrevia,
        int cuposAsignados,
        CriteriosElegibilidadCiclo criteriosElegibilidad,
        Guid usuarioCreacionId,
        DateTimeOffset? fechaCreacion = null)
    {
        if (programaBecaId == Guid.Empty)
        {
            throw new ArgumentException("El programa de becas de la convocatoria es obligatorio.", nameof(programaBecaId));
        }

        if (string.IsNullOrWhiteSpace(periodoAcademicoId))
        {
            throw new ArgumentException("El periodo académico de la convocatoria es obligatorio.", nameof(periodoAcademicoId));
        }

        if (string.IsNullOrWhiteSpace(codigo))
        {
            throw new ArgumentException("El código de la convocatoria es obligatorio.", nameof(codigo));
        }

        if (string.IsNullOrWhiteSpace(nombre))
        {
            throw new ArgumentException("El nombre de la convocatoria es obligatorio.", nameof(nombre));
        }

        if (cuposAsignados < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(cuposAsignados), "Los cupos asignados deben ser mayores o iguales a 1.");
        }

        ArgumentNullException.ThrowIfNull(criteriosElegibilidad);

        ValidarCronologia(
            fechaApertura,
            fechaCierre,
            fechaLimiteSubsanacionDocumentos,
            fechaInicioEvaluacion,
            fechaCierreEvaluacion,
            requiereRevisionDocumentalPrevia);

        var fechaEfectiva = (fechaCreacion ?? DateTimeOffset.UtcNow).ToUniversalTime();

        return new Convocatoria(
            UuidV7.Nuevo(fechaEfectiva),
            programaBecaId,
            periodoAcademicoId.Trim(),
            codigo.Trim().ToUpperInvariant(),
            nombre.Trim(),
            fechaApertura.ToUniversalTime(),
            fechaCierre.ToUniversalTime(),
            fechaLimiteSubsanacionDocumentos.ToUniversalTime(),
            fechaInicioEvaluacion.ToUniversalTime(),
            fechaCierreEvaluacion.ToUniversalTime(),
            requiereRevisionDocumentalPrevia,
            cuposAsignados,
            criteriosElegibilidad,
            fechaEfectiva,
            usuarioCreacionId);
    }

    public void Actualizar(
        string periodoAcademicoId,
        string nombre,
        DateTimeOffset fechaApertura,
        DateTimeOffset fechaCierre,
        DateTimeOffset fechaLimiteSubsanacionDocumentos,
        DateTimeOffset fechaInicioEvaluacion,
        DateTimeOffset fechaCierreEvaluacion,
        bool requiereRevisionDocumentalPrevia,
        int cuposAsignados,
        CriteriosElegibilidadCiclo criteriosElegibilidad,
        Guid usuarioModificacionId,
        DateTimeOffset? fechaModificacion = null)
    {
        AsegurarBorrador();

        ValidarUsuario(usuarioModificacionId, nameof(usuarioModificacionId));
        var fechaEfectiva = NormalizarInstante(
            fechaModificacion ?? DateTimeOffset.UtcNow,
            nameof(fechaModificacion));

        if (string.IsNullOrWhiteSpace(periodoAcademicoId))
        {
            throw new ArgumentException("El periodo académico de la convocatoria es obligatorio.", nameof(periodoAcademicoId));
        }

        if (string.IsNullOrWhiteSpace(nombre))
        {
            throw new ArgumentException("El nombre de la convocatoria es obligatorio.", nameof(nombre));
        }

        if (cuposAsignados < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(cuposAsignados), "Los cupos asignados deben ser mayores o iguales a 1.");
        }

        ArgumentNullException.ThrowIfNull(criteriosElegibilidad);

        ValidarCronologia(
            fechaApertura,
            fechaCierre,
            fechaLimiteSubsanacionDocumentos,
            fechaInicioEvaluacion,
            fechaCierreEvaluacion,
            requiereRevisionDocumentalPrevia);

        PeriodoAcademicoId = periodoAcademicoId.Trim();
        Nombre = nombre.Trim();
        FechaApertura = fechaApertura.ToUniversalTime();
        FechaCierre = fechaCierre.ToUniversalTime();
        FechaLimiteSubsanacionDocumentos = fechaLimiteSubsanacionDocumentos.ToUniversalTime();
        FechaInicioEvaluacion = fechaInicioEvaluacion.ToUniversalTime();
        FechaCierreEvaluacion = fechaCierreEvaluacion.ToUniversalTime();
        RequiereRevisionDocumentalPrevia = requiereRevisionDocumentalPrevia;
        CuposAsignados = cuposAsignados;
        CriteriosElegibilidad = criteriosElegibilidad;

        ActualizarAuditoria(usuarioModificacionId, fechaEfectiva);
    }

    public DocumentoRequerido AgregarDocumento(
        string tipoDocumento,
        string nombre,
        string? descripcion,
        bool obligatorio,
        IReadOnlyCollection<string> tiposMimePermitidos,
        int tamanioMaximoMb,
        Guid usuarioModificacionId,
        DateTimeOffset? fechaModificacion = null)
    {
        AsegurarBorrador();

        ValidarUsuario(usuarioModificacionId, nameof(usuarioModificacionId));
        var fechaEfectiva = NormalizarInstante(
            fechaModificacion ?? DateTimeOffset.UtcNow,
            nameof(fechaModificacion));

        var documento = DocumentoRequerido.Crear(
            Id,
            tipoDocumento,
            nombre,
            descripcion,
            obligatorio,
            tiposMimePermitidos,
            tamanioMaximoMb,
            usuarioModificacionId,
            fechaEfectiva);

        AsegurarNombreDocumentoUnico(documento.Nombre);

        _documentosRequeridos.Add(documento);
        ActualizarAuditoria(usuarioModificacionId, fechaEfectiva);

        return documento;
    }

    public DocumentoRequerido EditarDocumento(
        Guid documentoId,
        string tipoDocumento,
        string nombre,
        string? descripcion,
        bool obligatorio,
        IReadOnlyCollection<string> tiposMimePermitidos,
        int tamanioMaximoMb,
        Guid usuarioModificacionId,
        DateTimeOffset? fechaModificacion = null)
    {
        AsegurarBorrador();

        ValidarUsuario(usuarioModificacionId, nameof(usuarioModificacionId));
        var fechaEfectiva = NormalizarInstante(
            fechaModificacion ?? DateTimeOffset.UtcNow,
            nameof(fechaModificacion));

        var documento = _documentosRequeridos.SingleOrDefault(item => item.Id == documentoId)
            ?? throw new DocumentoRequeridoNoEncontradoException(Id, documentoId);

        if (!string.IsNullOrWhiteSpace(nombre))
        {
            AsegurarNombreDocumentoUnico(nombre.Trim(), documentoId);
        }

        documento.Actualizar(
            tipoDocumento,
            nombre,
            descripcion,
            obligatorio,
            tiposMimePermitidos,
            tamanioMaximoMb,
            usuarioModificacionId,
            fechaEfectiva);

        ActualizarAuditoria(usuarioModificacionId, fechaEfectiva);

        return documento;
    }

    private void AsegurarNombreDocumentoUnico(string nombreNormalizado, Guid? documentoExcluidoId = null)
    {
        var duplicado = _documentosRequeridos.Any(item =>
            (!documentoExcluidoId.HasValue || item.Id != documentoExcluidoId.Value)
            && string.Equals(item.Nombre, nombreNormalizado, StringComparison.OrdinalIgnoreCase));

        if (duplicado)
        {
            throw new DocumentoRequeridoDuplicadoException(Id, nombreNormalizado);
        }
    }

    public void QuitarDocumento(
        Guid documentoId,
        Guid usuarioModificacionId,
        DateTimeOffset? fechaModificacion = null)
    {
        AsegurarBorrador();
        ValidarUsuario(usuarioModificacionId, nameof(usuarioModificacionId));
        var fechaEfectiva = NormalizarInstante(
            fechaModificacion ?? DateTimeOffset.UtcNow,
            nameof(fechaModificacion));

        var documento = _documentosRequeridos.SingleOrDefault(item => item.Id == documentoId)
            ?? throw new DocumentoRequeridoNoEncontradoException(Id, documentoId);

        _documentosRequeridos.Remove(documento);
        ActualizarAuditoria(usuarioModificacionId, fechaEfectiva);
    }

    public void Publicar(
        DateTimeOffset instanteActual,
        Guid usuarioModificacionId,
        Guid? correlacionId = null)
    {
        if (Estado != EstadoConvocatoria.Borrador)
        {
            throw new ConvocatoriaNoEditableException(Id, Estado);
        }

        if (_documentosRequeridos.Count == 0)
        {
            throw new ConvocatoriaSinDocumentosException(Id);
        }

        var ahoraUtc = NormalizarInstante(instanteActual, nameof(instanteActual));
        if (FechaCierre <= ahoraUtc)
        {
            throw new ConvocatoriaFechaCierreVencidaException(Id, FechaCierre);
        }

        ValidarUsuario(usuarioModificacionId, nameof(usuarioModificacionId));
        TransicionarEstado(EstadoConvocatoria.Publicada, usuarioModificacionId, ahoraUtc);
        FechaPublicacion = ahoraUtc;

        var correlacion = correlacionId.HasValue && correlacionId.Value != Guid.Empty
            ? correlacionId.Value
            : UuidV7.Nuevo(ahoraUtc);

        RegistrarEventoDominio(new ConvocatoriaPublicadaDominioEvent(
            Id,
            ProgramaBecaId,
            Codigo,
            FechaApertura,
            FechaCierre,
            CuposAsignados,
            correlacion,
            ahoraUtc));
    }

    /// <summary>
    /// Cierra la convocatoria si está publicada y ya alcanzó su fecha de cierre. Es idempotente.
    /// </summary>
    public bool Cerrar(
        DateTimeOffset instanteCierre,
        Guid usuarioModificacionId,
        Guid? correlacionId = null)
    {
        if (Estado != EstadoConvocatoria.Publicada)
        {
            return false;
        }

        var fechaUtc = NormalizarInstante(instanteCierre, nameof(instanteCierre));
        if (fechaUtc < FechaCierre)
        {
            return false;
        }

        ValidarUsuario(usuarioModificacionId, nameof(usuarioModificacionId));
        TransicionarEstado(EstadoConvocatoria.Cerrada, usuarioModificacionId, fechaUtc);

        var correlacion = correlacionId.HasValue && correlacionId.Value != Guid.Empty
            ? correlacionId.Value
            : UuidV7.Nuevo(fechaUtc);

        RegistrarEventoDominio(new ConvocatoriaCerradaDominioEvent(
            Id,
            ProgramaBecaId,
            Codigo,
            FechaCierre,
            correlacion,
            fechaUtc));

        return true;
    }

    /// <summary>
    /// Cierra manualmente una convocatoria publicada antes o después de su fecha de cierre.
    /// </summary>
    public void CerrarManual(
        DateTimeOffset instanteCierre,
        Guid usuarioModificacionId,
        Guid? correlacionId = null)
    {
        var fechaUtc = NormalizarInstante(instanteCierre, nameof(instanteCierre));
        ValidarUsuario(usuarioModificacionId, nameof(usuarioModificacionId));
        TransicionarEstado(EstadoConvocatoria.Cerrada, usuarioModificacionId, fechaUtc);

        var correlacion = correlacionId.HasValue && correlacionId.Value != Guid.Empty
            ? correlacionId.Value
            : UuidV7.Nuevo(fechaUtc);

        RegistrarEventoDominio(new ConvocatoriaCerradaDominioEvent(
            Id,
            ProgramaBecaId,
            Codigo,
            FechaCierre,
            correlacion,
            fechaUtc));
    }

    /// <summary>
    /// Cancela una convocatoria en estado Borrador o Publicada.
    /// </summary>
    public void Cancelar(
        DateTimeOffset instanteCancelacion,
        Guid usuarioModificacionId,
        string? motivo = null,
        Guid? correlacionId = null)
    {
        var fechaUtc = NormalizarInstante(instanteCancelacion, nameof(instanteCancelacion));
        ValidarUsuario(usuarioModificacionId, nameof(usuarioModificacionId));
        TransicionarEstado(EstadoConvocatoria.Cancelada, usuarioModificacionId, fechaUtc);

        var motivoLimpio = string.IsNullOrWhiteSpace(motivo) ? null : motivo.Trim();
        var correlacion = correlacionId.HasValue && correlacionId.Value != Guid.Empty
            ? correlacionId.Value
            : UuidV7.Nuevo(fechaUtc);

        RegistrarEventoDominio(new ConvocatoriaCanceladaDominioEvent(
            Id,
            ProgramaBecaId,
            Codigo,
            motivoLimpio,
            correlacion,
            fechaUtc));
    }

    private void TransicionarEstado(
        EstadoConvocatoria estadoDestino,
        Guid usuarioModificacionId,
        DateTimeOffset fechaUtc)
    {
        MaquinaEstadosConvocatoria.AsegurarTransicionValida(Id, Estado, estadoDestino);
        Estado = estadoDestino;
        ActualizarAuditoria(usuarioModificacionId, fechaUtc);
    }

    private void AsegurarBorrador()
    {
        if (Estado != EstadoConvocatoria.Borrador)
        {
            throw new ConvocatoriaNoEditableException(Id, Estado);
        }
    }

    private static void ValidarUsuario(Guid usuarioId, string nombreParametro)
    {
        if (usuarioId == Guid.Empty)
        {
            throw new ArgumentException("El usuario de auditoría es obligatorio.", nombreParametro);
        }
    }

    private static DateTimeOffset NormalizarInstante(DateTimeOffset instante, string nombreParametro)
    {
        if (instante == default)
        {
            throw new ArgumentException("El instante de auditoría es obligatorio.", nombreParametro);
        }

        return instante.ToUniversalTime();
    }

    private static readonly TimeSpan _desfaseCaracas = TimeSpan.FromHours(-4);

    private static DateOnly FechaCalendarioCaracas(DateTimeOffset instante)
        => DateOnly.FromDateTime(instante.ToOffset(_desfaseCaracas).DateTime);

    private static void ValidarCronologia(
        DateTimeOffset fechaApertura,
        DateTimeOffset fechaCierre,
        DateTimeOffset fechaLimiteSubsanacionDocumentos,
        DateTimeOffset fechaInicioEvaluacion,
        DateTimeOffset fechaCierreEvaluacion,
        bool requiereRevisionDocumentalPrevia)
    {
        if (fechaCierre <= fechaApertura)
        {
            throw new FechasConvocatoriaInvalidasException("la fecha de cierre debe ser posterior a la fecha de apertura.");
        }

        if (fechaLimiteSubsanacionDocumentos < fechaCierre)
        {
            throw new FechasConvocatoriaInvalidasException("el límite de subsanación no puede ser anterior al cierre.");
        }

        if (fechaCierreEvaluacion <= fechaInicioEvaluacion)
        {
            throw new FechasConvocatoriaInvalidasException("el cierre de evaluación debe ser posterior al inicio de evaluación.");
        }

        if (fechaCierreEvaluacion <= fechaLimiteSubsanacionDocumentos)
        {
            throw new FechasConvocatoriaInvalidasException("el cierre de evaluación debe ser posterior al límite de subsanación.");
        }

        var diaApertura = FechaCalendarioCaracas(fechaApertura);
        var diaCierre = FechaCalendarioCaracas(fechaCierre);
        var diaInicioEvaluacion = FechaCalendarioCaracas(fechaInicioEvaluacion);

        if (requiereRevisionDocumentalPrevia && diaInicioEvaluacion < diaCierre)
        {
            throw new FechasConvocatoriaInvalidasException(
                "con revisión documental previa, la evaluación no puede iniciar antes del cierre de la convocatoria.");
        }

        if (!requiereRevisionDocumentalPrevia && diaInicioEvaluacion < diaApertura)
        {
            throw new FechasConvocatoriaInvalidasException(
                "sin revisión documental previa, la evaluación no puede iniciar antes de la apertura.");
        }
    }
}
