using Ascenso.Becas.Application.Otorgamiento.Dtos;
using Ascenso.Becas.Domain.Enums;
using Ascenso.Becas.Domain.Otorgamiento.Agregados;
using Ascenso.Becas.Domain.Otorgamiento.Datos;
using Ascenso.Becas.Domain.ValueObjects;
using Ascenso.Becas.Infrastructure.Adapters.Persistence.Consultas;
using FluentAssertions;

namespace Ascenso.Becas.IntegrationTests.Persistencia;

[Collection(ColeccionPostgreSql.Nombre)]
public sealed class ConsultasListadoBecasTests
{
    private static readonly DateTimeOffset _fechaBase = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);
    private readonly PostgreSqlFixture _fixture;

    public ConsultasListadoBecasTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task ListarOfertasAsync_FiltraOrdenaBuscaYPaginaCorrectamente()
    {
        var programaA = Guid.CreateVersion7();
        var programaB = Guid.CreateVersion7();
        var periodoA = Guid.CreateVersion7();
        var periodoB = Guid.CreateVersion7();
        var postulante1 = Guid.CreateVersion7();
        var postulante2 = Guid.CreateVersion7();

        var sufijo = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        var codigo1 = $"B-{sufijo}-001";
        var codigo2 = $"B-{sufijo}-002";
        var codigo3 = $"B-{sufijo}-003";

        var beca1 = CrearBecaConOferta(
            postulante1,
            "V-25100001",
            programaA,
            periodoA,
            codigo1,
            "Beca Ingenieria STEM",
            _fechaBase.AddDays(1),
            aceptarOferta: false);
        var beca2 = CrearBecaConOferta(
            postulante1,
            "V-25100002",
            programaA,
            periodoA,
            codigo2,
            "Beca Talento Regional",
            _fechaBase.AddDays(2),
            aceptarOferta: true);
        var beca3 = CrearBecaConOferta(
            postulante2,
            "V-25999999",
            programaB,
            periodoB,
            codigo3,
            "Beca Ingenieria Civil",
            _fechaBase.AddDays(3),
            aceptarOferta: false);

        await using (var escritura = _fixture.CrearContexto())
        {
            escritura.Becas.AddRange(beca1, beca2, beca3);
            await escritura.SaveChangesAsync();
        }

        await using var lectura = _fixture.CrearContexto();
        var consultas = new ConsultasBeca(lectura);

        var pagina1 = await consultas.ListarOfertasAsync(new FiltroListadoOfertas(
            Busqueda: sufijo.ToLowerInvariant(),
            ProgramaBecaId: null,
            PeriodoAcademicoId: null,
            Estado: null,
            PostulanteEstudianteId: null,
            ProgramasPermitidos: [programaA, programaB],
            Pagina: 1,
            TamanoPagina: 2));

        pagina1.TotalRegistros.Should().Be(3);
        pagina1.Items.Select(i => i.CodigoBeca).Should().Equal(codigo3, codigo2);

        var pagina2 = await consultas.ListarOfertasAsync(new FiltroListadoOfertas(
            Busqueda: sufijo.ToLowerInvariant(),
            ProgramaBecaId: null,
            PeriodoAcademicoId: null,
            Estado: null,
            PostulanteEstudianteId: null,
            ProgramasPermitidos: [programaA, programaB],
            Pagina: 2,
            TamanoPagina: 2));

        pagina2.TotalRegistros.Should().Be(3);
        pagina2.Items.Select(i => i.CodigoBeca).Should().Equal(codigo1);

        var porDocumento = await consultas.ListarOfertasAsync(new FiltroListadoOfertas(
            Busqueda: "25999999",
            ProgramaBecaId: null,
            PeriodoAcademicoId: null,
            Estado: EstadoOferta.PendienteRespuesta,
            PostulanteEstudianteId: postulante2,
            ProgramasPermitidos: [programaB],
            Pagina: 1,
            TamanoPagina: 10));

        porDocumento.TotalRegistros.Should().Be(1);
        porDocumento.Items[0].CodigoBeca.Should().Be(codigo3);
        porDocumento.Items[0].NombrePrograma.Should().Be("Beca Ingenieria Civil");

        var porProgramaYEstado = await consultas.ListarOfertasAsync(new FiltroListadoOfertas(
            Busqueda: "ingenieria",
            ProgramaBecaId: programaA,
            PeriodoAcademicoId: periodoA,
            Estado: EstadoOferta.PendienteRespuesta,
            PostulanteEstudianteId: null,
            ProgramasPermitidos: null,
            Pagina: 1,
            TamanoPagina: 10));

        porProgramaYEstado.TotalRegistros.Should().Be(1);
        porProgramaYEstado.Items[0].CodigoBeca.Should().Be(codigo1);

        var sinAlcance = await consultas.ListarOfertasAsync(new FiltroListadoOfertas(
            Busqueda: sufijo,
            ProgramaBecaId: null,
            PeriodoAcademicoId: null,
            Estado: null,
            PostulanteEstudianteId: null,
            ProgramasPermitidos: [],
            Pagina: 1,
            TamanoPagina: 10));

        sinAlcance.TotalRegistros.Should().Be(0);
        sinAlcance.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task ListarBecasAsync_IncluyeCompromisoOpcionalYFiltraPorEstadoYAlcance()
    {
        var programaA = Guid.CreateVersion7();
        var programaB = Guid.CreateVersion7();
        var periodo = Guid.CreateVersion7();
        var postulante1 = Guid.CreateVersion7();
        var postulante2 = Guid.CreateVersion7();

        var sufijo = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        var codigoConCompromiso = $"C-{sufijo}-001";
        var codigoSinCompromiso = $"C-{sufijo}-002";

        var becaConCompromiso = CrearBecaConOferta(
            postulante1,
            "V-26100001",
            programaA,
            periodo,
            codigoConCompromiso,
            "Beca Excelencia Compromiso",
            _fechaBase.AddDays(4),
            aceptarOferta: true,
            requiereCompromiso: true);
        becaConCompromiso.CargarCompromiso(
            "https://storage.example/compromiso-firmado.pdf",
            new string('b', 64),
            2048L,
            "application/pdf",
            "127.0.0.1",
            DatosPrueba.CrearContextoOperacion(_fechaBase.AddDays(5)));

        var becaSinCompromiso = CrearBecaConOferta(
            postulante2,
            "V-26200002",
            programaB,
            periodo,
            codigoSinCompromiso,
            "Beca Sin Compromiso",
            _fechaBase.AddDays(2),
            aceptarOferta: false,
            requiereCompromiso: false);

        await using (var escritura = _fixture.CrearContexto())
        {
            escritura.Becas.AddRange(becaConCompromiso, becaSinCompromiso);
            await escritura.SaveChangesAsync();
        }

        await using var lectura = _fixture.CrearContexto();
        var consultas = new ConsultasBeca(lectura);

        var todas = await consultas.ListarBecasAsync(new FiltroListadoBecas(
            Busqueda: sufijo,
            ProgramaBecaId: null,
            PeriodoAcademicoId: periodo,
            Estado: null,
            EstadoCompromiso: null,
            PostulanteEstudianteId: null,
            ProgramasPermitidos: [programaA, programaB],
            Pagina: 1,
            TamanoPagina: 10));

        todas.TotalRegistros.Should().Be(2);
        var conCompromiso = todas.Items.Single(b => b.CodigoBeca == codigoConCompromiso);
        conCompromiso.CompromisoId.Should().NotBeNull();
        conCompromiso.EstadoCompromiso.Should().Be("EN_REVISION");
        conCompromiso.Estado.Should().Be("ACTIVA");

        var sinCompromiso = todas.Items.Single(b => b.CodigoBeca == codigoSinCompromiso);
        sinCompromiso.CompromisoId.Should().BeNull();
        sinCompromiso.EstadoCompromiso.Should().BeNull();
        sinCompromiso.Estado.Should().Be("OTORGADA");

        var soloEnRevision = await consultas.ListarBecasAsync(new FiltroListadoBecas(
            Busqueda: sufijo,
            ProgramaBecaId: null,
            PeriodoAcademicoId: null,
            Estado: EstadoBeca.Activa,
            EstadoCompromiso: EstadoCompromiso.EnRevision,
            PostulanteEstudianteId: postulante1,
            ProgramasPermitidos: null,
            Pagina: 1,
            TamanoPagina: 10));

        soloEnRevision.TotalRegistros.Should().Be(1);
        soloEnRevision.Items[0].CodigoBeca.Should().Be(codigoConCompromiso);
    }

    private static Beca CrearBecaConOferta(
        Guid postulanteId,
        string documento,
        Guid programaId,
        Guid periodoId,
        string codigoBeca,
        string nombrePrograma,
        DateTimeOffset fechaOperacion,
        bool aceptarOferta,
        bool requiereCompromiso = false)
    {
        var datosBeca = new DatosCreacionBeca(
            postulanteId,
            documento,
            Guid.CreateVersion7(),
            programaId,
            Guid.CreateVersion7(),
            periodoId,
            8,
            new PoliticaCobertura(TipoCobertura.Parcial, 80m, 0m, "USD"),
            Guid.CreateVersion7(),
            1200m,
            true,
            requiereCompromiso,
            codigoBeca,
            requiereCompromiso ? "https://storage.example/plantilla.pdf" : null,
            nombrePrograma);

        var contexto = DatosPrueba.CrearContextoOperacion(fechaOperacion);
        var beca = Beca.CrearOtorgada(datosBeca, contexto);
        var oferta = beca.EmitirOferta(DatosPrueba.CrearDatosOferta(datosBeca), contexto);
        if (aceptarOferta)
        {
            beca.AceptarOferta(oferta.Id, contexto);
        }

        return beca;
    }
}
