using Ascenso.Becas.Application.Desembolsos.Dtos;
using Ascenso.Becas.Application.Pausas.Dtos;
using Ascenso.Becas.Application.Renovacion.Dtos;
using Ascenso.Becas.Application.SeguimientoAcademico.Dtos;
using Ascenso.Becas.Domain.Desembolsos.Agregados;
using Ascenso.Becas.Domain.Desembolsos.Datos;
using Ascenso.Becas.Domain.Enums;
using Ascenso.Becas.Domain.Otorgamiento.Agregados;
using Ascenso.Becas.Domain.Otorgamiento.Datos;
using Ascenso.Becas.Domain.Pausas.Agregados;
using Ascenso.Becas.Domain.Pausas.Datos;
using Ascenso.Becas.Domain.Ports;
using Ascenso.Becas.Domain.Renovacion.Agregados;
using Ascenso.Becas.Domain.Renovacion.Datos;
using Ascenso.Becas.Domain.SeguimientoAcademico.Agregados;
using Ascenso.Becas.Domain.SeguimientoAcademico.Datos;
using Ascenso.Becas.Domain.ValueObjects;
using Ascenso.Becas.Infrastructure.Adapters.Persistence.Consultas;
using FluentAssertions;

namespace Ascenso.Becas.IntegrationTests.Persistencia;

