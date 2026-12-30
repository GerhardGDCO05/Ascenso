using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using Ascenso.Programas.Api.Seguridad;
using Ascenso.Programas.Application.Programas.Comandos.ActivarReservaInterna;
using Ascenso.Programas.Application.Programas.Comandos.ConfirmarReservaInterna;
using Ascenso.Programas.Application.Programas.Comandos.LiberarCupoOcupadoInterno;
using Ascenso.Programas.Application.Programas.Comandos.LiberarReservaInterna;
using Ascenso.Programas.Application.Programas.Comandos.RegistrarMovimientoPresupuestoInterno;
using Ascenso.Programas.Application.Programas.Comandos.ReservarPresupuestoInterno;
using Ascenso.Programas.Application.Programas.Consultas.ObtenerCalendarioAcademicoInterno;
using Ascenso.Programas.Application.Programas.Consultas.ObtenerCondicionesProgramaInterno;
using Ascenso.Programas.Application.Programas.Consultas.ObtenerDisponibilidadProgramaInterno;
using Ascenso.Programas.Application.Programas.Consultas.ObtenerDisponibilidadRenovacionInterna;
using Ascenso.Programas.Application.Programas.Consultas.ObtenerMovimientoPresupuestoPorClave;
using Ascenso.Programas.Application.Programas.Consultas.ObtenerPeriodoSiguienteRenovacionInterno;
using Ascenso.Programas.Application.Programas.Consultas.ObtenerPlanDesembolsosInterno;
using Ascenso.Programas.Application.Programas.Consultas.ObtenerPlanRenovacionInterno;
using Ascenso.Programas.Application.Programas.Consultas.ObtenerPoliticaPausaInterna;
using Ascenso.Programas.Application.Programas.Consultas.ObtenerVentanaRenovacionInterna;
using Ascenso.Programas.Application.Programas.Consultas.ObtenerVinculoProgramaUniversidadInterno;
using Ascenso.Programas.Application.Programas.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Programas.Api.Controllers.internalv1;

/// <summary>
/// Contratos internos de <c>MS-PRG</c> consumidos por <c>MS-BEC</c> y <c>MS-POS</c>
/// para condiciones, disponibilidad y ciclo completo de reservas con <c>Idempotency-Key</c>.
/// </summary>
[ApiController]
[Route("internal/v1/programas")]
public sealed class ProgramasInternosController : ControllerBase
{
    public const string EncabezadoIdempotencia = "Idempotency-Key";
    private static readonly Guid _usuarioSistemaPorDefecto = Guid.Parse("01966000-0000-7000-8000-000000000000");
    private static readonly JsonSerializerOptions _opcionesJson = new(JsonSerializerDefaults.Web);

    private readonly ObtenerCondicionesProgramaInternoQueryHandler _obtenerCondicionesHandler;
    private readonly ObtenerDisponibilidadProgramaInternoQueryHandler _obtenerDisponibilidadHandler;
    private readonly ObtenerCalendarioAcademicoInternoQueryHandler _obtenerCalendarioHandler;
    private readonly ObtenerPlanDesembolsosInternoQueryHandler _obtenerPlanDesembolsosHandler;
    private readonly ObtenerVentanaRenovacionInternaQueryHandler _obtenerVentanaRenovacionHandler;
    private readonly ObtenerPeriodoSiguienteRenovacionInternoQueryHandler _obtenerPeriodoSiguienteHandler;
    private readonly ObtenerPlanRenovacionInternoQueryHandler _obtenerPlanRenovacionHandler;
    private readonly ObtenerDisponibilidadRenovacionInternaQueryHandler _obtenerDisponibilidadRenovacionHandler;
    private readonly ObtenerPoliticaPausaInternaQueryHandler _obtenerPoliticaPausaHandler;
    private readonly ObtenerVinculoProgramaUniversidadInternoQueryHandler _obtenerVinculoUniversidadHandler;
    private readonly ObtenerMovimientoPresupuestoPorClaveQueryHandler _obtenerMovimientoPorClaveHandler;
    private readonly ReservarPresupuestoInternoCommandHandler _reservarHandler;
    private readonly ConfirmarReservaInternaCommandHandler _confirmarHandler;
    private readonly ActivarReservaInternaCommandHandler _activarHandler;
    private readonly LiberarReservaInternaCommandHandler _liberarHandler;
    private readonly LiberarCupoOcupadoInternoCommandHandler _liberarCupoHandler;
    private readonly RegistrarMovimientoPresupuestoInternoCommandHandler _registrarMovimientoHandler;

