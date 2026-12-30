using Ascenso.Programas.Application.Convocatorias.Abstracciones;
using Ascenso.Programas.Application.Donantes.Abstracciones;
using Ascenso.Programas.Application.Programas.Abstracciones;
using Ascenso.Programas.Application.Programas.Comandos.ActivarReservaInterna;
using Ascenso.Programas.Application.Programas.Comandos.ConfigurarCalendarioAcademico;
using Ascenso.Programas.Application.Programas.Comandos.ConfigurarPlanDesembolsos;
using Ascenso.Programas.Application.Programas.Comandos.ConfirmarReservaInterna;
using Ascenso.Programas.Application.Programas.Comandos.LiberarCupoOcupadoInterno;
using Ascenso.Programas.Application.Programas.Comandos.LiberarReservaInterna;
using Ascenso.Programas.Application.Programas.Comandos.RegistrarMovimientoPresupuestoInterno;
using Ascenso.Programas.Application.Programas.Comandos.ReservarPresupuestoInterno;
using Ascenso.Programas.Application.Programas.Consultas.ObtenerCalendarioAcademicoInterno;
using Ascenso.Programas.Application.Programas.Consultas.ObtenerCondicionesProgramaInterno;
using Ascenso.Programas.Application.Programas.Consultas.ObtenerDisponibilidadProgramaInterno;
using Ascenso.Programas.Application.Programas.Consultas.ObtenerDisponibilidadRenovacionInterna;
using Ascenso.Programas.Application.Programas.Consultas.ObtenerPeriodoSiguienteRenovacionInterno;
using Ascenso.Programas.Application.Programas.Consultas.ObtenerPlanDesembolsosInterno;
using Ascenso.Programas.Application.Programas.Consultas.ObtenerPlanRenovacionInterno;
using Ascenso.Programas.Application.Programas.Consultas.ObtenerPoliticaPausaInterna;
using Ascenso.Programas.Application.Programas.Consultas.ObtenerVentanaRenovacionInterna;
using Ascenso.Programas.Application.Programas.DTOs;
using Ascenso.Programas.Application.Programas.EventosIntegracion;
using Ascenso.Programas.Application.Universidades.Abstracciones;
using Ascenso.Programas.Application.Universidades.Consultas.ConsultarUniversidadesActivasInterno;
using Ascenso.Programas.Application.Universidades.Consultas.ValidarUniversidadInterno;
using Ascenso.Programas.Domain.Enums;
using Ascenso.Programas.Domain.Excepciones;
using Ascenso.Programas.Domain.Interfaces;
using Ascenso.Programas.Domain.Programas.Agregados;
using Ascenso.Programas.Domain.Programas.Entidades;
using Ascenso.Programas.Domain.Programas.ObjetosValor;
using Ascenso.Programas.Domain.Universidades.Agregados;
using Ascenso.Programas.Domain.Universidades.ObjetosValor;
using FluentAssertions;
using FluentValidation;
using NSubstitute;

namespace Ascenso.Programas.Application.Tests.Programas;

public sealed class ContratosInternosApplicationTests
{
    private static readonly Guid _actorId = Guid.Parse("01966000-0000-7000-8000-000000000591");
    private static readonly DateTimeOffset _ahoraFijo = new(2026, 6, 15, 12, 0, 0, TimeSpan.Zero);

    private readonly IProgramaInternoReader _programaReader = Substitute.For<IProgramaInternoReader>();
    private readonly IUniversidadInternaReader _universidadReader = Substitute.For<IUniversidadInternaReader>();
    private readonly IProgramaBecaRepository _programaRepository = Substitute.For<IProgramaBecaRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IIntegrationEventPublisher _eventPublisher = Substitute.For<IIntegrationEventPublisher>();
    private readonly RelojFijo _reloj = new(_ahoraFijo);

    private static (ProgramaBeca Programa, UniversidadAliada Universidad, Guid CarreraId, Guid PeriodoId) CrearEscenarioCondiciones(
        bool convenioVigente = true,
        bool universidadActiva = true)
    {
        var periodoId = Guid.Parse("01966000-0000-7000-8000-000000000592");
        var fechaFinConvenio = convenioVigente
            ? new DateOnly(2027, 12, 31)
            : new DateOnly(2025, 12, 31);

        var universidad = UniversidadAliada.CrearConConvenioInicial(
            "UCAB",
            "Universidad Católica Andrés Bello",
            "Montalbán, Caracas",
            new ContactoEnlace("Laura Ríos", "lrios@ucab.edu.ve", "+58 212 4074111"),
            null,
            null,
            "CONV-UCAB-01",
            "Convenio vigente",
            new DateOnly(2024, 1, 1),
            fechaFinConvenio,
            "/universidades/ucab/convenio.pdf",
            permiteIntercambioAutomaticoDatos: true,
            _actorId,
            _ahoraFijo);

        if (!convenioVigente)
        {
            universidad.MarcarConvenioVencido(universidad.Convenios.Single().Id, _actorId, _ahoraFijo);
        }

        var carrera = universidad.AgregarCarreraElegible("ING-INF", "Ingeniería Informática", 10, _actorId, _ahoraFijo);
        universidad.ActualizarCostoMatricula(carrera.Id, periodoId.ToString("D"), 1800.00m, "USD", _actorId, _ahoraFijo);

        if (!universidadActiva)
        {
            typeof(UniversidadAliada)
                .GetProperty(nameof(UniversidadAliada.Estado))!
                .SetValue(universidad, EstadoUniversidad.Inactiva);
        }

        var programa = ProgramaBeca.Crear(
            "BECA-UCAB",
            "Beca Excelencia UCAB",
            "Beca completa",
            new PoliticaCobertura(ModalidadCobertura.Total, 100.00m, 0.00m, "USD"),
            10,
            8,
            periodoId.ToString("D"),
            new DateOnly(2026, 1, 1),
            new DateOnly(2026, 12, 31),
            permiteAcumulacion: false,
            requiereCompromisoFirmado: true,
            null,
            _actorId,
            _ahoraFijo);

        programa.AsignarFondoDonante(Guid.NewGuid(), periodoId.ToString("D"), 30000.00m, _actorId, _ahoraFijo);
        programa.ConfigurarElegibilidadYPermanencia(
            new CriteriosElegibilidadPrograma(15.00m, 17, 25, 1200.00m, [universidad.Id], [carrera.Id]),
            new CondicionesPermanencia(14.50m, 4, 1, 12, FrecuenciaReporteAcademico.Semestral, ConsecuenciaIncumplimiento.Suspension, 0.50m, 2, true),
            todasLasUniversidadesTienenConvenioVigente: true,
            todasLasCarrerasSonElegibles: true,
            _actorId,
            _ahoraFijo);
        programa.Activar(_actorId, _ahoraFijo);

        return (programa, universidad, carrera.Id, periodoId);
    }

