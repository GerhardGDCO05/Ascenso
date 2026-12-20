using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Mensajeria.Agregados;

namespace Ascenso.Plataforma.Domain.Mensajeria.Entidades;

/// <summary>
/// Entidad hija inmutable que representa un mensaje dentro de una <see cref="Consulta"/> (RF-32).
/// No expone operaciones de edición ni eliminación.
/// </summary>
public sealed class MensajeConsulta : IEquatable<MensajeConsulta>
{
    private MensajeConsulta()
    {
    }

    private MensajeConsulta(
        Guid id,
        Guid consultaId,
        Guid usuarioRemitenteId,
        string rolRemitente,
        string contenido,
        DateTimeOffset fechaEnvioUtc)
    {
        Id = id;
        ConsultaId = consultaId;
        UsuarioRemitenteId = usuarioRemitenteId;
        RolRemitente = rolRemitente;
        Contenido = contenido;
        Leido = false;
        FechaEnvio = fechaEnvioUtc.ToUniversalTime();
        FechaLectura = null;
    }

    public Guid Id { get; private set; }

    public Guid ConsultaId { get; private set; }

    public Guid UsuarioRemitenteId { get; private set; }

    public string RolRemitente { get; private set; } = string.Empty;

    public string Contenido { get; private set; } = string.Empty;

    public bool Leido { get; private set; }

    public DateTimeOffset FechaEnvio { get; private set; }

    public DateTimeOffset? FechaLectura { get; private set; }

    internal static MensajeConsulta Crear(
        Guid consultaId,
        Guid usuarioRemitenteId,
        string rolRemitente,
        string contenido,
        int longitudMaximaMensaje,
        DateTimeOffset fechaEnvioUtc)
    {
        if (consultaId == Guid.Empty)
        {
            throw new MensajeConsultaInvalidoException("El identificador de la consulta es obligatorio.");
        }

        if (usuarioRemitenteId == Guid.Empty)
        {
            throw new MensajeConsultaInvalidoException("El identificador del remitente es obligatorio.");
        }

        if (fechaEnvioUtc == default)
        {
            throw new MensajeConsultaInvalidoException("La fecha de envío es obligatoria.");
        }

        if (longitudMaximaMensaje <= 0)
        {
            throw new MensajeConsultaInvalidoException("La longitud máxima del mensaje debe ser mayor que cero.");
        }

        var rolNormalizado = rolRemitente?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(rolNormalizado) || rolNormalizado.Length > Consulta.LongitudMaximaRolRemitente)
        {
            throw new MensajeConsultaInvalidoException(
                $"El rol del remitente es obligatorio y no puede superar {Consulta.LongitudMaximaRolRemitente} caracteres.");
        }

        var contenidoNormalizado = contenido?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(contenidoNormalizado))
        {
            throw new MensajeConsultaInvalidoException("El contenido del mensaje no puede estar vacío.");
        }

        if (contenidoNormalizado.Length > longitudMaximaMensaje)
        {
            throw new MensajeConsultaInvalidoException(
                $"El contenido del mensaje no puede superar {longitudMaximaMensaje} caracteres.");
        }

        return new MensajeConsulta(
            UuidV7.Nuevo(fechaEnvioUtc),
            consultaId,
            usuarioRemitenteId,
            rolNormalizado.ToUpperInvariant(),
            contenidoNormalizado,
            fechaEnvioUtc);
    }

    public bool Equals(MensajeConsulta? other)
    {
        if (other is null)
        {
            return false;
        }

        return ReferenceEquals(this, other) || Id == other.Id;
    }

    public override bool Equals(object? obj)
        => obj is MensajeConsulta other && Equals(other);

    public override int GetHashCode()
        => Id.GetHashCode();

    public static bool operator ==(MensajeConsulta? izquierda, MensajeConsulta? derecha)
        => Equals(izquierda, derecha);

    public static bool operator !=(MensajeConsulta? izquierda, MensajeConsulta? derecha)
        => !Equals(izquierda, derecha);
}
