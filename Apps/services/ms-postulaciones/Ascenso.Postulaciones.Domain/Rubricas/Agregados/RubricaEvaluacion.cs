using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Rubricas.Entidades;

namespace Ascenso.Postulaciones.Domain.Rubricas.Agregados;

/// <summary>
/// Raíz de agregado que representa la rúbrica de evaluación cuantitativa de un programa
/// y convocatoria de beca.
/// </summary>
public sealed class RubricaEvaluacion : AggregateRoot
{
    public const int LongitudMaximaNombre = 200;
    public const decimal SumaObjetivoPesos = 100.00m;

    private readonly List<CriterioEvaluacion> _criterios = [];

    // Constructor requerido por los adaptadores de persistencia.
    private RubricaEvaluacion()
    {
    }

    private RubricaEvaluacion(
        Guid programaBecaId,
        Guid convocatoriaId,
        string nombre,
        DateTimeOffset fechaCreacion,
        Guid usuarioCreacionId,
        Guid? rubricaOrigenClonadaId = null)
        : base(UuidV7.Nuevo(), fechaCreacion, usuarioCreacionId)
    {
        ProgramaBecaId = programaBecaId;
        ConvocatoriaId = convocatoriaId;
        Nombre = nombre;
        Estado = EstadoRubrica.Borrador;
        RubricaOrigenClonadaId = rubricaOrigenClonadaId;
    }

    public Guid ProgramaBecaId { get; private set; }

    public Guid ConvocatoriaId { get; private set; }

    public string Nombre { get; private set; } = string.Empty;

    public EstadoRubrica Estado { get; private set; }

    public DateTimeOffset? FechaPublicacion { get; private set; }

    public MotivoBloqueoRubrica? MotivoBloqueo { get; private set; }

    public DateTimeOffset? FechaBloqueo { get; private set; }

    public Guid? RubricaOrigenClonadaId { get; private set; }

    public IReadOnlyCollection<CriterioEvaluacion> Criterios => _criterios.AsReadOnly();

    public decimal SumaPesos => _criterios.Count == 0
        ? 0.00m
        : _criterios.Sum(criterio => criterio.PesoPorcentual);

    public decimal DiferenciaPara100 => SumaObjetivoPesos - SumaPesos;

    public static RubricaEvaluacion Crear(
        Guid programaBecaId,
        Guid convocatoriaId,
        string nombre,
        DateTimeOffset fechaCreacion,
        Guid usuarioCreacionId)
    {
        if (programaBecaId == Guid.Empty)
        {
            throw new RubricaEvaluacionInvalidaException(
                "El identificador del programa de beca es obligatorio.");
        }

        if (convocatoriaId == Guid.Empty)
        {
            throw new RubricaEvaluacionInvalidaException(
                "El identificador de la convocatoria es obligatorio.");
        }

        var nombreNormalizado = NormalizarNombre(nombre);

        return new RubricaEvaluacion(
            programaBecaId,
            convocatoriaId,
            nombreNormalizado,
            fechaCreacion,
            usuarioCreacionId);
    }

    public CriterioEvaluacion AgregarCriterio(
        string nombre,
        string descripcion,
        decimal pesoPorcentual,
        decimal puntajeMinimo,
        decimal puntajeMaximo,
        DateTimeOffset fechaModificacion,
        Guid usuarioModificacionId)
    {
        AsegurarEstadoBorrador();

        var siguienteOrden = _criterios.Count == 0
            ? 1
            : _criterios.Max(criterio => criterio.Orden) + 1;

        var criterio = CriterioEvaluacion.Crear(
            Id,
            nombre,
            descripcion,
            pesoPorcentual,
            puntajeMinimo,
            puntajeMaximo,
            siguienteOrden,
            fechaModificacion,
            usuarioModificacionId);

        ActualizarAuditoria(usuarioModificacionId, fechaModificacion);
        _criterios.Add(criterio);

        return criterio;
    }

    public CriterioEvaluacion EditarCriterio(
        Guid criterioId,
        string nombre,
        string descripcion,
        decimal pesoPorcentual,
        decimal puntajeMinimo,
        decimal puntajeMaximo,
        DateTimeOffset fechaModificacion,
        Guid usuarioModificacionId)
    {
        AsegurarEstadoBorrador();

        var criterio = ObtenerCriterioRequerido(criterioId);

        criterio.Actualizar(
            nombre,
            descripcion,
            pesoPorcentual,
            puntajeMinimo,
            puntajeMaximo,
            fechaModificacion,
            usuarioModificacionId);

        ActualizarAuditoria(usuarioModificacionId, fechaModificacion);

        return criterio;
    }

    public void EliminarCriterio(
        Guid criterioId,
        DateTimeOffset fechaModificacion,
        Guid usuarioModificacionId)
    {
        AsegurarEstadoBorrador();

        var criterio = ObtenerCriterioRequerido(criterioId);

        ActualizarAuditoria(usuarioModificacionId, fechaModificacion);
        _criterios.Remove(criterio);
    }

