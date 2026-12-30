using Ascenso.Becas.Application.Comun;
using Ascenso.Becas.Application.Despacho;
using Ascenso.Becas.Application.Excepciones;
using Ascenso.Becas.Application.Otorgamiento.Dtos;
using Ascenso.Becas.Application.Otorgamiento.Puertos;
using Ascenso.Becas.Application.Otorgamiento.Servicios;
using Ascenso.Becas.Domain.Comun;
using Ascenso.Becas.Domain.Excepciones;
using Ascenso.Becas.Domain.Otorgamiento.Agregados;
using Ascenso.Becas.Domain.Otorgamiento.Datos;
using Ascenso.Becas.Domain.Otorgamiento.Servicios;
using Ascenso.Becas.Domain.Otorgamiento.ValueObjects;
using Ascenso.Becas.Domain.Ports;

namespace Ascenso.Becas.Application.Otorgamiento.Comandos.EmitirOfertaBeca;

/// <summary>
/// Orquesta la emisión: configuración oficial de MS-PRG, adjudicabilidad, reserva,
/// generación y subida de la carta, creación del agregado, persistencia y
/// Outbox. Persiste una intención antes de llamar a MS-POS para recuperar
/// la oferta si la transacción local falla después de la confirmación remota.
/// </summary>
public sealed class EmitirOfertaBecaHandler
    : ICommandHandler<EmitirOfertaBecaCommand, OfertaEmitidaDto>
{
    private const string TipoMimePdf = "application/pdf";

    private readonly IContextoOperacionActual _contextoActual;
    private readonly IClock _reloj;
    private readonly IPostulacionesClient _postulaciones;
    private readonly IPeriodosAcademicosClient _periodos;
    private readonly IMetricaConfiguracionFaltante _metricaConfiguracion;
    private readonly IMetricasOtorgamiento _metricas;
    private readonly IProgramasClient _programas;
    private readonly ICartaOfertaPdfGenerator _generadorCarta;
    private readonly IPlantillaCompromisoPdfGenerator _generadorPlantilla;
    private readonly IAlmacenamientoArchivos _almacenamiento;
    private readonly IProgramadorExpiracionOfertas _programador;
    private readonly IIntencionEmisionOfertaStore _intenciones;
    private readonly FinalizadorEmisionOferta _finalizador;

    public EmitirOfertaBecaHandler(
        IContextoOperacionActual contextoActual,
        IClock reloj,
        IPostulacionesClient postulaciones,
        IPeriodosAcademicosClient periodos,
        IMetricaConfiguracionFaltante metricaConfiguracion,
        IMetricasOtorgamiento metricas,
        IProgramasClient programas,
        ICartaOfertaPdfGenerator generadorCarta,
        IPlantillaCompromisoPdfGenerator generadorPlantilla,
        IAlmacenamientoArchivos almacenamiento,
        IProgramadorExpiracionOfertas programador,
        IIntencionEmisionOfertaStore intenciones,
        FinalizadorEmisionOferta finalizador)
    {
        _contextoActual = contextoActual ?? throw new ArgumentNullException(nameof(contextoActual));
        _reloj = reloj ?? throw new ArgumentNullException(nameof(reloj));
        _postulaciones = postulaciones ?? throw new ArgumentNullException(nameof(postulaciones));
        _periodos = periodos ?? throw new ArgumentNullException(nameof(periodos));
        _metricaConfiguracion = metricaConfiguracion
            ?? throw new ArgumentNullException(nameof(metricaConfiguracion));
        _metricas = metricas ?? throw new ArgumentNullException(nameof(metricas));
        _programas = programas ?? throw new ArgumentNullException(nameof(programas));
        _generadorCarta = generadorCarta ?? throw new ArgumentNullException(nameof(generadorCarta));
        _generadorPlantilla = generadorPlantilla
            ?? throw new ArgumentNullException(nameof(generadorPlantilla));
        _almacenamiento = almacenamiento ?? throw new ArgumentNullException(nameof(almacenamiento));
        _programador = programador ?? throw new ArgumentNullException(nameof(programador));
        _intenciones = intenciones ?? throw new ArgumentNullException(nameof(intenciones));
        _finalizador = finalizador ?? throw new ArgumentNullException(nameof(finalizador));
    }

    public async Task<OfertaEmitidaDto> HandleAsync(
        EmitirOfertaBecaCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (await _intenciones.ObtenerPorPostulacionAsync(command.PostulacionId,
            cancellationToken) is not null)
            throw new DependenciaNoDisponibleException("coordinacion-emision");

        var ahora = _reloj.UtcNow;
        var fechaOperacion = DateOnly.FromDateTime(ahora.UtcDateTime);
        var adjudicacion = await ObtenerAdjudicabilidadAsync(command.PostulacionId, cancellationToken);

        if (!adjudicacion.Adjudicable)
        {
            throw new PostulacionNoAdjudicableException(
                adjudicacion.PostulacionId == Guid.Empty
                    ? command.PostulacionId
                    : adjudicacion.PostulacionId,
                adjudicacion.MotivoNoAdjudicable);
        }

        ValidarRespuestaAdjudicabilidad(adjudicacion, command.PostulacionId);
        var codigoPeriodo = await ObtenerCodigoPeriodoActualAsync(
            adjudicacion.PeriodoAcademicoId,
            cancellationToken);
        adjudicacion = adjudicacion with { PeriodoCodigo = codigoPeriodo };

        var condiciones = await ObtenerCondicionesAsync(adjudicacion, cancellationToken);

        if (condiciones is null)
        {
            _metricaConfiguracion.Registrar(IMetricaConfiguracionFaltante.RecursoPrograma);
            throw new ConfiguracionProgramaNoDisponibleException(
                adjudicacion.ProgramaBecaId!.Value,
                "MS-PRG no devolvió condiciones vigentes para el programa, la carrera y el periodo.");
        }

        var proyeccion = CrearConfiguracionOficial(condiciones, adjudicacion);
        ValidarProyeccion(proyeccion, fechaOperacion);

        var montoPorPeriodo = CalculadoraMontoOferta.CalcularMontoPorPeriodo(
            proyeccion.Programa.PoliticaCobertura,
            proyeccion.CostoMatricula.MontoReferenciaMatricula);

        if (montoPorPeriodo <= 0m)
        {
            _metricaConfiguracion.Registrar(IMetricaConfiguracionFaltante.RecursoPrograma);
            throw new ConfiguracionProgramaNoDisponibleException(
                adjudicacion.ProgramaBecaId!.Value,
                "El monto calculado de la oferta debe ser mayor que cero.");
        }

        var montoTotal = CalculadoraMontoOferta.CalcularMontoTotalEstimado(
            montoPorPeriodo,
            proyeccion.Programa.DuracionPeriodos);

        var becaId = UuidV7.Nuevo(ahora);
        var ofertaId = UuidV7.Nuevo(ahora);
        var codigoBeca = FolioBeca.Crear(becaId);
        var reserva = await ReservarAsync(
            adjudicacion,
            ofertaId,
            becaId,
            montoPorPeriodo,
            cancellationToken);

        var fechaVencimiento = ahora.AddDays(Beca.DiasVigenciaOferta);
        Stream? carta = null;
        ArchivoAlmacenado? archivo = null;
        Stream? plantilla = null;
        ArchivoAlmacenado? archivoPlantilla = null;
        string? referenciaJob = null;
        var registroIntentado = false;
        var intencionPersistida = false;

        try
        {
            carta = await GenerarCartaAsync(
                becaId,
                codigoBeca,
                ofertaId,
                adjudicacion,
                proyeccion,
                montoPorPeriodo,
                fechaVencimiento,
                cancellationToken);

            archivo = await SubirPdfAsync(
                carta,
                $"becas/{becaId}/ofertas/{ofertaId}/carta-otorgamiento.pdf",
                cancellationToken);

            if (proyeccion.Programa.RequiereCompromisoFirmado)
            {
                plantilla = await GenerarPlantillaAsync(
                    becaId,
                    codigoBeca,
                    adjudicacion,
                    proyeccion,
                    montoPorPeriodo,
                    fechaOperacion,
                    cancellationToken);

                archivoPlantilla = await SubirPdfAsync(
                    plantilla,
                    $"becas/{becaId}/compromisos/plantilla-compromiso.pdf",
                    cancellationToken);
            }

            referenciaJob = await ProgramarExpiracionAsync(
                ofertaId,
                fechaVencimiento,
                cancellationToken);

            var contexto = ContextoAplicacion.Crear(_contextoActual, _reloj);
            var intencion = CrearIntencion(
                becaId,
                ofertaId,
                codigoBeca,
                adjudicacion,
                proyeccion,
                reserva,
                montoPorPeriodo,
                montoTotal,
                archivo,
                archivoPlantilla?.Url,
                referenciaJob,
                contexto,
                _contextoActual.RolAutor,
                _contextoActual.NombreAutor);

            registroIntentado = true;
            await _intenciones.GuardarAsync(intencion, cancellationToken);
            intencionPersistida = true;
            var resultado = await _finalizador.ConfirmarAsync(intencion,
                cancellationToken);

            _metricas.OfertaEmitida();

            return resultado;
        }
        catch
        {
            var compensar = !registroIntentado;
            if (registroIntentado && !intencionPersistida)
            {
                try
                {
                    compensar = await _intenciones.ObtenerAsync(
                        ofertaId, CancellationToken.None) is null;
                }
                catch
                {
                    // Si no se puede confirmar el resultado de la escritura,
                    // conservar los recursos evita romper una intención durable.
                    compensar = false;
                }
            }
            if (compensar)
                await CompensarAsync(referenciaJob, archivo?.Url, archivoPlantilla?.Url);
            throw;
        }
        finally
        {
            if (carta is not null)
            {
                await carta.DisposeAsync();
            }

            if (plantilla is not null)
            {
                await plantilla.DisposeAsync();
            }
        }
    }

    private async Task<ResultadoAdjudicabilidad> ObtenerAdjudicabilidadAsync(
        Guid postulacionId,
        CancellationToken cancellationToken)
    {
        try
        {
            return await _postulaciones.ObtenerAdjudicabilidadAsync(postulacionId, cancellationToken);
        }
        catch (Exception excepcion) when (
            !cancellationToken.IsCancellationRequested
            && excepcion is HttpRequestException or TimeoutException or TaskCanceledException)
        {
            throw new DependenciaNoDisponibleException("MS-POS", excepcion);
        }
    }

    private async Task<string> ObtenerCodigoPeriodoActualAsync(
        Guid periodoAcademicoId,
        CancellationToken cancellationToken)
    {
        ResultadoPeriodoAcademico periodoActual;

        try
        {
            periodoActual = await _periodos.ObtenerActualAsync(cancellationToken);
        }
        catch (Exception excepcion) when (
            !cancellationToken.IsCancellationRequested
            && excepcion is HttpRequestException or TimeoutException or TaskCanceledException)
        {
            throw new DependenciaNoDisponibleException("MS-PLT", excepcion);
        }

        if (periodoActual.PeriodoAcademicoId != periodoAcademicoId
            || string.IsNullOrWhiteSpace(periodoActual.Codigo))
        {
            throw new DependenciaNoDisponibleException(
                "MS-PLT",
                new InvalidOperationException(
                    "El periodo actual no coincide con el periodo de la postulación adjudicable o no tiene código."));
        }

        return periodoActual.Codigo;
    }

    private async Task<ResultadoReservaPresupuesto> ReservarAsync(
        ResultadoAdjudicabilidad adjudicacion,
        Guid ofertaId,
        Guid becaId,
        decimal montoPorPeriodo,
        CancellationToken cancellationToken)
    {
        var solicitud = new SolicitudReservaPresupuesto(
            "OFERTA_BECA",
            ofertaId,
            adjudicacion.PeriodoAcademicoId,
            montoPorPeriodo,
            1,
            BecaId: becaId);

        ResultadoReservaPresupuesto resultado;

        try
        {
            resultado = await _programas.ReservarAsync(
                adjudicacion.ProgramaBecaId!.Value,
                solicitud,
                cancellationToken);
        }
        catch (Exception excepcion) when (
            !cancellationToken.IsCancellationRequested
            && excepcion is HttpRequestException or TimeoutException or TaskCanceledException)
        {
            throw new DependenciaNoDisponibleException("MS-PRG", excepcion);
        }

        if (resultado.ReservaId == Guid.Empty
            || string.IsNullOrWhiteSpace(resultado.Estado)
            || resultado.ExpiraEn == default)
        {
            throw new DependenciaNoDisponibleException(
                "MS-PRG",
                new InvalidOperationException("La reserva devuelta no contiene los datos mínimos."));
        }

        var estado = resultado.Estado.Trim().ToUpperInvariant();

        if (estado is not ("PENDIENTE" or "CONFIRMADA"))
        {
            throw ReservaPresupuestoRechazadaException.PorFaltaDeCupoOPresupuesto();
        }

        if (resultado.Cupos != 1 || resultado.Monto != montoPorPeriodo)
        {
            throw ReservaPresupuestoRechazadaException.PorFaltaDeCupoOPresupuesto();
        }

        return resultado;
    }

    private async Task<ResultadoCondicionesPrograma?> ObtenerCondicionesAsync(
        ResultadoAdjudicabilidad adjudicacion,
        CancellationToken cancellationToken)
    {
        try
        {
            return await _programas.ObtenerCondicionesAsync(
                adjudicacion.ProgramaBecaId!.Value,
                adjudicacion.CarreraId,
                adjudicacion.PeriodoAcademicoId,
                adjudicacion.UniversidadAliadaId,
                cancellationToken);
        }
        catch (Exception excepcion) when (
            !cancellationToken.IsCancellationRequested
            && excepcion is HttpRequestException or TimeoutException or TaskCanceledException)
        {
            throw new DependenciaNoDisponibleException("MS-PRG", excepcion);
        }
    }

    private static ProyeccionOtorgamiento CrearConfiguracionOficial(
        ResultadoCondicionesPrograma condiciones,
        ResultadoAdjudicabilidad adjudicacion)
    {
        if (condiciones.ProgramaBecaId != adjudicacion.ProgramaBecaId!.Value
            || condiciones.CarreraId != adjudicacion.CarreraId
            || condiciones.PeriodoAcademicoId != adjudicacion.PeriodoAcademicoId
            || condiciones.UniversidadAliadaId != adjudicacion.UniversidadAliadaId
            || condiciones.CostoMatricula.CarreraId != adjudicacion.CarreraId
            || condiciones.CostoMatricula.PeriodoAcademicoId != adjudicacion.PeriodoAcademicoId
            || condiciones.Convenio.UniversidadAliadaId != adjudicacion.UniversidadAliadaId)
        {
            throw new DependenciaNoDisponibleException(
                "MS-PRG",
                new InvalidOperationException(
                    "Las condiciones oficiales no coinciden con la postulación adjudicable."));
        }

        if (string.IsNullOrWhiteSpace(condiciones.Codigo)
            || string.IsNullOrWhiteSpace(condiciones.Nombre)
            || string.IsNullOrWhiteSpace(condiciones.Estado)
            || condiciones.DuracionPeriodos <= 0)
        {
            throw new ConfiguracionProgramaNoDisponibleException(
                adjudicacion.ProgramaBecaId!.Value,
                "MS-PRG devolvió una configuración de programa incompleta.");
        }

        return new ProyeccionOtorgamiento(
            new ProgramaOtorgamientoProyeccion(
                condiciones.ProgramaBecaId,
                condiciones.Codigo,
                condiciones.Nombre,
                condiciones.PoliticaCobertura,
                condiciones.CondicionesPermanencia,
                condiciones.PermiteAcumulacion,
                condiciones.RequiereCompromisoFirmado,
                condiciones.DuracionPeriodos,
                condiciones.Estado),
            new CostoMatriculaProyeccion(
                condiciones.CostoMatricula.CostoMatriculaReferenciaId,
                condiciones.CostoMatricula.MontoReferenciaMatricula,
                condiciones.CostoMatricula.Moneda,
                condiciones.CostoMatricula.Estado,
                condiciones.CostoMatricula.FechaVigenciaDesde,
                condiciones.CostoMatricula.FechaVigenciaHasta,
                condiciones.CostoMatricula.NumeroVersion),
            new ConvenioProyeccion(
                condiciones.Convenio.ConvenioId,
                condiciones.Convenio.Estado,
                condiciones.Convenio.FechaFin));
    }

    private async Task<Stream> GenerarCartaAsync(
        Guid becaId,
        string codigoBeca,
        Guid ofertaId,
        ResultadoAdjudicabilidad adjudicacion,
        ProyeccionOtorgamiento proyeccion,
        decimal montoPorPeriodo,
        DateTimeOffset fechaVencimiento,
        CancellationToken cancellationToken)
    {
        try
        {
            return await _generadorCarta.GenerarAsync(
                new DatosCartaOferta(
                    becaId,
                    ofertaId,
                    adjudicacion.NombreEstudiante.Trim(),
                    proyeccion.Programa.Nombre,
                    adjudicacion.PeriodoCodigo,
                    proyeccion.Programa.PoliticaCobertura,
                    montoPorPeriodo,
                    DateOnly.FromDateTime(fechaVencimiento.UtcDateTime),
                    codigoBeca),
                cancellationToken);
        }
        catch (Exception excepcion) when (!cancellationToken.IsCancellationRequested)
        {
            throw new DependenciaNoDisponibleException("generador-carta", excepcion);
        }
    }

    private async Task<Stream> GenerarPlantillaAsync(
        Guid becaId,
        string codigoBeca,
        ResultadoAdjudicabilidad adjudicacion,
        ProyeccionOtorgamiento proyeccion,
        decimal montoPorPeriodo,
        DateOnly fechaEmision,
        CancellationToken cancellationToken)
    {
        try
        {
            return await _generadorPlantilla.GenerarAsync(
                new DatosPlantillaCompromiso(
                    becaId,
                    codigoBeca,
                    adjudicacion.NombreEstudiante.Trim(),
                    adjudicacion.NumeroDocumentoEstudiante.Trim(),
                    proyeccion.Programa.Nombre,
                    adjudicacion.PeriodoCodigo,
                    proyeccion.Programa.PoliticaCobertura,
                    montoPorPeriodo,
                    proyeccion.Programa.DuracionPeriodos,
                    proyeccion.Programa.CondicionesPermanencia,
                    fechaEmision),
                cancellationToken);
        }
        catch (Exception excepcion) when (!cancellationToken.IsCancellationRequested)
        {
            throw new DependenciaNoDisponibleException(
                "generador-plantilla-compromiso",
                excepcion);
        }
    }

    private async Task<ArchivoAlmacenado> SubirPdfAsync(
        Stream contenido,
        string rutaLogica,
        CancellationToken cancellationToken)
    {
        ArchivoAlmacenado archivo;

        try
        {
            archivo = await _almacenamiento.SubirAsync(
                contenido,
                TipoMimePdf,
                rutaLogica,
                cancellationToken);
        }
        catch (Exception excepcion) when (!cancellationToken.IsCancellationRequested)
        {
            throw new DependenciaNoDisponibleException("almacenamiento", excepcion);
        }

        if (string.IsNullOrWhiteSpace(archivo.Url) || !EsHashSha256Valido(archivo.HashSha256))
        {
            if (!string.IsNullOrWhiteSpace(archivo.Url))
            {
                await EliminarArchivoSilenciosoAsync(archivo.Url, cancellationToken);
            }

            throw new DependenciaNoDisponibleException(
                "almacenamiento",
                new InvalidOperationException("El almacenamiento devolvió una URL o un hash inválido."));
        }

        if (archivo.TamanioBytes <= 0)
        {
            await EliminarArchivoSilenciosoAsync(archivo.Url, cancellationToken);
            throw new DependenciaNoDisponibleException(
                "almacenamiento",
                new InvalidOperationException("El almacenamiento devolvió un tamaño inválido."));
        }

        return archivo;
    }

    private async Task<string> ProgramarExpiracionAsync(
        Guid ofertaId,
        DateTimeOffset fechaVencimiento,
        CancellationToken cancellationToken)
    {
        try
        {
            var referencia = await _programador.ProgramarAsync(
                ofertaId,
                fechaVencimiento,
                cancellationToken);

            if (string.IsNullOrWhiteSpace(referencia))
            {
                throw new InvalidOperationException("El planificador devolvió una referencia vacía.");
            }

            return referencia;
        }
        catch (Exception excepcion) when (!cancellationToken.IsCancellationRequested)
        {
            throw new DependenciaNoDisponibleException("planificador-expiracion", excepcion);
        }
    }

    private static IntencionEmisionOferta CrearIntencion(
        Guid becaId,
        Guid ofertaId,
        string codigoBeca,
        ResultadoAdjudicabilidad adjudicacion,
        ProyeccionOtorgamiento proyeccion,
        ResultadoReservaPresupuesto reserva,
        decimal montoPorPeriodo,
        decimal montoTotal,
        ArchivoAlmacenado archivo,
        string? urlPlantillaCompromiso,
        string referenciaJob,
        ContextoOperacion contexto,
        string? rolAutor,
        string? nombreAutor)
    {
        try
        {
            var datosBeca = new DatosCreacionBeca(
                    adjudicacion.PostulanteEstudianteId,
                    adjudicacion.NumeroDocumentoEstudiante,
                    adjudicacion.PostulacionId,
                    proyeccion.Programa.ProgramaBecaId,
                    adjudicacion.ConvocatoriaOrigenId,
                    adjudicacion.PeriodoAcademicoId,
                    proyeccion.Programa.DuracionPeriodos,
                    proyeccion.Programa.PoliticaCobertura,
                    proyeccion.CostoMatricula.CostoMatriculaReferenciaId,
                    montoPorPeriodo,
                    proyeccion.Programa.PermiteAcumulacion,
                    proyeccion.Programa.RequiereCompromisoFirmado,
                    codigoBeca,
                    urlPlantillaCompromiso,
                    proyeccion.Programa.Nombre,
                    adjudicacion.UniversidadAliadaId,
                    adjudicacion.CarreraId);
            var datosOferta = new DatosOfertaBeca(
                    adjudicacion.PostulacionId,
                    reserva.ReservaId,
                    montoPorPeriodo,
                    montoTotal,
                    proyeccion.Programa.DuracionPeriodos,
                    proyeccion.Programa.CondicionesPermanencia,
                    archivo.Url,
                    archivo.HashSha256,
                    TipoMimePdf,
                    archivo.TamanioBytes,
                    referenciaJob,
                    contexto.AutorizacionOtpId,
                    reserva.Monto);
            var intencion = new IntencionEmisionOferta(becaId, ofertaId,
                adjudicacion.PostulacionId, datosBeca, datosOferta, contexto,
                rolAutor, nombreAutor);
            _ = intencion.Reconstruir();
            return intencion;
        }
        catch (InvalidOperationException excepcion)
        {
            throw new ConflictoOperacionException(excepcion.Message);
        }
        catch (ArgumentException excepcion)
        {
            throw new SolicitudInvalidaException(excepcion.Message);
        }
    }

    private async Task CompensarAsync(
        string? referenciaJob,
        string? urlCarta,
        string? urlPlantilla)
    {
        if (!string.IsNullOrWhiteSpace(referenciaJob))
        {
            try
            {
                await _programador.CancelarAsync(referenciaJob, CancellationToken.None);
            }
            catch
            {
                // Compensación best-effort: el job es idempotente y la oferta no existe.
            }
        }

        if (!string.IsNullOrWhiteSpace(urlCarta))
        {
            await EliminarArchivoSilenciosoAsync(urlCarta, CancellationToken.None);
        }

        if (!string.IsNullOrWhiteSpace(urlPlantilla))
        {
            await EliminarArchivoSilenciosoAsync(urlPlantilla, CancellationToken.None);
        }
    }

    private async Task EliminarArchivoSilenciosoAsync(string url, CancellationToken cancellationToken)
    {
        try
        {
            await _almacenamiento.EliminarAsync(url, cancellationToken);
        }
        catch
        {
            // Compensación best-effort: se prioriza el error original.
        }
    }

    private static void ValidarRespuestaAdjudicabilidad(
        ResultadoAdjudicabilidad adjudicacion,
        Guid postulacionSolicitada)
    {
        if (adjudicacion.PostulacionId != Guid.Empty
            && adjudicacion.PostulacionId != postulacionSolicitada)
        {
            throw new DependenciaNoDisponibleException(
                "MS-POS",
                new InvalidOperationException("La postulación devuelta no coincide con la solicitada."));
        }

        if (adjudicacion.ProgramaBecaId is null
            || adjudicacion.ProgramaBecaId == Guid.Empty
            || adjudicacion.PeriodoAcademicoId == Guid.Empty
            || adjudicacion.UniversidadAliadaId == Guid.Empty
            || adjudicacion.CarreraId == Guid.Empty
            || adjudicacion.PostulanteEstudianteId == Guid.Empty
            || string.IsNullOrWhiteSpace(adjudicacion.NombreEstudiante)
            || string.IsNullOrWhiteSpace(adjudicacion.NumeroDocumentoEstudiante)
            || adjudicacion.ConvocatoriaOrigenId == Guid.Empty)
        {
            throw new DependenciaNoDisponibleException(
                "MS-POS",
                new InvalidOperationException("La respuesta de adjudicabilidad está incompleta."));
        }
    }

    private void ValidarProyeccion(
        ProyeccionOtorgamiento proyeccion,
        DateOnly fechaOperacion)
    {
        var programa = proyeccion.Programa;

        if (!string.Equals(programa.Estado, "ACTIVO", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(programa.Estado, "CONFIGURADO", StringComparison.OrdinalIgnoreCase))
        {
            _metricaConfiguracion.Registrar(IMetricaConfiguracionFaltante.RecursoPrograma);
            throw new ConfiguracionProgramaNoDisponibleException(
                programa.ProgramaBecaId,
                "El programa de becas no está activo para emitir ofertas.");
        }

        if (programa.DuracionPeriodos <= 0)
        {
            _metricaConfiguracion.Registrar(IMetricaConfiguracionFaltante.RecursoPrograma);
            throw new ConfiguracionProgramaNoDisponibleException(
                programa.ProgramaBecaId,
                "La duración del programa debe ser mayor que cero.");
        }

        var costo = proyeccion.CostoMatricula;

        if (!string.Equals(costo.Estado, "VIGENTE", StringComparison.OrdinalIgnoreCase)
            || costo.FechaVigenciaDesde > fechaOperacion
            || (costo.FechaVigenciaHasta is { } hasta && hasta < fechaOperacion))
        {
            _metricaConfiguracion.Registrar(
                IMetricaConfiguracionFaltante.RecursoCostoMatricula);
            throw new ConfiguracionProgramaNoDisponibleException(
                programa.ProgramaBecaId,
                "No existe un costo de matrícula vigente para la carrera y el periodo.");
        }

        if (string.Equals(proyeccion.Convenio.Estado, "VENCIDO", StringComparison.OrdinalIgnoreCase)
            || proyeccion.Convenio.FechaFin < fechaOperacion)
        {
            _metricaConfiguracion.Registrar(IMetricaConfiguracionFaltante.RecursoConvenio);
            throw ReservaPresupuestoRechazadaException.PorConvenioVencido();
        }

        if (!string.Equals(proyeccion.Convenio.Estado, "VIGENTE", StringComparison.OrdinalIgnoreCase))
        {
            _metricaConfiguracion.Registrar(IMetricaConfiguracionFaltante.RecursoConvenio);
            throw new ConfiguracionProgramaNoDisponibleException(
                programa.ProgramaBecaId,
                "El convenio con la universidad no está vigente para emitir ofertas.");
        }
    }

    private static bool EsHashSha256Valido(string? hash)
    {
        if (hash is null || hash.Length != 64)
        {
            return false;
        }

        foreach (var caracter in hash)
        {
            if (!Uri.IsHexDigit(caracter))
            {
                return false;
            }
        }

        return true;
    }
}
