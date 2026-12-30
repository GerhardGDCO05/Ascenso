using Ascenso.Becas.Domain.Comun;
using Ascenso.Becas.Domain.Enums;
using Ascenso.Becas.Domain.Excepciones;
using Ascenso.Becas.Domain.Otorgamiento.Datos;
using Ascenso.Becas.Domain.Otorgamiento.Entidades;
using Ascenso.Becas.Domain.Otorgamiento.Eventos;
using Ascenso.Becas.Domain.Otorgamiento.Servicios;
using Ascenso.Becas.Domain.Otorgamiento.ValueObjects;
using Ascenso.Becas.Domain.Transiciones;
using Ascenso.Becas.Domain.ValueObjects;

namespace Ascenso.Becas.Domain.Otorgamiento.Agregados;

/// <summary>
/// Raíz del agregado de otorgamiento. Concentra las transiciones de la beca,
/// de su oferta y de su compromiso firmado.
/// </summary>
public sealed class Beca : AggregateRoot
{
    public const int DiasVigenciaOferta = 15;
    private const int LongitudMinimaJustificacion = 10;
    private const string JustificacionRechazoOferta = "Oferta rechazada por el postulante.";
    private const string JustificacionExpiracionOferta = "Expiración automática de la oferta de beca.";

    private readonly List<HistorialEstadoBeca> _historial = [];
    private readonly List<SuspensionDesembolso> _suspensiones = [];

    private Beca()
    {
    }

    private Beca(Guid id, ContextoOperacion contexto)
        : base(id, contexto.Fecha, contexto.UsuarioAutorId)
    {
    }

    public Guid CadenaBecaId { get; private set; }

    public Guid? BecaAnteriorId { get; private set; }

    public string CodigoBeca { get; private set; } = string.Empty;

    public Guid PostulanteEstudianteId { get; private set; }

    public string NumeroDocumentoEstudiante { get; private set; } = string.Empty;

    public Guid PostulacionOrigenId { get; private set; }

    public Guid ProgramaBecaId { get; private set; }

    public Guid? UniversidadAliadaId { get; private set; }

    public Guid? CarreraId { get; private set; }

    public string? NombreProgramaSnapshot { get; private set; }

    public Guid ConvocatoriaOrigenId { get; private set; }

    public Guid PeriodoOtorgamientoId { get; private set; }

    public Guid PeriodoVigenteActualId { get; private set; }

    public int PeriodosCursados { get; private set; }

    public int DuracionTotalPeriodos { get; private set; }

    public PoliticaCobertura CoberturaAplicada { get; private set; } = null!;

    public Guid CostoMatriculaReferenciaSnapshotId { get; private set; }

    public decimal MontoComprometidoPeriodoActual { get; private set; }

    public decimal MontoDesembolsadoPeriodoActual { get; private set; }

    public EstadoBeca Estado { get; private set; }

    public TipoCierreBeca? TipoCierre { get; private set; }

    public bool PermiteAcumulacion { get; private set; }

    public bool RequiereCompromisoFirmado { get; private set; }

    public bool CompromisoFirmadoAprobado { get; private set; }

    public bool HabilitadaParaDesembolso { get; private set; }

    public bool TieneRenovacionEnCurso { get; private set; }

    public DateOnly FechaOtorgamiento { get; private set; }

    public DateOnly? FechaActivacion { get; private set; }

    public DateOnly? FechaConclusionORevocacion { get; private set; }

    public OfertaBeca? Oferta { get; private set; }

    public CondicionesPermanencia? CondicionesPermanenciaSnapshot { get; private set; }

    public CompromisoBecario? Compromiso { get; private set; }

    public IReadOnlyCollection<HistorialEstadoBeca> Historial => _historial.AsReadOnly();

    public IReadOnlyCollection<SuspensionDesembolso> Suspensiones => _suspensiones.AsReadOnly();