    public void Publicar(
        DateTimeOffset fechaPublicacion,
        Guid usuarioPublicacionId)
    {
        AsegurarEstadoBorrador();

        if (SumaPesos != SumaObjetivoPesos)
        {
            throw new PesosInvalidosException(SumaPesos, DiferenciaPara100);
        }

        ActualizarAuditoria(usuarioPublicacionId, fechaPublicacion);
        Estado = EstadoRubrica.Publicada;
        FechaPublicacion = FechaUltimaModificacion;
    }

    public bool Bloquear(
        MotivoBloqueoRubrica motivo,
        DateTimeOffset fechaBloqueo,
        Guid usuarioBloqueoId)
    {
        if (!Enum.IsDefined(motivo))
        {
            throw new ArgumentOutOfRangeException(
                nameof(motivo),
                motivo,
                "El motivo de bloqueo de la rúbrica no es válido.");
        }

        if (fechaBloqueo == default)
        {
            throw new ArgumentException("La fecha de bloqueo es obligatoria.", nameof(fechaBloqueo));
        }

        if (usuarioBloqueoId == Guid.Empty)
        {
            throw new ArgumentException("El usuario de bloqueo es obligatorio.", nameof(usuarioBloqueoId));
        }

        if (Estado == EstadoRubrica.Bloqueada)
        {
            return false;
        }

        if (Estado != EstadoRubrica.Publicada)
        {
            throw new RubricaNoPublicadaException();
        }

        ActualizarAuditoria(usuarioBloqueoId, fechaBloqueo);
        Estado = EstadoRubrica.Bloqueada;
        MotivoBloqueo = motivo;
        FechaBloqueo = FechaUltimaModificacion;

        return true;
    }

    public RubricaEvaluacion Clonar(
        Guid convocatoriaDestinoId,
        Guid? programaBecaDestinoId,
        string? nombrePersonalizado,
        DateTimeOffset fechaCreacion,
        Guid usuarioCreacionId)
    {
        if (Estado is not (EstadoRubrica.Publicada or EstadoRubrica.Bloqueada))
        {
            throw new RubricaOrigenNoClonableException();
        }

        if (convocatoriaDestinoId == Guid.Empty)
        {
            throw new RubricaEvaluacionInvalidaException(
                "El identificador de la convocatoria destino es obligatorio.");
        }

        if (programaBecaDestinoId.HasValue && programaBecaDestinoId.Value == Guid.Empty)
        {
            throw new RubricaEvaluacionInvalidaException(
                "El identificador del programa de beca destino no puede ser vacío.");
        }

        var programaDestino = programaBecaDestinoId ?? ProgramaBecaId;
        var nombreClon = nombrePersonalizado is null
            ? Nombre
            : NormalizarNombre(nombrePersonalizado);

        var clon = new RubricaEvaluacion(
            programaDestino,
            convocatoriaDestinoId,
            nombreClon,
            fechaCreacion,
            usuarioCreacionId,
            rubricaOrigenClonadaId: Id);

        foreach (var criterio in _criterios.OrderBy(criterio => criterio.Orden))
        {
            var criterioCopiado = CriterioEvaluacion.Crear(
                clon.Id,
                criterio.Nombre,
                criterio.Descripcion,
                criterio.PesoPorcentual,
                criterio.PuntajeMinimo,
                criterio.PuntajeMaximo,
                criterio.Orden,
                fechaCreacion,
                usuarioCreacionId);

            clon._criterios.Add(criterioCopiado);
        }

        return clon;
    }

    private void AsegurarEstadoBorrador()
    {
        if (Estado == EstadoRubrica.Borrador)
        {
            return;
        }

        if (Estado == EstadoRubrica.Publicada)
        {
            throw RubricaBloqueadaException.Publicada();
        }

        if (Estado == EstadoRubrica.Bloqueada
            && FechaBloqueo.HasValue
            && MotivoBloqueo.HasValue)
        {
            throw RubricaBloqueadaException.Bloqueada(FechaBloqueo.Value, MotivoBloqueo.Value);
        }

        throw new RubricaBloqueadaException();
    }

    private CriterioEvaluacion ObtenerCriterioRequerido(Guid criterioId)
        => _criterios.FirstOrDefault(criterio => criterio.Id == criterioId)
            ?? throw new CriterioNoEncontradoException();

    private static string NormalizarNombre(string nombre)
    {
        if (string.IsNullOrWhiteSpace(nombre))
        {
            throw new RubricaEvaluacionInvalidaException(
                "El nombre de la rúbrica de evaluación es obligatorio.");
        }

        var nombreNormalizado = nombre.Trim();

        if (nombreNormalizado.Length > LongitudMaximaNombre)
        {
            throw new RubricaEvaluacionInvalidaException(
                $"El nombre de la rúbrica de evaluación no puede superar los {LongitudMaximaNombre} caracteres.");
        }

        return nombreNormalizado;
    }
}
