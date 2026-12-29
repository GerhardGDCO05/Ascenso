using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Programas.Api.Controllers.internalv1;
using Ascenso.Programas.Api.Controllers.v1;
using Ascenso.Programas.Application.Convocatorias.Abstracciones;
using Ascenso.Programas.Application.Donantes.Abstracciones;
using Ascenso.Programas.Application.Programas.Abstracciones;
using Ascenso.Programas.Application.Programas.DTOs;
using Ascenso.Programas.Application.Universidades.Abstracciones;
using Ascenso.Programas.Domain.Enums;
using Ascenso.Programas.Domain.Excepciones;
using Ascenso.Programas.Domain.Interfaces;
using Ascenso.Programas.Domain.Programas.Agregados;
using Ascenso.Programas.Domain.Programas.Entidades;
using Ascenso.Programas.Domain.Programas.ObjetosValor;
using Ascenso.Programas.Domain.Universidades.Agregados;
using Ascenso.Programas.Domain.Universidades.ObjetosValor;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;

namespace Ascenso.Programas.IntegrationTests.Api;

public sealed class ContratosInternosApiIntegrationTests
{
    private static readonly Guid _actorId = Guid.Parse("01966000-0000-7000-8000-000000000701");
    private static readonly DateTimeOffset _ahoraFijo = new(2026, 6, 15, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Debe_ExigirAutenticacionYPermisosPbac_EnTodasLasRutasInternasDeProgramasYUniversidades()
    {
        var programaReader = Substitute.For<IProgramaInternoReader>();
        var universidadReader = Substitute.For<IUniversidadInternaReader>();
        var programaRepository = Substitute.For<IProgramaBecaRepository>();
        var store = new IdempotenciaStoreEnMemoria();

        using var factory = CrearFactory(programaReader, universidadReader, programaRepository, store);
        using var cliente = factory.CreateClient();

        var programaId = Guid.NewGuid();
        var periodoId = Guid.NewGuid();
        var reservaId = Guid.NewGuid();
        var universidadId = Guid.NewGuid();

        var rutas = new (HttpMethod Metodo, string Ruta, object? Cuerpo, string PermisoValido)[]
        {
            (HttpMethod.Get, $"/internal/v1/programas/{programaId:D}/condiciones?carreraId={Guid.NewGuid():D}&periodoId={periodoId:D}", null, "programas:leer"),
            (HttpMethod.Get, $"/internal/v1/programas/{programaId:D}/disponibilidad", null, "programas:leer"),
            (HttpMethod.Get, $"/internal/v1/programas/{programaId:D}/periodos/{periodoId:D}/calendario-academico", null, "programas:leer"),
            (HttpMethod.Get, $"/internal/v1/programas/{programaId:D}/periodos/{periodoId:D}/plan-desembolsos", null, "programas:leer"),
            (HttpMethod.Get, $"/internal/v1/programas/{programaId:D}/periodos/{periodoId:D}/renovacion", null, "programas:leer"),
            (HttpMethod.Get, $"/internal/v1/programas/{programaId:D}/periodos/{periodoId:D}/siguiente", null, "programas:leer"),
            (HttpMethod.Get, $"/internal/v1/programas/{programaId:D}/periodos/{periodoId:D}/plan-renovacion", null, "programas:leer"),
            (HttpMethod.Get, $"/internal/v1/programas/{programaId:D}/periodos/{periodoId:D}/disponibilidad-renovacion?montoSolicitado=500.00", null, "programas:leer"),
            (HttpMethod.Get, $"/internal/v1/programas/{programaId:D}/politica-pausa?periodoId={periodoId:D}", null, "programas:leer"),
            (HttpMethod.Get, $"/internal/v1/programas/{programaId:D}/universidades/{universidadId:D}/vinculo", null, "programas:leer"),
            (HttpMethod.Put, $"/api/v1/programas/{programaId:D}/periodos/{periodoId:D}/calendario-academico", new ConfigurarCalendarioAcademicoRequest(new DateOnly(2027, 6, 15)), "programas:editar"),
            (HttpMethod.Put, $"/api/v1/programas/{programaId:D}/periodos/{periodoId:D}/plan-desembolsos", new ConfigurarPlanDesembolsosRequest("MENSUAL", "BECARIO", new DateOnly(2027, 1, 1), new DateOnly(2027, 6, 30), [new CuotaPlanDesembolsoInternoDto(1, new DateOnly(2027, 2, 1), 100.00m)]), "programas:editar"),
            (HttpMethod.Post, $"/internal/v1/programas/{programaId:D}/reservas", new ReservarPresupuestoInternoRequest("OFERTA_BECA", Guid.NewGuid(), Guid.NewGuid(), 1000.00m, 1), "programas:asignar_cupos"),
            (HttpMethod.Post, $"/internal/v1/programas/{programaId:D}/reservas/{reservaId:D}/confirmar", null, "programas:asignar_cupos"),
            (HttpMethod.Post, $"/internal/v1/programas/{programaId:D}/reservas/{reservaId:D}/activar", null, "programas:asignar_cupos"),
            (HttpMethod.Post, $"/internal/v1/programas/{programaId:D}/reservas/{reservaId:D}/liberar", null, "programas:asignar_cupos"),
            (HttpMethod.Post, $"/internal/v1/programas/{programaId:D}/movimientos-presupuesto", new RegistrarMovimientoPresupuestoInternoRequest(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "DESEMBOLSO_CONFIRMADO", 100.00m), "programas:asignar_cupos"),
            (HttpMethod.Get, $"/internal/v1/programas/{programaId:D}/movimientos-presupuesto/por-clave/clave-seguridad-1", null, "programas:leer"),
            (HttpMethod.Post, $"/internal/v1/programas/{programaId:D}/cupos/{Guid.NewGuid():D}/liberaciones", new LiberarCupoOcupadoInternoRequest(Guid.NewGuid(), "CONCLUSION_RENOVACION"), "programas:asignar_cupos"),
            (HttpMethod.Get, "/internal/v1/universidades/activas", null, "universidades:leer"),
            (HttpMethod.Get, $"/internal/v1/universidades/{universidadId:D}/validar", null, "universidades:leer")
        };

        foreach (var (metodo, ruta, cuerpo, _) in rutas)
        {
            using var sinToken = CrearSolicitud(metodo, ruta, permiso: null, cuerpo: cuerpo, autenticado: false);
            var respSinToken = await cliente.SendAsync(sinToken);
            respSinToken.StatusCode.Should().Be(HttpStatusCode.Unauthorized, ruta);

            using var sinPermiso = CrearSolicitud(metodo, ruta, permiso: "convocatorias:leer", cuerpo: cuerpo, autenticado: true);
            var respSinPermiso = await cliente.SendAsync(sinPermiso);
            respSinPermiso.StatusCode.Should().Be(HttpStatusCode.Forbidden, ruta);

            using var json = await JsonDocument.ParseAsync(await respSinPermiso.Content.ReadAsStreamAsync());
            json.RootElement.GetProperty("codigo").GetString().Should().Be("PERMISO_DENEGADO", ruta);
        }
    }

    [Fact]
    public async Task Debe_ExponerContratosInternosCompatibles1A1ConConsumidores_YRechazarErroresEsperados()
    {
        var programaReader = Substitute.For<IProgramaInternoReader>();
        var universidadReader = Substitute.For<IUniversidadInternaReader>();
        var programaRepository = Substitute.For<IProgramaBecaRepository>();
        var store = new IdempotenciaStoreEnMemoria();

        var periodoId = Guid.Parse("01966000-0000-7000-8000-000000000801");
        var universidadActiva = UniversidadAliada.CrearConConvenioInicial(
            "UCAB",
            "Universidad Católica Andrés Bello",
            "Caracas",
            new ContactoEnlace("Laura", "laura@ucab.edu.ve", "+58 212 4074111"),
            null,
            null,
            "CONV-2026",
            "Convenio vigente",
            new DateOnly(2025, 1, 1),
            new DateOnly(2028, 12, 31),
            "/convenios/ucab.pdf",
            true,
            _actorId,
            _ahoraFijo);
        var carrera = universidadActiva.AgregarCarreraElegible("ING-INF", "Ingeniería Informática", 10, _actorId, _ahoraFijo);
        var costo = universidadActiva.ActualizarCostoMatricula(carrera.Id, periodoId.ToString("D"), 2200.00m, "USD", _actorId, _ahoraFijo);

        var universidadVencida = UniversidadAliada.CrearConConvenioInicial(
            "UNIV-VENC",
            "Universidad Convenio Vencido",
            "Caracas",
            new ContactoEnlace("Pedro", "pedro@univ.edu.ve", "+58 212 5551111"),
            null,
            null,
            "CONV-OLD",
            "Convenio vencido",
            new DateOnly(2020, 1, 1),
            new DateOnly(2025, 12, 31),
            "/convenios/vencido.pdf",
            true,
            _actorId,
            _ahoraFijo);
        universidadVencida.MarcarConvenioVencido(universidadVencida.Convenios.Single().Id, _actorId, _ahoraFijo);
        var carreraVencida = universidadVencida.AgregarCarreraElegible("DER", "Derecho", 10, _actorId, _ahoraFijo);
        var costoVencido = universidadVencida.ActualizarCostoMatricula(carreraVencida.Id, periodoId.ToString("D"), 1500.00m, "USD", _actorId, _ahoraFijo);

        var programa = ProgramaBeca.Crear(
            "BECA-STEM",
            "Beca STEM",
            "Programa STEM",
            new PoliticaCobertura(ModalidadCobertura.Parcial, 75.00m, 0.00m, "USD"),
            5,
            8,
            periodoId.ToString("D"),
            new DateOnly(2026, 1, 1),
            new DateOnly(2026, 12, 31),
            false,
            true,
            null,
            _actorId,
            _ahoraFijo);
        programa.AsignarFondoDonante(Guid.NewGuid(), periodoId.ToString("D"), 10000.00m, _actorId, _ahoraFijo);
        programa.ConfigurarElegibilidadYPermanencia(
            new CriteriosElegibilidadPrograma(15.00m, 17, 25, 1200.00m, [universidadActiva.Id, universidadVencida.Id], [carrera.Id, carreraVencida.Id]),
            new CondicionesPermanencia(14.00m, 4, 1, 10, FrecuenciaReporteAcademico.Semestral, ConsecuenciaIncumplimiento.Suspension, 0.50m, 2, true),
            todasLasUniversidadesTienenConvenioVigente: true,
            todasLasCarrerasSonElegibles: true,
            _actorId,
            _ahoraFijo);
        programa.Activar(_actorId, _ahoraFijo);

        programaReader.ObtenerDatosCondicionesAsync(programa.Id, carrera.Id, periodoId, Arg.Any<CancellationToken>())
            .Returns(new DatosCondicionesProgramaInterno(programa, universidadActiva, carrera, costo));
        programaReader.ObtenerDatosCondicionesAsync(programa.Id, carreraVencida.Id, periodoId, Arg.Any<CancellationToken>())
            .Returns(new DatosCondicionesProgramaInterno(programa, universidadVencida, carreraVencida, costoVencido));
        programaReader.ObtenerDatosDisponibilidadAsync(programa.Id, Arg.Any<CancellationToken>())
            .Returns(_ => new DatosDisponibilidadProgramaInterna(programa, 0.00m));

        universidadReader.ObtenerActivasConConveniosYCarrerasAsync(Arg.Any<CancellationToken>())
            .Returns([universidadActiva, universidadVencida]);
        universidadReader.ObtenerPorIdConConveniosYCarrerasAsync(universidadVencida.Id, Arg.Any<CancellationToken>())
            .Returns(universidadVencida);

        var ofertaId = Guid.Parse("01966000-0000-7000-8000-000000000809");
        ReservaPresupuestaria? reservaCreada = null;
        programaRepository.ReservarPresupuestoInternoAtomicoAsync(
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
            .Returns(call =>
            {
                var (reserva, mov, _) = programa.ReservarPresupuesto(
                    ofertaId,
                    periodoId.ToString("D"),
                    2000.00m,
                    "Reserva API",
                    _actorId,
                    _ahoraFijo,
                    call.ArgAt<Guid?>(10));
                reservaCreada = reserva;
                return (programa, reserva, mov);
            });
        programaRepository.ObtenerPorIdAsync(programa.Id, Arg.Any<CancellationToken>())
            .Returns(programa);

        using var factory = CrearFactory(programaReader, universidadReader, programaRepository, store);
        using var cliente = factory.CreateClient();

        // 1. Condiciones 200 OK
        using var reqCond = CrearSolicitud(
            HttpMethod.Get,
            $"/internal/v1/programas/{programa.Id:D}/condiciones?carreraId={carrera.Id:D}&periodoId={periodoId:D}",
            "programas:leer");
        var respCond = await cliente.SendAsync(reqCond);
        respCond.StatusCode.Should().Be(HttpStatusCode.OK);
        using (var jsonCond = await JsonDocument.ParseAsync(await respCond.Content.ReadAsStreamAsync()))
        {
            var root = jsonCond.RootElement;
            root.GetProperty("programaBecaId").GetGuid().Should().Be(programa.Id);
            root.GetProperty("costoMatricula").GetProperty("fechaVigenciaDesde").GetString().Should().Be("2026-06-15");
            root.GetProperty("convenio").GetProperty("fechaFin").GetString().Should().Be("2028-12-31");
        }

        // 2. Condiciones 422 CONVENIO_VENCIDO
        using var reqVenc = CrearSolicitud(
            HttpMethod.Get,
            $"/internal/v1/programas/{programa.Id:D}/condiciones?carreraId={carreraVencida.Id:D}&periodoId={periodoId:D}",
            "programas:leer");
        var respVenc = await cliente.SendAsync(reqVenc);
        respVenc.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using (var jsonVenc = await JsonDocument.ParseAsync(await respVenc.Content.ReadAsStreamAsync()))
        {
            jsonVenc.RootElement.GetProperty("codigo").GetString().Should().Be("CONVENIO_VENCIDO");
        }

        // 3. Disponibilidad 200 OK
        using var reqDisp = CrearSolicitud(
            HttpMethod.Get,
            $"/internal/v1/programas/{programa.Id:D}/disponibilidad",
            "programas:leer");
        var respDisp = await cliente.SendAsync(reqDisp);
        respDisp.StatusCode.Should().Be(HttpStatusCode.OK);
        using (var jsonDisp = await JsonDocument.ParseAsync(await respDisp.Content.ReadAsStreamAsync()))
        {
            jsonDisp.RootElement.GetProperty("presupuestoDisponible").GetDecimal().Should().Be(10000.00m);
            jsonDisp.RootElement.GetProperty("cuposDisponibles").GetInt32().Should().Be(5);
        }

        // 4. POST /reservas sin Idempotency-Key -> 400 IDEMPOTENCY_KEY_REQUERIDA
        using var reqSinKey = CrearSolicitud(
            HttpMethod.Post,
            $"/internal/v1/programas/{programa.Id:D}/reservas",
            "programas:asignar_cupos",
            new ReservarPresupuestoInternoRequest("OFERTA_BECA", ofertaId, periodoId, 2000.00m, 1));
        var respSinKey = await cliente.SendAsync(reqSinKey);
        respSinKey.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        using (var jsonSinKey = await JsonDocument.ParseAsync(await respSinKey.Content.ReadAsStreamAsync()))
        {
            jsonSinKey.RootElement.GetProperty("codigo").GetString().Should().Be("IDEMPOTENCY_KEY_REQUERIDA");
        }

        // 5. Ciclo completo: Reservar (201) -> Confirmar (200) -> Activar (200) + Reintento idempotente (200) con X-Correlation-Id
        var correlacionCiclo = Guid.Parse("01966000-0000-7000-8000-000000000899");
        using var reqReservar = CrearSolicitud(
            HttpMethod.Post,
            $"/internal/v1/programas/{programa.Id:D}/reservas",
            "programas:asignar_cupos",
            new ReservarPresupuestoInternoRequest("OFERTA_BECA", ofertaId, periodoId, 2000.00m, 1),
            idempotencyKey: $"oferta-{ofertaId}",
            correlationId: correlacionCiclo.ToString("D"));
        var respReservar = await cliente.SendAsync(reqReservar);
        respReservar.StatusCode.Should().Be(HttpStatusCode.Created);
        using (var jsonRes = await JsonDocument.ParseAsync(await respReservar.Content.ReadAsStreamAsync()))
        {
            jsonRes.RootElement.GetProperty("reservaId").GetGuid().Should().Be(reservaCreada!.Id);
            jsonRes.RootElement.GetProperty("estado").GetString().Should().Be("PENDIENTE");
        }

        using var reqConfirmar = CrearSolicitud(
            HttpMethod.Post,
            $"/internal/v1/programas/{programa.Id:D}/reservas/{reservaCreada!.Id:D}/confirmar",
            "programas:asignar_cupos",
            idempotencyKey: $"confirmar-{ofertaId}",
            correlationId: correlacionCiclo.ToString("D"));
        var respConfirmar = await cliente.SendAsync(reqConfirmar);
        respConfirmar.StatusCode.Should().Be(HttpStatusCode.OK);

        using var reqActivar = CrearSolicitud(
            HttpMethod.Post,
            $"/internal/v1/programas/{programa.Id:D}/reservas/{reservaCreada.Id:D}/activar",
            "programas:asignar_cupos",
            idempotencyKey: $"activar-{ofertaId}",
            correlationId: correlacionCiclo.ToString("D"));
        var respActivar = await cliente.SendAsync(reqActivar);
        respActivar.StatusCode.Should().Be(HttpStatusCode.OK);
        using (var jsonAct = await JsonDocument.ParseAsync(await respActivar.Content.ReadAsStreamAsync()))
        {
            jsonAct.RootElement.GetProperty("estado").GetString().Should().Be("ACTIVADA");
        }

        programa.MovimientosPresupuestarios
            .Where(m => m.ReferenciaExternaId == ofertaId)
            .Should()
            .HaveCount(3)
            .And.OnlyContain(m => m.CorrelacionId == correlacionCiclo);

        programa.PresupuestoDisponible.Should().Be(8000.00m);
        programa.ComprometidoBecasActivas.Should().Be(2000.00m);
        programa.CuposDisponibles.Should().Be(4);

        // Reintento de reserva con mismo key -> 200 OK
        using var reqReintento = CrearSolicitud(
            HttpMethod.Post,
            $"/internal/v1/programas/{programa.Id:D}/reservas",
            "programas:asignar_cupos",
            new ReservarPresupuestoInternoRequest("OFERTA_BECA", ofertaId, periodoId, 2000.00m, 1),
            idempotencyKey: $"oferta-{ofertaId}");
        var respReintento = await cliente.SendAsync(reqReintento);
        respReintento.StatusCode.Should().Be(HttpStatusCode.OK);

        // Reintento con mismo key pero distinto monto -> 409 IDEMPOTENCY_KEY_CONFLICTO
        using var reqConflicto = CrearSolicitud(
            HttpMethod.Post,
            $"/internal/v1/programas/{programa.Id:D}/reservas",
            "programas:asignar_cupos",
            new ReservarPresupuestoInternoRequest("OFERTA_BECA", ofertaId, periodoId, 3000.00m, 1),
            idempotencyKey: $"oferta-{ofertaId}");
        var respConflicto = await cliente.SendAsync(reqConflicto);
        respConflicto.StatusCode.Should().Be(HttpStatusCode.Conflict);
        using (var jsonConf = await JsonDocument.ParseAsync(await respConflicto.Content.ReadAsStreamAsync()))
        {
            jsonConf.RootElement.GetProperty("codigo").GetString().Should().Be("IDEMPOTENCY_KEY_CONFLICTO");
        }

        // 6. Universidades internas: activas y validar
        using var reqActivas = CrearSolicitud(HttpMethod.Get, "/internal/v1/universidades/activas", "universidades:leer");
        var respActivas = await cliente.SendAsync(reqActivas);
        respActivas.StatusCode.Should().Be(HttpStatusCode.OK);
        using (var jsonActivas = await JsonDocument.ParseAsync(await respActivas.Content.ReadAsStreamAsync()))
        {
            jsonActivas.RootElement.GetArrayLength().Should().Be(1);
            jsonActivas.RootElement[0].GetProperty("id").GetGuid().Should().Be(universidadActiva.Id);
        }

        using var reqValidar = CrearSolicitud(
            HttpMethod.Get,
            $"/internal/v1/universidades/{universidadVencida.Id:D}/validar",
            "universidades:leer");
        var respValidar = await cliente.SendAsync(reqValidar);
        respValidar.StatusCode.Should().Be(HttpStatusCode.OK);
        using (var jsonVal = await JsonDocument.ParseAsync(await respValidar.Content.ReadAsStreamAsync()))
        {
            jsonVal.RootElement.GetProperty("tieneConvenioVigente").GetBoolean().Should().BeFalse();
        }
    }

    [Fact]
    public async Task Debe_RegistrarMovimientosPresupuestoInternos_Replay200_Conflicto409_YExponerBalanceAditivo()
    {
        var programaReader = Substitute.For<IProgramaInternoReader>();
        var universidadReader = Substitute.For<IUniversidadInternaReader>();
        var programaRepository = Substitute.For<IProgramaBecaRepository>();
        var store = new IdempotenciaStoreEnMemoria();

        var periodoId = Guid.Parse("01966000-0000-7000-8000-000000000901");
        var becaId = Guid.Parse("01966000-0000-7000-8000-000000000902");
        var programa = ProgramaBeca.Crear(
            "BECA-MOV-API",
            "Beca Movimientos API",
            "Pruebas HTTP de movimientos",
            new PoliticaCobertura(ModalidadCobertura.Total, 100.00m, 0.00m, "USD"),
            4,
            8,
            periodoId.ToString("D"),
            new DateOnly(2026, 1, 1),
            new DateOnly(2026, 12, 31),
            false,
            true,
            null,
            _actorId,
            _ahoraFijo);
        programa.AsignarFondoDonante(Guid.NewGuid(), periodoId.ToString("D"), 10000.00m, _actorId, _ahoraFijo);
        programa.ConfigurarElegibilidadYPermanencia(
            new CriteriosElegibilidadPrograma(15.00m, 17, 25, 1200.00m, [Guid.NewGuid()], [Guid.NewGuid()]),
            new CondicionesPermanencia(14.00m, 4, 1, 10, FrecuenciaReporteAcademico.Semestral, ConsecuenciaIncumplimiento.Suspension, 0.50m, 2, true),
            todasLasUniversidadesTienenConvenioVigente: true,
            todasLasCarrerasSonElegibles: true,
            _actorId,
            _ahoraFijo);
        programa.Activar(_actorId, _ahoraFijo);
        var (res, _, _) = programa.ReservarPresupuesto(Guid.NewGuid(), periodoId.ToString("D"), 2000.00m, "Reserva inicial", _actorId, _ahoraFijo);
        programa.ConfirmarReservaInterna(res.Id, _actorId, _ahoraFijo);
        programa.ActivarReservaInterna(res.Id, _actorId, _ahoraFijo);

        programaRepository.ObtenerPorIdAsync(programa.Id, Arg.Any<CancellationToken>()).Returns(programa);
        programaRepository.BecaEstaSuspendidaEnProgramaAsync(programa.Id, becaId, Arg.Any<CancellationToken>()).Returns(false);
        programaReader.ExisteMovimientoEnProgramaAsync(programa.Id, Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(true);

        using var factory = CrearFactory(programaReader, universidadReader, programaRepository, store);
        using var cliente = factory.CreateClient();

        // 1. Desembolso confirmado con clave de 200 caracteres -> 200 OK exacto
        var clave200 = new string('m', 200);
        var refDesembolso = Guid.NewGuid();
        var bodyDesembolso = new RegistrarMovimientoPresupuestoInternoRequest(
            becaId, periodoId, refDesembolso, "DESEMBOLSO_CONFIRMADO", 500.00m);

        using var reqDes = CrearSolicitud(
            HttpMethod.Post,
            $"/internal/v1/programas/{programa.Id:D}/movimientos-presupuesto",
            "programas:asignar_cupos",
            bodyDesembolso,
            idempotencyKey: clave200);
        var respDes = await cliente.SendAsync(reqDes);
        respDes.StatusCode.Should().Be(HttpStatusCode.OK);
        using var jsonDes = await JsonDocument.ParseAsync(await respDes.Content.ReadAsStreamAsync());
        var movId = jsonDes.RootElement.GetProperty("movimientoId").GetGuid();
        movId.Should().NotBeEmpty();
        jsonDes.RootElement.GetProperty("referenciaId").GetGuid().Should().Be(refDesembolso);
        jsonDes.RootElement.GetProperty("claveIdempotencia").GetString().Should().Be(clave200);
        jsonDes.RootElement.GetProperty("estado").GetString().Should().Be("REGISTRADO");
        var huellaDesembolso = jsonDes.RootElement.GetProperty("huellaPayload").GetString();
        huellaDesembolso.Should().NotBeNullOrWhiteSpace();
        huellaDesembolso!.Length.Should().Be(64);

        // 2. Replay idempotente -> 200 OK con el mismo movimientoId y huellaPayload
        using var reqReplay = CrearSolicitud(
            HttpMethod.Post,
            $"/internal/v1/programas/{programa.Id:D}/movimientos-presupuesto",
            "programas:asignar_cupos",
            bodyDesembolso,
            idempotencyKey: clave200);
        var respReplay = await cliente.SendAsync(reqReplay);
        respReplay.StatusCode.Should().Be(HttpStatusCode.OK);
        using var jsonReplay = await JsonDocument.ParseAsync(await respReplay.Content.ReadAsStreamAsync());
        jsonReplay.RootElement.GetProperty("movimientoId").GetGuid().Should().Be(movId);
        jsonReplay.RootElement.GetProperty("huellaPayload").GetString().Should().Be(huellaDesembolso);

        // 3. Conflicto de huella -> 409 IDEMPOTENCY_KEY_CONFLICTO
        using var reqConflicto = CrearSolicitud(
            HttpMethod.Post,
            $"/internal/v1/programas/{programa.Id:D}/movimientos-presupuesto",
            "programas:asignar_cupos",
            bodyDesembolso with { Monto = 600.00m },
            idempotencyKey: clave200);
        var respConflicto = await cliente.SendAsync(reqConflicto);
        respConflicto.StatusCode.Should().Be(HttpStatusCode.Conflict);
        using var jsonConf = await JsonDocument.ParseAsync(await respConflicto.Content.ReadAsStreamAsync());
        jsonConf.RootElement.GetProperty("codigo").GetString().Should().Be("IDEMPOTENCY_KEY_CONFLICTO");

        // 4. Suspensión, reanudación y revocación
        using var reqSusp = CrearSolicitud(
            HttpMethod.Post,
            $"/internal/v1/programas/{programa.Id:D}/movimientos-presupuesto",
            "programas:asignar_cupos",
            new RegistrarMovimientoPresupuestoInternoRequest(becaId, periodoId, Guid.NewGuid(), "SUSPENSION", 1500.00m),
            idempotencyKey: "susp-api-1");
        (await cliente.SendAsync(reqSusp)).StatusCode.Should().Be(HttpStatusCode.OK);

        // 5. GET /api/v1/programas/{id}/balance mantiene 14 campos existentes + 3 aditivos
        using var reqBal = CrearSolicitud(
            HttpMethod.Get,
            $"/api/v1/programas/{programa.Id:D}/balance",
            "programas:leer");
        var respBal = await cliente.SendAsync(reqBal);
        respBal.StatusCode.Should().Be(HttpStatusCode.OK);
        using var jsonBal = await JsonDocument.ParseAsync(await respBal.Content.ReadAsStreamAsync());
        var root = jsonBal.RootElement;
        foreach (var campoExistente in new[]
        {
            "programaBecaId", "codigo", "nombre", "estado", "moneda",
            "presupuestoTotalAsignado", "presupuestoReservado", "presupuestoEjecutado", "presupuestoDisponible",
            "cupoTotal", "cuposReservados", "cuposOcupados", "cuposDisponibles", "fechaUltimaModificacion"
        })
        {
            root.TryGetProperty(campoExistente, out _).Should().BeTrue($"falta campo existente '{campoExistente}'");
        }
        root.GetProperty("comprometidoBecasActivas").GetDecimal().Should().Be(0.00m);
        root.GetProperty("comprometidoBecasSuspendidas").GetDecimal().Should().Be(1500.00m);
        root.GetProperty("cuposSuspendidos").GetInt32().Should().Be(1);
        root.GetProperty("presupuestoDisponible").GetDecimal().Should().Be(8000.00m);
        root.GetProperty("cuposDisponibles").GetInt32().Should().Be(3);

        // 6. Clave > 200 -> 400 IDEMPOTENCY_KEY_REQUERIDA
        using var reqKeyLarga = CrearSolicitud(
            HttpMethod.Post,
            $"/internal/v1/programas/{programa.Id:D}/movimientos-presupuesto",
            "programas:asignar_cupos",
            bodyDesembolso,
            idempotencyKey: new string('x', 201));
        var respKeyLarga = await cliente.SendAsync(reqKeyLarga);
        respKeyLarga.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        using var jsonKey = await JsonDocument.ParseAsync(await respKeyLarga.Content.ReadAsStreamAsync());
        jsonKey.RootElement.GetProperty("codigo").GetString().Should().Be("IDEMPOTENCY_KEY_REQUERIDA");

        // 7. Reanudación y revocación desde activa
        using var reqRean = CrearSolicitud(
            HttpMethod.Post,
            $"/internal/v1/programas/{programa.Id:D}/movimientos-presupuesto",
            "programas:asignar_cupos",
            new RegistrarMovimientoPresupuestoInternoRequest(becaId, periodoId, Guid.NewGuid(), "REANUDACION", 1500.00m),
            idempotencyKey: "rean-api-1");
        (await cliente.SendAsync(reqRean)).StatusCode.Should().Be(HttpStatusCode.OK);

        using var reqRev = CrearSolicitud(
            HttpMethod.Post,
            $"/internal/v1/programas/{programa.Id:D}/movimientos-presupuesto",
            "programas:asignar_cupos",
            new RegistrarMovimientoPresupuestoInternoRequest(becaId, periodoId, Guid.NewGuid(), "REVOCACION", 1500.00m),
            idempotencyKey: "rev-api-1");
        (await cliente.SendAsync(reqRev)).StatusCode.Should().Be(HttpStatusCode.OK);

        // 8. Saldo comprometido insuficiente -> 409 SALDO_COMPROMETIDO_INSUFICIENTE
        using var reqInsuf = CrearSolicitud(
            HttpMethod.Post,
            $"/internal/v1/programas/{programa.Id:D}/movimientos-presupuesto",
            "programas:asignar_cupos",
            new RegistrarMovimientoPresupuestoInternoRequest(becaId, periodoId, Guid.NewGuid(), "DESEMBOLSO_CONFIRMADO", 100.00m),
            idempotencyKey: "des-insuf-1");
        var respInsuf = await cliente.SendAsync(reqInsuf);
        respInsuf.StatusCode.Should().Be(HttpStatusCode.Conflict);
        using var jsonInsuf = await JsonDocument.ParseAsync(await respInsuf.Content.ReadAsStreamAsync());
        jsonInsuf.RootElement.GetProperty("codigo").GetString().Should().Be("SALDO_COMPROMETIDO_INSUFICIENTE");

        // 9. POST con validación inválida (monto 0 en desembolso) -> 400 VALIDACION_INVALIDA
        using var reqValInvalida = CrearSolicitud(
            HttpMethod.Post,
            $"/internal/v1/programas/{programa.Id:D}/movimientos-presupuesto",
            "programas:asignar_cupos",
            new RegistrarMovimientoPresupuestoInternoRequest(becaId, periodoId, Guid.NewGuid(), "DESEMBOLSO_CONFIRMADO", 0.00m),
            idempotencyKey: "des-cero-1");
        var respValInvalida = await cliente.SendAsync(reqValInvalida);
        respValInvalida.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        using var jsonValInvalida = await JsonDocument.ParseAsync(await respValInvalida.Content.ReadAsStreamAsync());
        jsonValInvalida.RootElement.GetProperty("codigo").GetString().Should().Be("VALIDACION_INVALIDA");

        // 10. POST sobre programa inexistente -> 404 PROGRAMA_BECA_NO_ENCONTRADO
        var programaInexistenteId = Guid.NewGuid();
        using var reqProgNoExiste = CrearSolicitud(
            HttpMethod.Post,
            $"/internal/v1/programas/{programaInexistenteId:D}/movimientos-presupuesto",
            "programas:asignar_cupos",
            bodyDesembolso,
            idempotencyKey: "des-prog-inexistente-1");
        var respProgNoExiste = await cliente.SendAsync(reqProgNoExiste);
        respProgNoExiste.StatusCode.Should().Be(HttpStatusCode.NotFound);
        using var jsonProgNoExiste = await JsonDocument.ParseAsync(await respProgNoExiste.Content.ReadAsStreamAsync());
        jsonProgNoExiste.RootElement.GetProperty("codigo").GetString().Should().Be("PROGRAMA_BECA_NO_ENCONTRADO");

        // 11. GET /por-clave/{clave} reconcilia el movimiento existente -> 200 OK con huellaPayload
        using var reqGetOk = CrearSolicitud(
            HttpMethod.Get,
            $"/internal/v1/programas/{programa.Id:D}/movimientos-presupuesto/por-clave/{Uri.EscapeDataString(clave200)}",
            "programas:leer");
        var respGetOk = await cliente.SendAsync(reqGetOk);
        respGetOk.StatusCode.Should().Be(HttpStatusCode.OK);
        using var jsonGetOk = await JsonDocument.ParseAsync(await respGetOk.Content.ReadAsStreamAsync());
        jsonGetOk.RootElement.GetProperty("movimientoId").GetGuid().Should().Be(movId);
        jsonGetOk.RootElement.GetProperty("referenciaId").GetGuid().Should().Be(refDesembolso);
        jsonGetOk.RootElement.GetProperty("claveIdempotencia").GetString().Should().Be(clave200);
        jsonGetOk.RootElement.GetProperty("estado").GetString().Should().Be("REGISTRADO");
        jsonGetOk.RootElement.GetProperty("huellaPayload").GetString().Should().Be(huellaDesembolso);

        // 12. GET /por-clave/{clave} con caracteres codificados en URL y fallback de huellaPayload
        var claveCodificada = "desembolso:cuota 1+extra";
        var movHistoricoId = Guid.NewGuid();
        var refHistoricaId = Guid.NewGuid();
        var huellaHistorica = new string('f', 64);
        store.SembrarRegistro(
            claveCodificada,
            "PROGRAMA_MOVIMIENTO_PRESUPUESTO",
            huellaHistorica,
            new MovimientoPresupuestoInternoAcuseDto(movHistoricoId, refHistoricaId, claveCodificada, "REGISTRADO", null));

        using var reqGetEncoded = CrearSolicitud(
            HttpMethod.Get,
            $"/internal/v1/programas/{programa.Id:D}/movimientos-presupuesto/por-clave/{Uri.EscapeDataString(claveCodificada)}",
            "programas:leer");
        var respGetEncoded = await cliente.SendAsync(reqGetEncoded);
        respGetEncoded.StatusCode.Should().Be(HttpStatusCode.OK);
        using var jsonGetEncoded = await JsonDocument.ParseAsync(await respGetEncoded.Content.ReadAsStreamAsync());
        jsonGetEncoded.RootElement.GetProperty("movimientoId").GetGuid().Should().Be(movHistoricoId);
        jsonGetEncoded.RootElement.GetProperty("claveIdempotencia").GetString().Should().Be(claveCodificada);
        jsonGetEncoded.RootElement.GetProperty("huellaPayload").GetString().Should().Be(huellaHistorica);

        // 13. GET /por-clave/{clave} para otro programa (aislamiento) y clave inexistente -> 404 MOVIMIENTO_PRESUPUESTO_NO_ENCONTRADO
        var otroProgramaId = Guid.NewGuid();
        programaReader.ExisteMovimientoEnProgramaAsync(otroProgramaId, movId, Arg.Any<CancellationToken>()).Returns(false);
        using var reqGetOtroProg = CrearSolicitud(
            HttpMethod.Get,
            $"/internal/v1/programas/{otroProgramaId:D}/movimientos-presupuesto/por-clave/{Uri.EscapeDataString(clave200)}",
            "programas:leer");
        var respGetOtroProg = await cliente.SendAsync(reqGetOtroProg);
        respGetOtroProg.StatusCode.Should().Be(HttpStatusCode.NotFound);
        using var jsonGetOtroProg = await JsonDocument.ParseAsync(await respGetOtroProg.Content.ReadAsStreamAsync());
        jsonGetOtroProg.RootElement.GetProperty("codigo").GetString().Should().Be("MOVIMIENTO_PRESUPUESTO_NO_ENCONTRADO");

        using var reqGetNoExiste = CrearSolicitud(
            HttpMethod.Get,
            $"/internal/v1/programas/{programa.Id:D}/movimientos-presupuesto/por-clave/clave-no-registrada",
            "programas:leer");
        var respGetNoExiste = await cliente.SendAsync(reqGetNoExiste);
        respGetNoExiste.StatusCode.Should().Be(HttpStatusCode.NotFound);
        using var jsonGetNoExiste = await JsonDocument.ParseAsync(await respGetNoExiste.Content.ReadAsStreamAsync());
        jsonGetNoExiste.RootElement.GetProperty("codigo").GetString().Should().Be("MOVIMIENTO_PRESUPUESTO_NO_ENCONTRADO");

        // 14. GET /por-clave/{clave} con clave > 200 o programa vacío -> 400
        using var reqGetClaveLarga = CrearSolicitud(
            HttpMethod.Get,
            $"/internal/v1/programas/{programa.Id:D}/movimientos-presupuesto/por-clave/{new string('z', 201)}",
            "programas:leer");
        var respGetClaveLarga = await cliente.SendAsync(reqGetClaveLarga);
        respGetClaveLarga.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        using var jsonGetClaveLarga = await JsonDocument.ParseAsync(await respGetClaveLarga.Content.ReadAsStreamAsync());
        jsonGetClaveLarga.RootElement.GetProperty("codigo").GetString().Should().Be("IDEMPOTENCY_KEY_REQUERIDA");

        using var reqGetProgVacio = CrearSolicitud(
            HttpMethod.Get,
            $"/internal/v1/programas/{Guid.Empty:D}/movimientos-presupuesto/por-clave/clave-valida",
            "programas:leer");
        var respGetProgVacio = await cliente.SendAsync(reqGetProgVacio);
        respGetProgVacio.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        using var jsonGetProgVacio = await JsonDocument.ParseAsync(await respGetProgVacio.Content.ReadAsStreamAsync());
        jsonGetProgVacio.RootElement.GetProperty("codigo").GetString().Should().Be("SOLICITUD_INVALIDA");
    }

    [Fact]
    public async Task Debe_LiberarReservaActivada_LiberarCupoOcupado_YPrevenirDobleContabilidadConIdempotencia()
    {
        var programaReader = Substitute.For<IProgramaInternoReader>();
        var universidadReader = Substitute.For<IUniversidadInternaReader>();
        var programaRepository = Substitute.For<IProgramaBecaRepository>();
        var store = new IdempotenciaStoreEnMemoria();

        var periodoId = Guid.Parse("01966000-0000-7000-8000-000000000951");
        var programa = ProgramaBeca.Crear(
            "BECA-ETAPA1",
            "Beca Etapa 1",
            "Pruebas HTTP de liberación desde activada y cupo ocupado",
            new PoliticaCobertura(ModalidadCobertura.Total, 100.00m, 0.00m, "USD"),
            5,
            8,
            periodoId.ToString("D"),
            new DateOnly(2026, 1, 1),
            new DateOnly(2026, 12, 31),
            false,
            true,
            null,
            _actorId,
            _ahoraFijo);
        programa.AsignarFondoDonante(Guid.NewGuid(), periodoId.ToString("D"), 10000.00m, _actorId, _ahoraFijo);
        programa.ConfigurarElegibilidadYPermanencia(
            new CriteriosElegibilidadPrograma(15.00m, 17, 25, 1200.00m, [Guid.NewGuid()], [Guid.NewGuid()]),
            new CondicionesPermanencia(14.00m, 4, 1, 10, FrecuenciaReporteAcademico.Semestral, ConsecuenciaIncumplimiento.Suspension, 0.50m, 2, true),
            todasLasUniversidadesTienenConvenioVigente: true,
            todasLasCarrerasSonElegibles: true,
            _actorId,
            _ahoraFijo);
        programa.Activar(_actorId, _ahoraFijo);

        ReservaPresupuestaria? reservaActiva = null;
        programaRepository.ReservarPresupuestoInternoAtomicoAsync(
                programa.Id,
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
            .Returns(call =>
            {
                var (reserva, mov, _) = programa.ReservarPresupuesto(
                    call.ArgAt<Guid>(2),
                    call.ArgAt<string>(3),
                    call.ArgAt<decimal>(4),
                    call.ArgAt<string>(6),
                    call.ArgAt<Guid>(7),
                    call.ArgAt<DateTimeOffset>(8),
                    call.ArgAt<Guid?>(10));
                reservaActiva = reserva;
                return (programa, reserva, mov);
            });

        programaRepository.ObtenerPorIdAsync(programa.Id, Arg.Any<CancellationToken>()).Returns(programa);
        programaRepository.ReferenciaTieneCierreTerminalEnProgramaAsync(programa.Id, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var refId = call.ArgAt<Guid>(1);
                return programa.MovimientosPresupuestarios.Any(m =>
                    (m.ReferenciaExternaId == refId || m.BecaId == refId)
                    && m.TipoMovimiento is TipoMovimientoPresupuestario.RevocacionBeca or TipoMovimientoPresupuestario.ConclusionBeca);
            });
        programaRepository.BecaTieneCierreTerminalEnProgramaAsync(programa.Id, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var bId = call.ArgAt<Guid>(1);
                return programa.MovimientosPresupuestarios.Any(m =>
                    m.BecaId == bId
                    && m.TipoMovimiento is TipoMovimientoPresupuestario.RevocacionBeca or TipoMovimientoPresupuestario.ConclusionBeca);
            });
        programaRepository.BecaEstaSuspendidaEnProgramaAsync(programa.Id, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(false);

        using var factory = CrearFactory(programaReader, universidadReader, programaRepository, store);
        using var cliente = factory.CreateClient();

        // A. Ciclo completo POST /reservas -> /confirmar -> /activar -> /liberar + reintento idempotente
        var oferta1 = Guid.NewGuid();
        using var reqRes = CrearSolicitud(
            HttpMethod.Post,
            $"/internal/v1/programas/{programa.Id:D}/reservas",
            "programas:asignar_cupos",
            new ReservarPresupuestoInternoRequest("OFERTA_BECA", oferta1, periodoId, 2000.00m, 1),
            idempotencyKey: $"oferta-{oferta1}");
        (await cliente.SendAsync(reqRes)).StatusCode.Should().Be(HttpStatusCode.Created);

        using var reqConf = CrearSolicitud(
            HttpMethod.Post,
            $"/internal/v1/programas/{programa.Id:D}/reservas/{reservaActiva!.Id:D}/confirmar",
            "programas:asignar_cupos",
            idempotencyKey: $"confirmar-{oferta1}");
        (await cliente.SendAsync(reqConf)).StatusCode.Should().Be(HttpStatusCode.OK);

        using var reqAct = CrearSolicitud(
            HttpMethod.Post,
            $"/internal/v1/programas/{programa.Id:D}/reservas/{reservaActiva.Id:D}/activar",
            "programas:asignar_cupos",
            idempotencyKey: $"activar-{oferta1}");
        (await cliente.SendAsync(reqAct)).StatusCode.Should().Be(HttpStatusCode.OK);
        programa.ComprometidoBecasActivas.Should().Be(2000.00m);
        programa.CuposOcupados.Should().Be(1);

        var claveLib1 = $"liberar-{oferta1}";
        using var reqLib = CrearSolicitud(
            HttpMethod.Post,
            $"/internal/v1/programas/{programa.Id:D}/reservas/{reservaActiva.Id:D}/liberar",
            "programas:asignar_cupos",
            new LiberarReservaInternaRequest("Revocación definitiva"),
            idempotencyKey: claveLib1);
        var respLib = await cliente.SendAsync(reqLib);
        respLib.StatusCode.Should().Be(HttpStatusCode.OK);
        using (var jsonLib = await JsonDocument.ParseAsync(await respLib.Content.ReadAsStreamAsync()))
        {
            jsonLib.RootElement.GetProperty("estado").GetString().Should().Be("LIBERADA");
        }
        programa.ComprometidoBecasActivas.Should().Be(0.00m);
        programa.CuposOcupados.Should().Be(0);
        programa.PresupuestoDisponible.Should().Be(10000.00m);
        programa.CuposDisponibles.Should().Be(5);

        // Reintento idempotente con misma clave -> 200 OK sin doble descuento
        using var reqLibRetry = CrearSolicitud(
            HttpMethod.Post,
            $"/internal/v1/programas/{programa.Id:D}/reservas/{reservaActiva.Id:D}/liberar",
            "programas:asignar_cupos",
            new LiberarReservaInternaRequest("Revocación definitiva"),
            idempotencyKey: claveLib1);
        (await cliente.SendAsync(reqLibRetry)).StatusCode.Should().Be(HttpStatusCode.OK);
        programa.PresupuestoDisponible.Should().Be(10000.00m);
        programa.CuposDisponibles.Should().Be(5);

        // B. Liberación de cupo ocupado por conclusión 1:1 con LiberacionCupoProgramaClient.cs
        var becaConcluida = Guid.NewGuid();
        var (res2, _, _) = programa.ReservarPresupuesto(becaConcluida, periodoId.ToString("D"), 1500.00m, "Beca a concluir", _actorId, _ahoraFijo);
        programa.ConfirmarReservaInterna(res2.Id, _actorId, _ahoraFijo);
        programa.ActivarReservaInterna(res2.Id, _actorId, _ahoraFijo);
        programa.RegistrarDesembolsoConfirmado(becaConcluida, Guid.NewGuid(), periodoId.ToString("D"), 1500.00m, _actorId, _ahoraFijo);

        var claveConclusion = $"concluir-beca-{becaConcluida}-{periodoId}";
        var bodyConclusion = new LiberarCupoOcupadoInternoRequest(periodoId, "CONCLUSION_RENOVACION");
        using var reqCupo = CrearSolicitud(
            HttpMethod.Post,
            $"/internal/v1/programas/{programa.Id:D}/cupos/{becaConcluida:D}/liberaciones",
            "programas:asignar_cupos",
            bodyConclusion,
            idempotencyKey: claveConclusion);
        var respCupo = await cliente.SendAsync(reqCupo);
        respCupo.StatusCode.Should().Be(HttpStatusCode.OK);
        Guid liberacionId;
        using (var jsonCupo = await JsonDocument.ParseAsync(await respCupo.Content.ReadAsStreamAsync()))
        {
            liberacionId = jsonCupo.RootElement.GetProperty("liberacionId").GetGuid();
            liberacionId.Should().NotBeEmpty();
            jsonCupo.RootElement.GetProperty("programaBecaId").GetGuid().Should().Be(programa.Id);
            jsonCupo.RootElement.GetProperty("becaId").GetGuid().Should().Be(becaConcluida);
            jsonCupo.RootElement.GetProperty("periodoAcademicoId").GetGuid().Should().Be(periodoId);
            jsonCupo.RootElement.GetProperty("claveIdempotencia").GetString().Should().Be(claveConclusion);
            jsonCupo.RootElement.GetProperty("estado").GetString().Should().Be("LIBERADO");
        }
        programa.CuposOcupados.Should().Be(0);
        programa.CuposDisponibles.Should().Be(5);
        programa.PresupuestoEjecutado.Should().Be(1500.00m);

        // Reintento idempotente de /cupos/{becaId}/liberaciones -> 200 OK con mismo liberacionId
        using var reqCupoRetry = CrearSolicitud(
            HttpMethod.Post,
            $"/internal/v1/programas/{programa.Id:D}/cupos/{becaConcluida:D}/liberaciones",
            "programas:asignar_cupos",
            bodyConclusion,
            idempotencyKey: claveConclusion);
        var respCupoRetry = await cliente.SendAsync(reqCupoRetry);
        respCupoRetry.StatusCode.Should().Be(HttpStatusCode.OK);
        using (var jsonCupoRetry = await JsonDocument.ParseAsync(await respCupoRetry.Content.ReadAsStreamAsync()))
        {
            jsonCupoRetry.RootElement.GetProperty("liberacionId").GetGuid().Should().Be(liberacionId);
        }

        // C. Prevención de doble contabilidad: revocar o liberar reserva activada ya liquidada -> 409 Conflict
        using var reqRevDuplicada = CrearSolicitud(
            HttpMethod.Post,
            $"/internal/v1/programas/{programa.Id:D}/movimientos-presupuesto",
            "programas:asignar_cupos",
            new RegistrarMovimientoPresupuestoInternoRequest(becaConcluida, periodoId, becaConcluida, "REVOCACION", 0.00m),
            idempotencyKey: "revocacion-tras-conclusion");
        var respRevDup = await cliente.SendAsync(reqRevDuplicada);
        respRevDup.StatusCode.Should().Be(HttpStatusCode.Conflict);
        using (var jsonRevDup = await JsonDocument.ParseAsync(await respRevDup.Content.ReadAsStreamAsync()))
        {
            jsonRevDup.RootElement.GetProperty("codigo").GetString().Should().Be("BECA_YA_LIQUIDADA");
        }

        using var reqLibTrasConclusion = CrearSolicitud(
            HttpMethod.Post,
            $"/internal/v1/programas/{programa.Id:D}/reservas/{res2.Id:D}/liberar",
            "programas:asignar_cupos",
            new LiberarReservaInternaRequest("Intento duplicado"),
            idempotencyKey: "liberar-tras-conclusion");
        var respLibDup = await cliente.SendAsync(reqLibTrasConclusion);
        respLibDup.StatusCode.Should().Be(HttpStatusCode.Conflict);
        using (var jsonLibDup = await JsonDocument.ParseAsync(await respLibDup.Content.ReadAsStreamAsync()))
        {
            jsonLibDup.RootElement.GetProperty("codigo").GetString().Should().Be("RESERVA_YA_LIQUIDADA_POR_MOVIMIENTO");
        }
    }

    [Fact]
    public async Task Debe_ExponerCalendarioAcademicoYPlanDesembolsos1A1_YSoportarUpsertDeCuotas()
    {
        var programaReader = Substitute.For<IProgramaInternoReader>();
        var universidadReader = Substitute.For<IUniversidadInternaReader>();
        var programaRepository = Substitute.For<IProgramaBecaRepository>();
        var store = new IdempotenciaStoreEnMemoria();

        var periodoId = Guid.Parse("01966000-0000-7000-8000-000000000951");
        var periodoSinConfigId = Guid.Parse("01966000-0000-7000-8000-000000000952");

        var programa = ProgramaBeca.Crear(
            "BECA-ETAPA2",
            "Beca Etapa 2",
            "Programa Etapa 2",
            new PoliticaCobertura(ModalidadCobertura.MontoFijo, 0.00m, 500.00m, "USD"),
            10,
            6,
            periodoId.ToString("D"),
            new DateOnly(2026, 1, 1),
            new DateOnly(2028, 12, 31),
            false,
            true,
            null,
            _actorId,
            _ahoraFijo);
        programa.AsignarFondoDonante(Guid.NewGuid(), periodoId.ToString("D"), 10000.00m, _actorId, _ahoraFijo);
        programa.ConfigurarElegibilidadYPermanencia(
            new CriteriosElegibilidadPrograma(15.00m, 17, 25, 1200.00m, [Guid.NewGuid()], [Guid.NewGuid()]),
            new CondicionesPermanencia(14.00m, 4, 1, 10, FrecuenciaReporteAcademico.Semestral, ConsecuenciaIncumplimiento.Suspension, 0.50m, 2, true),
            todasLasUniversidadesTienenConvenioVigente: true,
            todasLasCarrerasSonElegibles: true,
            _actorId,
            _ahoraFijo);
        programa.Activar(_actorId, _ahoraFijo);

        programaRepository.ObtenerPorIdAsync(programa.Id, Arg.Any<CancellationToken>())
            .Returns(programa);

        programaReader.ObtenerDatosCalendarioAcademicoAsync(programa.Id, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var pId = call.ArgAt<Guid>(1);
                var cal = programa.CalendariosAcademicos.SingleOrDefault(c => c.PeriodoAcademicoId == pId);
                return new DatosCalendarioAcademicoInterno(programa, cal);
            });

        programaReader.ObtenerDatosPlanDesembolsosAsync(programa.Id, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var pId = call.ArgAt<Guid>(1);
                var plan = programa.PlanesDesembolso.SingleOrDefault(p => p.PeriodoAcademicoId == pId);
                return new DatosPlanDesembolsosInterno(programa, plan);
            });

        using var factory = CrearFactory(programaReader, universidadReader, programaRepository, store);
        using var cliente = factory.CreateClient();

        // 1. PUT administrativo calendario académico -> GET interno 1:1 con CalendarioAcademicoProgramaClient
        using var reqPutCal = CrearSolicitud(
            HttpMethod.Put,
            $"/api/v1/programas/{programa.Id:D}/periodos/{periodoId:D}/calendario-academico",
            "programas:editar",
            new ConfigurarCalendarioAcademicoRequest(
                new DateOnly(2027, 6, 15),
                new DateOnly(2027, 6, 20),
                new DateOnly(2027, 6, 30),
                true));
        var respPutCal = await cliente.SendAsync(reqPutCal);
        respPutCal.StatusCode.Should().Be(HttpStatusCode.OK);

        using var reqGetCal = CrearSolicitud(
            HttpMethod.Get,
            $"/internal/v1/programas/{programa.Id:D}/periodos/{periodoId:D}/calendario-academico",
            "programas:leer");
        var respGetCal = await cliente.SendAsync(reqGetCal);
        respGetCal.StatusCode.Should().Be(HttpStatusCode.OK);
        using (var jsonCal = await JsonDocument.ParseAsync(await respGetCal.Content.ReadAsStreamAsync()))
        {
            jsonCal.RootElement.GetProperty("programaBecaId").GetGuid().Should().Be(programa.Id);
            jsonCal.RootElement.GetProperty("periodoAcademicoId").GetGuid().Should().Be(periodoId);
            jsonCal.RootElement.GetProperty("fechaLimiteReporteAcademico").GetString().Should().Be("2027-06-15");
            jsonCal.RootElement.GetProperty("activo").GetBoolean().Should().BeTrue();
        }

        // 2. PUT inicial plan de desembolsos (3 cuotas) -> PUT actualización (2 cuotas) -> GET interno 1:1
        using var reqPutPlan1 = CrearSolicitud(
            HttpMethod.Put,
            $"/api/v1/programas/{programa.Id:D}/periodos/{periodoId:D}/plan-desembolsos",
            "programas:editar",
            new ConfigurarPlanDesembolsosRequest(
                "MENSUAL",
                "BECARIO",
                new DateOnly(2027, 1, 1),
                new DateOnly(2027, 6, 30),
                [
                    new CuotaPlanDesembolsoInternoDto(1, new DateOnly(2027, 2, 1), 100.00m),
                    new CuotaPlanDesembolsoInternoDto(2, new DateOnly(2027, 3, 1), 100.00m),
                    new CuotaPlanDesembolsoInternoDto(3, new DateOnly(2027, 4, 1), 100.00m)
                ],
                true));
        var respPutPlan1 = await cliente.SendAsync(reqPutPlan1);
        respPutPlan1.StatusCode.Should().Be(HttpStatusCode.OK);

        // 2a. GET interno inmediatamente tras configuración inicial MENSUAL / BECARIO -> 200 OK
        using var reqGetPlanMensual = CrearSolicitud(
            HttpMethod.Get,
            $"/internal/v1/programas/{programa.Id:D}/periodos/{periodoId:D}/plan-desembolsos",
            "programas:leer");
        var respGetPlanMensual = await cliente.SendAsync(reqGetPlanMensual);
        respGetPlanMensual.StatusCode.Should().Be(HttpStatusCode.OK);
        using (var jsonPlanMensual = await JsonDocument.ParseAsync(await respGetPlanMensual.Content.ReadAsStreamAsync()))
        {
            jsonPlanMensual.RootElement.GetProperty("programaBecaId").GetGuid().Should().Be(programa.Id);
            jsonPlanMensual.RootElement.GetProperty("periodoAcademicoId").GetGuid().Should().Be(periodoId);
            jsonPlanMensual.RootElement.GetProperty("frecuencia").GetString().Should().Be("MENSUAL");
            jsonPlanMensual.RootElement.GetProperty("destinatario").GetString().Should().Be("BECARIO");
            jsonPlanMensual.RootElement.GetProperty("cuotas").GetArrayLength().Should().Be(3);
        }

        using var reqPutPlan2 = CrearSolicitud(
            HttpMethod.Put,
            $"/api/v1/programas/{programa.Id:D}/periodos/{periodoId:D}/plan-desembolsos",
            "programas:editar",
            new ConfigurarPlanDesembolsosRequest(
                "SEMESTRAL",
                "INSTITUCION",
                new DateOnly(2027, 1, 1),
                new DateOnly(2027, 6, 30),
                [
                    new CuotaPlanDesembolsoInternoDto(1, new DateOnly(2027, 2, 15), 250.50m),
                    new CuotaPlanDesembolsoInternoDto(2, new DateOnly(2027, 5, 15), 250.50m)
                ],
                true));
        var respPutPlan2 = await cliente.SendAsync(reqPutPlan2);
        respPutPlan2.StatusCode.Should().Be(HttpStatusCode.OK);

        using var reqGetPlan = CrearSolicitud(
            HttpMethod.Get,
            $"/internal/v1/programas/{programa.Id:D}/periodos/{periodoId:D}/plan-desembolsos",
            "programas:leer");
        var respGetPlan = await cliente.SendAsync(reqGetPlan);
        respGetPlan.StatusCode.Should().Be(HttpStatusCode.OK);
        using (var jsonPlan = await JsonDocument.ParseAsync(await respGetPlan.Content.ReadAsStreamAsync()))
        {
            jsonPlan.RootElement.GetProperty("programaBecaId").GetGuid().Should().Be(programa.Id);
            jsonPlan.RootElement.GetProperty("periodoAcademicoId").GetGuid().Should().Be(periodoId);
            jsonPlan.RootElement.GetProperty("frecuencia").GetString().Should().Be("SEMESTRAL");
            jsonPlan.RootElement.GetProperty("destinatario").GetString().Should().Be("INSTITUCION");
            jsonPlan.RootElement.GetProperty("fechaInicio").GetString().Should().Be("2027-01-01");
            jsonPlan.RootElement.GetProperty("fechaFin").GetString().Should().Be("2027-06-30");
            var cuotas = jsonPlan.RootElement.GetProperty("cuotas");
            cuotas.GetArrayLength().Should().Be(2);
            cuotas[0].GetProperty("numeroCuota").GetInt32().Should().Be(1);
            cuotas[0].GetProperty("fechaProgramada").GetString().Should().Be("2027-02-15");
            cuotas[0].GetProperty("monto").GetDecimal().Should().Be(250.50m);
            cuotas[1].GetProperty("numeroCuota").GetInt32().Should().Be(2);
            cuotas[1].GetProperty("fechaProgramada").GetString().Should().Be("2027-05-15");
            cuotas[1].GetProperty("monto").GetDecimal().Should().Be(250.50m);
        }

        // 3. Período sin configuración -> 404 con códigos específicos
        using var reqCal404 = CrearSolicitud(
            HttpMethod.Get,
            $"/internal/v1/programas/{programa.Id:D}/periodos/{periodoSinConfigId:D}/calendario-academico",
            "programas:leer");
        var respCal404 = await cliente.SendAsync(reqCal404);
        respCal404.StatusCode.Should().Be(HttpStatusCode.NotFound);
        using (var json = await JsonDocument.ParseAsync(await respCal404.Content.ReadAsStreamAsync()))
        {
            json.RootElement.GetProperty("codigo").GetString().Should().Be("CALENDARIO_ACADEMICO_NO_ENCONTRADO");
        }

        using var reqPlan404 = CrearSolicitud(
            HttpMethod.Get,
            $"/internal/v1/programas/{programa.Id:D}/periodos/{periodoSinConfigId:D}/plan-desembolsos",
            "programas:leer");
        var respPlan404 = await cliente.SendAsync(reqPlan404);
        respPlan404.StatusCode.Should().Be(HttpStatusCode.NotFound);
        using (var json = await JsonDocument.ParseAsync(await respPlan404.Content.ReadAsStreamAsync()))
        {
            json.RootElement.GetProperty("codigo").GetString().Should().Be("PLAN_DESEMBOLSOS_NO_ENCONTRADO");
        }

        // 4. Parámetro Guid.Empty -> 400 SOLICITUD_INVALIDA en calendario y plan-desembolsos
        using var reqBad = CrearSolicitud(
            HttpMethod.Get,
            $"/internal/v1/programas/{programa.Id:D}/periodos/{Guid.Empty:D}/calendario-academico",
            "programas:leer");
        var respBad = await cliente.SendAsync(reqBad);
        respBad.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        using var reqBadPlanPeriodo = CrearSolicitud(
            HttpMethod.Get,
            $"/internal/v1/programas/{programa.Id:D}/periodos/{Guid.Empty:D}/plan-desembolsos",
            "programas:leer");
        var respBadPlanPeriodo = await cliente.SendAsync(reqBadPlanPeriodo);
        respBadPlanPeriodo.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        using (var json = await JsonDocument.ParseAsync(await respBadPlanPeriodo.Content.ReadAsStreamAsync()))
        {
            json.RootElement.GetProperty("codigo").GetString().Should().Be("SOLICITUD_INVALIDA");
        }

        using var reqBadPlanPrograma = CrearSolicitud(
            HttpMethod.Get,
            $"/internal/v1/programas/{Guid.Empty:D}/periodos/{periodoId:D}/plan-desembolsos",
            "programas:leer");
        var respBadPlanPrograma = await cliente.SendAsync(reqBadPlanPrograma);
        respBadPlanPrograma.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        using (var json = await JsonDocument.ParseAsync(await respBadPlanPrograma.Content.ReadAsStreamAsync()))
        {
            json.RootElement.GetProperty("codigo").GetString().Should().Be("SOLICITUD_INVALIDA");
        }

        // 4b. Programa inexistente -> 404 PROGRAMA_BECA_NO_ENCONTRADO
        using var reqPlanProgNoExiste = CrearSolicitud(
            HttpMethod.Get,
            $"/internal/v1/programas/{Guid.NewGuid():D}/periodos/{periodoId:D}/plan-desembolsos",
            "programas:leer");
        var respPlanProgNoExiste = await cliente.SendAsync(reqPlanProgNoExiste);
        respPlanProgNoExiste.StatusCode.Should().Be(HttpStatusCode.NotFound);
        using (var json = await JsonDocument.ParseAsync(await respPlanProgNoExiste.Content.ReadAsStreamAsync()))
        {
            json.RootElement.GetProperty("codigo").GetString().Should().Be("PROGRAMA_BECA_NO_ENCONTRADO");
        }

        // 4c. Plan configurado con activo = false -> 404 PLAN_DESEMBOLSOS_NO_ENCONTRADO
        var periodoPlanInactivoId = Guid.NewGuid();
        using var reqPutPlanInactivo = CrearSolicitud(
            HttpMethod.Put,
            $"/api/v1/programas/{programa.Id:D}/periodos/{periodoPlanInactivoId:D}/plan-desembolsos",
            "programas:editar",
            new ConfigurarPlanDesembolsosRequest(
                "MENSUAL",
                "BECARIO",
                new DateOnly(2027, 7, 1),
                new DateOnly(2027, 12, 31),
                [new CuotaPlanDesembolsoInternoDto(1, new DateOnly(2027, 8, 1), 150.00m)],
                false));
        (await cliente.SendAsync(reqPutPlanInactivo)).StatusCode.Should().Be(HttpStatusCode.OK);

        using var reqGetPlanInactivo = CrearSolicitud(
            HttpMethod.Get,
            $"/internal/v1/programas/{programa.Id:D}/periodos/{periodoPlanInactivoId:D}/plan-desembolsos",
            "programas:leer");
        var respGetPlanInactivo = await cliente.SendAsync(reqGetPlanInactivo);
        respGetPlanInactivo.StatusCode.Should().Be(HttpStatusCode.NotFound);
        using (var json = await JsonDocument.ParseAsync(await respGetPlanInactivo.Content.ReadAsStreamAsync()))
        {
            json.RootElement.GetProperty("codigo").GetString().Should().Be("PLAN_DESEMBOLSOS_NO_ENCONTRADO");
        }

        // 5. Programa cerrado/inactivo -> 404 PROGRAMA_BECA_INACTIVO
        programa.CerrarPeriodo(periodoId.ToString("D"), "Cierre", true, _actorId, _ahoraFijo);
        using var reqInactivo = CrearSolicitud(
            HttpMethod.Get,
            $"/internal/v1/programas/{programa.Id:D}/periodos/{periodoId:D}/plan-desembolsos",
            "programas:leer");
        var respInactivo = await cliente.SendAsync(reqInactivo);
        respInactivo.StatusCode.Should().Be(HttpStatusCode.NotFound);
        using (var json = await JsonDocument.ParseAsync(await respInactivo.Content.ReadAsStreamAsync()))
        {
            json.RootElement.GetProperty("codigo").GetString().Should().Be("PROGRAMA_BECA_INACTIVO");
        }
    }

    [Fact]
    public async Task Debe_ExponerLasCincoRutasDeRenovacionYPausa1A1ConMsBec_YValidarQueryParams()
    {
        var programaReader = Substitute.For<IProgramaInternoReader>();
        var universidadReader = Substitute.For<IUniversidadInternaReader>();
        var programaRepository = Substitute.For<IProgramaBecaRepository>();
        var store = new IdempotenciaStoreEnMemoria();

        var periodo1Id = Guid.Parse("01966000-0000-7000-8000-000000000961");
        var periodo2Id = Guid.Parse("01966000-0000-7000-8000-000000000962");
        var periodoSinConfigId = Guid.Parse("01966000-0000-7000-8000-000000000963");

        var universidad = UniversidadAliada.CrearConConvenioInicial(
            "UCAB-E3",
            "Universidad Etapa 3",
            "Caracas",
            new ContactoEnlace("Laura", "laura@ucab.edu.ve", "+58 212 4074111"),
            null,
            null,
            "CONV-E3",
            "Convenio vigente",
            new DateOnly(2025, 1, 1),
            new DateOnly(2028, 12, 31),
            "/convenios/e3.pdf",
            true,
            _actorId,
            _ahoraFijo);
        var carrera = universidad.AgregarCarreraElegible("ING-E3", "Ingeniería E3", 10, _actorId, _ahoraFijo);
        var costoP2 = universidad.ActualizarCostoMatricula(carrera.Id, periodo2Id.ToString("D"), 2000.00m, "USD", _actorId, _ahoraFijo);

        var programa = ProgramaBeca.Crear(
            "BECA-ETAPA3",
            "Beca Etapa 3",
            "Programa Etapa 3",
            new PoliticaCobertura(ModalidadCobertura.Parcial, 75.00m, 0.00m, "USD"),
            10,
            6,
            periodo1Id.ToString("D"),
            new DateOnly(2026, 1, 1),
            new DateOnly(2028, 12, 31),
            permiteAcumulacion: true,
            requiereCompromisoFirmado: true,
            null,
            _actorId,
            _ahoraFijo);
        programa.AsignarFondoDonante(Guid.NewGuid(), periodo1Id.ToString("D"), 10000.00m, _actorId, _ahoraFijo);
        programa.ConfigurarElegibilidadYPermanencia(
            new CriteriosElegibilidadPrograma(15.00m, 17, 25, 1200.00m, [universidad.Id], [carrera.Id]),
            new CondicionesPermanencia(14.00m, 4, 1, 10, FrecuenciaReporteAcademico.Semestral, ConsecuenciaIncumplimiento.Suspension, 0.50m, 2, true),
            todasLasUniversidadesTienenConvenioVigente: true,
            todasLasCarrerasSonElegibles: true,
            _actorId,
            _ahoraFijo);
        programa.Activar(_actorId, _ahoraFijo);

        programaRepository.ObtenerPorIdAsync(programa.Id, Arg.Any<CancellationToken>())
            .Returns(programa);

        programaReader.ObtenerProgramaPorIdAsync(programa.Id, Arg.Any<CancellationToken>())
            .Returns(programa);

        programaReader.ObtenerDatosCalendarioAcademicoAsync(programa.Id, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var pId = call.ArgAt<Guid>(1);
                var cal = programa.CalendariosAcademicos.SingleOrDefault(c => c.PeriodoAcademicoId == pId);
                return new DatosCalendarioAcademicoInterno(programa, cal);
            });

        programaReader.ObtenerDatosPeriodoSiguienteRenovacionAsync(programa.Id, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var origenId = call.ArgAt<Guid>(1);
                var calOrigen = programa.CalendariosAcademicos.SingleOrDefault(c => c.PeriodoAcademicoId == origenId);
                var calSig = calOrigen?.PeriodoSiguienteId is Guid sigId
                    ? programa.CalendariosAcademicos.SingleOrDefault(c => c.PeriodoAcademicoId == sigId)
                    : null;
                return new DatosPeriodoSiguienteRenovacionInterno(programa, calOrigen, calSig);
            });