    [Fact]
    public async Task Debe_DevolverCondicionesCompletasConFechasDateOnly_Cuando_ConvenioYArancelEstanVigentes()
    {
        var (programa, universidad, carreraId, periodoId) = CrearEscenarioCondiciones(convenioVigente: true);
        var carrera = universidad.Carreras.Single();
        var costo = carrera.CostosMatricula.Single();

        _programaReader.ObtenerDatosCondicionesAsync(programa.Id, carreraId, periodoId, Arg.Any<CancellationToken>())
            .Returns(new DatosCondicionesProgramaInterno(programa, universidad, carrera, costo));

        var handler = new ObtenerCondicionesProgramaInternoQueryHandler(_programaReader, _reloj);
        var resultado = await handler.HandleAsync(new ObtenerCondicionesProgramaInternoQuery(programa.Id, carreraId, periodoId));

        resultado.ProgramaBecaId.Should().Be(programa.Id);
        resultado.Codigo.Should().Be("BECA-UCAB");
        resultado.CarreraId.Should().Be(carreraId);
        resultado.PeriodoAcademicoId.Should().Be(periodoId);
        resultado.UniversidadAliadaId.Should().Be(universidad.Id);
        resultado.PoliticaCobertura.Modalidad.Should().Be("TOTAL");
        resultado.CondicionesPermanencia.ConsecuenciaIncumplimiento.Should().Be("SUSPENSION");
        resultado.CostoMatricula.MontoReferenciaMatricula.Should().Be(1800.00m);
        resultado.CostoMatricula.FechaVigenciaDesde.Should().Be(new DateOnly(2026, 6, 15));
        resultado.CostoMatricula.FechaVigenciaHasta.Should().BeNull();
        resultado.Convenio.Estado.Should().Be("VIGENTE");
        resultado.Convenio.FechaFin.Should().Be(new DateOnly(2027, 12, 31));
    }

    [Fact]
    public async Task Debe_RechazarCondicionesCon422ConvenioVencido_Cuando_UniversidadNoTieneConvenioVigente()
    {
        var (programa, universidad, carreraId, periodoId) = CrearEscenarioCondiciones(convenioVigente: false);
        var carrera = universidad.Carreras.Single();
        var costo = carrera.CostosMatricula.Single();

        _programaReader.ObtenerDatosCondicionesAsync(programa.Id, carreraId, periodoId, Arg.Any<CancellationToken>())
            .Returns(new DatosCondicionesProgramaInterno(programa, universidad, carrera, costo));

        var handler = new ObtenerCondicionesProgramaInternoQueryHandler(_programaReader, _reloj);

        var accion = async () => await handler.HandleAsync(
            new ObtenerCondicionesProgramaInternoQuery(programa.Id, carreraId, periodoId));

        var excepcion = (await accion.Should().ThrowAsync<ConvenioUniversidadVencidoException>()).Which;
        excepcion.EstadoHttp.Should().Be(422);
        excepcion.Codigo.Should().Be("CONVENIO_VENCIDO");
    }

    [Fact]
    public async Task Debe_CalcularDisponibilidadBrutaSinDobleDescuentoConRenovacionesPendientes()
    {
        var (programa, _, _, periodoId) = CrearEscenarioCondiciones();
        // Programa inicia con 30,000.00. Reservamos 2,500.00 de renovación (PresupuestoDisponible pasa a 27,500.00).
        programa.ReservarPresupuesto(
            Guid.NewGuid(),
            periodoId.ToString("D"),
            2500.00m,
            "Renovación pendiente",
            _actorId,
            _ahoraFijo);

        _programaReader.ObtenerDatosDisponibilidadAsync(programa.Id, Arg.Any<CancellationToken>())
            .Returns(new DatosDisponibilidadProgramaInterna(programa, 2500.00m));

        var handler = new ObtenerDisponibilidadProgramaInternoQueryHandler(_programaReader);
        var resultado = await handler.HandleAsync(new ObtenerDisponibilidadProgramaInternoQuery(programa.Id));

        resultado.ProgramaBecaId.Should().Be(programa.Id);
        resultado.Moneda.Should().Be("USD");
        resultado.PresupuestoDisponible.Should().Be(30000.00m);
        resultado.ComprometidoRenovacionesPendientes.Should().Be(2500.00m);
        resultado.CuposDisponibles.Should().Be(9);

        // Simula cálculo exacto de DisponibilidadProgramaRanking en MS-POS: no produce doble descuento.
        var efectivoEnMsPos = Math.Max(0.00m, resultado.PresupuestoDisponible - resultado.ComprometidoRenovacionesPendientes);
        efectivoEnMsPos.Should().Be(programa.PresupuestoDisponible);
    }

    [Fact]
    public async Task Debe_ConsultarUniversidadesActivasConConvenioVigente_YValidarPorId()
    {
        var (_, activa, _, _) = CrearEscenarioCondiciones(convenioVigente: true, universidadActiva: true);
        var (_, vencida, _, _) = CrearEscenarioCondiciones(convenioVigente: false, universidadActiva: true);
        var (_, inactiva, _, _) = CrearEscenarioCondiciones(convenioVigente: true, universidadActiva: false);

        _universidadReader.ObtenerActivasConConveniosYCarrerasAsync(Arg.Any<CancellationToken>())
            .Returns([activa, vencida, inactiva]);
        _universidadReader.ObtenerPorIdConConveniosYCarrerasAsync(vencida.Id, Arg.Any<CancellationToken>())
            .Returns(vencida);

        var handlerActivas = new ConsultarUniversidadesActivasInternoQueryHandler(_universidadReader, _reloj);
        var activas = await handlerActivas.HandleAsync(new ConsultarUniversidadesActivasInternoQuery());

        activas.Should().ContainSingle(item => item.Id == activa.Id && item.TieneConvenioVigente);

        var handlerValidar = new ValidarUniversidadInternoQueryHandler(_universidadReader, _reloj);
        var validacionVencida = await handlerValidar.HandleAsync(new ValidarUniversidadInternoQuery(vencida.Id));

        validacionVencida.Id.Should().Be(vencida.Id);
        validacionVencida.Estado.Should().Be("ACTIVA");
        validacionVencida.TieneConvenioVigente.Should().BeFalse();
    }

