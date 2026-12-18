using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Mensajeria.Entidades;
using Ascenso.Plataforma.Domain.Mensajeria.Enums;
using Ascenso.Plataforma.Domain.Mensajeria.Eventos;

namespace Ascenso.Plataforma.Domain.Mensajeria.Agregados;

/// <summary>
/// Agregado raíz que representa un hilo de consulta contextual entre un postulante/becario
/// y la Fundación, vinculado obligatoriamente a una postulación o beca específica (RF-32).
/// </summary>
public sealed class Consulta : AggregateRoot
{
    public const int LongitudMaximaAsunto = 200;
    public const int LongitudMaximaMensajePorDefecto = 2000;
    public const int LongitudMaximaRolRemitente = 40;
    public const int LongitudMaximaNotaInternaCierre = 500;

    private readonly List<MensajeConsulta> _mensajes = [];

    private Consulta()
    {
    }

    private Consulta(
        Guid id,
        Guid usuarioSolicitanteId,
        TipoReferenciaConsulta tipoReferencia,
        Guid referenciaId,
        Guid programaId,
        string asunto,
        DateTimeOffset ahoraUtc)
        : base(id, ahoraUtc, usuarioSolicitanteId)
    {
        UsuarioSolicitanteId = usuarioSolicitanteId;
        TipoReferencia = tipoReferencia;
        ReferenciaId = referenciaId;
        PostulacionId = tipoReferencia == TipoReferenciaConsulta.Postulacion ? referenciaId : null;
        BecaId = tipoReferencia == TipoReferenciaConsulta.Beca ? referenciaId : null;
        ProgramaId = programaId;
        Asunto = asunto;
        Estado = EstadoConsulta.Abierta;
        CoordinadorAsignadoId = null;
        FechaUltimoMensaje = ahoraUtc.ToUniversalTime();
    }

    public Guid UsuarioSolicitanteId { get; private set; }

    public TipoReferenciaConsulta TipoReferencia { get; private set; }

    public Guid ReferenciaId { get; private set; }

    public Guid? PostulacionId { get; private set; }

    public Guid? BecaId { get; private set; }

    public Guid ProgramaId { get; private set; }

    public string Asunto { get; private set; } = string.Empty;

    public EstadoConsulta Estado { get; private set; }

    public Guid? CoordinadorAsignadoId { get; private set; }

    public DateTimeOffset FechaUltimoMensaje { get; private set; }

    public Guid? UsuarioCierreId { get; private set; }

    public DateTimeOffset? FechaCierreUtc { get; private set; }

    public string? NotaInternaCierre { get; private set; }

    public IReadOnlyCollection<MensajeConsulta> Mensajes => _mensajes.AsReadOnly();

    public static Consulta Crear(
        Guid usuarioSolicitanteId,
        string rolRemitente,
        TipoReferenciaConsulta tipoReferencia,
        Guid referenciaId,
        Guid programaId,
        string asunto,
        string mensajeInicial,
        int longitudMaximaMensaje,
        DateTimeOffset ahoraUtc)
    {
        if (usuarioSolicitanteId == Guid.Empty)
        {
            throw new MensajeConsultaInvalidoException("El identificador del usuario solicitante es obligatorio.");
        }

        if (!Enum.IsDefined(tipoReferencia))
        {
            throw new MensajeConsultaInvalidoException("El tipo de referencia de la consulta no es válido.");
        }

        if (referenciaId == Guid.Empty)
        {
            throw new MensajeConsultaInvalidoException("El identificador de la postulación o beca es obligatorio.");
        }

        if (programaId == Guid.Empty)
        {
            throw new MensajeConsultaInvalidoException("El identificador del programa es obligatorio.");
        }

        if (ahoraUtc == default)
        {
            throw new MensajeConsultaInvalidoException("La fecha de creación es obligatoria.");
        }

        var asuntoNormalizado = asunto?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(asuntoNormalizado))
        {
            throw new MensajeConsultaInvalidoException("El asunto de la consulta no puede estar vacío.");
        }

        if (asuntoNormalizado.Length > LongitudMaximaAsunto)
        {
            throw new MensajeConsultaInvalidoException(
                $"El asunto de la consulta no puede superar {LongitudMaximaAsunto} caracteres.");
        }

        var consulta = new Consulta(
            UuidV7.Nuevo(ahoraUtc),
            usuarioSolicitanteId,
            tipoReferencia,
            referenciaId,
            programaId,
            asuntoNormalizado,
            ahoraUtc);

        var primerMensaje = MensajeConsulta.Crear(
            consulta.Id,
            usuarioSolicitanteId,
            rolRemitente,
            mensajeInicial,
            longitudMaximaMensaje,
            ahoraUtc);

        consulta._mensajes.Add(primerMensaje);
        consulta.FechaUltimoMensaje = primerMensaje.FechaEnvio;

        consulta.RegistrarEventoDominio(new ConsultaCreadaEvento(
            consulta.Id,
            consulta.UsuarioSolicitanteId,
            consulta.TipoReferencia,
            consulta.ReferenciaId,
            consulta.ProgramaId,
            primerMensaje.Id,
            equipoConectadoEnHilo: false,
            consulta.Version,
            primerMensaje.FechaEnvio));