    public ProgramasInternosController(
        ObtenerCondicionesProgramaInternoQueryHandler obtenerCondicionesHandler,
        ObtenerDisponibilidadProgramaInternoQueryHandler obtenerDisponibilidadHandler,
        ObtenerCalendarioAcademicoInternoQueryHandler obtenerCalendarioHandler,
        ObtenerPlanDesembolsosInternoQueryHandler obtenerPlanDesembolsosHandler,
        ObtenerVentanaRenovacionInternaQueryHandler obtenerVentanaRenovacionHandler,
        ObtenerPeriodoSiguienteRenovacionInternoQueryHandler obtenerPeriodoSiguienteHandler,
        ObtenerPlanRenovacionInternoQueryHandler obtenerPlanRenovacionHandler,
        ObtenerDisponibilidadRenovacionInternaQueryHandler obtenerDisponibilidadRenovacionHandler,
        ObtenerPoliticaPausaInternaQueryHandler obtenerPoliticaPausaHandler,
        ObtenerVinculoProgramaUniversidadInternoQueryHandler obtenerVinculoUniversidadHandler,
        ObtenerMovimientoPresupuestoPorClaveQueryHandler obtenerMovimientoPorClaveHandler,
        ReservarPresupuestoInternoCommandHandler reservarHandler,
        ConfirmarReservaInternaCommandHandler confirmarHandler,
        ActivarReservaInternaCommandHandler activarHandler,
        LiberarReservaInternaCommandHandler liberarHandler,
        LiberarCupoOcupadoInternoCommandHandler liberarCupoHandler,
        RegistrarMovimientoPresupuestoInternoCommandHandler registrarMovimientoHandler)
    {
        _obtenerCondicionesHandler = obtenerCondicionesHandler ?? throw new ArgumentNullException(nameof(obtenerCondicionesHandler));
        _obtenerDisponibilidadHandler = obtenerDisponibilidadHandler ?? throw new ArgumentNullException(nameof(obtenerDisponibilidadHandler));
        _obtenerCalendarioHandler = obtenerCalendarioHandler ?? throw new ArgumentNullException(nameof(obtenerCalendarioHandler));
        _obtenerPlanDesembolsosHandler = obtenerPlanDesembolsosHandler ?? throw new ArgumentNullException(nameof(obtenerPlanDesembolsosHandler));
        _obtenerVentanaRenovacionHandler = obtenerVentanaRenovacionHandler ?? throw new ArgumentNullException(nameof(obtenerVentanaRenovacionHandler));
        _obtenerPeriodoSiguienteHandler = obtenerPeriodoSiguienteHandler ?? throw new ArgumentNullException(nameof(obtenerPeriodoSiguienteHandler));
        _obtenerPlanRenovacionHandler = obtenerPlanRenovacionHandler ?? throw new ArgumentNullException(nameof(obtenerPlanRenovacionHandler));
        _obtenerDisponibilidadRenovacionHandler = obtenerDisponibilidadRenovacionHandler ?? throw new ArgumentNullException(nameof(obtenerDisponibilidadRenovacionHandler));
        _obtenerPoliticaPausaHandler = obtenerPoliticaPausaHandler ?? throw new ArgumentNullException(nameof(obtenerPoliticaPausaHandler));
        _obtenerVinculoUniversidadHandler = obtenerVinculoUniversidadHandler ?? throw new ArgumentNullException(nameof(obtenerVinculoUniversidadHandler));
        _obtenerMovimientoPorClaveHandler = obtenerMovimientoPorClaveHandler ?? throw new ArgumentNullException(nameof(obtenerMovimientoPorClaveHandler));
        _reservarHandler = reservarHandler ?? throw new ArgumentNullException(nameof(reservarHandler));
        _confirmarHandler = confirmarHandler ?? throw new ArgumentNullException(nameof(confirmarHandler));
        _activarHandler = activarHandler ?? throw new ArgumentNullException(nameof(activarHandler));
        _liberarHandler = liberarHandler ?? throw new ArgumentNullException(nameof(liberarHandler));
        _liberarCupoHandler = liberarCupoHandler ?? throw new ArgumentNullException(nameof(liberarCupoHandler));
        _registrarMovimientoHandler = registrarMovimientoHandler ?? throw new ArgumentNullException(nameof(registrarMovimientoHandler));
    }