        programaReader.ObtenerDatosPlanRenovacionAsync(programa.Id, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var pId = call.ArgAt<Guid>(1);
                var plan = programa.PlanesDesembolso.SingleOrDefault(p => p.PeriodoAcademicoId == pId);
                var costo = pId == periodo2Id ? costoP2 : null;
                return new DatosPlanRenovacionInterno(programa, plan, costo);
            });

        using var factory = CrearFactory(programaReader, universidadReader, programaRepository, store);
        using var cliente = factory.CreateClient();

        // Configurar P1 (enlazado a P2) y P2 (ventana + plan de renovación con 75% de 2000 = 1500)
        using (var reqPutP1 = CrearSolicitud(
            HttpMethod.Put,
            $"/api/v1/programas/{programa.Id:D}/periodos/{periodo1Id:D}/calendario-academico",
            "programas:editar",
            new ConfigurarCalendarioAcademicoRequest(
                new DateOnly(2027, 6, 15),
                new DateOnly(2027, 6, 20),
                new DateOnly(2027, 6, 30),
                true,
                null,
                periodo2Id)))
        {
            (await cliente.SendAsync(reqPutP1)).StatusCode.Should().Be(HttpStatusCode.OK);
        }

        using (var reqPutP2 = CrearSolicitud(
            HttpMethod.Put,
            $"/api/v1/programas/{programa.Id:D}/periodos/{periodo2Id:D}/calendario-academico",
            "programas:editar",
            new ConfigurarCalendarioAcademicoRequest(
                new DateOnly(2027, 12, 15),
                new DateOnly(2027, 12, 1),
                new DateOnly(2027, 12, 20),
                true)))
        {
            (await cliente.SendAsync(reqPutP2)).StatusCode.Should().Be(HttpStatusCode.OK);
        }

        using (var reqPutPlanP2 = CrearSolicitud(
            HttpMethod.Put,
            $"/api/v1/programas/{programa.Id:D}/periodos/{periodo2Id:D}/plan-desembolsos",
            "programas:editar",
            new ConfigurarPlanDesembolsosRequest(
                "SEMESTRAL",
                "INSTITUCION",
                new DateOnly(2027, 7, 1),
                new DateOnly(2027, 12, 31),
                [
                    new CuotaPlanDesembolsoInternoDto(1, new DateOnly(2027, 8, 1), 750.00m),
                    new CuotaPlanDesembolsoInternoDto(2, new DateOnly(2027, 11, 1), 750.00m)
                ],
                true,
                null,
                costoP2.Id,
                true,
                "https://ascenso.edu/plantillas/compromiso-renovacion.pdf")))
        {
            (await cliente.SendAsync(reqPutPlanP2)).StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // 1. GET /renovacion
        using (var req = CrearSolicitud(HttpMethod.Get, $"/internal/v1/programas/{programa.Id:D}/periodos/{periodo2Id:D}/renovacion", "programas:leer"))
        {
            var resp = await cliente.SendAsync(req);
            resp.StatusCode.Should().Be(HttpStatusCode.OK);
            using var json = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync());
            json.RootElement.GetProperty("programaBecaId").GetGuid().Should().Be(programa.Id);
            json.RootElement.GetProperty("periodoAcademicoId").GetGuid().Should().Be(periodo2Id);
            json.RootElement.GetProperty("ventanaRenovacionInicio").GetString().Should().Be("2027-12-01");
            json.RootElement.GetProperty("ventanaRenovacionFin").GetString().Should().Be("2027-12-20");
            json.RootElement.GetProperty("activo").GetBoolean().Should().BeTrue();
            json.RootElement.GetProperty("permiteRenovacionTardiaExcepcional").GetBoolean().Should().BeTrue();
        }

        // 2. GET /siguiente
        using (var req = CrearSolicitud(HttpMethod.Get, $"/internal/v1/programas/{programa.Id:D}/periodos/{periodo1Id:D}/siguiente", "programas:leer"))
        {
            var resp = await cliente.SendAsync(req);
            resp.StatusCode.Should().Be(HttpStatusCode.OK);
            using var json = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync());
            json.RootElement.GetProperty("programaBecaId").GetGuid().Should().Be(programa.Id);
            json.RootElement.GetProperty("periodoOrigenId").GetGuid().Should().Be(periodo1Id);
            json.RootElement.GetProperty("periodoSiguienteId").GetGuid().Should().Be(periodo2Id);
            var v = json.RootElement.GetProperty("ventana");
            v.GetProperty("periodoAcademicoId").GetGuid().Should().Be(periodo2Id);
            v.GetProperty("ventanaRenovacionInicio").GetString().Should().Be("2027-12-01");
            v.GetProperty("ventanaRenovacionFin").GetString().Should().Be("2027-12-20");
            v.GetProperty("activo").GetBoolean().Should().BeTrue();
            v.GetProperty("permiteRenovacionTardiaExcepcional").GetBoolean().Should().BeTrue();
        }

        // 3. GET /plan-renovacion
        using (var req = CrearSolicitud(HttpMethod.Get, $"/internal/v1/programas/{programa.Id:D}/periodos/{periodo2Id:D}/plan-renovacion", "programas:leer"))
        {
            var resp = await cliente.SendAsync(req);
            resp.StatusCode.Should().Be(HttpStatusCode.OK);
            using var json = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync());
            json.RootElement.GetProperty("programaBecaId").GetGuid().Should().Be(programa.Id);
            json.RootElement.GetProperty("periodoAcademicoId").GetGuid().Should().Be(periodo2Id);
            json.RootElement.GetProperty("nombrePrograma").GetString().Should().Be("Beca Etapa 3");
            json.RootElement.GetProperty("permiteAcumulacion").GetBoolean().Should().BeTrue();
            json.RootElement.GetProperty("requiereCompromisoFirmado").GetBoolean().Should().BeTrue();
            json.RootElement.GetProperty("requiereNuevaFirma").GetBoolean().Should().BeTrue();
            json.RootElement.GetProperty("urlPlantillaCompromiso").GetString().Should().Be("https://ascenso.edu/plantillas/compromiso-renovacion.pdf");
            json.RootElement.GetProperty("frecuencia").GetString().Should().Be("SEMESTRAL");
            json.RootElement.GetProperty("destinatario").GetString().Should().Be("INSTITUCION");
            json.RootElement.GetProperty("fechaInicio").GetString().Should().Be("2027-07-01");
            json.RootElement.GetProperty("fechaFin").GetString().Should().Be("2027-12-31");
            json.RootElement.GetProperty("costoMatricula").GetProperty("costoMatriculaReferenciaId").GetGuid().Should().Be(costoP2.Id);
            json.RootElement.GetProperty("costoMatricula").GetProperty("estado").GetString().Should().Be("VIGENTE");
            json.RootElement.GetProperty("cuotas").GetArrayLength().Should().Be(2);
        }

        // 4. GET /disponibilidad-renovacion (cultura invariante + 400 para valores inválidos)
        using (var req = CrearSolicitud(HttpMethod.Get, $"/internal/v1/programas/{programa.Id:D}/periodos/{periodo2Id:D}/disponibilidad-renovacion?montoSolicitado=1500.50", "programas:leer"))
        {
            var resp = await cliente.SendAsync(req);
            resp.StatusCode.Should().Be(HttpStatusCode.OK);
            using var json = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync());
            json.RootElement.GetProperty("montoSolicitado").GetDecimal().Should().Be(1500.50m);
            json.RootElement.GetProperty("tieneDisponibilidad").GetBoolean().Should().BeTrue();
        }

        foreach (var montoMalo in new[] { "0", "-10.00", "abc", "10,50", "10.123", string.Empty })
        {
            using var reqBad = CrearSolicitud(
                HttpMethod.Get,
                $"/internal/v1/programas/{programa.Id:D}/periodos/{periodo2Id:D}/disponibilidad-renovacion?montoSolicitado={montoMalo}",
                "programas:leer");
            (await cliente.SendAsync(reqBad)).StatusCode.Should().Be(HttpStatusCode.BadRequest, $"montoSolicitado={montoMalo}");
        }

        // 5. GET /politica-pausa (200 OK + 400 sin periodoId o Guid.Empty + 404 sin calendario o calendario inactivo)
        using (var req = CrearSolicitud(HttpMethod.Get, $"/internal/v1/programas/{programa.Id:D}/politica-pausa?periodoId={periodo1Id:D}", "programas:leer"))
        {
            var resp = await cliente.SendAsync(req);
            resp.StatusCode.Should().Be(HttpStatusCode.OK);
            using var json = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync());
            json.RootElement.GetProperty("programaBecaId").GetGuid().Should().Be(programa.Id);
            json.RootElement.GetProperty("periodoAcademicoId").GetGuid().Should().Be(periodo1Id);
            json.RootElement.GetProperty("duracionMaximaPausaPeriodos").GetInt32().Should().Be(2);
            json.RootElement.GetProperty("estado").GetString().Should().Be("ACTIVO");
        }

        using (var reqSinCalendario = CrearSolicitud(HttpMethod.Get, $"/internal/v1/programas/{programa.Id:D}/politica-pausa?periodoId={periodoSinConfigId:D}", "programas:leer"))
        {
            var resp = await cliente.SendAsync(reqSinCalendario);
            resp.StatusCode.Should().Be(HttpStatusCode.NotFound);
            using var json = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync());
            json.RootElement.GetProperty("codigo").GetString().Should().Be("POLITICA_PAUSA_NO_ENCONTRADA");
            json.RootElement.GetProperty("causa").GetString().Should().Be("CALENDARIO_ACADEMICO_NO_ENCONTRADO");
        }

        var periodoPausaInactivoId = Guid.Parse("01966000-0000-7000-8000-000000000964");
        programa.ConfigurarCalendarioAcademico(
            periodoPausaInactivoId,
            new DateOnly(2028, 6, 15),
            new DateOnly(2028, 6, 1),
            new DateOnly(2028, 6, 20),
            activo: false,
            _actorId,
            _ahoraFijo);
        using (var reqCalInactivo = CrearSolicitud(HttpMethod.Get, $"/internal/v1/programas/{programa.Id:D}/politica-pausa?periodoId={periodoPausaInactivoId:D}", "programas:leer"))
        {
            var resp = await cliente.SendAsync(reqCalInactivo);
            resp.StatusCode.Should().Be(HttpStatusCode.NotFound);
            using var json = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync());
            json.RootElement.GetProperty("codigo").GetString().Should().Be("POLITICA_PAUSA_NO_ENCONTRADA");
            json.RootElement.GetProperty("causa").GetString().Should().Be("CALENDARIO_ACADEMICO_NO_ENCONTRADO");
        }

        using (var reqSinPeriodo = CrearSolicitud(HttpMethod.Get, $"/internal/v1/programas/{programa.Id:D}/politica-pausa", "programas:leer"))
        {
            (await cliente.SendAsync(reqSinPeriodo)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        using (var reqPeriodoVacio = CrearSolicitud(HttpMethod.Get, $"/internal/v1/programas/{programa.Id:D}/politica-pausa?periodoId={Guid.Empty:D}", "programas:leer"))
        {
            (await cliente.SendAsync(reqPeriodoVacio)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        // 404 para período sin siguiente y sin plan de renovación
        using (var reqSig404 = CrearSolicitud(HttpMethod.Get, $"/internal/v1/programas/{programa.Id:D}/periodos/{periodoSinConfigId:D}/siguiente", "programas:leer"))
        {
            var resp = await cliente.SendAsync(reqSig404);
            resp.StatusCode.Should().Be(HttpStatusCode.NotFound);
            using var json = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync());
            json.RootElement.GetProperty("codigo").GetString().Should().Be("PERIODO_SIGUIENTE_NO_ENCONTRADO");
        }

        using (var reqPlan404 = CrearSolicitud(HttpMethod.Get, $"/internal/v1/programas/{programa.Id:D}/periodos/{periodoSinConfigId:D}/plan-renovacion", "programas:leer"))
        {
            var resp = await cliente.SendAsync(reqPlan404);
            resp.StatusCode.Should().Be(HttpStatusCode.NotFound);
            using var json = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync());
            json.RootElement.GetProperty("codigo").GetString().Should().Be("PLAN_RENOVACION_NO_ENCONTRADO");
        }
    }

    [Fact]
    public async Task Debe_RechazarConfirmarReservaVencidaAntesDelJob_YTransicionesSobreReservaExpiradaPorJob()
    {
        var programaReader = Substitute.For<IProgramaInternoReader>();
        var universidadReader = Substitute.For<IUniversidadInternaReader>();
        var programaRepository = Substitute.For<IProgramaBecaRepository>();
        var store = new IdempotenciaStoreEnMemoria();

        var periodoId = Guid.Parse("01966000-0000-7000-8000-000000000971");
        var programa = ProgramaBeca.Crear(
            "BECA-EXP-API",
            "Beca Reservas Vencidas API",
            "Pruebas HTTP de reservas vencidas antes y después del job",
            new PoliticaCobertura(ModalidadCobertura.Total, 100.00m, 0.00m, "USD"),
            5,
            8,
            periodoId.ToString("D"),
            new DateOnly(2026, 1, 1),
            new DateOnly(2026, 12, 31),
            false,
            true,
            null,
            _actorId,
            _ahoraFijo.AddHours(-1));
        programa.AsignarFondoDonante(Guid.NewGuid(), periodoId.ToString("D"), 10000.00m, _actorId, _ahoraFijo.AddHours(-1));
        programa.ConfigurarElegibilidadYPermanencia(
            new CriteriosElegibilidadPrograma(15.00m, 17, 25, 1200.00m, [Guid.NewGuid()], [Guid.NewGuid()]),
            new CondicionesPermanencia(14.00m, 4, 1, 10, FrecuenciaReporteAcademico.Semestral, ConsecuenciaIncumplimiento.Suspension, 0.50m, 2, true),
            todasLasUniversidadesTienenConvenioVigente: true,
            todasLasCarrerasSonElegibles: true,
            _actorId,
            _ahoraFijo.AddHours(-1));
        programa.Activar(_actorId, _ahoraFijo.AddHours(-1));

        // Reserva 1: vencida hace 5 minutos, pero el job aún no corrió (sigue en Reservada)
        var (resVencidaSinJob, _, _) = programa.ReservarPresupuesto(
            Guid.NewGuid(),
            periodoId.ToString("D"),
            2000.00m,
            "Vencida sin job",
            _actorId,
            _ahoraFijo.AddMinutes(-10));

        // Reserva 2: vencida y ya expirada por el job (estado Liberada con EXPIRACION_AUTOMATICA_TTL)
        var (resExpiradaPorJob, _, _) = programa.ReservarPresupuesto(
            Guid.NewGuid(),
            periodoId.ToString("D"),
            1500.00m,
            "Expirada por job",
            _actorId,
            _ahoraFijo.AddMinutes(-10));
        programa.ExpirarReservaPendiente(resExpiradaPorJob.Id, _actorId, _ahoraFijo).Should().NotBeNull();

        programaRepository.ObtenerPorIdAsync(programa.Id, Arg.Any<CancellationToken>())
            .Returns(programa);

        using var factory = CrearFactory(programaReader, universidadReader, programaRepository, store);
        using var cliente = factory.CreateClient();

        // 1. POST /confirmar sobre reserva vencida antes del job -> 409 RESERVA_EXPIRADA sin mutar saldos ni cupos
        using (var reqConfirmarVencida = CrearSolicitud(
            HttpMethod.Post,
            $"/internal/v1/programas/{programa.Id:D}/reservas/{resVencidaSinJob.Id:D}/confirmar",
            "programas:asignar_cupos",
            idempotencyKey: "confirmar-vencida-sin-job"))
        {
            var resp = await cliente.SendAsync(reqConfirmarVencida);
            resp.StatusCode.Should().Be(HttpStatusCode.Conflict);
            using var json = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync());
            json.RootElement.GetProperty("codigo").GetString().Should().Be("RESERVA_EXPIRADA");
        }

        resVencidaSinJob.Estado.Should().Be(EstadoReservaPresupuestaria.Reservada);
        programa.PresupuestoReservado.Should().Be(2000.00m);
        programa.CuposReservados.Should().Be(1);

        // 2. POST /liberar sobre reserva vencida antes del job -> 200 OK y corrida posterior del job expira 0
        using (var reqLiberarVencida = CrearSolicitud(
            HttpMethod.Post,
            $"/internal/v1/programas/{programa.Id:D}/reservas/{resVencidaSinJob.Id:D}/liberar",
            "programas:asignar_cupos",
            new LiberarReservaInternaRequest("Liberación tras TTL"),
            idempotencyKey: "liberar-vencida-sin-job"))
        {
            var resp = await cliente.SendAsync(reqLiberarVencida);
            resp.StatusCode.Should().Be(HttpStatusCode.OK);
            using var json = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync());
            json.RootElement.GetProperty("estado").GetString().Should().Be("LIBERADA");
        }

        programa.ExpirarReservaPendiente(resVencidaSinJob.Id, _actorId, _ahoraFijo.AddMinutes(1)).Should().BeNull();
        programa.PresupuestoReservado.Should().Be(0.00m);
        programa.CuposReservados.Should().Be(0);
        programa.PresupuestoDisponible.Should().Be(10000.00m);
        programa.CuposDisponibles.Should().Be(5);

        // 3. POST /confirmar, /activar y /liberar sobre reserva ya expirada por el job -> 409 TRANSICION_ESTADO_RESERVA_INVALIDA
        foreach (var operacion in new[] { "confirmar", "activar", "liberar" })
        {
            using var req = CrearSolicitud(
                HttpMethod.Post,
                $"/internal/v1/programas/{programa.Id:D}/reservas/{resExpiradaPorJob.Id:D}/{operacion}",
                "programas:asignar_cupos",
                idempotencyKey: $"{operacion}-ya-expirada-job");
            var resp = await cliente.SendAsync(req);
            resp.StatusCode.Should().Be(HttpStatusCode.Conflict, operacion);
            using var json = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync());
            json.RootElement.GetProperty("codigo").GetString().Should().Be("TRANSICION_ESTADO_RESERVA_INVALIDA", operacion);
        }

        programa.PresupuestoReservado.Should().Be(0.00m);
        programa.CuposReservados.Should().Be(0);
        programa.PresupuestoDisponible.Should().Be(10000.00m);
        programa.CuposDisponibles.Should().Be(5);
    }

    [Fact]
    public async Task Debe_ExponerVinculoProgramaUniversidadInterno_ConSemanticaExactaYErroresEsperados()
    {
        var programaReader = Substitute.For<IProgramaInternoReader>();
        var universidadReader = Substitute.For<IUniversidadInternaReader>();
        var programaRepository = Substitute.For<IProgramaBecaRepository>();
        var store = new IdempotenciaStoreEnMemoria();

        var usuarioEnlaceId = Guid.Parse("01966000-0000-7000-8000-000000000942");

        var universidadVigente = UniversidadAliada.CrearConConvenioInicial(
            "UCAB",
            "Universidad Católica Andrés Bello",
            "Caracas",
            new ContactoEnlace("Laura", "laura@ucab.edu.ve", "+58 212 4074111"),
            null,
            usuarioEnlaceId,
            "CONV-UCAB-2026",
            "Convenio vigente",
            new DateOnly(2025, 1, 1),
            new DateOnly(2028, 12, 31),
            "/convenios/ucab.pdf",
            true,
            _actorId,
            _ahoraFijo);
        var carreraVigente = universidadVigente.AgregarCarreraElegible("ING-INF", "Ingeniería Informática", 10, _actorId, _ahoraFijo);

        var universidadNoVinculada = UniversidadAliada.CrearConConvenioInicial(
            "USB",
            "Universidad Simón Bolívar",
            "Caracas",
            new ContactoEnlace("Carlos", "carlos@usb.ve", "+58 212 9063111"),
            null,
            null,
            "CONV-USB-2026",
            "Convenio vigente",
            new DateOnly(2025, 1, 1),
            new DateOnly(2028, 12, 31),
            "/convenios/usb.pdf",
            true,
            _actorId,
            _ahoraFijo);

        var universidadConvenioVencido = UniversidadAliada.CrearConConvenioInicial(
            "UNIV-VENC",
            "Universidad Convenio Vencido",
            "Caracas",
            new ContactoEnlace("Pedro", "pedro@univ.edu.ve", "+58 212 5551111"),
            null,
            usuarioEnlaceId,
            "CONV-OLD",
            "Convenio vencido",
            new DateOnly(2020, 1, 1),
            new DateOnly(2026, 6, 14),
            "/convenios/vencido.pdf",
            true,
            _actorId,
            _ahoraFijo);
        var carreraVencida = universidadConvenioVencido.AgregarCarreraElegible("DER", "Derecho", 10, _actorId, _ahoraFijo);

        var universidadInactiva = UniversidadAliada.CrearConConvenioInicial(
            "UNIV-INAC",
            "Universidad Inactiva",
            "Caracas",
            new ContactoEnlace("Ana", "ana@univ.edu.ve", "+58 212 5552222"),
            null,
            usuarioEnlaceId,
            "CONV-INAC",
            "Convenio con fecha vigente pero universidad inactiva",
            new DateOnly(2025, 1, 1),
            new DateOnly(2028, 12, 31),
            "/convenios/inactiva.pdf",
            true,
            _actorId,
            _ahoraFijo);
        var carreraInactiva = universidadInactiva.AgregarCarreraElegible("ADM", "Administración", 10, _actorId, _ahoraFijo);
        typeof(UniversidadAliada)
            .GetProperty(nameof(UniversidadAliada.Estado))!
            .SetValue(universidadInactiva, EstadoUniversidad.Inactiva);

        var programaActivo = ProgramaBeca.Crear(
            "BECA-VINC",
            "Beca Vínculo",
            "Programa activo",
            new PoliticaCobertura(ModalidadCobertura.Total, 100.00m, 0.00m, "USD"),
            5,
            8,
            "2026-1",
            new DateOnly(2026, 1, 1),
            new DateOnly(2026, 12, 31),
            false,
            true,
            null,
            _actorId,
            _ahoraFijo);
        programaActivo.AsignarFondoDonante(Guid.NewGuid(), "2026-1", 10000.00m, _actorId, _ahoraFijo);
        programaActivo.ConfigurarElegibilidadYPermanencia(
            new CriteriosElegibilidadPrograma(
                15.00m,
                17,
                25,
                1200.00m,
                [universidadVigente.Id, universidadConvenioVencido.Id, universidadInactiva.Id],
                [carreraVigente.Id, carreraVencida.Id, carreraInactiva.Id]),
            new CondicionesPermanencia(14.00m, 4, 1, 10, FrecuenciaReporteAcademico.Semestral, ConsecuenciaIncumplimiento.Suspension, 0.50m, 2, true),
            todasLasUniversidadesTienenConvenioVigente: true,
            todasLasCarrerasSonElegibles: true,
            _actorId,
            _ahoraFijo);
        programaActivo.Activar(_actorId, _ahoraFijo);

        var programaBorrador = ProgramaBeca.Crear(
            "BECA-BORR",
            "Beca Borrador",
            "Programa sin configurar",
            new PoliticaCobertura(ModalidadCobertura.Total, 100.00m, 0.00m, "USD"),
            5,
            8,
            "2026-1",
            new DateOnly(2026, 1, 1),
            new DateOnly(2026, 12, 31),
            false,
            true,
            null,
            _actorId,
            _ahoraFijo);

        var programaInexistenteId = Guid.Parse("01966000-0000-7000-8000-000000000998");
        var universidadInexistenteId = Guid.Parse("01966000-0000-7000-8000-000000000999");

        programaReader.ObtenerDatosVinculoUniversidadAsync(programaActivo.Id, universidadVigente.Id, Arg.Any<CancellationToken>())
            .Returns(new DatosVinculoProgramaUniversidadInterno(programaActivo, universidadVigente));
        programaReader.ObtenerDatosVinculoUniversidadAsync(programaActivo.Id, universidadNoVinculada.Id, Arg.Any<CancellationToken>())
            .Returns(new DatosVinculoProgramaUniversidadInterno(programaActivo, universidadNoVinculada));
        programaReader.ObtenerDatosVinculoUniversidadAsync(programaActivo.Id, universidadConvenioVencido.Id, Arg.Any<CancellationToken>())
            .Returns(new DatosVinculoProgramaUniversidadInterno(programaActivo, universidadConvenioVencido));
        programaReader.ObtenerDatosVinculoUniversidadAsync(programaActivo.Id, universidadInactiva.Id, Arg.Any<CancellationToken>())
            .Returns(new DatosVinculoProgramaUniversidadInterno(programaActivo, universidadInactiva));
        programaReader.ObtenerDatosVinculoUniversidadAsync(programaBorrador.Id, universidadVigente.Id, Arg.Any<CancellationToken>())
            .Returns(new DatosVinculoProgramaUniversidadInterno(programaBorrador, universidadVigente));
        programaReader.ObtenerDatosVinculoUniversidadAsync(programaInexistenteId, universidadVigente.Id, Arg.Any<CancellationToken>())
            .Returns((DatosVinculoProgramaUniversidadInterno?)null);
        programaReader.ObtenerDatosVinculoUniversidadAsync(programaActivo.Id, universidadInexistenteId, Arg.Any<CancellationToken>())
            .Returns(new DatosVinculoProgramaUniversidadInterno(programaActivo, null));

        using var factory = CrearFactory(programaReader, universidadReader, programaRepository, store);
        using var cliente = factory.CreateClient();

        // 1. 200 OK - Vinculada con convenio vigente
        using (var req = CrearSolicitud(HttpMethod.Get, $"/internal/v1/programas/{programaActivo.Id:D}/universidades/{universidadVigente.Id:D}/vinculo", "programas:leer"))
        {
            var resp = await cliente.SendAsync(req);
            resp.StatusCode.Should().Be(HttpStatusCode.OK);
            using var json = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync());
            var root = json.RootElement;
            root.GetProperty("programaBecaId").GetGuid().Should().Be(programaActivo.Id);
            root.GetProperty("universidadAliadaId").GetGuid().Should().Be(universidadVigente.Id);
            root.GetProperty("programaEstado").GetString().Should().Be("ACTIVO");
            root.GetProperty("universidadActiva").GetBoolean().Should().BeTrue();
            root.GetProperty("tieneConvenioVigente").GetBoolean().Should().BeTrue();
            root.GetProperty("vinculadaAlPrograma").GetBoolean().Should().BeTrue();
            root.GetProperty("usuarioEnlaceId").GetGuid().Should().Be(usuarioEnlaceId);
        }

        // 2. 200 OK - No vinculada (y usuarioEnlaceId null)
        using (var req = CrearSolicitud(HttpMethod.Get, $"/internal/v1/programas/{programaActivo.Id:D}/universidades/{universidadNoVinculada.Id:D}/vinculo", "programas:leer"))
        {
            var resp = await cliente.SendAsync(req);
            resp.StatusCode.Should().Be(HttpStatusCode.OK);
            using var json = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync());
            var root = json.RootElement;
            root.GetProperty("vinculadaAlPrograma").GetBoolean().Should().BeFalse();
            root.GetProperty("universidadActiva").GetBoolean().Should().BeTrue();
            root.GetProperty("tieneConvenioVigente").GetBoolean().Should().BeTrue();
            root.GetProperty("usuarioEnlaceId").ValueKind.Should().Be(JsonValueKind.Null);
        }

        // 3. 200 OK - Convenio vencido según fecha UTC del servidor (2026-06-15 > 2026-06-14)
        using (var req = CrearSolicitud(HttpMethod.Get, $"/internal/v1/programas/{programaActivo.Id:D}/universidades/{universidadConvenioVencido.Id:D}/vinculo", "programas:leer"))
        {
            var resp = await cliente.SendAsync(req);
            resp.StatusCode.Should().Be(HttpStatusCode.OK);
            using var json = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync());
            var root = json.RootElement;
            root.GetProperty("universidadActiva").GetBoolean().Should().BeTrue();
            root.GetProperty("tieneConvenioVigente").GetBoolean().Should().BeFalse();
            root.GetProperty("vinculadaAlPrograma").GetBoolean().Should().BeTrue();
        }

        // 4. 200 OK - Universidad inactiva
        using (var req = CrearSolicitud(HttpMethod.Get, $"/internal/v1/programas/{programaActivo.Id:D}/universidades/{universidadInactiva.Id:D}/vinculo", "programas:leer"))
        {
            var resp = await cliente.SendAsync(req);
            resp.StatusCode.Should().Be(HttpStatusCode.OK);
            using var json = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync());
            var root = json.RootElement;
            root.GetProperty("universidadActiva").GetBoolean().Should().BeFalse();
            root.GetProperty("tieneConvenioVigente").GetBoolean().Should().BeFalse();
            root.GetProperty("vinculadaAlPrograma").GetBoolean().Should().BeTrue();
        }

        // 5. 200 OK - Programa inactivo (BORRADOR) devuelve estado real y vinculadaAlPrograma = false
        using (var req = CrearSolicitud(HttpMethod.Get, $"/internal/v1/programas/{programaBorrador.Id:D}/universidades/{universidadVigente.Id:D}/vinculo", "programas:leer"))
        {
            var resp = await cliente.SendAsync(req);
            resp.StatusCode.Should().Be(HttpStatusCode.OK);
            using var json = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync());
            var root = json.RootElement;
            root.GetProperty("programaEstado").GetString().Should().Be("BORRADOR");
            root.GetProperty("vinculadaAlPrograma").GetBoolean().Should().BeFalse();
        }

        // 6. 404 PROGRAMA_BECA_NO_ENCONTRADO
        using (var req = CrearSolicitud(HttpMethod.Get, $"/internal/v1/programas/{programaInexistenteId:D}/universidades/{universidadVigente.Id:D}/vinculo", "programas:leer"))
        {
            var resp = await cliente.SendAsync(req);
            resp.StatusCode.Should().Be(HttpStatusCode.NotFound);
            using var json = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync());
            json.RootElement.GetProperty("codigo").GetString().Should().Be("PROGRAMA_BECA_NO_ENCONTRADO");
        }

        // 7. 404 UNIVERSIDAD_ALIADA_NO_ENCONTRADA
        using (var req = CrearSolicitud(HttpMethod.Get, $"/internal/v1/programas/{programaActivo.Id:D}/universidades/{universidadInexistenteId:D}/vinculo", "programas:leer"))
        {
            var resp = await cliente.SendAsync(req);
            resp.StatusCode.Should().Be(HttpStatusCode.NotFound);
            using var json = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync());
            json.RootElement.GetProperty("codigo").GetString().Should().Be("UNIVERSIDAD_ALIADA_NO_ENCONTRADA");
        }

        // 8. 400 SOLICITUD_INVALIDA por Guid.Empty
        foreach (var rutaInvalida in new[]
        {
            $"/internal/v1/programas/{Guid.Empty:D}/universidades/{universidadVigente.Id:D}/vinculo",
            $"/internal/v1/programas/{programaActivo.Id:D}/universidades/{Guid.Empty:D}/vinculo"
        })
        {
            using var req = CrearSolicitud(HttpMethod.Get, rutaInvalida, "programas:leer");
            var resp = await cliente.SendAsync(req);
            resp.StatusCode.Should().Be(HttpStatusCode.BadRequest, rutaInvalida);
            using var json = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync());
            json.RootElement.GetProperty("codigo").GetString().Should().Be("SOLICITUD_INVALIDA", rutaInvalida);
        }
    }

    private static WebApplicationFactory<global::Program> CrearFactory(
        IProgramaInternoReader programaReader,
        IUniversidadInternaReader universidadReader,
        IProgramaBecaRepository programaRepository,
        IIdempotenciaOperacionStore idempotenciaStore)
    {
        return new WebApplicationFactory<global::Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:Programas", string.Empty);

            builder.ConfigureAppConfiguration((_, configuracion) =>
                configuracion.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:Programas"] = string.Empty,
                    ["Keycloak:Authority"] = string.Empty,
                    ["Keycloak:Audience"] = string.Empty,
                    ["Keycloak:RequireHttpsMetadata"] = "false",
                    ["Mensajeria:Transporte"] = "InMemory"
                }));

            builder.ConfigureTestServices(servicios =>
            {
                servicios.RemoveAll<IRelojConvocatorias>();
                servicios.AddSingleton<IRelojConvocatorias>(new RelojFijo(_ahoraFijo));

                servicios.AddScoped(_ => programaReader);
                servicios.AddScoped(_ => universidadReader);
                servicios.AddScoped(_ => programaRepository);
                servicios.AddScoped(_ => Substitute.For<IDonanteRepository>());
                servicios.AddScoped(_ => Substitute.For<IUniversidadAliadaRepository>());
                servicios.AddSingleton(Substitute.For<ICifradorCuentaInstitucional>());
                servicios.AddScoped<IIdempotenciaOperacionStore>(_ => idempotenciaStore);
                servicios.AddScoped(_ => Substitute.For<IUnitOfWork>());
                servicios.AddScoped(_ => Substitute.For<IIntegrationEventPublisher>());

                servicios
                    .AddAuthentication(opciones =>
                    {
                        opciones.DefaultAuthenticateScheme = AutenticacionPruebaHandler.Esquema;
                        opciones.DefaultChallengeScheme = AutenticacionPruebaHandler.Esquema;
                        opciones.DefaultForbidScheme = AutenticacionPruebaHandler.Esquema;
                    })
                    .AddScheme<AuthenticationSchemeOptions, AutenticacionPruebaHandler>(
                        AutenticacionPruebaHandler.Esquema,
                        _ => { });
            });
        });
    }

    private static HttpRequestMessage CrearSolicitud(
        HttpMethod metodo,
        string ruta,
        string? permiso,
        object? cuerpo = null,
        bool autenticado = true,
        string? idempotencyKey = null,
        string? correlationId = null)
    {
        var solicitud = new HttpRequestMessage(metodo, ruta);
        if (autenticado)
        {
            solicitud.Headers.Add(AutenticacionPruebaHandler.CabeceraAutenticado, "true");
        }

        if (permiso is not null)
        {
            solicitud.Headers.Add(AutenticacionPruebaHandler.CabeceraPermiso, permiso);
        }

        if (idempotencyKey is not null)
        {
            solicitud.Headers.Add(ProgramasInternosController.EncabezadoIdempotencia, idempotencyKey);
        }

        if (correlationId is not null)
        {
            solicitud.Headers.Add("X-Correlation-Id", correlationId);
        }

        if (cuerpo is not null)
        {
            solicitud.Content = JsonContent.Create(cuerpo);
        }

        return solicitud;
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

        public void SembrarRegistro(string claveIdempotencia, string operacion, string huellaPayload, object respuesta)
            => _registros[(claveIdempotencia, operacion)] = (huellaPayload, respuesta);
    }
}
