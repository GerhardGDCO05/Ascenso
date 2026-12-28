using Ascenso.Becas.Application.Comun;
using Ascenso.Becas.Domain.Comun;
using Ascenso.Becas.Domain.Otorgamiento.Agregados;
using Ascenso.Becas.Domain.Otorgamiento.Eventos;
using Ascenso.Becas.Domain.Otorgamiento.ValueObjects;
using Ascenso.Contratos.Auditoria;

namespace Ascenso.Becas.Application.IntegracionEventos;

/// <summary>
/// Construye los sobres de auditoría y reportería hacia <c>MS-AUD</c> garantizando
/// campos obligatorios no vacíos tanto en peticiones HTTP como en jobs de fondo.
/// </summary>
internal static class FabricaEventosAuditoria
{
    public const string RolSistema = "SISTEMA";
    public const string NombreSistema = "Sistema MS-BEC";
    private const int LongitudMaximaMotivo = 2000;

    public static Ascenso.Contratos.Auditoria.EventoIntegracion<DecisionAuditable> CrearDecision(
        string tipoAccion,
        string entidadAfectada,
        Guid idEntidadAfectada,
        string? estadoAnterior,
        string estadoNuevo,
        string motivoJustificado,
        Guid becaId,
        Guid programaBecaId,
        Guid postulanteEstudianteId,
        ContextoOperacion contexto,
        int aggregateVersion,
        string? rolAutor,
        string? nombreAutor,
        string rolPorDefecto,
        string nombrePorDefecto,
        Guid? eventId = null)
    {
        ArgumentNullException.ThrowIfNull(contexto);

        var esSistema = contexto.UsuarioAutorId == IdentidadSistema.UsuarioId;
        var rol = Normalizar(rolAutor) ?? (esSistema ? RolSistema : rolPorDefecto);
        var nombre = Normalizar(nombreAutor) ?? (esSistema ? NombreSistema : nombrePorDefecto);
        var motivo = NormalizarMotivo(motivoJustificado);

        return new Ascenso.Contratos.Auditoria.EventoIntegracion<DecisionAuditable>
        {
            EventId = eventId ?? UuidV7.Nuevo(contexto.Fecha),
            OccurredAt = contexto.Fecha,
            CorrelationId = contexto.CorrelacionId,
            Producer = MapeadorEventosIntegracion.Productor,
            AggregateId = becaId,
            AggregateVersion = aggregateVersion,
            Payload = new DecisionAuditable
            {
                TipoAccion = tipoAccion,
                FechaHoraDecision = contexto.Fecha,
                UsuarioAutorId = contexto.UsuarioAutorId,
                RolAutor = rol,
                NombreAutor = nombre,
                EntidadAfectada = entidadAfectada,
                IdEntidadAfectada = idEntidadAfectada,
                EstadoAnterior = estadoAnterior,
                EstadoNuevo = estadoNuevo,
                MotivoJustificado = motivo,
                PostulanteEstudianteId = postulanteEstudianteId,
                BecaId = becaId,
                ProgramaBecaId = programaBecaId,
                OperacionCriticaConOtp = contexto.AutorizacionOtpId.HasValue
            }
        };
    }

    public static Ascenso.Contratos.Auditoria.EventoIntegracion<HechoReportable> CrearBecaActivada(
        Guid becaId,
        Guid programaBecaId,
        Guid periodoAcademicoId,
        Guid postulanteEstudianteId,
        ContextoOperacion contexto,
        int aggregateVersion,
        Guid? eventId = null)
    {
        ArgumentNullException.ThrowIfNull(contexto);

        return new Ascenso.Contratos.Auditoria.EventoIntegracion<HechoReportable>
        {
            EventId = eventId ?? UuidV7.Nuevo(contexto.Fecha),
            OccurredAt = contexto.Fecha,
            CorrelationId = contexto.CorrelacionId,
            Producer = MapeadorEventosIntegracion.Productor,
            AggregateId = becaId,
            AggregateVersion = aggregateVersion,
            Payload = new HechoReportable(
                TipoHecho: "BECA_ACTIVADA",
                ProgramaBecaId: programaBecaId,
                PeriodoAcademicoId: periodoAcademicoId,
                UniversidadAliadaId: null,
                CarreraId: null,
                PostulanteEstudianteId: postulanteEstudianteId,
                BecaId: becaId,
                Monto: null,
                Moneda: null)
        };
    }

    public static Ascenso.Contratos.Auditoria.EventoIntegracion<HechoReportable>
        CrearHechoReportable(
            string tipoHecho,
            Guid programaBecaId,
            Guid periodoAcademicoId,
            Guid becaId,
            Guid? postulanteEstudianteId,
            ContextoOperacion contexto,
            int aggregateVersion,
            Guid eventId,
            decimal? promedioAcademico = null,
            decimal? monto = null,
            string? moneda = null)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        if (eventId == Guid.Empty)
            throw new ArgumentException("El eventId de auditoría es obligatorio.", nameof(eventId));
        if (string.IsNullOrWhiteSpace(tipoHecho))
            throw new ArgumentException("El tipo de hecho es obligatorio.", nameof(tipoHecho));

        return new Ascenso.Contratos.Auditoria.EventoIntegracion<HechoReportable>
        {
            EventId = eventId,
            OccurredAt = contexto.Fecha,
            CorrelationId = contexto.CorrelacionId,
            Producer = MapeadorEventosIntegracion.Productor,
            AggregateId = becaId,
            AggregateVersion = aggregateVersion,
            Payload = new HechoReportable(
                tipoHecho.Trim().ToUpperInvariant(), programaBecaId,
                periodoAcademicoId, null, null, postulanteEstudianteId,
                becaId, monto, moneda, PromedioAcademico: promedioAcademico)
        };
    }

    public static Ascenso.Contratos.Auditoria.EventoIntegracion<HechoReportable>
        CrearFinalizacionPorRevocacion(Beca beca, ContextoOperacion contexto)
    {
        var revocacion = beca.EventosDominio.OfType<BecaRevocadaDefinitivamenteEvento>().Single();
        return CrearHechoReportable("BECA_FINALIZADA", revocacion.ProgramaBecaId,
            revocacion.PeriodoAcademicoId, beca.Id, null, contexto, beca.Version, revocacion.EventId);
    }

    private static string? Normalizar(string? valor)
        => string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();

    private static string NormalizarMotivo(string motivo)
    {
        var limpio = string.IsNullOrWhiteSpace(motivo)
            ? "Decisión registrada en MS-BEC"
            : motivo.Trim();

        return limpio.Length <= LongitudMaximaMotivo
            ? limpio
            : limpio[..LongitudMaximaMotivo];
    }
}