        return consulta;
    }

    public void ValidarTitularidad(Guid usuarioId)
    {
        if (usuarioId == Guid.Empty || usuarioId != UsuarioSolicitanteId)
        {
            throw new AccesoConsultaDenegadoException(
                "Solo el titular del expediente puede acceder a esta consulta.");
        }
    }

    public MensajeConsulta AgregarMensajeSolicitante(
        Guid usuarioSolicitanteId,
        string rolRemitente,
        string contenido,
        int longitudMaximaMensaje,
        DateTimeOffset ahoraUtc)
    {
        ValidarTitularidad(usuarioSolicitanteId);

        if (Estado == EstadoConsulta.Cerrada)
        {
            throw new ConsultaCerradaException(Id);
        }

        var mensaje = MensajeConsulta.Crear(
            Id,
            usuarioSolicitanteId,
            rolRemitente,
            contenido,
            longitudMaximaMensaje,
            ahoraUtc);

        var estadoAnterior = Estado;
        if (Estado == EstadoConsulta.Respondida)
        {
            Estado = EstadoConsulta.Abierta;
        }

        _mensajes.Add(mensaje);
        FechaUltimoMensaje = mensaje.FechaEnvio;
        ActualizarAuditoria(usuarioSolicitanteId, ahoraUtc);

        RegistrarEventoDominio(new MensajeConsultaEnviadoEvento(
            Id,
            mensaje.Id,
            usuarioSolicitanteId,
            mensaje.RolRemitente,
            TipoReferencia,
            ReferenciaId,
            ProgramaId,
            estadoAnterior,
            Estado,
            equipoConectadoEnHilo: false,
            Version,
            mensaje.FechaEnvio));

        return mensaje;
    }

    /// <summary>
    /// Registra una respuesta del equipo de la Fundación, transicionando a RESPONDIDA y asignando el coordinador si estaba vacío (RF-32).
    /// </summary>
    public MensajeConsulta RegistrarRespuestaEquipo(
        Guid usuarioEquipoId,
        string rolEquipo,
        string contenido,
        int longitudMaximaMensaje,
        DateTimeOffset ahoraUtc)
    {
        if (Estado == EstadoConsulta.Cerrada)
        {
            throw new ConsultaCerradaException(Id);
        }

        var mensaje = MensajeConsulta.Crear(
            Id,
            usuarioEquipoId,
            rolEquipo,
            contenido,
            longitudMaximaMensaje,
            ahoraUtc);

        var estadoAnterior = Estado;
        Estado = EstadoConsulta.Respondida;
        CoordinadorAsignadoId ??= usuarioEquipoId;

        _mensajes.Add(mensaje);
        FechaUltimoMensaje = mensaje.FechaEnvio;
        ActualizarAuditoria(usuarioEquipoId, ahoraUtc);

        RegistrarEventoDominio(new MensajeConsultaEnviadoEvento(
            Id,
            mensaje.Id,
            usuarioEquipoId,
            mensaje.RolRemitente,
            TipoReferencia,
            ReferenciaId,
            ProgramaId,
            estadoAnterior,
            Estado,
            equipoConectadoEnHilo: true,
            Version,
            mensaje.FechaEnvio));

        return mensaje;
    }

    /// <summary>
    /// Cierra definitivamente la consulta en modo solo lectura registrando metadatos inmutables y nota interna opcional (RF-32 / DDD V7 Tabla 3.3).
    /// </summary>
    public void Cerrar(Guid actorId, DateTimeOffset ahoraUtc, string? notaInterna = null)
    {
        if (actorId == Guid.Empty)
        {
            throw new MensajeConsultaInvalidoException("El identificador del actor es obligatorio.");
        }

        if (ahoraUtc == default)
        {
            throw new MensajeConsultaInvalidoException("La fecha de cierre es obligatoria.");
        }

        if (Estado == EstadoConsulta.Cerrada)
        {
            throw new ConsultaCerradaException(Id);
        }

        string? notaNormalizada = null;
        if (!string.IsNullOrWhiteSpace(notaInterna))
        {
            notaNormalizada = notaInterna.Trim();
            if (notaNormalizada.Length > LongitudMaximaNotaInternaCierre)
            {
                throw new MensajeConsultaInvalidoException(
                    $"La nota interna de cierre no puede superar {LongitudMaximaNotaInternaCierre} caracteres.");
            }
        }

        var estadoAnterior = Estado;
        var fechaCierreUtc = ahoraUtc.ToUniversalTime();

        Estado = EstadoConsulta.Cerrada;
        UsuarioCierreId = actorId;
        FechaCierreUtc = fechaCierreUtc;
        NotaInternaCierre = notaNormalizada;
        ActualizarAuditoria(actorId, fechaCierreUtc);

        RegistrarEventoDominio(new ConsultaCerradaEvento(
            Id,
            UsuarioSolicitanteId,
            actorId,
            TipoReferencia,
            ReferenciaId,
            ProgramaId,
            estadoAnterior,
            tieneNotaInterna: notaNormalizada is not null,
            Version,
            fechaCierreUtc));
    }
}