    public static Beca CrearOtorgada(
        DatosCreacionBeca datos,
        ContextoOperacion contexto,
        Guid? id = null)
    {
        ArgumentNullException.ThrowIfNull(datos);
        ArgumentNullException.ThrowIfNull(contexto);
        ValidarDatosCreacion(datos);

        var becaId = id ?? UuidV7.Nuevo();
        if (!UuidV7.EsVersion7(becaId))
        {
            throw new ArgumentException("El identificador de la beca debe ser UUIDv7.", nameof(id));
        }

        var beca = new Beca(becaId, contexto)
        {
            CadenaBecaId = becaId,
            BecaAnteriorId = null,
            CodigoBeca = datos.CodigoBeca.Trim(),
            PostulanteEstudianteId = datos.PostulanteEstudianteId,
            NumeroDocumentoEstudiante = datos.NumeroDocumentoEstudiante.Trim(),
            PostulacionOrigenId = datos.PostulacionOrigenId,
            ProgramaBecaId = datos.ProgramaBecaId,
            UniversidadAliadaId = datos.UniversidadAliadaId,
            CarreraId = datos.CarreraId,
            NombreProgramaSnapshot = datos.NombreProgramaSnapshot?.Trim(),
            ConvocatoriaOrigenId = datos.ConvocatoriaOrigenId,
            PeriodoOtorgamientoId = datos.PeriodoOtorgamientoId,
            PeriodoVigenteActualId = datos.PeriodoOtorgamientoId,
            PeriodosCursados = 0,
            DuracionTotalPeriodos = datos.DuracionTotalPeriodos,
            CoberturaAplicada = datos.CoberturaAplicada,
            CostoMatriculaReferenciaSnapshotId = datos.CostoMatriculaReferenciaSnapshotId,
            MontoComprometidoPeriodoActual = datos.MontoComprometidoPeriodoActual,
            MontoDesembolsadoPeriodoActual = 0m,
            Estado = EstadoBeca.Otorgada,
            TipoCierre = null,
            PermiteAcumulacion = datos.PermiteAcumulacion,
            RequiereCompromisoFirmado = datos.RequiereCompromisoFirmado,
            CompromisoFirmadoAprobado = false,
            HabilitadaParaDesembolso = false,
            TieneRenovacionEnCurso = false,
            FechaOtorgamiento = DateOnly.FromDateTime(contexto.Fecha.UtcDateTime),
            FechaActivacion = null,
            FechaConclusionORevocacion = null
        };

        if (datos.RequiereCompromisoFirmado)
        {
            if (string.IsNullOrWhiteSpace(datos.UrlPlantillaCompromiso))
            {
                throw new ArgumentException(
                    "La plantilla del compromiso es obligatoria cuando el programa exige compromiso firmado.",
                    nameof(datos));
            }

            beca.Compromiso = CompromisoBecario.Crear(
                becaId,
                datos.UrlPlantillaCompromiso,
                contexto);
        }

        beca.RegistrarHistorialBeca(
            estadoAnterior: null,
            estadoNuevo: EstadoBeca.Otorgada,
            motivo: "Creación de la beca en estado OTORGADA",
            contexto,
            estadoTerminalIrreversible: false);

        return beca;
    }

    public OfertaBeca EmitirOferta(
        DatosOfertaBeca datos,
        ContextoOperacion contexto,
        Guid? ofertaId = null)
    {
        ArgumentNullException.ThrowIfNull(datos);
        ArgumentNullException.ThrowIfNull(contexto);

        if (Estado != EstadoBeca.Otorgada)
        {
            throw new InvalidOperationException("Solo una beca en estado OTORGADA puede emitir una oferta.");
        }

        if (Oferta is not null)
        {
            throw new InvalidOperationException("La beca ya tiene una oferta emitida.");
        }

        if (datos.PostulacionId != PostulacionOrigenId)
        {
            throw new ArgumentException(
                "La postulación de la oferta debe coincidir con la postulación de origen de la beca.",
                nameof(datos));
        }

        if (datos.DuracionPeriodos != DuracionTotalPeriodos)
        {
            throw new ArgumentException(
                "La duración de la oferta debe coincidir con la duración total de la beca.",
                nameof(datos));
        }

        var oferta = OfertaBeca.Crear(
            Id,
            datos,
            contexto,
            contexto.Fecha.AddDays(DiasVigenciaOferta),
            ofertaId);

        Oferta = oferta;
        CondicionesPermanenciaSnapshot = datos.CondicionesSnapshot;
        ActualizarAuditoria(contexto.UsuarioAutorId, contexto.Fecha);
        RegistrarHistorialOferta(
            estadoAnterior: null,
            estadoNuevo: EstadoOferta.PendienteRespuesta,
            motivo: "Emisión de la oferta de beca",
            contexto,
            estadoTerminalIrreversible: false);

        RegistrarEventoDominio(new OfertaBecaEmitidaEvento(
            Id,
            oferta.Id,
            oferta.PostulacionId,
            ProgramaBecaId,
            PeriodoVigenteActualId,
            oferta.FechaVencimientoAceptacion,
            contexto.CorrelacionId,
            contexto.Fecha));

        return oferta;
    }

    public void AceptarOferta(
        Guid ofertaId,
        ContextoOperacion contexto,
        Guid? autorizacionOtpAceptacionId = null)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        var oferta = ObtenerOferta(ofertaId);

        ValidarAceptacionOferta(ofertaId, contexto, autorizacionOtpAceptacionId);

        var estadoAnteriorBeca = Estado;
        var estadoAnteriorOferta = oferta.Estado;
        var contextoConOtp = autorizacionOtpAceptacionId is null
            ? contexto
            : ContextoConOtp(contexto, autorizacionOtpAceptacionId.Value);

        oferta.Aceptar(contextoConOtp, autorizacionOtpAceptacionId);

        Estado = EstadoBeca.Activa;
        FechaActivacion = DateOnly.FromDateTime(contexto.Fecha.UtcDateTime);
        HabilitadaParaDesembolso = !RequiereCompromisoFirmado || CompromisoFirmadoAprobado;
        ActualizarAuditoria(contexto.UsuarioAutorId, contexto.Fecha);

        RegistrarHistorialOferta(
            estadoAnteriorOferta,
            oferta.Estado,
            "Aceptación de la oferta",
            contextoConOtp,
            estadoTerminalIrreversible: true);
        RegistrarHistorialBeca(
            estadoAnteriorBeca,
            Estado,
            "Activación de la beca",
            contextoConOtp,
            estadoTerminalIrreversible: false);

