using Ascenso.Programas.Application.Convocatorias.Abstracciones;
using Ascenso.Programas.Application.Convocatorias.Comandos.AgregarDocumentoRequerido;
using Ascenso.Programas.Application.Convocatorias.Comandos.EditarDocumentoRequerido;
using Ascenso.Programas.Application.Convocatorias.Consultas.ConsultarDocumentosRequeridos;
using Ascenso.Programas.Domain.Convocatorias.Agregados;
using Ascenso.Programas.Domain.Convocatorias.ObjetosValor;
using Ascenso.Programas.Domain.Enums;
using Ascenso.Programas.Domain.Excepciones;
using Ascenso.Programas.Domain.Interfaces;
using FluentAssertions;
using FluentValidation;

namespace Ascenso.Programas.Application.Tests.Convocatorias;

public sealed class DocumentoRequeridoHu31ApplicationTests
{
    private static readonly DateTimeOffset _fechaCreacion = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _fechaEdicion = new(2026, 12, 1, 14, 30, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(1, true)]
    [InlineData(5, true)]
    [InlineData(0, false)]
    [InlineData(6, false)]
    public void AgregarDocumentoValidator_SegunTamanioMaximoMb_ValidaBordes1Y5(
        int tamanioMaximoMb,
        bool debeSerValido)
    {
        var validador = new AgregarDocumentoRequeridoCommandValidator();
        var comando = new AgregarDocumentoRequeridoCommand(
            Guid.NewGuid(),
            "IDENTIDAD",
            "Cédula",
            "Copia legible",
            true,
            ["application/pdf"],
            tamanioMaximoMb,
            Guid.NewGuid());

        var resultado = validador.Validate(comando);

        resultado.IsValid.Should().Be(debeSerValido);
    }

    [Fact]
    public void AgregarDocumentoValidator_ConFormatosEnBlanco_RetornaInvalido()
    {
        var validador = new AgregarDocumentoRequeridoCommandValidator();
        var comando = new AgregarDocumentoRequeridoCommand(
            Guid.NewGuid(),
            "IDENTIDAD",
            "Cédula",
            null,
            true,
            [" ", ""],
            2,
            Guid.NewGuid());

        var resultado = validador.Validate(comando);

        resultado.IsValid.Should().BeFalse();
    }

    [Fact]
    public async Task EditarDocumentoHandler_EnConvocatoriaBorrador_ActualizaYRetornaDto()
    {
        var usuarioId = Guid.NewGuid();
        var convocatoria = CrearConvocatoriaBorrador(usuarioId);
        var documento = convocatoria.AgregarDocumento(
            "IDENTIDAD",
            "Cédula",
            "Original",
            obligatorio: true,
            ["application/pdf"],
            5,
            usuarioId,
            _fechaCreacion);

        var repositorio = new FakeConvocatoriaRepository(convocatoria);
        var unitOfWork = new FakeUnitOfWork();
        var handler = new EditarDocumentoRequeridoCommandHandler(
            repositorio,
            unitOfWork,
            new FakeRelojConvocatorias(_fechaEdicion),
            new EditarDocumentoRequeridoCommandValidator());

        var resultado = await handler.HandleAsync(new EditarDocumentoRequeridoCommand(
            convocatoria.Id,
            documento.Id,
            "identidad_vigente",
            "Cédula de Identidad",
            "Anverso y reverso en un solo PDF",
            Obligatorio: false,
            ["application/pdf", "image/jpeg"],
            4,
            usuarioId));

        resultado.Id.Should().Be(documento.Id);
        resultado.TipoDocumento.Should().Be("IDENTIDAD_VIGENTE");
        resultado.Nombre.Should().Be("Cédula de Identidad");
        resultado.Descripcion.Should().Be("Anverso y reverso en un solo PDF");
        resultado.Obligatorio.Should().BeFalse();
        resultado.TiposMimePermitidos.Should().Equal("application/pdf", "image/jpeg");
        resultado.TamanioMaximoMb.Should().Be(4);
        unitOfWork.CambiosGuardados.Should().Be(1);
    }

