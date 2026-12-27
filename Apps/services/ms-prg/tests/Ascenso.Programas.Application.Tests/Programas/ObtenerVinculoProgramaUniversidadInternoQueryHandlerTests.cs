using System.Reflection;
using Ascenso.Programas.Application.Convocatorias.Abstracciones;
using Ascenso.Programas.Application.Programas.Abstracciones;
using Ascenso.Programas.Application.Programas.Consultas.ObtenerVinculoProgramaUniversidadInterno;
using Ascenso.Programas.Domain.Enums;
using Ascenso.Programas.Domain.Excepciones;
using Ascenso.Programas.Domain.Programas.Agregados;
using Ascenso.Programas.Domain.Programas.ObjetosValor;
using Ascenso.Programas.Domain.Universidades.Agregados;
using Ascenso.Programas.Domain.Universidades.ObjetosValor;
using FluentAssertions;
using NSubstitute;

namespace Ascenso.Programas.Application.Tests.Programas;

public sealed class ObtenerVinculoProgramaUniversidadInternoQueryHandlerTests
{
    private static readonly Guid _actorId = Guid.Parse("01966000-0000-7000-8000-000000000601");
    private static readonly Guid _usuarioEnlaceId = Guid.Parse("01966000-0000-7000-8000-000000000602");
    private static readonly DateTimeOffset _ahoraUtcFijo = new(2026, 12, 31, 23, 30, 0, TimeSpan.Zero);

    private readonly IProgramaInternoReader _programaReader = Substitute.For<IProgramaInternoReader>();

    [Fact]
    public async Task Debe_RetornarVinculoValidoYUsuarioEnlace_CuandoUniversidadActivaConConvenioVigenteEstaVinculada()
    {
        var universidad = CrearUniversidad(
            fechaFinConvenio: new DateOnly(2027, 12, 31),
            usuarioEnlaceId: _usuarioEnlaceId);
        var programa = CrearProgramaActivoConUniversidades(universidad);

        _programaReader.ObtenerDatosVinculoUniversidadAsync(programa.Id, universidad.Id, Arg.Any<CancellationToken>())
            .Returns(new DatosVinculoProgramaUniversidadInterno(programa, universidad));

        var handler = new ObtenerVinculoProgramaUniversidadInternoQueryHandler(_programaReader, new RelojFijo(_ahoraUtcFijo));

        var dto = await handler.HandleAsync(new ObtenerVinculoProgramaUniversidadInternoQuery(programa.Id, universidad.Id));

        dto.ProgramaBecaId.Should().Be(programa.Id);
        dto.UniversidadAliadaId.Should().Be(universidad.Id);
        dto.ProgramaEstado.Should().Be("ACTIVO");
        dto.UniversidadActiva.Should().BeTrue();
        dto.TieneConvenioVigente.Should().BeTrue();
        dto.VinculadaAlPrograma.Should().BeTrue();
        dto.UsuarioEnlaceId.Should().Be(_usuarioEnlaceId);
    }

    [Fact]
    public async Task Debe_EvaluarBordeExactoDeFechaUtcDelServidor_EnTieneConvenioVigente()
    {
        var fechaFinConvenio = new DateOnly(2026, 12, 31);
        var universidad = CrearUniversidad(fechaFinConvenio: fechaFinConvenio, usuarioEnlaceId: null);
        var programa = CrearProgramaActivoConUniversidades(universidad);

        _programaReader.ObtenerDatosVinculoUniversidadAsync(programa.Id, universidad.Id, Arg.Any<CancellationToken>())
            .Returns(new DatosVinculoProgramaUniversidadInterno(programa, universidad));

        // Borde exacto: FechaFin == fechaUtcServidor (2026-12-31) -> true
        var handlerEnBorde = new ObtenerVinculoProgramaUniversidadInternoQueryHandler(
            _programaReader,
            new RelojFijo(new DateTimeOffset(2026, 12, 31, 23, 59, 59, TimeSpan.Zero)));
        var dtoEnBorde = await handlerEnBorde.HandleAsync(
            new ObtenerVinculoProgramaUniversidadInternoQuery(programa.Id, universidad.Id));

        dtoEnBorde.UniversidadActiva.Should().BeTrue();
        dtoEnBorde.TieneConvenioVigente.Should().BeTrue();
        dtoEnBorde.UsuarioEnlaceId.Should().BeNull();

        // Día siguiente UTC: FechaFin == fechaUtcServidor.AddDays(-1) (2027-01-01) -> false
        var handlerVencido = new ObtenerVinculoProgramaUniversidadInternoQueryHandler(
            _programaReader,
            new RelojFijo(new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero)));
        var dtoVencido = await handlerVencido.HandleAsync(
            new ObtenerVinculoProgramaUniversidadInternoQuery(programa.Id, universidad.Id));