[Collection(ColeccionPostgreSql.Nombre)]
public sealed class ConsultasListadoBloqueBTests
{
    private static readonly DateTimeOffset _fechaBase = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);
    private readonly PostgreSqlFixture _fixture;

    public ConsultasListadoBloqueBTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task ListarDesembolsosYDatosPagoAsync_ProyectaIncidenciaAbiertaYOcultaCiphertext()
    {
        var programaA = Guid.CreateVersion7();
        var programaB = Guid.CreateVersion7();
        var periodo = Guid.CreateVersion7();
        var postulante = Guid.CreateVersion7();
        var sufijo = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        var codigo = $"BD-{sufijo}-001";
        var contexto = DatosPrueba.CrearContextoOperacion(_fechaBase);

        var beca = CrearBecaActiva(postulante, "V-26111222", programaA, periodo, codigo, "Beca Finanzas", _fechaBase);
        var becaAjena = CrearBecaActiva(Guid.CreateVersion7(), "V-26999888", programaB, periodo, $"BD-{sufijo}-002", "Beca Otra", _fechaBase);

        var cifrador = new CifradorFalso();
        var datosPago = DatosPagoBecario.Crear(
            postulante,
            beca.Id,
            "Banco Mercantil",
            "0105",
            TipoCuentaBancaria.Corriente,
            "01050011223344556677",
            "V-26111222",
            Guid.CreateVersion7(),
            cifrador,
            contexto);

        var calendario = CalendarioDesembolso.Programar(
            beca.Id,
            periodo,
            FrecuenciaDesembolso.Mensual,
            DestinatarioPago.Becario,
            1000m,
            new DateOnly(2026, 12, 1),
            new DateOnly(2027, 2, 1),
            [
                new CuotaProgramada(1, new DateOnly(2026, 12, 15), 500m),
                new CuotaProgramada(2, new DateOnly(2027, 1, 15), 500m)
            ],
            contexto);

        calendario.RegistrarEjecucion(
            1,
            500m,
            new DateOnly(2026, 12, 15),
            DestinatarioPago.Becario,
            datosPago.Id,
            datosPago.NumeroCuentaCifradoAesGcm,
            MetodoPago.TransferenciaBancaria,
            $"REF-{sufijo}",
            contexto);
        var incidencia = calendario.ReportarIncidencia(
            1,
            EstadoDesembolso.Fallido,
            "Cuenta rechazada",
            "Error bancario 99",
            contexto);

        var calendarioAjeno = CalendarioDesembolso.Programar(
            becaAjena.Id,
            periodo,
            FrecuenciaDesembolso.Mensual,
            DestinatarioPago.Institucion,
            600m,
            new DateOnly(2026, 12, 1),
            new DateOnly(2027, 1, 1),
            [new CuotaProgramada(1, new DateOnly(2026, 12, 20), 600m)],
            contexto);

        await using (var escritura = _fixture.CrearContexto())
        {
            escritura.Becas.AddRange(beca, becaAjena);
            escritura.DatosPagoBecarios.Add(datosPago);
            escritura.CalendariosDesembolso.AddRange(calendario, calendarioAjeno);
            await escritura.SaveChangesAsync();
        }

        await using var lectura = _fixture.CrearContexto();
        var consultas = new ConsultasBeca(lectura);

        var listado = await consultas.ListarDesembolsosAsync(new FiltroListadoDesembolsos(
            Busqueda: sufijo.ToLowerInvariant(),
            Estado: null,
            ProgramaBecaId: null,
            PeriodoAcademicoId: periodo,
            BecaId: null,
            ProgramasPermitidos: [programaA],
            Pagina: 1,
            TamanoPagina: 10));

        listado.TotalRegistros.Should().Be(2);
        listado.Items[0].NumeroCuota.Should().Be(2);
        listado.Items[0].Estado.Should().Be("PROGRAMADO");
        listado.Items[0].IncidenciaAbiertaId.Should().BeNull();
        listado.Items[1].NumeroCuota.Should().Be(1);
        listado.Items[1].Estado.Should().Be("FALLIDO");
        listado.Items[1].NombreBanco.Should().Be("Banco Mercantil");
        listado.Items[1].IncidenciaAbiertaId.Should().Be(incidencia.Id);

        var cuentas = await consultas.ListarDatosPagoAsync(beca.Id);
        cuentas.Should().HaveCount(1);
        cuentas[0].DatosPagoBecarioId.Should().Be(datosPago.Id);
        cuentas[0].NombreBanco.Should().Be("Banco Mercantil");
        cuentas[0].Estado.Should().Be("ACTIVO");
        typeof(DatosPagoResumenDto).GetProperties()
            .Select(p => p.Name)
            .Should().NotContain(n => n.Contains("Cifrado", StringComparison.OrdinalIgnoreCase)
                || n.Equals("NumeroCuenta", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ListarRenovacionesPausasYReportesAcademicosAsync_FiltranYPaginanConEvaluacion()
    {
        var programaA = Guid.CreateVersion7();
        var periodoOrigen = Guid.CreateVersion7();
        var periodoDestino = Guid.CreateVersion7();
        var postulante = Guid.CreateVersion7();
        var universidadId = Guid.CreateVersion7();
        var sufijo = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        var codigo = $"BR-{sufijo}-001";
        var hash = new string('A', 64);
        var contexto = DatosPrueba.CrearContextoOperacion(_fechaBase);

        var beca = CrearBecaActiva(postulante, "V-27333444", programaA, periodoOrigen, codigo, "Beca Excelencia", _fechaBase);

        var renovacion = SolicitudRenovacion.Solicitar(
            new DatosSolicitudRenovacion(
                beca.Id,
                periodoOrigen,
                periodoDestino,
                DateOnly.FromDateTime(_fechaBase.AddDays(10).UtcDateTime),
                true,
                true,
                1200m),
            contexto);

        var pausa = PausaAplazamiento.Solicitar(
            new DatosSolicitudPausa(
                $"PAU-{sufijo}",
                beca.Id,
                TipoPausa.Pausa,
                "Reposo médico certificado",
                new DateOnly(2026, 12, 15),
                new DateOnly(2027, 2, 15),
                1,
                $"gs://becas/pausas/{sufijo}.pdf",
                hash,
                1024,
                "application/pdf"),
            2,
            contexto);

        var reporte = ReporteAcademico.Registrar(
            new DatosReporteAcademico(
                beca.Id,
                periodoOrigen,
                17.5m,
                5,
                0,
                0,
                18,
                EstadoMatricula.Matriculado,
                $"gs://becas/reportes/{sufijo}.pdf",
                hash,
                2048,
                "application/pdf",
                FuenteReporte.Becario,
                universidadId,
                new DateOnly(2026, 12, 20),
                null,
                null,
                null),
            contexto);
        reporte.IniciarRevision(contexto);
        reporte.Evaluar(new CondicionesPermanencia(15m, 1, 1, 0, ConsecuenciaPermanencia.Suspension), contexto);

        await using (var escritura = _fixture.CrearContexto())
        {
            escritura.Becas.Add(beca);
            escritura.SolicitudesRenovacion.Add(renovacion);
            escritura.PausasAplazamientos.Add(pausa);
            escritura.ReportesAcademicos.Add(reporte);
            await escritura.SaveChangesAsync();
        }

        await using var lectura = _fixture.CrearContexto();
        var consultas = new ConsultasBeca(lectura);

        var renovaciones = await consultas.ListarRenovacionesAsync(new FiltroListadoRenovaciones(
            Busqueda: sufijo,
            Estado: EstadoRenovacion.SolicitadaEnCurso,
            ProgramaBecaId: programaA,
            PeriodoAcademicoId: periodoDestino,
            BecaId: beca.Id,
            PostulanteEstudianteId: postulante,
            ProgramasPermitidos: [programaA],
            Pagina: 1,
            TamanoPagina: 10));
        renovaciones.TotalRegistros.Should().Be(1);
        renovaciones.Items[0].CodigoBeca.Should().Be(codigo);

        var pausas = await consultas.ListarPausasAsync(new FiltroListadoPausas(
            Busqueda: $"pau-{sufijo.ToLowerInvariant()}",
            Estado: EstadoPausa.Solicitada,
            TipoPausa: TipoPausa.Pausa,
            ProgramaBecaId: programaA,
            BecaId: beca.Id,
            PostulanteEstudianteId: postulante,
            ProgramasPermitidos: [programaA],
            Pagina: 1,
            TamanoPagina: 10));
        pausas.TotalRegistros.Should().Be(1);
        pausas.Items[0].NumeroSolicitud.Should().Be($"PAU-{sufijo}");

        var reportes = await consultas.ListarReportesAcademicosAsync(new FiltroListadoReportesAcademicos(
            Busqueda: "27333444",
            Estado: EstadoReporteAcademico.EnRevision,
            ProgramaBecaId: programaA,
            PeriodoAcademicoId: periodoOrigen,
            BecaId: beca.Id,
            PostulanteEstudianteId: postulante,
            ProgramasPermitidos: [programaA],
            Pagina: 1,
            TamanoPagina: 10));
        reportes.TotalRegistros.Should().Be(1);
        reportes.Items[0].CodigoBeca.Should().Be(codigo);
        reportes.Items[0].Evaluacion.Should().NotBeNull();
        reportes.Items[0].Evaluacion!.CumpleCondiciones.Should().BeTrue();
    }

    private static Beca CrearBecaActiva(
        Guid postulanteId,
        string documento,
        Guid programaId,
        Guid periodoId,
        string codigoBeca,
        string nombrePrograma,
        DateTimeOffset fechaOperacion)
    {
        var datosBeca = new DatosCreacionBeca(
            postulanteId,
            documento,
            Guid.CreateVersion7(),
            programaId,
            Guid.CreateVersion7(),
            periodoId,
            8,
            new PoliticaCobertura(TipoCobertura.Total, 100m, 0m, "USD"),
            Guid.CreateVersion7(),
            1000m,
            true,
            false,
            codigoBeca,
            null,
            nombrePrograma);

        var contexto = DatosPrueba.CrearContextoOperacion(fechaOperacion);
        var beca = Beca.CrearOtorgada(datosBeca, contexto);
        var oferta = beca.EmitirOferta(DatosPrueba.CrearDatosOferta(datosBeca), contexto);
        beca.AceptarOferta(oferta.Id, contexto);
        return beca;
    }

    private sealed class CifradorFalso : ICifradorCuentaBancaria
    {
        public string Cifrar(string numeroCuenta)
        {
            var nonce = Convert.ToBase64String(new byte[12]);
            var tag = Convert.ToBase64String(new byte[16]);
            var cuerpo = Convert.ToBase64String(new byte[] { 1, 2, 3, 4 });
            return $"v1:{nonce}:{tag}:{cuerpo}";
        }
    }
}
