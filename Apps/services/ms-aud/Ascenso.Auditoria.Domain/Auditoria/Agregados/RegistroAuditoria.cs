using Ascenso.Auditoria.Domain.Auditoria.Enums;
using Ascenso.Auditoria.Domain.Auditoria.ObjetosValor;
using Ascenso.Auditoria.Domain.Auditoria.Servicios;
using Ascenso.Auditoria.Domain.Comun;

namespace Ascenso.Auditoria.Domain.Auditoria.Agregados;

/// <summary>
/// Eslabón inmutable de la bitácora de decisiones (RF-35, HU-35A, RN-AUD-01).
/// Solo puede crearse mediante <see cref="Registrar"/>; no expone ninguna
/// operación de modificación ni de borrado.
/// </summary>
public sealed class RegistroAuditoria : EntidadInmutable
{
    // Constructor requerido por los adaptadores de persistencia.
    private RegistroAuditoria()
    {
    }

    private RegistroAuditoria(
        Guid id,
        DateTimeOffset fechaCreacion,
        long secuencia,
        DatosDecisionAuditada datos,
        string hashAnterior,
        string hashRegistro)
        : base(id, fechaCreacion, datos.UsuarioAutorId, datos.CorrelacionId)
    {
        Secuencia = secuencia;
        EventoOrigenId = datos.EventoOrigenId;
        MicroservicioOrigen = datos.MicroservicioOrigen;
        FechaHoraExacta = datos.FechaHoraExacta;
        RolAutor = datos.RolAutor;
        NombreAutor = datos.NombreAutor;
        TipoAccion = datos.TipoAccion;
        EntidadAfectada = datos.EntidadAfectada;
        IdEntidadAfectada = datos.IdEntidadAfectada;
        EstadoAnterior = datos.EstadoAnterior;
        EstadoNuevo = datos.EstadoNuevo;
        MotivoJustificado = datos.MotivoJustificado;
        PostulanteEstudianteId = datos.PostulanteEstudianteId;
        BecaId = datos.BecaId;
        ProgramaBecaId = datos.ProgramaBecaId;
        OperacionCriticaConOtp = datos.OperacionCriticaConOtp;
        HashAnterior = hashAnterior;
        HashRegistro = hashRegistro;
    }

    public long Secuencia { get; }

    public Guid EventoOrigenId { get; }

    public string MicroservicioOrigen { get; } = string.Empty;

    public DateTimeOffset FechaHoraExacta { get; }

    public string RolAutor { get; } = string.Empty;

    public string NombreAutor { get; } = string.Empty;

    public TipoAccionAuditoria TipoAccion { get; }

    public string EntidadAfectada { get; } = string.Empty;

    public Guid IdEntidadAfectada { get; }

    public string? EstadoAnterior { get; }

    public string EstadoNuevo { get; } = string.Empty;

    public string MotivoJustificado { get; } = string.Empty;

    public Guid? PostulanteEstudianteId { get; }

    public Guid? BecaId { get; }

    public Guid? ProgramaBecaId { get; }

    public bool OperacionCriticaConOtp { get; }

    public string HashAnterior { get; } = string.Empty;

    public string HashRegistro { get; } = string.Empty;

    /// <summary>
    /// Crea el siguiente eslabón de la cadena. Si no existe un eslabón previo,
    /// la secuencia es 1 y el hash anterior es el génesis de 64 ceros.
    /// </summary>
    public static RegistroAuditoria Registrar(
        DatosDecisionAuditada datos,
        RegistroAuditoria? ultimoEslabon,
        DateTimeOffset fechaRegistro)
    {
        ArgumentNullException.ThrowIfNull(datos);

        var secuencia = ultimoEslabon is null ? 1 : ultimoEslabon.Secuencia + 1;
        var hashAnterior = ultimoEslabon?.HashRegistro ?? CalculadoraHashAuditoria.HashGenesis;
        var hashRegistro = CalculadoraHashAuditoria.Calcular(secuencia, datos, hashAnterior);

        return new RegistroAuditoria(
            UuidV7.Nuevo(fechaRegistro),
            fechaRegistro,
            secuencia,
            datos,
            hashAnterior,
            hashRegistro);
    }

    /// <summary>
    /// Reconstruye los datos de la decisión para recalcular el hash al verificar la cadena.
    /// </summary>
    public DatosDecisionAuditada ADatosDecision()
        => new(
            EventoOrigenId,
            CorrelacionId,
            MicroservicioOrigen,
            FechaHoraExacta,
            UsuarioAutorId,
            RolAutor,
            NombreAutor,
            TipoAccion,
            EntidadAfectada,
            IdEntidadAfectada,
            EstadoAnterior,
            EstadoNuevo,
            MotivoJustificado,
            PostulanteEstudianteId,
            BecaId,
            ProgramaBecaId,
            OperacionCriticaConOtp);

    /// <summary>
    /// Indica si el hash almacenado coincide con el contenido del registro.
    /// </summary>
    public bool TieneHashIntegro()
        => string.Equals(
            HashRegistro,
            CalculadoraHashAuditoria.Calcular(Secuencia, ADatosDecision(), HashAnterior),
            StringComparison.Ordinal);
}