        dtoVencido.UniversidadActiva.Should().BeTrue();
        dtoVencido.TieneConvenioVigente.Should().BeFalse();
        dtoVencido.VinculadaAlPrograma.Should().BeTrue();
    }

    [Fact]
    public async Task Debe_RetornarUniversidadInactivaYConvenioNoVigente_CuandoUniversidadEstaInactivaAunqueFechaSeaVigente()
    {
        var universidad = CrearUniversidad(
            fechaFinConvenio: new DateOnly(2028, 12, 31),
            usuarioEnlaceId: _usuarioEnlaceId,
            activa: false);
        var programa = CrearProgramaActivoConUniversidades(universidad);

        _programaReader.ObtenerDatosVinculoUniversidadAsync(programa.Id, universidad.Id, Arg.Any<CancellationToken>())
            .Returns(new DatosVinculoProgramaUniversidadInterno(programa, universidad));

        var handler = new ObtenerVinculoProgramaUniversidadInternoQueryHandler(_programaReader, new RelojFijo(_ahoraUtcFijo));

        var dto = await handler.HandleAsync(new ObtenerVinculoProgramaUniversidadInternoQuery(programa.Id, universidad.Id));

        dto.UniversidadActiva.Should().BeFalse();
        dto.TieneConvenioVigente.Should().BeFalse();
        dto.VinculadaAlPrograma.Should().BeTrue();
    }

    [Fact]
    public async Task Debe_RetornarVinculadaFalse_CuandoUniversidadNoEstaEnListaOProgramaSinCriteriosOListaVacia()
    {
        var universidadVinculada = CrearUniversidad(new DateOnly(2028, 12, 31), codigo: "UCAB");
        var universidadNoVinculada = CrearUniversidad(new DateOnly(2028, 12, 31), codigo: "USB");
        var programaActivo = CrearProgramaActivoConUniversidades(universidadVinculada);

        _programaReader.ObtenerDatosVinculoUniversidadAsync(programaActivo.Id, universidadNoVinculada.Id, Arg.Any<CancellationToken>())
            .Returns(new DatosVinculoProgramaUniversidadInterno(programaActivo, universidadNoVinculada));

        var handler = new ObtenerVinculoProgramaUniversidadInternoQueryHandler(_programaReader, new RelojFijo(_ahoraUtcFijo));

        // 1. Universidad no listada en UniversidadesElegiblesIds
        var dtoNoVinculada = await handler.HandleAsync(
            new ObtenerVinculoProgramaUniversidadInternoQuery(programaActivo.Id, universidadNoVinculada.Id));
        dtoNoVinculada.VinculadaAlPrograma.Should().BeFalse();
        dtoNoVinculada.UniversidadActiva.Should().BeTrue();
        dtoNoVinculada.TieneConvenioVigente.Should().BeTrue();

        // 2. Programa en BORRADOR sin CriteriosElegibilidad (null) -> fallo cerrado y 200 OK con estado BORRADOR
        var programaBorrador = CrearProgramaBorrador();
        _programaReader.ObtenerDatosVinculoUniversidadAsync(programaBorrador.Id, universidadVinculada.Id, Arg.Any<CancellationToken>())
            .Returns(new DatosVinculoProgramaUniversidadInterno(programaBorrador, universidadVinculada));

        var dtoBorrador = await handler.HandleAsync(
            new ObtenerVinculoProgramaUniversidadInternoQuery(programaBorrador.Id, universidadVinculada.Id));
        dtoBorrador.ProgramaEstado.Should().Be("BORRADOR");
        dtoBorrador.VinculadaAlPrograma.Should().BeFalse();

        // 3. Programa con CriteriosElegibilidad deserializado con lista vacía -> fallo cerrado (false)
        var criteriosVacios = (CriteriosElegibilidadPrograma)Activator.CreateInstance(
            typeof(CriteriosElegibilidadPrograma),
            nonPublic: true)!;
        typeof(ProgramaBeca)
            .GetProperty(nameof(ProgramaBeca.CriteriosElegibilidad))!
            .SetValue(programaBorrador, criteriosVacios);

        var dtoListaVacia = await handler.HandleAsync(
            new ObtenerVinculoProgramaUniversidadInternoQuery(programaBorrador.Id, universidadVinculada.Id));
        dtoListaVacia.VinculadaAlPrograma.Should().BeFalse();
    }

    [Fact]
    public async Task Debe_Retornar200ConEstadoReal_CuandoProgramaEstaCerrado()
    {
        var universidad = CrearUniversidad(new DateOnly(2028, 12, 31), _usuarioEnlaceId);
        var programa = CrearProgramaActivoConUniversidades(universidad);
        programa.CerrarPeriodo("2026-1", "Cierre de prueba", cerrarProgramaDefinitivamente: true, _actorId, _ahoraUtcFijo);

        _programaReader.ObtenerDatosVinculoUniversidadAsync(programa.Id, universidad.Id, Arg.Any<CancellationToken>())
            .Returns(new DatosVinculoProgramaUniversidadInterno(programa, universidad));

        var handler = new ObtenerVinculoProgramaUniversidadInternoQueryHandler(_programaReader, new RelojFijo(_ahoraUtcFijo));

        var dto = await handler.HandleAsync(new ObtenerVinculoProgramaUniversidadInternoQuery(programa.Id, universidad.Id));

        dto.ProgramaEstado.Should().Be("CERRADO");
        dto.VinculadaAlPrograma.Should().BeTrue();
    }

    [Fact]
    public async Task Debe_Lanzar404Diferenciado_CuandoProgramaOUniversidadNoExisten()
    {
        var programaId = Guid.NewGuid();
        var universidadId = Guid.NewGuid();
        var handler = new ObtenerVinculoProgramaUniversidadInternoQueryHandler(_programaReader, new RelojFijo(_ahoraUtcFijo));

        // Programa inexistente
        _programaReader.ObtenerDatosVinculoUniversidadAsync(programaId, universidadId, Arg.Any<CancellationToken>())
            .Returns((DatosVinculoProgramaUniversidadInterno?)null);

        var actPrograma = () => handler.HandleAsync(new ObtenerVinculoProgramaUniversidadInternoQuery(programaId, universidadId));
        var exPrograma = await actPrograma.Should().ThrowAsync<ProgramaBecaNoEncontradoException>();
        exPrograma.Which.EstadoHttp.Should().Be(404);
        exPrograma.Which.Codigo.Should().Be("PROGRAMA_BECA_NO_ENCONTRADO");

        // Programa existe, universidad inexistente
        var programa = CrearProgramaBorrador();
        _programaReader.ObtenerDatosVinculoUniversidadAsync(programa.Id, universidadId, Arg.Any<CancellationToken>())
            .Returns(new DatosVinculoProgramaUniversidadInterno(programa, null));

        var actUniversidad = () => handler.HandleAsync(new ObtenerVinculoProgramaUniversidadInternoQuery(programa.Id, universidadId));
        var exUniversidad = await actUniversidad.Should().ThrowAsync<UniversidadAliadaNoEncontradaException>();
        exUniversidad.Which.EstadoHttp.Should().Be(404);
        exUniversidad.Which.Codigo.Should().Be("UNIVERSIDAD_ALIADA_NO_ENCONTRADA");
    }

    [Fact]
    public async Task Debe_LanzarArgumentException_CuandoAlgunIdentificadorEsVacio()
    {
        var handler = new ObtenerVinculoProgramaUniversidadInternoQueryHandler(_programaReader, new RelojFijo(_ahoraUtcFijo));

        var actProgramaVacio = () => handler.HandleAsync(new ObtenerVinculoProgramaUniversidadInternoQuery(Guid.Empty, Guid.NewGuid()));
        await actProgramaVacio.Should().ThrowAsync<ArgumentException>();

        var actUniversidadVacia = () => handler.HandleAsync(new ObtenerVinculoProgramaUniversidadInternoQuery(Guid.NewGuid(), Guid.Empty));
        await actUniversidadVacia.Should().ThrowAsync<ArgumentException>();
    }

    private static UniversidadAliada CrearUniversidad(
        DateOnly fechaFinConvenio,
        Guid? usuarioEnlaceId = null,
        bool activa = true,
        string codigo = "UCAB")
    {
        var universidad = UniversidadAliada.CrearConConvenioInicial(
            codigo,
            $"Universidad {codigo}",
            "Caracas",
            new ContactoEnlace("Enlace", "enlace@univ.edu.ve", "+58 212 5550000"),
            null,
            usuarioEnlaceId,
            $"CONV-{codigo}-2026",
            "Convenio marco",
            new DateOnly(2024, 1, 1),
            fechaFinConvenio,
            $"/convenios/{codigo.ToLowerInvariant()}.pdf",
            permiteIntercambioAutomaticoDatos: true,
            _actorId,
            _ahoraUtcFijo);

        if (!activa)
        {
            typeof(UniversidadAliada)
                .GetProperty(nameof(UniversidadAliada.Estado), BindingFlags.Instance | BindingFlags.Public)!
                .SetValue(universidad, EstadoUniversidad.Inactiva);
        }

        return universidad;
    }

    private static ProgramaBeca CrearProgramaBorrador()
        => ProgramaBeca.Crear(
            "BECA-BORR",
            "Beca Borrador",
            "Programa en borrador",
            new PoliticaCobertura(ModalidadCobertura.Total, 100.00m, 0.00m, "USD"),
            5,
            8,
            "2026-1",
            new DateOnly(2026, 1, 1),
            new DateOnly(2026, 12, 31),
            permiteAcumulacion: false,
            requiereCompromisoFirmado: true,
            null,
            _actorId,
            _ahoraUtcFijo);

    private static ProgramaBeca CrearProgramaActivoConUniversidades(params UniversidadAliada[] universidades)
    {
        var carrerasIds = universidades
            .Select((u, idx) => u.AgregarCarreraElegible($"CAR-{idx + 1}", $"Carrera {idx + 1}", 8, _actorId, _ahoraUtcFijo).Id)
            .ToArray();

        var programa = ProgramaBeca.Crear(
            "BECA-ACT",
            "Beca Activa",
            "Programa activo",
            new PoliticaCobertura(ModalidadCobertura.Total, 100.00m, 0.00m, "USD"),
            5,
            8,
            "2026-1",
            new DateOnly(2026, 1, 1),
            new DateOnly(2026, 12, 31),
            permiteAcumulacion: false,
            requiereCompromisoFirmado: true,
            null,
            _actorId,
            _ahoraUtcFijo);

        programa.AsignarFondoDonante(Guid.NewGuid(), "2026-1", 10000.00m, _actorId, _ahoraUtcFijo);
        programa.ConfigurarElegibilidadYPermanencia(
            new CriteriosElegibilidadPrograma(15.00m, 17, 25, 1200.00m, universidades.Select(u => u.Id).ToArray(), carrerasIds),
            new CondicionesPermanencia(14.00m, 4, 1, 10, FrecuenciaReporteAcademico.Semestral, ConsecuenciaIncumplimiento.Suspension, 0.50m, 2, true),
            todasLasUniversidadesTienenConvenioVigente: true,
            todasLasCarrerasSonElegibles: true,
            _actorId,
            _ahoraUtcFijo);
        programa.Activar(_actorId, _ahoraUtcFijo);

        return programa;
    }

    private sealed class RelojFijo(DateTimeOffset ahora) : IRelojConvocatorias
    {
        public DateTimeOffset Ahora { get; } = ahora;
    }
}