    [Fact]
    public async Task EditarDocumentoHandler_CuandoConvocatoriaNoExiste_LanzaConvocatoriaNoEncontradaException()
    {
        var repositorio = new FakeConvocatoriaRepository();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new EditarDocumentoRequeridoCommandHandler(
            repositorio,
            unitOfWork,
            new FakeRelojConvocatorias(_fechaEdicion),
            new EditarDocumentoRequeridoCommandValidator());

        var accion = () => handler.HandleAsync(new EditarDocumentoRequeridoCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "IDENTIDAD",
            "Cédula",
            null,
            true,
            ["application/pdf"],
            3,
            Guid.NewGuid()));

        await accion.Should()
            .ThrowAsync<ConvocatoriaNoEncontradaException>()
            .Where(ex => ex.Codigo == ConvocatoriaNoEncontradaException.CodigoError && ex.EstadoHttp == 404);
    }

    [Fact]
    public async Task EditarDocumentoHandler_EnConvocatoriaPublicada_LanzaConvocatoriaNoEditableException()
    {
        var usuarioId = Guid.NewGuid();
        var convocatoria = CrearConvocatoriaBorrador(usuarioId);
        var documento = convocatoria.AgregarDocumento(
            "IDENTIDAD",
            "Cédula",
            null,
            true,
            ["application/pdf"],
            5,
            usuarioId,
            _fechaCreacion);
        convocatoria.Publicar(_fechaCreacion.AddHours(1), usuarioId);

        var repositorio = new FakeConvocatoriaRepository(convocatoria);
        var unitOfWork = new FakeUnitOfWork();
        var handler = new EditarDocumentoRequeridoCommandHandler(
            repositorio,
            unitOfWork,
            new FakeRelojConvocatorias(_fechaEdicion),
            new EditarDocumentoRequeridoCommandValidator());

        var accion = () => handler.HandleAsync(new EditarDocumentoRequeridoCommand(
            convocatoria.Id,
            documento.Id,
            "IDENTIDAD",
            "Cédula Editada",
            null,
            false,
            ["application/pdf"],
            2,
            usuarioId));

        await accion.Should()
            .ThrowAsync<ConvocatoriaNoEditableException>()
            .Where(ex => ex.Codigo == ConvocatoriaNoEditableException.CodigoError && ex.EstadoHttp == 409);
        unitOfWork.CambiosGuardados.Should().Be(0);
    }

    [Fact]
    public async Task EditarDocumentoHandler_ConTamanioMayorA5Mb_LanzaValidationException()
    {
        var handler = new EditarDocumentoRequeridoCommandHandler(
            new FakeConvocatoriaRepository(),
            new FakeUnitOfWork(),
            new FakeRelojConvocatorias(_fechaEdicion),
            new EditarDocumentoRequeridoCommandValidator());

        var accion = () => handler.HandleAsync(new EditarDocumentoRequeridoCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "IDENTIDAD",
            "Cédula",
            null,
            true,
            ["application/pdf"],
            6,
            Guid.NewGuid()));

        await accion.Should().ThrowAsync<ValidationException>();
    }

    [Fact]
    public async Task ConsultarDocumentosRequeridosHandler_ConvocatoriaExistente_RetornaListaOrdenadaPorNombre()
    {
        var usuarioId = Guid.NewGuid();
        var convocatoria = CrearConvocatoriaBorrador(usuarioId);
        convocatoria.AgregarDocumento("NOTAS", "Notas Certificadas", null, true, ["application/pdf"], 5, usuarioId, _fechaCreacion);
        convocatoria.AgregarDocumento("CARTA", "Carta de Motivación", null, false, ["application/pdf"], 2, usuarioId, _fechaCreacion);

        var handler = new ConsultarDocumentosRequeridosQueryHandler(new FakeConvocatoriaRepository(convocatoria));

        var resultado = await handler.HandleAsync(new ConsultarDocumentosRequeridosQuery(convocatoria.Id));

        resultado.Select(d => d.Nombre).Should().Equal("Carta de Motivación", "Notas Certificadas");
    }

    [Fact]
    public async Task ConsultarDocumentosRequeridosHandler_ConvocatoriaInexistente_LanzaConvocatoriaNoEncontradaException()
    {
        var handler = new ConsultarDocumentosRequeridosQueryHandler(new FakeConvocatoriaRepository());

        var accion = () => handler.HandleAsync(new ConsultarDocumentosRequeridosQuery(Guid.NewGuid()));

        await accion.Should()
            .ThrowAsync<ConvocatoriaNoEncontradaException>()
            .Where(ex => ex.Codigo == ConvocatoriaNoEncontradaException.CodigoError && ex.EstadoHttp == 404);
    }

    private static Convocatoria CrearConvocatoriaBorrador(Guid usuarioId)
        => Convocatoria.CrearBorrador(
            Guid.NewGuid(),
            "2026-I",
            "CONV-HU31",
            "Convocatoria HU 3.1",
            new DateTimeOffset(2026, 12, 10, 4, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 20, 3, 59, 59, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 22, 3, 59, 59, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 22, 4, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 30, 3, 59, 59, TimeSpan.Zero),
            requiereRevisionDocumentalPrevia: true,
            cuposAsignados: 10,
            new CriteriosElegibilidadCiclo(15.00m, 18, 30, 1200.00m, [Guid.NewGuid()], [Guid.NewGuid()]),
            usuarioId,
            _fechaCreacion);

    private sealed class FakeRelojConvocatorias(DateTimeOffset ahora) : IRelojConvocatorias
    {
        public DateTimeOffset Ahora => ahora;
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public int CambiosGuardados { get; private set; }

        public Task<int> GuardarCambiosAsync(CancellationToken cancellationToken = default)
        {
            CambiosGuardados++;
            return Task.FromResult(1);
        }
    }

    private sealed class FakeConvocatoriaRepository : IConvocatoriaRepository
    {
        private readonly Dictionary<Guid, Convocatoria> _convocatorias = [];

        public FakeConvocatoriaRepository(params Convocatoria[] iniciales)
        {
            foreach (var convocatoria in iniciales)
            {
                _convocatorias[convocatoria.Id] = convocatoria;
            }
        }

        public Task<Convocatoria?> ObtenerPorIdAsync(Guid convocatoriaId, CancellationToken cancellationToken = default)
            => Task.FromResult(_convocatorias.GetValueOrDefault(convocatoriaId));

        public Task<bool> ExisteCodigoAsync(string codigo, CancellationToken cancellationToken = default)
            => Task.FromResult(_convocatorias.Values.Any(c => string.Equals(c.Codigo, codigo, StringComparison.OrdinalIgnoreCase)));

        public Task AgregarAsync(Convocatoria convocatoria, CancellationToken cancellationToken = default)
        {
            _convocatorias[convocatoria.Id] = convocatoria;
            return Task.CompletedTask;
        }

        public void Actualizar(Convocatoria convocatoria)
            => _convocatorias[convocatoria.Id] = convocatoria;

        public Task<(IReadOnlyList<Convocatoria> Items, int TotalCount)> ConsultarPaginadoAsync(
            int pagina,
            int tamanoPagina,
            EstadoConvocatoria? estado,
            Guid? programaBecaId,
            string? busqueda,
            IReadOnlyCollection<Guid>? programasAutorizados = null,
            CancellationToken cancellationToken = default)
            => Task.FromResult<(IReadOnlyList<Convocatoria>, int)>((Array.Empty<Convocatoria>(), 0));

        public Task<IReadOnlyList<Convocatoria>> ConsultarAbiertasAsync(
            DateTimeOffset instanteActual,
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Convocatoria>>(Array.Empty<Convocatoria>());

        public Task<IReadOnlyList<Convocatoria>> ObtenerPublicadasVencidasAsync(
            DateTimeOffset instanteActual,
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Convocatoria>>(Array.Empty<Convocatoria>());
    }
}