    [Fact]
    public async Task Debe_GarantizarIdempotenciaRealEnReservarConfirmarActivar_YDetectarConflictos()
    {
        var (programa, _, _, periodoId) = CrearEscenarioCondiciones();
        var ofertaId = Guid.Parse("01966000-0000-7000-8000-000000000599");
        var store = new IdempotenciaStoreEnMemoria();

        ReservaPresupuestaria? reservaCreada = null;
        var llamadasRepositorioReserva = 0;

        _programaRepository.ReservarPresupuestoInternoAtomicoAsync(
                programa.Id,
                TipoReservaPresupuestaria.OfertaBeca,
                ofertaId,
                periodoId.ToString("D"),
                2000.00m,
                1,
                Arg.Any<string>(),
                _actorId,
                _ahoraFijo,
                _ahoraFijo.AddMinutes(5),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                llamadasRepositorioReserva++;
                var (reserva, mov, _) = programa.ReservarPresupuesto(
                    ofertaId,
                    periodoId.ToString("D"),
                    2000.00m,
                    "Reserva interna OFERTA_BECA",
                    _actorId,
                    _ahoraFijo);
                reservaCreada = reserva;
                return (programa, reserva, mov);
            });

        _programaRepository.ObtenerPorIdAsync(programa.Id, Arg.Any<CancellationToken>())
            .Returns(programa);

        var reservarHandler = new ReservarPresupuestoInternoCommandHandler(
            _programaRepository,
            store,
            _unitOfWork,
            _eventPublisher,
            _reloj,
            new ReservarPresupuestoInternoCommandValidator());

        var comandoReservar = new ReservarPresupuestoInternoCommand(
            programa.Id,
            $"oferta-{ofertaId}",
            "OFERTA_BECA",
            ofertaId,
            periodoId,
            2000.00m,
            1,
            _actorId);

        var res1 = await reservarHandler.HandleAsync(comandoReservar);
        res1.EsReintento.Should().BeFalse();
        res1.Datos.Estado.Should().Be("PENDIENTE");
        res1.Datos.ExpiraEn.Should().Be(_ahoraFijo.AddMinutes(5));

        // Confirmar y Activar la reserva
        var confirmarHandler = new ConfirmarReservaInternaCommandHandler(
            _programaRepository,
            store,
            _unitOfWork,
            _reloj,
            new ConfirmarReservaInternaCommandValidator());
        var activarHandler = new ActivarReservaInternaCommandHandler(
            _programaRepository,
            store,
            _unitOfWork,
            _eventPublisher,
            _reloj,
            new ActivarReservaInternaCommandValidator());

        var resConfirmar = await confirmarHandler.HandleAsync(
            new ConfirmarReservaInternaCommand(programa.Id, reservaCreada!.Id, $"confirmar-{ofertaId}", _actorId));
        resConfirmar.EsReintento.Should().BeFalse();
        resConfirmar.Datos.Estado.Should().Be("CONFIRMADA");

        var resActivar = await activarHandler.HandleAsync(
            new ActivarReservaInternaCommand(programa.Id, reservaCreada.Id, $"activar-{ofertaId}", _actorId));
        resActivar.EsReintento.Should().BeFalse();
        resActivar.Datos.Estado.Should().Be("ACTIVADA");

        // Reintento tardío del POST /reservas original aun cuando la reserva ya está ACTIVADA.
        var reintentoReservar = await reservarHandler.HandleAsync(comandoReservar);
        reintentoReservar.EsReintento.Should().BeTrue();
        reintentoReservar.Datos.ReservaId.Should().Be(res1.Datos.ReservaId);
        reintentoReservar.Datos.Estado.Should().Be("PENDIENTE");
        llamadasRepositorioReserva.Should().Be(1);

        // Reintento con misma Idempotency-Key pero distinto monto -> 409 IDEMPOTENCY_KEY_CONFLICTO.
        var conflicto = async () => await reservarHandler.HandleAsync(
            comandoReservar with { Monto = 3500.00m });
        (await conflicto.Should().ThrowAsync<IdempotencyKeyConflictoException>()).Which.EstadoHttp.Should().Be(409);