    [HttpGet("{programaBecaId:guid}/condiciones")]
    [Authorize(Policy = PermisosPrograma.Leer)]
    [ProducesResponseType(typeof(CondicionesProgramaInternoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<CondicionesProgramaInternoDto>> ObtenerCondiciones(
        Guid programaBecaId,
        [FromQuery] Guid carreraId,
        [FromQuery] Guid periodoId,
        CancellationToken cancellationToken = default)
    {
        var resultado = await _obtenerCondicionesHandler.HandleAsync(
            new ObtenerCondicionesProgramaInternoQuery(programaBecaId, carreraId, periodoId),
            cancellationToken);

        return Ok(resultado);
    }

    [HttpGet("{programaBecaId:guid}/disponibilidad")]
    [Authorize(Policy = PermisosPrograma.Leer)]
    [ProducesResponseType(typeof(DisponibilidadProgramaInternaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DisponibilidadProgramaInternaDto>> ObtenerDisponibilidad(
        Guid programaBecaId,
        CancellationToken cancellationToken = default)
    {
        var resultado = await _obtenerDisponibilidadHandler.HandleAsync(
            new ObtenerDisponibilidadProgramaInternoQuery(programaBecaId),
            cancellationToken);

        return Ok(resultado);
    }

    [HttpGet("{programaBecaId:guid}/periodos/{periodoAcademicoId:guid}/calendario-academico")]
    [Authorize(Policy = PermisosPrograma.Leer)]
    [ProducesResponseType(typeof(CalendarioAcademicoInternoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CalendarioAcademicoInternoDto>> ObtenerCalendarioAcademico(
        Guid programaBecaId,
        Guid periodoAcademicoId,
        CancellationToken cancellationToken = default)
    {
        var resultado = await _obtenerCalendarioHandler.HandleAsync(
            new ObtenerCalendarioAcademicoInternoQuery(programaBecaId, periodoAcademicoId),
            cancellationToken);

        return Ok(resultado);
    }

    [HttpGet("{programaBecaId:guid}/periodos/{periodoAcademicoId:guid}/plan-desembolsos")]
    [Authorize(Policy = PermisosPrograma.Leer)]
    [ProducesResponseType(typeof(PlanDesembolsoInternoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PlanDesembolsoInternoDto>> ObtenerPlanDesembolsos(
        Guid programaBecaId,
        Guid periodoAcademicoId,
        CancellationToken cancellationToken = default)
    {
        var resultado = await _obtenerPlanDesembolsosHandler.HandleAsync(
            new ObtenerPlanDesembolsosInternoQuery(programaBecaId, periodoAcademicoId),
            cancellationToken);

        return Ok(resultado);
    }

    [HttpGet("{programaBecaId:guid}/periodos/{periodoSolicitadoId:guid}/renovacion")]
    [Authorize(Policy = PermisosPrograma.Leer)]
    [ProducesResponseType(typeof(VentanaRenovacionInternaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<VentanaRenovacionInternaDto>> ObtenerVentanaRenovacion(
        Guid programaBecaId,
        Guid periodoSolicitadoId,
        CancellationToken cancellationToken = default)
    {
        var resultado = await _obtenerVentanaRenovacionHandler.HandleAsync(
            new ObtenerVentanaRenovacionInternaQuery(programaBecaId, periodoSolicitadoId),
            cancellationToken);

        return Ok(resultado);
    }

    [HttpGet("{programaBecaId:guid}/periodos/{periodoOrigenId:guid}/siguiente")]
    [Authorize(Policy = PermisosPrograma.Leer)]
    [ProducesResponseType(typeof(PeriodoSiguienteRenovacionInternoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PeriodoSiguienteRenovacionInternoDto>> ObtenerPeriodoSiguienteRenovacion(
        Guid programaBecaId,
        Guid periodoOrigenId,
        CancellationToken cancellationToken = default)
    {
        var resultado = await _obtenerPeriodoSiguienteHandler.HandleAsync(
            new ObtenerPeriodoSiguienteRenovacionInternoQuery(programaBecaId, periodoOrigenId),
            cancellationToken);

        return Ok(resultado);
    }

    [HttpGet("{programaBecaId:guid}/periodos/{periodoSolicitadoId:guid}/plan-renovacion")]
    [Authorize(Policy = PermisosPrograma.Leer)]
    [ProducesResponseType(typeof(PlanRenovacionInternoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PlanRenovacionInternoDto>> ObtenerPlanRenovacion(
        Guid programaBecaId,
        Guid periodoSolicitadoId,
        CancellationToken cancellationToken = default)
    {
        var resultado = await _obtenerPlanRenovacionHandler.HandleAsync(
            new ObtenerPlanRenovacionInternoQuery(programaBecaId, periodoSolicitadoId),
            cancellationToken);

        return Ok(resultado);
    }

    [HttpGet("{programaBecaId:guid}/periodos/{periodoSolicitadoId:guid}/disponibilidad-renovacion")]
    [Authorize(Policy = PermisosPrograma.Leer)]
    [ProducesResponseType(typeof(DisponibilidadRenovacionInternaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DisponibilidadRenovacionInternaDto>> ObtenerDisponibilidadRenovacion(
        Guid programaBecaId,
        Guid periodoSolicitadoId,
        [FromQuery] string? montoSolicitado,
        [FromQuery] decimal? saldoAnterior = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(montoSolicitado)
            || !decimal.TryParse(
                montoSolicitado.Trim(),
                NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
                CultureInfo.InvariantCulture,
                out var montoDecimal))
        {
            throw new ArgumentException(
                "El parámetro montoSolicitado es obligatorio y debe ser un decimal válido en formato invariante.",
                nameof(montoSolicitado));
        }

        var resultado = await _obtenerDisponibilidadRenovacionHandler.HandleAsync(
            new ObtenerDisponibilidadRenovacionInternaQuery(programaBecaId, periodoSolicitadoId, montoDecimal, saldoAnterior),
            cancellationToken);

        return Ok(resultado);
    }

    [HttpGet("{programaBecaId:guid}/politica-pausa")]
    [Authorize(Policy = PermisosPrograma.Leer)]
    [ProducesResponseType(typeof(PoliticaPausaInternaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PoliticaPausaInternaDto>> ObtenerPoliticaPausa(
        Guid programaBecaId,
        [FromQuery] Guid? periodoId,
        CancellationToken cancellationToken = default)
    {
        if (!periodoId.HasValue || periodoId.Value == Guid.Empty)
        {
            throw new ArgumentException(
                "El parámetro periodoId es obligatorio y debe ser un UUID válido.",
                nameof(periodoId));
        }

        var resultado = await _obtenerPoliticaPausaHandler.HandleAsync(
            new ObtenerPoliticaPausaInternaQuery(programaBecaId, periodoId.Value),
            cancellationToken);

        return Ok(resultado);
    }

    [HttpGet("{programaBecaId:guid}/universidades/{universidadAliadaId:guid}/vinculo")]
    [Authorize(Policy = PermisosPrograma.Leer)]
    [ProducesResponseType(typeof(VinculoProgramaUniversidadInternoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<VinculoProgramaUniversidadInternoDto>> ObtenerVinculoUniversidad(
        Guid programaBecaId,
        Guid universidadAliadaId,
        CancellationToken cancellationToken = default)
    {
        var resultado = await _obtenerVinculoUniversidadHandler.HandleAsync(
            new ObtenerVinculoProgramaUniversidadInternoQuery(programaBecaId, universidadAliadaId),
            cancellationToken);

        return Ok(resultado);
    }

    [HttpPost("{programaBecaId:guid}/reservas")]
    [Authorize(Policy = PermisosPrograma.AsignarCupos)]
    [ProducesResponseType(typeof(ReservaPresupuestoInternaDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ReservaPresupuestoInternaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ReservaPresupuestoInternaDto>> Reservar(
        Guid programaBecaId,
        [FromHeader(Name = EncabezadoIdempotencia)] string? claveIdempotencia,
        [FromHeader(Name = "X-Correlation-Id")] string? correlationId,
        [FromBody] ReservarPresupuestoInternoRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var comando = new ReservarPresupuestoInternoCommand(
            programaBecaId,
            claveIdempotencia ?? string.Empty,
            request.ReferenciaTipo,
            request.ReferenciaId,
            request.PeriodoAcademicoId,
            request.Monto,
            request.Cupos,
            ResolverActorId(),
            ParsearCorrelacion(correlationId),
            request.BecaId,
            request.BecaAnteriorId,
            request.ReservaAnteriorId,
            request.SaldoAnterior);

        var resultado = await _reservarHandler.HandleAsync(comando, cancellationToken);

        return resultado.EsReintento
            ? Ok(resultado.Datos)
            : StatusCode(StatusCodes.Status201Created, resultado.Datos);
    }

    [HttpPost("{programaBecaId:guid}/reservas/{reservaId:guid}/confirmar")]
    [Authorize(Policy = PermisosPrograma.AsignarCupos)]
    [ProducesResponseType(typeof(ReservaPresupuestoInternaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ReservaPresupuestoInternaDto>> ConfirmarReserva(
        Guid programaBecaId,
        Guid reservaId,
        [FromHeader(Name = EncabezadoIdempotencia)] string? claveIdempotencia,
        [FromHeader(Name = "X-Correlation-Id")] string? correlationId,
        CancellationToken cancellationToken = default)
    {
        var comando = new ConfirmarReservaInternaCommand(
            programaBecaId,
            reservaId,
            claveIdempotencia ?? string.Empty,
            ResolverActorId(),
            ParsearCorrelacion(correlationId));

        var resultado = await _confirmarHandler.HandleAsync(comando, cancellationToken);
        return Ok(resultado.Datos);
    }

    [HttpPost("{programaBecaId:guid}/reservas/{reservaId:guid}/activar")]
    [Authorize(Policy = PermisosPrograma.AsignarCupos)]
    [ProducesResponseType(typeof(ReservaPresupuestoInternaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ReservaPresupuestoInternaDto>> ActivarReserva(
        Guid programaBecaId,
        Guid reservaId,
        [FromHeader(Name = EncabezadoIdempotencia)] string? claveIdempotencia,
        [FromHeader(Name = "X-Correlation-Id")] string? correlationId,
        CancellationToken cancellationToken = default)
    {
        var comando = new ActivarReservaInternaCommand(
            programaBecaId,
            reservaId,
            claveIdempotencia ?? string.Empty,
            ResolverActorId(),
            ParsearCorrelacion(correlationId));

        var resultado = await _activarHandler.HandleAsync(comando, cancellationToken);
        return Ok(resultado.Datos);
    }

    [HttpPost("{programaBecaId:guid}/reservas/{reservaId:guid}/liberar")]
    [Authorize(Policy = PermisosPrograma.AsignarCupos)]
    [ProducesResponseType(typeof(ReservaPresupuestoInternaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ReservaPresupuestoInternaDto>> LiberarReserva(
        Guid programaBecaId,
        Guid reservaId,
        [FromHeader(Name = EncabezadoIdempotencia)] string? claveIdempotencia,
        [FromHeader(Name = "X-Correlation-Id")] string? correlationId,
        CancellationToken cancellationToken = default)
    {
        var motivo = await LeerMotivoOpcionalAsync(cancellationToken);

        var comando = new LiberarReservaInternaCommand(
            programaBecaId,
            reservaId,
            claveIdempotencia ?? string.Empty,
            motivo,
            ResolverActorId(),
            ParsearCorrelacion(correlationId));

        var resultado = await _liberarHandler.HandleAsync(comando, cancellationToken);
        return Ok(resultado.Datos);
    }

    [HttpPost("{programaBecaId:guid}/movimientos-presupuesto")]
    [Authorize(Policy = PermisosPrograma.AsignarCupos)]
    [ProducesResponseType(typeof(MovimientoPresupuestoInternoAcuseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MovimientoPresupuestoInternoAcuseDto>> RegistrarMovimientoPresupuesto(
        Guid programaBecaId,
        [FromHeader(Name = EncabezadoIdempotencia)] string? claveIdempotencia,
        [FromHeader(Name = "X-Correlation-Id")] string? correlationId,
        [FromBody] RegistrarMovimientoPresupuestoInternoRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        Guid? correlacionGuid = Guid.TryParse(correlationId, out var parsed) && parsed != Guid.Empty
            ? parsed
            : null;

        var comando = new RegistrarMovimientoPresupuestoInternoCommand(
            programaBecaId,
            claveIdempotencia ?? string.Empty,
            request.BecaId,
            request.PeriodoAcademicoId,
            request.ReferenciaId,
            request.TipoMovimiento,
            request.Monto,
            ResolverActorId(),
            correlacionGuid,
            request.ReservaId);

        var resultado = await _registrarMovimientoHandler.HandleAsync(comando, cancellationToken);
        return Ok(resultado.Datos);
    }

    [HttpGet("{programaBecaId:guid}/movimientos-presupuesto/por-clave/{clave}")]
    [Authorize(Policy = PermisosPrograma.Leer)]
    [ProducesResponseType(typeof(MovimientoPresupuestoInternoAcuseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MovimientoPresupuestoInternoAcuseDto>> ObtenerMovimientoPresupuestoPorClave(
        Guid programaBecaId,
        string clave,
        CancellationToken cancellationToken = default)
    {
        var resultado = await _obtenerMovimientoPorClaveHandler.HandleAsync(
            new ObtenerMovimientoPresupuestoPorClaveQuery(programaBecaId, clave),
            cancellationToken);

        return Ok(resultado);
    }

    [HttpPost("{programaBecaId:guid}/cupos/{becaId:guid}/liberaciones")]
    [Authorize(Policy = PermisosPrograma.AsignarCupos)]
    [ProducesResponseType(typeof(LiberacionCupoInternoAcuseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<LiberacionCupoInternoAcuseDto>> LiberarCupoOcupado(
        Guid programaBecaId,
        Guid becaId,
        [FromHeader(Name = EncabezadoIdempotencia)] string? claveIdempotencia,
        [FromHeader(Name = "X-Correlation-Id")] string? correlationId,
        [FromBody] LiberarCupoOcupadoInternoRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        Guid? correlacionGuid = Guid.TryParse(correlationId, out var parsed) && parsed != Guid.Empty
            ? parsed
            : null;

        var comando = new LiberarCupoOcupadoInternoCommand(
            programaBecaId,
            becaId,
            claveIdempotencia ?? string.Empty,
            request.PeriodoAcademicoId,
            request.Motivo,
            ResolverActorId(),
            correlacionGuid,
            request.ReservaId,
            request.MontoPendiente);

        var resultado = await _liberarCupoHandler.HandleAsync(comando, cancellationToken);
        return Ok(resultado.Datos);
    }

    private async Task<string?> LeerMotivoOpcionalAsync(CancellationToken cancellationToken)
    {
        if (Request.ContentLength is null or 0 || !Request.HasJsonContentType())
        {
            return null;
        }

        try
        {
            var payload = await JsonSerializer.DeserializeAsync<LiberarReservaInternaRequest>(
                Request.Body,
                _opcionesJson,
                cancellationToken);
            return payload?.Motivo;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static Guid? ParsearCorrelacion(string? correlationId)
        => Guid.TryParse(correlationId, out var parsed) && parsed != Guid.Empty
            ? parsed
            : null;

    private Guid ResolverActorId()
    {
        var sub = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return Guid.TryParse(sub, out var parsed) && parsed != Guid.Empty
            ? parsed
            : _usuarioSistemaPorDefecto;
    }
}

public sealed record ReservarPresupuestoInternoRequest(
    string ReferenciaTipo,
    Guid ReferenciaId,
    Guid PeriodoAcademicoId,
    decimal Monto,
    int Cupos,
    Guid? BecaId = null,
    Guid? BecaAnteriorId = null,
    Guid? ReservaAnteriorId = null,
    decimal? SaldoAnterior = null);

public sealed record LiberarReservaInternaRequest(string? Motivo = null);

public sealed record RegistrarMovimientoPresupuestoInternoRequest(
    Guid BecaId,
    Guid PeriodoAcademicoId,
    Guid ReferenciaId,
    string TipoMovimiento,
    decimal Monto,
    Guid? ReservaId = null);

public sealed record LiberarCupoOcupadoInternoRequest(
    Guid PeriodoAcademicoId,
    string Motivo,
    Guid? ReservaId = null,
    decimal? MontoPendiente = null);