        RegistrarEventoDominio(new BecaActivadaEvento(
            Id,
            oferta.Id,
            oferta.PostulacionId,
            ProgramaBecaId,
            PeriodoVigenteActualId,
            contexto.CorrelacionId,
            contexto.Fecha,
            PostulanteEstudianteId));
    }

    public void ValidarAceptacionOferta(Guid ofertaId, ContextoOperacion contexto,
        Guid? autorizacionOtpAceptacionId = null)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        var oferta = ObtenerOferta(ofertaId);

        TransicionesBeca.Tabla.Validar(Estado, EstadoBeca.Activa);
        TransicionesOfertaBeca.Tabla.Validar(oferta.Estado, EstadoOferta.Aceptada);
        var contextoConOtp = autorizacionOtpAceptacionId is null
            ? contexto
            : ContextoConOtp(contexto, autorizacionOtpAceptacionId.Value);
        oferta.ValidarAceptacion(contextoConOtp, autorizacionOtpAceptacionId);
    }

    public void RechazarOferta(Guid ofertaId, ContextoOperacion contexto)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        var oferta = ObtenerOferta(ofertaId);

        ValidarCierrePorOferta(EstadoOferta.RechazadaPorPostulante);

        var estadoAnteriorBeca = Estado;
        var estadoAnteriorOferta = oferta.Estado;

        oferta.Rechazar(contexto.Justificacion, contexto);
        CerrarPorOferta(TipoCierreBeca.OfertaRechazada, contexto);

        RegistrarHistorialOferta(
            estadoAnteriorOferta,
            oferta.Estado,
            "Rechazo de la oferta por el postulante",
            contexto,
            estadoTerminalIrreversible: true);
        RegistrarHistorialBeca(
            estadoAnteriorBeca,
            Estado,
            "Cierre de la beca por rechazo de la oferta",
            ContextoConJustificacion(contexto, JustificacionRechazoOferta),
            estadoTerminalIrreversible: true);

        RegistrarEventoDominio(new OfertaBecaRechazadaEvento(
            Id,
            oferta.Id,
            oferta.PostulacionId,
            ProgramaBecaId,
            PeriodoVigenteActualId,
            contexto.CorrelacionId,
            contexto.Fecha));
    }

    public void AnularOferta(Guid ofertaId, ContextoOperacion contexto)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        var oferta = ObtenerOferta(ofertaId);

        ValidarCierrePorOferta(EstadoOferta.AnuladaPorCoordinacion);
        ExigirJustificacion(contexto, "anular la oferta de beca");

        var estadoAnteriorBeca = Estado;
        var estadoAnteriorOferta = oferta.Estado;
        var justificacion = contexto.Justificacion!;

        oferta.Anular(justificacion, contexto);
        CerrarPorOferta(TipoCierreBeca.OfertaAnulada, contexto);

        RegistrarHistorialOferta(
            estadoAnteriorOferta,
            oferta.Estado,
            "Anulación de la oferta por coordinación",
            contexto,
            estadoTerminalIrreversible: true);
        RegistrarHistorialBeca(
            estadoAnteriorBeca,
            Estado,
            "Cierre de la beca por anulación de la oferta",
            contexto,
            estadoTerminalIrreversible: true);

        RegistrarEventoDominio(new OfertaBecaAnuladaEvento(
            Id,
            oferta.Id,
            oferta.PostulacionId,
            ProgramaBecaId,
            PeriodoVigenteActualId,
            contexto.CorrelacionId,
            contexto.Fecha));
    }

    public void ExpirarOferta(Guid ofertaId, ContextoOperacion contexto)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        var oferta = ObtenerOferta(ofertaId);

        ValidarCierrePorOferta(EstadoOferta.Expirada);

        var estadoAnteriorBeca = Estado;
        var estadoAnteriorOferta = oferta.Estado;

        oferta.Expirar(contexto);
        CerrarPorOferta(TipoCierreBeca.OfertaExpirada, contexto);

        RegistrarHistorialOferta(
            estadoAnteriorOferta,
            oferta.Estado,
            "Expiración automática de la oferta",
            contexto,
            estadoTerminalIrreversible: true);
        RegistrarHistorialBeca(
            estadoAnteriorBeca,
            Estado,
            "Cierre de la beca por expiración de la oferta",
            ContextoConJustificacion(contexto, JustificacionExpiracionOferta),
            estadoTerminalIrreversible: true);

        RegistrarEventoDominio(new OfertaBecaExpiradaEvento(
            Id,
            oferta.Id,
            oferta.PostulacionId,
            ProgramaBecaId,
            PeriodoVigenteActualId,
            contexto.CorrelacionId,
            contexto.Fecha));
    }

    public SuspensionDesembolso Suspender(TipoSuspensionBeca tipo,
        string motivo, string requisitos, DateOnly fechaInicio,
        DateOnly? fechaRevision, bool esIndefinida, ContextoOperacion contexto)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        TransicionesBeca.Tabla.Validar(Estado, EstadoBeca.Suspendida);
        ExigirJustificacion(contexto, "suspender la beca");
        if (contexto.Justificacion!.Length > 2000)
            throw new ArgumentException("La justificación supera los 2000 caracteres.", nameof(contexto));
        if (_suspensiones.Any(item => item.Estado == EstadoSuspension.Vigente))
            throw new InvalidOperationException("La beca ya tiene una suspensión vigente.");

        // Validar la entidad hija antes de mutar el estado de la raíz.
        var suspension = SuspensionDesembolso.Crear(Id, tipo, motivo, requisitos,
            fechaInicio, fechaRevision, esIndefinida, contexto);

        var estadoAnterior = Estado;
        Estado = EstadoBeca.Suspendida;
        HabilitadaParaDesembolso = false;
        _suspensiones.Add(suspension);
        // El saldo pendiente se traslada a la bolsa suspendida en MS-PRG;
        // sigue comprometido para esta beca y no se libera.
        ActualizarAuditoria(contexto.UsuarioAutorId, contexto.Fecha);

        RegistrarHistorialBeca(
            estadoAnterior,
            Estado,
            "Suspensión de la beca",
            contexto,
            estadoTerminalIrreversible: false);
        RegistrarEventoDominio(new DesembolsosBecaSuspendidosEvento(
            Id, suspension.Id, ProgramaBecaId, PeriodoVigenteActualId,
            MontoComprometidoPeriodoActual, contexto.CorrelacionId, contexto.Fecha,
            tipo == TipoSuspensionBeca.PausaAplazamiento
                ? null : suspension.FechaRevisionProgramada));
        return suspension;
    }

    public SuspensionDesembolso Reactivar(ContextoOperacion contexto)
    {
        ArgumentNullException.ThrowIfNull(contexto);

        if (Estado != EstadoBeca.Suspendida)
        {
            throw new TransicionEstadoInvalidaException(Estado, EstadoBeca.Activa);
        }

        TransicionesBeca.Tabla.Validar(Estado, EstadoBeca.Activa);
        ExigirJustificacion(contexto, "reactivar la beca");
        if (contexto.Justificacion!.Length > 2000)
            throw new ArgumentException("La justificación supera los 2000 caracteres.", nameof(contexto));
        var suspension = _suspensiones.SingleOrDefault(item => item.Estado == EstadoSuspension.Vigente)
            ?? throw new InvalidOperationException("La beca suspendida no tiene una suspensión vigente.");
        if (suspension.TipoSuspension == TipoSuspensionBeca.PausaAplazamiento)
            throw new InvalidOperationException(
                "La reactivación tras una pausa exige reporte académico y evaluación de permanencia favorables.");

        suspension.Levantar(contexto);
        var estadoAnterior = Estado;
        Estado = EstadoBeca.Activa;
        HabilitadaParaDesembolso = !RequiereCompromisoFirmado || CompromisoFirmadoAprobado;
        ActualizarAuditoria(contexto.UsuarioAutorId, contexto.Fecha);

        RegistrarHistorialBeca(
            estadoAnterior,
            Estado,
            "Reactivación de la beca",
            contexto,
            estadoTerminalIrreversible: false);
        RegistrarEventoDominio(new DesembolsosBecaReanudadosEvento(
            Id, suspension.Id, ProgramaBecaId, PeriodoVigenteActualId,
            MontoComprometidoPeriodoActual, contexto.CorrelacionId, contexto.Fecha));
        return suspension;
    }

    public SuspensionDesembolso ReactivarTrasPausa(Guid suspensionId,
        Guid reporteAcademicoId, Guid evaluacionPermanenciaId,
        bool cumpleCondiciones, ContextoOperacion contexto)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        TransicionesBeca.Tabla.Validar(Estado, EstadoBeca.Activa);
        ExigirJustificacion(contexto, "reactivar la beca tras una pausa");
        if (suspensionId == Guid.Empty || reporteAcademicoId == Guid.Empty
            || evaluacionPermanenciaId == Guid.Empty || !cumpleCondiciones)
            throw new InvalidOperationException(
                "La pausa requiere un reporte nuevo y una evaluación académica favorable.");
        var suspension = _suspensiones.SingleOrDefault(item => item.Estado == EstadoSuspension.Vigente)
            ?? throw new InvalidOperationException("La beca no tiene una suspensión vigente.");
        if (suspension.Id != suspensionId
            || suspension.TipoSuspension != TipoSuspensionBeca.PausaAplazamiento)
            throw new InvalidOperationException("La suspensión vigente no corresponde a esta pausa.");

        suspension.Levantar(contexto);
        var estadoAnterior = Estado;
        Estado = EstadoBeca.Activa;
        HabilitadaParaDesembolso = !RequiereCompromisoFirmado || CompromisoFirmadoAprobado;
        ActualizarAuditoria(contexto.UsuarioAutorId, contexto.Fecha);
        RegistrarHistorialBeca(estadoAnterior, Estado, "Reactivación tras pausa",
            contexto, estadoTerminalIrreversible: false);
        RegistrarEventoDominio(new DesembolsosBecaReanudadosEvento(
            Id, suspension.Id, ProgramaBecaId, PeriodoVigenteActualId,
            MontoComprometidoPeriodoActual, contexto.CorrelacionId, contexto.Fecha));
        return suspension;
    }

    /// <summary>Las ofertas históricas reservaron la duración completa y las sucesoras solo el periodo.</summary>
    public decimal ObtenerSaldoReservaVigente()
        => Estado is EstadoBeca.Renovada or EstadoBeca.Concluida or EstadoBeca.Revocada
            ? 0m : Oferta is { } oferta
                ? (oferta.MontoReservadoInicial ?? oferta.MontoTotalEstimadoDuracion)
                    - MontoDesembolsadoPeriodoActual
                : MontoComprometidoPeriodoActual;

    public bool EsUltimoPeriodo() => PeriodosCursados + 1 >= DuracionTotalPeriodos;

    public void Renovar(ContextoOperacion contexto)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        TransicionesBeca.Tabla.Validar(Estado, EstadoBeca.Renovada);
        ExigirJustificacion(contexto, "renovar la beca");

        var estadoAnterior = Estado;
        Estado = EstadoBeca.Renovada;
        MontoComprometidoPeriodoActual = 0m;
        FechaConclusionORevocacion = DateOnly.FromDateTime(contexto.Fecha.UtcDateTime);
        HabilitadaParaDesembolso = false;
        TieneRenovacionEnCurso = false;
        ActualizarAuditoria(contexto.UsuarioAutorId, contexto.Fecha);

        RegistrarHistorialBeca(
            estadoAnterior,
            Estado,
            "Renovación de la beca",
            contexto,
            estadoTerminalIrreversible: true);
    }

    public Beca CrearSucesoraPorRenovacion(DatosBecaSucesora datos,
        ContextoOperacion contexto)
    {
        ArgumentNullException.ThrowIfNull(datos);
        ArgumentNullException.ThrowIfNull(contexto);
        if (Estado != EstadoBeca.Activa || !TieneRenovacionEnCurso
            || EsUltimoPeriodo())
            throw new InvalidOperationException(
                "La beca debe estar activa, en renovación y dentro de su duración.");
        if (datos.PeriodoSolicitadoId == Guid.Empty
            || datos.PeriodoSolicitadoId == PeriodoVigenteActualId
            || datos.CostoMatriculaReferenciaSnapshotId == Guid.Empty
            || datos.ReservaPresupuestoConfirmadaId == Guid.Empty
            || datos.MontoComprometidoPeriodo <= 0m
            || CalculadoraMontoOferta.Redondear(datos.MontoComprometidoPeriodo)
                != datos.MontoComprometidoPeriodo
            || datos.CoberturaAplicada is null
            || datos.CondicionesSnapshot is null
            || string.IsNullOrWhiteSpace(datos.CodigoBeca)
            || datos.CodigoBeca.Trim().Length > 20
            || string.IsNullOrWhiteSpace(datos.NombreProgramaSnapshot)
            || datos.NombreProgramaSnapshot.Trim().Length > 200
            || (datos.RequiereNuevaFirma && !datos.RequiereCompromisoFirmado))
            throw new ArgumentException("Los datos de la beca sucesora son inválidos.", nameof(datos));

        var debeFirmar = datos.RequiereCompromisoFirmado
            && (datos.RequiereNuevaFirma || !CompromisoFirmadoAprobado);
        if (debeFirmar && string.IsNullOrWhiteSpace(datos.UrlPlantillaCompromiso))
            throw new ArgumentException(
                "La nueva firma requiere una plantilla de compromiso.", nameof(datos));

        if (datos.BecaSucesoraId is Guid nueva && (nueva == Id || !UuidV7.EsVersion7(nueva)))
            throw new ArgumentException("La identidad de la sucesora es inválida.", nameof(datos));
        var sucesora = new Beca(datos.BecaSucesoraId ?? UuidV7.Nuevo(), contexto)
        {
            CadenaBecaId = CadenaBecaId,
            BecaAnteriorId = Id,
            CodigoBeca = datos.CodigoBeca.Trim(),
            PostulanteEstudianteId = PostulanteEstudianteId,
            NumeroDocumentoEstudiante = NumeroDocumentoEstudiante,
            PostulacionOrigenId = PostulacionOrigenId,
            ProgramaBecaId = ProgramaBecaId,
            UniversidadAliadaId = this.UniversidadAliadaId,
            CarreraId = this.CarreraId,
            NombreProgramaSnapshot = datos.NombreProgramaSnapshot.Trim(),
            ConvocatoriaOrigenId = ConvocatoriaOrigenId,
            PeriodoOtorgamientoId = datos.PeriodoSolicitadoId,
            PeriodoVigenteActualId = datos.PeriodoSolicitadoId,
            PeriodosCursados = PeriodosCursados + 1,
            DuracionTotalPeriodos = DuracionTotalPeriodos,
            CoberturaAplicada = new PoliticaCobertura(
                datos.CoberturaAplicada.Modalidad,
                datos.CoberturaAplicada.PorcentajeCobertura,
                datos.CoberturaAplicada.MontoFijoPeriodo,
                datos.CoberturaAplicada.Moneda),
            CostoMatriculaReferenciaSnapshotId = datos.CostoMatriculaReferenciaSnapshotId,
            MontoComprometidoPeriodoActual = datos.MontoComprometidoPeriodo,
            MontoDesembolsadoPeriodoActual = 0m,
            Estado = EstadoBeca.Activa,
            TipoCierre = null,
            PermiteAcumulacion = datos.PermiteAcumulacion,
            RequiereCompromisoFirmado = datos.RequiereCompromisoFirmado,
            CompromisoFirmadoAprobado = datos.RequiereCompromisoFirmado
                && !debeFirmar && CompromisoFirmadoAprobado,
            HabilitadaParaDesembolso = !debeFirmar,
            TieneRenovacionEnCurso = false,
            FechaOtorgamiento = DateOnly.FromDateTime(contexto.Fecha.UtcDateTime),
            FechaActivacion = DateOnly.FromDateTime(contexto.Fecha.UtcDateTime),
            FechaConclusionORevocacion = null,
            CondicionesPermanenciaSnapshot = datos.CondicionesSnapshot
        };
        if (debeFirmar)
            sucesora.Compromiso = CompromisoBecario.Crear(
                sucesora.Id, datos.UrlPlantillaCompromiso!, contexto);
        sucesora.RegistrarHistorialBeca(null, EstadoBeca.Activa,
            "Activación por renovación del periodo anterior", contexto,
            estadoTerminalIrreversible: false);
        return sucesora;
    }

    public void IniciarRenovacion(ContextoOperacion contexto)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        if (Estado != EstadoBeca.Activa || TieneRenovacionEnCurso || EsUltimoPeriodo())
            throw new InvalidOperationException(
                "La beca debe estar activa, sin otra renovación y con periodos disponibles.");

        TieneRenovacionEnCurso = true;
        ActualizarAuditoria(contexto.UsuarioAutorId, contexto.Fecha);
    }

    public void RechazarRenovacionEnCurso(ContextoOperacion contexto)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        if (Estado != EstadoBeca.Activa || !TieneRenovacionEnCurso)
            throw new InvalidOperationException(
                "La beca no tiene una renovación activa que pueda rechazarse.");

        TieneRenovacionEnCurso = false;
        ActualizarAuditoria(contexto.UsuarioAutorId, contexto.Fecha);
    }

    public void Concluir(ContextoOperacion contexto)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        TransicionesBeca.Tabla.Validar(Estado, EstadoBeca.Concluida);
        ExigirJustificacion(contexto, "concluir la beca");

        var estadoAnterior = Estado;
        Estado = EstadoBeca.Concluida;
        FechaConclusionORevocacion = DateOnly.FromDateTime(contexto.Fecha.UtcDateTime);
        HabilitadaParaDesembolso = false;
        MontoComprometidoPeriodoActual = 0m;
        TieneRenovacionEnCurso = false;
        ActualizarAuditoria(contexto.UsuarioAutorId, contexto.Fecha);

        RegistrarHistorialBeca(
            estadoAnterior,
            Estado,
            "Conclusión de la beca",
            contexto,
            estadoTerminalIrreversible: true);
    }

    public void ConcluirPorDuracion(ContextoOperacion contexto)
    {
        if (Estado != EstadoBeca.Activa || TieneRenovacionEnCurso || !EsUltimoPeriodo())
            throw new InvalidOperationException(
                "La beca no está en el último periodo activo sin renovación.");
        Concluir(contexto);
        PeriodosCursados = DuracionTotalPeriodos;
    }

    public void ConcluirPorVencimientoRenovacion(Guid periodoSolicitadoId,
        ContextoOperacion contexto)
    {
        if (periodoSolicitadoId == Guid.Empty
            || periodoSolicitadoId == PeriodoVigenteActualId)
            throw new ArgumentException("El periodo siguiente es inválido.",
                nameof(periodoSolicitadoId));
        Concluir(contexto);
        RegistrarEventoDominio(new BecaConcluidaPorVencimientoRenovacionEvento(
            Id, CadenaBecaId, ProgramaBecaId, PeriodoVigenteActualId,
            periodoSolicitadoId, contexto.CorrelacionId, contexto.Fecha));
    }

    public void Revocar(ContextoOperacion contexto)
    {
        ArgumentNullException.ThrowIfNull(contexto);

        if (Estado is not (EstadoBeca.Otorgada or EstadoBeca.Activa or EstadoBeca.Suspendida))
        {
            throw new TransicionEstadoInvalidaException(Estado, EstadoBeca.Revocada);
        }

        TransicionesBeca.Tabla.Validar(Estado, EstadoBeca.Revocada);
        ExigirJustificacion(contexto, "revocar la beca");
        if (contexto.AutorizacionOtpId is null)
            throw new InvalidOperationException("La revocación definitiva requiere autorización OTP.");

        var estadoAnterior = Estado;
        if (Oferta?.Estado == EstadoOferta.PendienteRespuesta)
        {
            Oferta.Anular(contexto.Justificacion!, contexto);
            RegistrarHistorialOferta(EstadoOferta.PendienteRespuesta, Oferta.Estado,
                "Cierre de la oferta por revocación definitiva", contexto,
                estadoTerminalIrreversible: true);
        }
        CerrarPorOferta(TipoCierreBeca.RevocacionDefinitiva, contexto);
        MontoComprometidoPeriodoActual = 0m;

        RegistrarHistorialBeca(
            estadoAnterior,
            Estado,
            "Revocación definitiva de la beca",
            contexto,
            estadoTerminalIrreversible: true);
        RegistrarEventoDominio(new BecaRevocadaDefinitivamenteEvento(
            Id, ProgramaBecaId, PeriodoVigenteActualId,
            contexto.CorrelacionId, contexto.Fecha));
    }

    public void ExigirHabilitacionDesembolso()
    {
        if (RequiereCompromisoFirmado && !CompromisoFirmadoAprobado)
        {
            throw new CompromisoNoFirmadoException(Id);
        }

        if (Estado != EstadoBeca.Activa || !HabilitadaParaDesembolso)
        {
            throw new InvalidOperationException("La beca no está habilitada para desembolsos.");
        }
    }

    public void RegistrarDesembolsoConfirmado(decimal monto, ContextoOperacion contexto)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        ExigirHabilitacionDesembolso();
        if (monto <= 0 || decimal.Round(monto, 2) != monto)
        {
            throw new ArgumentOutOfRangeException(nameof(monto));
        }

        var totalAprobado = Oferta?.MontoOfertaPorPeriodo
            ?? MontoComprometidoPeriodoActual + MontoDesembolsadoPeriodoActual;
        if (monto > MontoComprometidoPeriodoActual
            || MontoDesembolsadoPeriodoActual + monto > totalAprobado)
        {
            throw new ExcedeOfertaException(Id);
        }

        MontoComprometidoPeriodoActual -= monto;
        MontoDesembolsadoPeriodoActual += monto;
        ActualizarAuditoria(contexto.UsuarioAutorId, contexto.Fecha);
    }

    public void CargarCompromiso(
        string urlPdfFirmadoFirebase,
        string hashDocumentoSha256,
        long tamanioDocumentoBytes,
        string tipoMimeDocumento,
        string ipCargaFirma,
        ContextoOperacion contexto)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        var compromiso = ObtenerCompromiso();
        var estadoAnterior = compromiso.Estado;

        compromiso.Cargar(
            urlPdfFirmadoFirebase,
            hashDocumentoSha256,
            tamanioDocumentoBytes,
            tipoMimeDocumento,
            ipCargaFirma,
            contexto);
        CompromisoFirmadoAprobado = false;
        HabilitadaParaDesembolso = false;
        ActualizarAuditoria(contexto.UsuarioAutorId, contexto.Fecha);

        RegistrarHistorialCompromiso(
            estadoAnterior,
            compromiso.Estado,
            "Carga del compromiso firmado",
            contexto);

        RegistrarEventoDominio(new CompromisoBecarioCargadoEvento(
            Id,
            compromiso.Id,
            compromiso.NumeroIntentoCarga,
            contexto.CorrelacionId,
            contexto.Fecha));
    }

    public void AprobarCompromiso(string? observaciones, ContextoOperacion contexto)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        var compromiso = ObtenerCompromiso();
        var estadoAnterior = compromiso.Estado;

        compromiso.Aprobar(observaciones, contexto);
        CompromisoFirmadoAprobado = true;
        HabilitadaParaDesembolso = Estado == EstadoBeca.Activa;
        ActualizarAuditoria(contexto.UsuarioAutorId, contexto.Fecha);

        RegistrarHistorialCompromiso(
            estadoAnterior,
            compromiso.Estado,
            "Aprobación del compromiso firmado",
            contexto);

        RegistrarEventoDominio(new CompromisoBecarioAprobadoEvento(
            Id,
            compromiso.Id,
            contexto.CorrelacionId,
            contexto.Fecha));
    }

    public void RechazarCompromiso(string observaciones, ContextoOperacion contexto)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        var compromiso = ObtenerCompromiso();
        var estadoAnterior = compromiso.Estado;

        compromiso.Rechazar(observaciones, contexto);
        CompromisoFirmadoAprobado = false;
        HabilitadaParaDesembolso = false;
        ActualizarAuditoria(contexto.UsuarioAutorId, contexto.Fecha);

        RegistrarHistorialCompromiso(
            estadoAnterior,
            compromiso.Estado,
            "Rechazo del compromiso firmado",
            contexto);

        RegistrarEventoDominio(new CompromisoBecarioRechazadoEvento(
            Id,
            compromiso.Id,
            contexto.CorrelacionId,
            contexto.Fecha));
    }

    private static void ValidarDatosCreacion(DatosCreacionBeca datos)
    {
        if (datos.CarreraId == Guid.Empty)
            throw new ArgumentException("La carrera de origen no puede estar vacía.", nameof(datos));

        if (datos.UniversidadAliadaId == Guid.Empty)
            throw new ArgumentException("La universidad de origen no puede estar vacía.", nameof(datos));

        if (datos.PostulanteEstudianteId == Guid.Empty)
        {
            throw new ArgumentException("El estudiante de la beca es obligatorio.", nameof(datos));
        }

        if (string.IsNullOrWhiteSpace(datos.NumeroDocumentoEstudiante))
        {
            throw new ArgumentException("El documento del estudiante es obligatorio.", nameof(datos));
        }

        if (datos.PostulacionOrigenId == Guid.Empty)
        {
            throw new ArgumentException("La postulación de origen es obligatoria.", nameof(datos));
        }

        if (datos.ProgramaBecaId == Guid.Empty)
        {
            throw new ArgumentException("El programa de beca es obligatorio.", nameof(datos));
        }

        if (datos.NombreProgramaSnapshot is { } nombre
            && (string.IsNullOrWhiteSpace(nombre) || nombre.Trim().Length > 200))
        {
            throw new ArgumentException("El nombre del programa debe tener entre 1 y 200 caracteres.", nameof(datos));
        }

        if (datos.ConvocatoriaOrigenId == Guid.Empty)
        {
            throw new ArgumentException("La convocatoria de origen es obligatoria.", nameof(datos));
        }

        if (datos.PeriodoOtorgamientoId == Guid.Empty)
        {
            throw new ArgumentException("El periodo de otorgamiento es obligatorio.", nameof(datos));
        }

        if (datos.DuracionTotalPeriodos <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(datos),
                "La duración total de la beca debe ser mayor que cero.");
        }

        ArgumentNullException.ThrowIfNull(datos.CoberturaAplicada);

        if (datos.CostoMatriculaReferenciaSnapshotId == Guid.Empty)
        {
            throw new ArgumentException("El costo de matrícula de referencia es obligatorio.", nameof(datos));
        }

        if (datos.MontoComprometidoPeriodoActual < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(datos),
                "El monto comprometido del periodo no puede ser negativo.");
        }

        if (CalculadoraMontoOferta.Redondear(datos.MontoComprometidoPeriodoActual)
            != datos.MontoComprometidoPeriodoActual)
        {
            throw new ArgumentException(
                "El monto comprometido del periodo admite como máximo dos decimales.",
                nameof(datos));
        }

        if (string.IsNullOrWhiteSpace(datos.CodigoBeca))
        {
            throw new ArgumentException("El código de la beca es obligatorio.", nameof(datos));
        }
    }

    private void ValidarCierrePorOferta(EstadoOferta estadoDestino)
    {
        TransicionesBeca.Tabla.Validar(Estado, EstadoBeca.Revocada);
        TransicionesOfertaBeca.Tabla.Validar(Oferta!.Estado, estadoDestino);
    }

    private void CerrarPorOferta(TipoCierreBeca tipoCierre, ContextoOperacion contexto)
    {
        Estado = EstadoBeca.Revocada;
        TipoCierre = tipoCierre;
        FechaConclusionORevocacion = DateOnly.FromDateTime(contexto.Fecha.UtcDateTime);
        HabilitadaParaDesembolso = false;
        TieneRenovacionEnCurso = false;
        ActualizarAuditoria(contexto.UsuarioAutorId, contexto.Fecha);
    }

    private OfertaBeca ObtenerOferta(Guid ofertaId)
    {
        if (Oferta is null)
        {
            throw new InvalidOperationException("La beca no tiene una oferta emitida.");
        }

        if (Oferta.Id != ofertaId)
        {
            throw new InvalidOperationException("La oferta no pertenece a la beca.");
        }

        return Oferta;
    }

    private CompromisoBecario ObtenerCompromiso()
    {
        if (!RequiereCompromisoFirmado)
        {
            throw new InvalidOperationException("El programa de la beca no exige compromiso firmado.");
        }

        return Compromiso
            ?? throw new InvalidOperationException("La beca no tiene un compromiso inicializado.");
    }

    private static void ExigirJustificacion(ContextoOperacion contexto, string operacion)
    {
        if (!contexto.TieneJustificacionSuficiente(LongitudMinimaJustificacion))
        {
            throw new JustificacionRequeridaException(operacion);
        }
    }

    private static ContextoOperacion ContextoConJustificacion(
        ContextoOperacion contexto,
        string justificacion)
        => new(
            contexto.UsuarioAutorId,
            contexto.CorrelacionId,
            contexto.Fecha,
            justificacion,
            contexto.AutorizacionOtpId);

    private static ContextoOperacion ContextoConOtp(ContextoOperacion contexto, Guid autorizacionOtpId)
        => new(
            contexto.UsuarioAutorId,
            contexto.CorrelacionId,
            contexto.Fecha,
            contexto.Justificacion,
            autorizacionOtpId);

    private void RegistrarHistorialBeca(
        EstadoBeca? estadoAnterior,
        EstadoBeca estadoNuevo,
        string motivo,
        ContextoOperacion contexto,
        bool estadoTerminalIrreversible)
        => RegistrarHistorial(HistorialEstadoBeca.ParaBeca(
            Id,
            estadoAnterior,
            estadoNuevo,
            motivo,
            contexto,
            estadoTerminalIrreversible));

    private void RegistrarHistorialOferta(
        EstadoOferta? estadoAnterior,
        EstadoOferta estadoNuevo,
        string motivo,
        ContextoOperacion contexto,
        bool estadoTerminalIrreversible)
        => RegistrarHistorial(HistorialEstadoBeca.ParaOferta(
            Id,
            Oferta!.Id,
            estadoAnterior,
            estadoNuevo,
            motivo,
            contexto,
            estadoTerminalIrreversible));

    private void RegistrarHistorialCompromiso(
        EstadoCompromiso? estadoAnterior,
        EstadoCompromiso estadoNuevo,
        string motivo,
        ContextoOperacion contexto)
        => RegistrarHistorial(HistorialEstadoBeca.ParaCompromiso(
            Id,
            Compromiso!.Id,
            estadoAnterior,
            estadoNuevo,
            motivo,
            contexto));

    private void RegistrarHistorial(HistorialEstadoBeca historial)
    {
        _historial.Add(historial);
        RegistrarEventoDominio(new HistorialEstadoBecaRegistradoEvento(historial,
            PostulanteEstudianteId, CadenaBecaId, ProgramaBecaId,
            PeriodoVigenteActualId));
    }
}