        // Clave vacía -> 400 IDEMPOTENCY_KEY_REQUERIDA.
        var sinClave = async () => await reservarHandler.HandleAsync(
            comandoReservar with { ClaveIdempotencia = " " });
        (await sinClave.Should().ThrowAsync<IdempotencyKeyRequeridaException>()).Which.EstadoHttp.Should().Be(400);
    }

    [Fact]
    public async Task Debe_RechazarSinCupoOPresupuestoYLiberarConIdempotencia()
    {
        var (programa, _, _, periodoId) = CrearEscenarioCondiciones();
        var store = new IdempotenciaStoreEnMemoria();

        _programaRepository.ReservarPresupuestoInternoAtomicoAsync(
                Arg.Any<Guid>(),
                Arg.Any<TipoReservaPresupuestaria>(),
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<decimal>(),
                Arg.Any<int>(),
                Arg.Any<string>(),
                Arg.Any<Guid>(),
                Arg.Any<DateTimeOffset>(),
                Arg.Any<DateTimeOffset>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>())
            .Returns<ValueTuple<ProgramaBeca, ReservaPresupuestaria, MovimientoPresupuestario>>(
                _ => throw new SinCupoOPresupuestoException(programa.Id, 50000.00m, 1));

        var reservarHandler = new ReservarPresupuestoInternoCommandHandler(
            _programaRepository,
            store,
            _unitOfWork,
            _eventPublisher,
            _reloj,
            new ReservarPresupuestoInternoCommandValidator());

        var ofertaId = Guid.NewGuid();
        var fallo = async () => await reservarHandler.HandleAsync(new ReservarPresupuestoInternoCommand(
            programa.Id,
            $"oferta-{ofertaId}",
            "OFERTA_BECA",
            ofertaId,
            periodoId,
            50000.00m,
            1,
            _actorId));

        (await fallo.Should().ThrowAsync<SinCupoOPresupuestoException>())
            .Which.Codigo.Should().Be("SIN_CUPO_O_PRESUPUESTO");

        // Liberar con idempotencia
        var (reserva, _, _) = programa.ReservarPresupuesto(
            ofertaId,
            periodoId.ToString("D"),
            1500.00m,
            "Reserva a liberar",
            _actorId,
            _ahoraFijo);
        _programaRepository.ObtenerPorIdAsync(programa.Id, Arg.Any<CancellationToken>()).Returns(programa);

        var liberarHandler = new LiberarReservaInternaCommandHandler(
            _programaRepository,
            store,
            _unitOfWork,
            _eventPublisher,
            _reloj,
            new LiberarReservaInternaCommandValidator());

        var resLiberar = await liberarHandler.HandleAsync(
            new LiberarReservaInternaCommand(programa.Id, reserva.Id, $"liberar-{ofertaId}", null, _actorId));
        resLiberar.EsReintento.Should().BeFalse();
        resLiberar.Datos.Estado.Should().Be("LIBERADA");

        var reintentoLiberar = await liberarHandler.HandleAsync(
            new LiberarReservaInternaCommand(programa.Id, reserva.Id, $"liberar-{ofertaId}", null, _actorId));
        reintentoLiberar.EsReintento.Should().BeTrue();
        reintentoLiberar.Datos.Estado.Should().Be("LIBERADA");
    }

    [Fact]
    public async Task Debe_CompletarCicloReservaActivadaALiberadaConIdempotenciaYRechazarSiYaLiquidada()
    {
        var (programa, _, _, periodoId) = CrearEscenarioCondiciones();
        var presupuestoInicial = programa.PresupuestoDisponible;
        var cuposIniciales = programa.CuposDisponibles;
        var store = new IdempotenciaStoreEnMemoria();
        var ofertaId = Guid.NewGuid();
        var (reserva, _, _) = programa.ReservarPresupuesto(
            ofertaId,
            periodoId.ToString("D"),
            2000.00m,
            "Reserva oferta ciclo completo",
            _actorId,
            _ahoraFijo);
        programa.ConfirmarReservaInterna(reserva.Id, _actorId, _ahoraFijo.AddMinutes(1));
        programa.ActivarReservaInterna(reserva.Id, _actorId, _ahoraFijo.AddMinutes(2));

        _programaRepository.ObtenerPorIdAsync(programa.Id, Arg.Any<CancellationToken>()).Returns(programa);
        _programaRepository.ReferenciaTieneCierreTerminalEnProgramaAsync(programa.Id, ofertaId, Arg.Any<CancellationToken>())
            .Returns(false);

        var liberarHandler = new LiberarReservaInternaCommandHandler(
            _programaRepository,
            store,
            _unitOfWork,
            _eventPublisher,
            _reloj,
            new LiberarReservaInternaCommandValidator());

        var clave = $"liberar-activada-{ofertaId}";
        var res1 = await liberarHandler.HandleAsync(
            new LiberarReservaInternaCommand(programa.Id, reserva.Id, clave, "Revocación acordada", _actorId));
        res1.EsReintento.Should().BeFalse();
        res1.Datos.Estado.Should().Be("LIBERADA");
        programa.ComprometidoBecasActivas.Should().Be(0.00m);
        programa.CuposOcupados.Should().Be(0);
        programa.PresupuestoDisponible.Should().Be(presupuestoInicial);
        programa.CuposDisponibles.Should().Be(cuposIniciales);

        // Reintento con la misma Idempotency-Key devuelve 200 OK cacheado sin doble descuento.
        var res2 = await liberarHandler.HandleAsync(
            new LiberarReservaInternaCommand(programa.Id, reserva.Id, clave, "Revocación acordada", _actorId));
        res2.EsReintento.Should().BeTrue();
        res2.Datos.Estado.Should().Be("LIBERADA");
        programa.PresupuestoDisponible.Should().Be(presupuestoInicial);
        programa.CuposDisponibles.Should().Be(cuposIniciales);

        // Otra reserva activada cuya referencia ya tiene cierre terminal -> 409 RESERVA_YA_LIQUIDADA_POR_MOVIMIENTO.
        var oferta2 = Guid.NewGuid();
        var (reserva2, _, _) = programa.ReservarPresupuesto(
            oferta2,
            periodoId.ToString("D"),
            1500.00m,
            "Reserva oferta 2",
            _actorId,
            _ahoraFijo.AddMinutes(3));
        programa.ConfirmarReservaInterna(reserva2.Id, _actorId, _ahoraFijo.AddMinutes(4));
        programa.ActivarReservaInterna(reserva2.Id, _actorId, _ahoraFijo.AddMinutes(5));
        _programaRepository.ReferenciaTieneCierreTerminalEnProgramaAsync(programa.Id, oferta2, Arg.Any<CancellationToken>())
            .Returns(true);

        var intentoDuplicado = async () => await liberarHandler.HandleAsync(
            new LiberarReservaInternaCommand(programa.Id, reserva2.Id, $"liberar-activada-{oferta2}", "Cierre duplicado", _actorId));
        (await intentoDuplicado.Should().ThrowAsync<ReservaYaLiquidadaPorMovimientoException>())
            .Which.Codigo.Should().Be("RESERVA_YA_LIQUIDADA_POR_MOVIMIENTO");
        reserva2.Estado.Should().Be(EstadoReservaPresupuestaria.Activada);
    }

    [Fact]
    public void Debe_ExigirReservaYSaldoJuntosEnConclusionYProtegerLaContinuidadSinOrigen()
    {
        var concluir = new LiberarCupoOcupadoInternoCommand(Guid.NewGuid(), Guid.NewGuid(), "cierre",
            Guid.NewGuid(), "CONCLUSION_RENOVACION", _actorId, ReservaId: Guid.NewGuid(), MontoPendiente: 0m);
        var cierre = new LiberarCupoOcupadoInternoCommandValidator();
        cierre.Validate(concluir).IsValid.Should().BeTrue();
        cierre.Validate(concluir with { MontoPendiente = null }).IsValid.Should().BeFalse();
        cierre.Validate(concluir with { ReservaId = null }).IsValid.Should().BeFalse();
        cierre.Validate(concluir with { ReservaId = null, MontoPendiente = null }).IsValid.Should().BeTrue();

        var renovar = new ReservarPresupuestoInternoCommand(Guid.NewGuid(), "continuidad", "RENOVACION",
            Guid.NewGuid(), Guid.NewGuid(), 1500m, 0, _actorId, BecaAnteriorId: Guid.NewGuid(),
            ReservaAnteriorId: Guid.NewGuid(), SaldoAnterior: 0m);
        var continuidad = new ReservarPresupuestoInternoCommandValidator();
        continuidad.Validate(renovar).IsValid.Should().BeTrue();
        continuidad.Validate(renovar with { ReservaAnteriorId = null }).IsValid.Should().BeFalse();
        continuidad.Validate(renovar with { ReservaAnteriorId = Guid.Empty }).IsValid.Should().BeFalse();
        continuidad.Validate(renovar with { Cupos = 1 }).IsValid.Should().BeFalse();
    }

    [Fact]
    public async Task Debe_LiberarCupoOcupadoPorConclusionConIdempotenciaYEvitarDobleCierreConRevocacion()
    {
        var (programa, _, _, periodoId) = CrearEscenarioCondiciones();
        var cuposIniciales = programa.CuposDisponibles;
        var store = new IdempotenciaStoreEnMemoria();
        var becaId = Guid.NewGuid();
        var (reserva, _, _) = programa.ReservarPresupuesto(
            Guid.NewGuid(),
            periodoId.ToString("D"),
            2000.00m,
            "Reserva beca activa",
            _actorId,
            _ahoraFijo);
        programa.ConfirmarReservaInterna(reserva.Id, _actorId, _ahoraFijo.AddMinutes(1));
        programa.ActivarReservaInterna(reserva.Id, _actorId, _ahoraFijo.AddMinutes(2));

        _programaRepository.ObtenerPorIdAsync(programa.Id, Arg.Any<CancellationToken>()).Returns(programa);
        _programaRepository.BecaTieneCierreTerminalEnProgramaAsync(programa.Id, becaId, Arg.Any<CancellationToken>())
            .Returns(false);

        var cupoHandler = new LiberarCupoOcupadoInternoCommandHandler(
            _programaRepository,
            store,
            _unitOfWork,
            _reloj,
            new LiberarCupoOcupadoInternoCommandValidator());

        var clave = $"concluir-beca-{becaId}-{periodoId}";
        var cmd = new LiberarCupoOcupadoInternoCommand(
            programa.Id,
            becaId,
            clave,
            periodoId,
            "CONCLUSION_RENOVACION",
            _actorId);

        var res1 = await cupoHandler.HandleAsync(cmd);
        res1.EsReintento.Should().BeFalse();
        res1.Datos.ProgramaBecaId.Should().Be(programa.Id);
        res1.Datos.BecaId.Should().Be(becaId);
        res1.Datos.PeriodoAcademicoId.Should().Be(periodoId);
        res1.Datos.ClaveIdempotencia.Should().Be(clave);
        res1.Datos.Estado.Should().Be("LIBERADO");
        programa.CuposOcupados.Should().Be(0);
        programa.CuposDisponibles.Should().Be(cuposIniciales);

        // Reintento idempotente
        var res2 = await cupoHandler.HandleAsync(cmd);
        res2.EsReintento.Should().BeTrue();
        res2.Datos.LiberacionId.Should().Be(res1.Datos.LiberacionId);
        programa.CuposOcupados.Should().Be(0);

        // Conflicto de payload con misma clave -> 409 IDEMPOTENCY_KEY_CONFLICTO
        var conflicto = async () => await cupoHandler.HandleAsync(cmd with { Motivo = "OTRO_MOTIVO" });
        (await conflicto.Should().ThrowAsync<IdempotencyKeyConflictoException>())
            .Which.EstadoHttp.Should().Be(409);

        // Si se intenta revocar la misma beca ya liquidada con otra clave -> 409 BECA_YA_LIQUIDADA
        _programaRepository.BecaTieneCierreTerminalEnProgramaAsync(programa.Id, becaId, Arg.Any<CancellationToken>())
            .Returns(true);
        _programaRepository.BecaEstaSuspendidaEnProgramaAsync(programa.Id, becaId, Arg.Any<CancellationToken>())
            .Returns(false);

        var movHandler = new RegistrarMovimientoPresupuestoInternoCommandHandler(
            _programaRepository,
            store,
            _unitOfWork,
            _reloj,
            new RegistrarMovimientoPresupuestoInternoCommandValidator());

        var revocacionDuplicada = async () => await movHandler.HandleAsync(
            new RegistrarMovimientoPresupuestoInternoCommand(
                programa.Id,
                $"revocacion-{becaId:N}-2",
                becaId,
                periodoId,
                becaId,
                "REVOCACION",
                0.00m,
                _actorId));
        (await revocacionDuplicada.Should().ThrowAsync<BecaYaLiquidadaException>())
            .Which.Codigo.Should().Be("BECA_YA_LIQUIDADA");
    }

    [Fact]
    public async Task Debe_ConsultarCalendarioAcademicoInterno_YValidarAusenciaOInactividad()
    {
        var (programa, _, _, periodoId) = CrearEscenarioCondiciones();
        var calendario = programa.ConfigurarCalendarioAcademico(
            periodoId,
            new DateOnly(2027, 6, 15),
            new DateOnly(2027, 6, 20),
            new DateOnly(2027, 6, 30),
            true,
            _actorId,
            _ahoraFijo);

        _programaReader.ObtenerDatosCalendarioAcademicoAsync(programa.Id, periodoId, Arg.Any<CancellationToken>())
            .Returns(new DatosCalendarioAcademicoInterno(programa, calendario));

        var handler = new ObtenerCalendarioAcademicoInternoQueryHandler(_programaReader);

        var dto = await handler.HandleAsync(new ObtenerCalendarioAcademicoInternoQuery(programa.Id, periodoId));
        dto.ProgramaBecaId.Should().Be(programa.Id);
        dto.PeriodoAcademicoId.Should().Be(periodoId);
        dto.FechaLimiteReporteAcademico.Should().Be(new DateOnly(2027, 6, 15));
        dto.Activo.Should().BeTrue();

        // Parámetros vacíos -> ArgumentException (400)
        var vacio = async () => await handler.HandleAsync(new ObtenerCalendarioAcademicoInternoQuery(Guid.Empty, periodoId));
        await vacio.Should().ThrowAsync<ArgumentException>();

        // Programa inexistente -> 404 PROGRAMA_BECA_NO_ENCONTRADO
        var inexistenteId = Guid.NewGuid();
        _programaReader.ObtenerDatosCalendarioAcademicoAsync(inexistenteId, periodoId, Arg.Any<CancellationToken>())
            .Returns((DatosCalendarioAcademicoInterno?)null);
        var noEncontrado = async () => await handler.HandleAsync(new ObtenerCalendarioAcademicoInternoQuery(inexistenteId, periodoId));
        (await noEncontrado.Should().ThrowAsync<ProgramaBecaNoEncontradoException>())
            .Which.EstadoHttp.Should().Be(404);

        // Calendario inactivo -> 404 CALENDARIO_ACADEMICO_NO_ENCONTRADO
        programa.ConfigurarCalendarioAcademico(periodoId, new DateOnly(2027, 6, 15), null, null, false, _actorId, _ahoraFijo);
        var inactivo = async () => await handler.HandleAsync(new ObtenerCalendarioAcademicoInternoQuery(programa.Id, periodoId));
        (await inactivo.Should().ThrowAsync<CalendarioAcademicoNoEncontradoException>())
            .Which.EstadoHttp.Should().Be(404);

        // Programa cerrado -> 404 PROGRAMA_BECA_INACTIVO
        programa.CerrarPeriodo(periodoId.ToString("D"), "Cierre", true, _actorId, _ahoraFijo);
        var programaCerrado = async () => await handler.HandleAsync(new ObtenerCalendarioAcademicoInternoQuery(programa.Id, periodoId));
        (await programaCerrado.Should().ThrowAsync<ProgramaBecaInactivoException>())
            .Which.EstadoHttp.Should().Be(404);
    }

    [Fact]
    public async Task Debe_ConsultarPlanDesembolsosInterno_YValidarAusenciaOInactividad()
    {
        var (programa, _, _, periodoId) = CrearEscenarioCondiciones();
        var plan = programa.ConfigurarPlanDesembolsos(
            periodoId,
            FrecuenciaDesembolso.Mensual,
            DestinatarioPago.Becario,
            new DateOnly(2027, 1, 1),
            new DateOnly(2027, 6, 30),
            [
                new DefinicionCuotaPlanDesembolso(1, new DateOnly(2027, 2, 1), 40.00m),
                new DefinicionCuotaPlanDesembolso(2, new DateOnly(2027, 3, 1), 40.00m)
            ],
            true,
            _actorId,
            _ahoraFijo);

        _programaReader.ObtenerDatosPlanDesembolsosAsync(programa.Id, periodoId, Arg.Any<CancellationToken>())
            .Returns(new DatosPlanDesembolsosInterno(programa, plan));

        var handler = new ObtenerPlanDesembolsosInternoQueryHandler(_programaReader);

        var dto = await handler.HandleAsync(new ObtenerPlanDesembolsosInternoQuery(programa.Id, periodoId));
        dto.ProgramaBecaId.Should().Be(programa.Id);
        dto.PeriodoAcademicoId.Should().Be(periodoId);
        dto.Frecuencia.Should().Be("MENSUAL");
        dto.Destinatario.Should().Be("BECARIO");
        dto.FechaInicio.Should().Be(new DateOnly(2027, 1, 1));
        dto.FechaFin.Should().Be(new DateOnly(2027, 6, 30));
        dto.Cuotas.Should().HaveCount(2);
        dto.Cuotas[0].NumeroCuota.Should().Be(1);
        dto.Cuotas[0].Monto.Should().Be(40.00m);

        // Plan inactivo -> 404 PLAN_DESEMBOLSOS_NO_ENCONTRADO
        programa.ConfigurarPlanDesembolsos(
            periodoId,
            FrecuenciaDesembolso.Mensual,
            DestinatarioPago.Becario,
            new DateOnly(2027, 1, 1),
            new DateOnly(2027, 6, 30),
            [new DefinicionCuotaPlanDesembolso(1, new DateOnly(2027, 2, 1), 40.00m)],
            false,
            _actorId,
            _ahoraFijo);

        var planInactivo = async () => await handler.HandleAsync(new ObtenerPlanDesembolsosInternoQuery(programa.Id, periodoId));
        (await planInactivo.Should().ThrowAsync<PlanDesembolsosNoEncontradoException>())
            .Which.EstadoHttp.Should().Be(404);
    }

    [Fact]
    public async Task Debe_EjecutarComandosAdministrativosDeCalendarioYPlanDesembolsos()
    {
        var (programa, _, _, periodoId) = CrearEscenarioCondiciones();
        _programaRepository.ObtenerPorIdAsync(programa.Id, Arg.Any<CancellationToken>())
            .Returns(programa);

        var calHandler = new ConfigurarCalendarioAcademicoCommandHandler(
            _programaRepository,
            _unitOfWork,
            new ConfigurarCalendarioAcademicoCommandValidator(),
            _reloj);

        var calDto = await calHandler.HandleAsync(new ConfigurarCalendarioAcademicoCommand(
            programa.Id,
            periodoId,
            new DateOnly(2027, 6, 15),
            new DateOnly(2027, 6, 20),
            new DateOnly(2027, 6, 30),
            true,
            _actorId));

        calDto.FechaLimiteReporteAcademico.Should().Be(new DateOnly(2027, 6, 15));
        calDto.Activo.Should().BeTrue();

        var planHandler = new ConfigurarPlanDesembolsosCommandHandler(
            _programaRepository,
            _unitOfWork,
            new ConfigurarPlanDesembolsosCommandValidator(),
            _reloj);

        var planDto = await planHandler.HandleAsync(new ConfigurarPlanDesembolsosCommand(
            programa.Id,
            periodoId,
            "SEMESTRAL",
            "INSTITUCION",
            new DateOnly(2027, 1, 1),
            new DateOnly(2027, 6, 30),
            true,
            [new CuotaPlanDesembolsoInternoDto(1, new DateOnly(2027, 2, 1), 1200.00m)],
            _actorId));

        planDto.Frecuencia.Should().Be("SEMESTRAL");
        planDto.Destinatario.Should().Be("INSTITUCION");
        planDto.Cuotas.Should().ContainSingle();

        // Frecuencia inválida -> ValidationException
        var invalido = async () => await planHandler.HandleAsync(new ConfigurarPlanDesembolsosCommand(
            programa.Id,
            periodoId,
            "ANUAL",
            "BECARIO",
            new DateOnly(2027, 1, 1),
            new DateOnly(2027, 6, 30),
            true,
            [new CuotaPlanDesembolsoInternoDto(1, new DateOnly(2027, 2, 1), 100.00m)],
            _actorId));
        await invalido.Should().ThrowAsync<ValidationException>();

        await _unitOfWork.Received(2).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Debe_ConsultarLasCincoRutasDeRenovacionYPausa_YValidarErrores400Y404()
    {
        var (programa, universidad, carreraId, periodo1Id) = CrearEscenarioCondiciones();
        var periodo2Id = Guid.Parse("01966000-0000-7000-8000-000000000599");
        var costoP2 = universidad.ActualizarCostoMatricula(carreraId, periodo2Id.ToString("D"), 2000.00m, "USD", _actorId, _ahoraFijo);

        var calP1 = programa.ConfigurarCalendarioAcademico(
            periodo1Id,
            new DateOnly(2027, 6, 15),
            new DateOnly(2027, 6, 20),
            new DateOnly(2027, 6, 30),
            true,
            _actorId,
            _ahoraFijo,
            periodo2Id);

        var calP2 = programa.ConfigurarCalendarioAcademico(
            periodo2Id,
            new DateOnly(2027, 12, 15),
            new DateOnly(2027, 12, 1),
            new DateOnly(2027, 12, 20),
            true,
            _actorId,
            _ahoraFijo);

        // Cobertura TOTAL 100% sobre 2000.00 = 2000.00
        var planP2 = programa.ConfigurarPlanDesembolsos(
            periodo2Id,
            FrecuenciaDesembolso.Semestral,
            DestinatarioPago.Institucion,
            new DateOnly(2027, 7, 1),
            new DateOnly(2027, 12, 31),
            [
                new DefinicionCuotaPlanDesembolso(1, new DateOnly(2027, 8, 1), 1000.00m),
                new DefinicionCuotaPlanDesembolso(2, new DateOnly(2027, 11, 1), 1000.00m)
            ],
            true,
            _actorId,
            _ahoraFijo,
            costoP2.Id,
            requiereNuevaFirma: true,
            urlPlantillaCompromiso: "https://ascenso.edu/plantillas/compromiso-renovacion.pdf");

        _programaReader.ObtenerDatosCalendarioAcademicoAsync(programa.Id, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var pId = call.ArgAt<Guid>(1);
                var cal = programa.CalendariosAcademicos.SingleOrDefault(c => c.PeriodoAcademicoId == pId);
                return new DatosCalendarioAcademicoInterno(programa, cal);
            });
        _programaReader.ObtenerDatosPeriodoSiguienteRenovacionAsync(programa.Id, periodo1Id, Arg.Any<CancellationToken>())
            .Returns(new DatosPeriodoSiguienteRenovacionInterno(programa, calP1, calP2));
        _programaReader.ObtenerDatosPlanRenovacionAsync(programa.Id, periodo2Id, Arg.Any<CancellationToken>())
            .Returns(new DatosPlanRenovacionInterno(programa, planP2, costoP2));
        _programaReader.ObtenerProgramaPorIdAsync(programa.Id, Arg.Any<CancellationToken>())
            .Returns(programa);

        // 1. Ventana renovación
        var ventanaHandler = new ObtenerVentanaRenovacionInternaQueryHandler(_programaReader);
        var ventana = await ventanaHandler.HandleAsync(new ObtenerVentanaRenovacionInternaQuery(programa.Id, periodo2Id));
        ventana.VentanaRenovacionInicio.Should().Be(new DateOnly(2027, 12, 1));
        ventana.VentanaRenovacionFin.Should().Be(new DateOnly(2027, 12, 20));
        ventana.Activo.Should().BeTrue();
        ventana.PermiteRenovacionTardiaExcepcional.Should().BeTrue();

        // 2. Período siguiente
        var sigHandler = new ObtenerPeriodoSiguienteRenovacionInternoQueryHandler(_programaReader);
        var sig = await sigHandler.HandleAsync(new ObtenerPeriodoSiguienteRenovacionInternoQuery(programa.Id, periodo1Id));
        sig.PeriodoOrigenId.Should().Be(periodo1Id);
        sig.PeriodoSiguienteId.Should().Be(periodo2Id);
        sig.Ventana.PeriodoAcademicoId.Should().Be(periodo2Id);

        // 3. Plan de renovación (1:1 con PlanNuevoPeriodoProgramaClient)
        var planRenHandler = new ObtenerPlanRenovacionInternoQueryHandler(_programaReader);
        var planRen = await planRenHandler.HandleAsync(new ObtenerPlanRenovacionInternoQuery(programa.Id, periodo2Id));
        planRen.NombrePrograma.Should().Be(programa.Nombre);
        planRen.CostoMatricula.CostoMatriculaReferenciaId.Should().Be(costoP2.Id);
        planRen.CostoMatricula.MontoReferenciaMatricula.Should().Be(2000.00m);
        planRen.RequiereNuevaFirma.Should().BeTrue();
        planRen.UrlPlantillaCompromiso.Should().Be("https://ascenso.edu/plantillas/compromiso-renovacion.pdf");
        planRen.Cuotas.Sum(c => c.Monto).Should().Be(2000.00m);

        // Si las cuotas no coinciden con la cobertura calculada -> 404 PLAN_RENOVACION_NO_ENCONTRADO
        programa.ConfigurarPlanDesembolsos(
            periodo2Id,
            FrecuenciaDesembolso.Semestral,
            DestinatarioPago.Institucion,
            new DateOnly(2027, 7, 1),
            new DateOnly(2027, 12, 31),
            [new DefinicionCuotaPlanDesembolso(1, new DateOnly(2027, 8, 1), 1000.00m)],
            true,
            _actorId,
            _ahoraFijo,
            costoP2.Id,
            true,
            "https://ascenso.edu/plantillas/compromiso-renovacion.pdf");
        var inconsistente = async () => await planRenHandler.HandleAsync(new ObtenerPlanRenovacionInternoQuery(programa.Id, periodo2Id));
        (await inconsistente.Should().ThrowAsync<PlanRenovacionNoEncontradoException>())
            .Which.EstadoHttp.Should().Be(404);

        // 4. Disponibilidad renovación (sin mutar presupuesto)
        var dispHandler = new ObtenerDisponibilidadRenovacionInternaQueryHandler(_programaReader);
        var dispOk = await dispHandler.HandleAsync(new ObtenerDisponibilidadRenovacionInternaQuery(programa.Id, periodo2Id, 5000.00m));
        dispOk.TieneDisponibilidad.Should().BeTrue();
        var dispNo = await dispHandler.HandleAsync(new ObtenerDisponibilidadRenovacionInternaQuery(programa.Id, periodo2Id, 99999.00m));
        dispNo.TieneDisponibilidad.Should().BeFalse();

        var montoInvalido = async () => await dispHandler.HandleAsync(new ObtenerDisponibilidadRenovacionInternaQuery(programa.Id, periodo2Id, 0.00m));
        await montoInvalido.Should().ThrowAsync<ArgumentException>();

        // 5. Política de pausa (valida calendario académico activo para el período)
        var pausaHandler = new ObtenerPoliticaPausaInternaQueryHandler(_programaReader);
        var pausa = await pausaHandler.HandleAsync(new ObtenerPoliticaPausaInternaQuery(programa.Id, periodo1Id));
        pausa.DuracionMaximaPausaPeriodos.Should().Be(2);
        pausa.Estado.Should().Be("ACTIVO");

        // Período sin calendario configurado -> 404 POLITICA_PAUSA_NO_ENCONTRADA
        var pausaSinCalendario = async () => await pausaHandler.HandleAsync(
            new ObtenerPoliticaPausaInternaQuery(programa.Id, Guid.NewGuid()));
        var exSinCal = (await pausaSinCalendario.Should().ThrowAsync<PoliticaPausaNoEncontradaException>()).Which;
        exSinCal.EstadoHttp.Should().Be(404);
        exSinCal.Codigo.Should().Be(PoliticaPausaNoEncontradaException.CodigoError);
        exSinCal.Causa.Should().Be(CalendarioAcademicoNoEncontradoException.CodigoError);

        // Período con calendario inactivo -> 404 POLITICA_PAUSA_NO_ENCONTRADA
        var periodoInactivoId = Guid.NewGuid();
        programa.ConfigurarCalendarioAcademico(
            periodoInactivoId,
            new DateOnly(2028, 6, 15),
            new DateOnly(2028, 6, 1),
            new DateOnly(2028, 6, 20),
            activo: false,
            _actorId,
            _ahoraFijo);
        var pausaCalInactivo = async () => await pausaHandler.HandleAsync(
            new ObtenerPoliticaPausaInternaQuery(programa.Id, periodoInactivoId));
        var exCalInactivo = (await pausaCalInactivo.Should().ThrowAsync<PoliticaPausaNoEncontradaException>()).Which;
        exCalInactivo.EstadoHttp.Should().Be(404);
        exCalInactivo.Codigo.Should().Be(PoliticaPausaNoEncontradaException.CodigoError);
        exCalInactivo.Causa.Should().Be(CalendarioAcademicoNoEncontradoException.CodigoError);

        // Política de pausa rechaza programa no ACTIVO con 404 PROGRAMA_BECA_INACTIVO
        programa.CerrarPeriodo(periodo1Id.ToString("D"), "Cierre", true, _actorId, _ahoraFijo);
        var pausaCerrado = async () => await pausaHandler.HandleAsync(new ObtenerPoliticaPausaInternaQuery(programa.Id, periodo1Id));
        (await pausaCerrado.Should().ThrowAsync<ProgramaBecaInactivoException>())
            .Which.EstadoHttp.Should().Be(404);
    }

    [Fact]
    public async Task Debe_PublicarSemanticaCorrectaEnPresupuestoProgramaConfirmado_YRechazarConfirmarReservaVencidaAntesDelJob()
    {
        var programa = ProgramaBeca.Crear(
            "BECA-SEM-APP",
            "Beca Semántica App",
            "Pruebas de aplicación de evento y reserva vencida",
            new PoliticaCobertura(ModalidadCobertura.Total, 100.00m, 0.00m, "USD"),
            4,
            8,
            "2026-1",
            new DateOnly(2026, 1, 1),
            new DateOnly(2026, 12, 31),
            false,
            true,
            null,
            _actorId,
            _ahoraFijo.AddHours(-1));
        programa.AsignarFondoDonante(Guid.NewGuid(), "2026-1", 10000.00m, _actorId, _ahoraFijo.AddHours(-1));
        programa.ConfigurarElegibilidadYPermanencia(
            new CriteriosElegibilidadPrograma(15.00m, 17, 25, 1200.00m, [Guid.NewGuid()], [Guid.NewGuid()]),
            new CondicionesPermanencia(14.00m, 4, 1, 10, FrecuenciaReporteAcademico.Semestral, ConsecuenciaIncumplimiento.Suspension, 0.50m, 2, true),
            todasLasUniversidadesTienenConvenioVigente: true,
            todasLasCarrerasSonElegibles: true,
            _actorId,
            _ahoraFijo.AddHours(-1));
        programa.Activar(_actorId, _ahoraFijo.AddHours(-1));

        var (resVigente, _, _) = programa.ReservarPresupuesto(
            Guid.NewGuid(),
            "2026-1",
            2000.00m,
            "Reserva vigente",
            _actorId,
            _ahoraFijo);
        programa.ConfirmarReservaInterna(resVigente.Id, _actorId, _ahoraFijo.AddMinutes(1));

        var (resVencida, _, _) = programa.ReservarPresupuesto(
            Guid.NewGuid(),
            "2026-1",
            1500.00m,
            "Reserva vencida",
            _actorId,
            _ahoraFijo.AddMinutes(-10));

        _programaRepository.ObtenerPorIdAsync(programa.Id, Arg.Any<CancellationToken>())
            .Returns(programa);

        var store = new IdempotenciaStoreEnMemoria();

        var activarHandler = new ActivarReservaInternaCommandHandler(
            _programaRepository,
            store,
            _unitOfWork,
            _eventPublisher,
            new RelojFijo(_ahoraFijo.AddMinutes(2)),
            new ActivarReservaInternaCommandValidator());

        var correlacionEsperada = Guid.Parse("01966000-0000-7000-8000-000000000977");
        var activada = await activarHandler.HandleAsync(new ActivarReservaInternaCommand(
            programa.Id,
            resVigente.Id,
            "activar-semantica-1",
            _actorId,
            correlacionEsperada));

        activada.Datos.Estado.Should().Be("ACTIVADA");
        await _eventPublisher.Received(1).PublicarAsync(
            Arg.Is<PresupuestoProgramaConfirmado>(e =>
                e.ReservaId == resVigente.Id
                && e.MontoConfirmado == 2000.00m
                && e.PresupuestoEjecutadoResultante == 0.00m
                && e.ComprometidoBecasActivasResultante == 2000.00m
                && e.PresupuestoDisponibleResultante == 6500.00m
                && e.EstadoReserva == "ACTIVADA"
                && e.Version == 1
                && e.CorrelationId == correlacionEsperada
                && e.CuposOcupadosResultantes == 1),
            Arg.Any<CancellationToken>());

        var confirmarHandler = new ConfirmarReservaInternaCommandHandler(
            _programaRepository,
            store,
            _unitOfWork,
            new RelojFijo(_ahoraFijo),
            new ConfirmarReservaInternaCommandValidator());

        var confirmarVencida = async () => await confirmarHandler.HandleAsync(new ConfirmarReservaInternaCommand(
            programa.Id,
            resVencida.Id,
            "confirmar-vencida-1",
            _actorId));

        var ex = (await confirmarVencida.Should().ThrowAsync<ReservaPresupuestariaExpiradaException>()).Which;
        ex.EstadoHttp.Should().Be(409);
        ex.Codigo.Should().Be("RESERVA_EXPIRADA");
        resVencida.Estado.Should().Be(EstadoReservaPresupuestaria.Reservada);
        programa.PresupuestoReservado.Should().Be(1500.00m);
        programa.CuposReservados.Should().Be(1);
    }

    private sealed class RelojFijo(DateTimeOffset ahora) : IRelojConvocatorias
    {
        public DateTimeOffset Ahora { get; } = ahora;
    }

    private sealed class IdempotenciaStoreEnMemoria : IIdempotenciaOperacionStore
    {
        private readonly Dictionary<(string Clave, string Operacion), (string Huella, object Respuesta)> _registros = [];

        public async Task<ResultadoIdempotente<TResponse>> EjecutarAsync<TResponse>(
            string claveIdempotencia,
            string operacion,
            string huellaPayload,
            int estadoHttpExito,
            Func<CancellationToken, Task<TResponse>> ejecutarOperacionAsync,
            CancellationToken cancellationToken = default)
            where TResponse : class
        {
            if (_registros.TryGetValue((claveIdempotencia, operacion), out var existente))
            {
                if (!string.Equals(existente.Huella, huellaPayload, StringComparison.Ordinal))
                {
                    throw new IdempotencyKeyConflictoException(claveIdempotencia, operacion);
                }

                return new ResultadoIdempotente<TResponse>((TResponse)existente.Respuesta, 200, EsReintento: true);
            }

            var respuesta = await ejecutarOperacionAsync(cancellationToken);
            _registros[(claveIdempotencia, operacion)] = (huellaPayload, respuesta);
            return new ResultadoIdempotente<TResponse>(respuesta, estadoHttpExito, EsReintento: false);
        }

        public Task<RegistroIdempotenciaLectura<TResponse>?> ObtenerAsync<TResponse>(
            string claveIdempotencia,
            string operacion,
            CancellationToken cancellationToken = default)
            where TResponse : class
        {
            if (!_registros.TryGetValue((claveIdempotencia, operacion), out var existente))
            {
                return Task.FromResult<RegistroIdempotenciaLectura<TResponse>?>(null);
            }

            return Task.FromResult<RegistroIdempotenciaLectura<TResponse>?>(
                new RegistroIdempotenciaLectura<TResponse>(
                    (TResponse)existente.Respuesta,
                    existente.Huella,
                    200,
                    _ahoraFijo));
        }
    }
}
