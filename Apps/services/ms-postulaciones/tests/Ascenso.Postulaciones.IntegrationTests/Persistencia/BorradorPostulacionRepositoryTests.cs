using Ascenso.Postulaciones.Domain.Borradores.Agregados;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Postulantes.Agregados;
using Ascenso.Postulaciones.Domain.Postulantes.ObjetosValor;
using Ascenso.Postulaciones.Infrastructure.Persistence.Repositorios;
using FluentAssertions;

namespace Ascenso.Postulaciones.IntegrationTests.Persistencia;

[Collection(ColeccionPostgreSql.Nombre)]
public sealed class BorradorPostulacionRepositoryTests
{
    private readonly PostgreSqlFixture _fixture;

    public BorradorPostulacionRepositoryTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Debe_PersistirConsultarYListarBorradoresEnPostgreSqlReal_Cuando_SeUsanTodosLosMetodos()
    {
        var usuarioId = Guid.CreateVersion7();
        var convocatoria1Id = Guid.CreateVersion7();
        var convocatoria2Id = Guid.CreateVersion7();
        var programaId = Guid.CreateVersion7();
        var periodoId = Guid.CreateVersion7();
        var ahora = new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

        var postulante = Postulante.Crear(
            personaId: null,
            usuarioId,
            $"V-{(uint)usuarioId.GetHashCode() % 900_000_000u + 100_000_000u}",
            "Carlos",
            "Ramírez",
            new DatosContacto($"carlos.{Guid.NewGuid():N}@example.com", "+59170000001"),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            periodoId,
            CondicionAcademicaIngreso.Admitido,
            aceptaTratamientoDatos: true,
            ahora.AddDays(-2));

        var borrador1 = BorradorPostulacion.Crear(
            postulante.Id,
            convocatoria1Id,
            programaId,
            periodoId,
            usuarioId,
            ahora.AddHours(-1));

        var borrador2 = BorradorPostulacion.Crear(
            postulante.Id,
            convocatoria2Id,
            programaId,
            periodoId,
            usuarioId,
            ahora);

        await using (var contexto = _fixture.CrearContexto())
        {
            var postulanteRepo = new PostulanteRepository(contexto);
            var borradorRepo = new BorradorPostulacionRepository(contexto);

            await postulanteRepo.AgregarAsync(postulante);
            await borradorRepo.AgregarAsync(borrador1);
            await borradorRepo.AgregarAsync(borrador2);
            await contexto.GuardarCambiosAsync();
        }

        await using (var contexto = _fixture.CrearContexto())
        {
            var borradorRepo = new BorradorPostulacionRepository(contexto);

            var porId = await borradorRepo.ObtenerPorIdAsync(borrador1.Id);
            porId.Should().NotBeNull();
            porId!.ConvocatoriaId.Should().Be(convocatoria1Id);
            porId.Estado.Should().Be(EstadoBorrador.EnProgreso);

            var porPostulanteYConvocatoria = await borradorRepo
                .ObtenerPorPostulanteYConvocatoriaAsync(postulante.Id, convocatoria2Id);
            porPostulanteYConvocatoria.Should().NotBeNull();
            porPostulanteYConvocatoria!.Id.Should().Be(borrador2.Id);

            var listado = await borradorRepo.ListarPorPostulanteAsync(postulante.Id);
            listado.Should().HaveCount(2);
            listado.Select(b => b.Id).Should().Equal(borrador2.Id, borrador1.Id);
        }
    }

    [Fact]
    public async Task Debe_LanzarExcepcionConflictoConcurrencia_Cuando_SeInsertaBorradorDuplicadoMismoPostulanteYConvocatoria()
    {
        var usuarioId = Guid.CreateVersion7();
        var convocatoriaId = Guid.CreateVersion7();
        var programaId = Guid.CreateVersion7();
        var periodoId = Guid.CreateVersion7();
        var ahora = new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

        var postulante = Postulante.Crear(
            personaId: null,
            usuarioId,
            $"V-{(uint)usuarioId.GetHashCode() % 900_000_000u + 100_000_000u}",
            "Lucía",
            "Gómez",
            new DatosContacto($"lucia.{Guid.NewGuid():N}@example.com", "+59170000002"),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            periodoId,
            CondicionAcademicaIngreso.Admitido,
            aceptaTratamientoDatos: true,
            ahora.AddDays(-2));

        var primero = BorradorPostulacion.Crear(
            postulante.Id,
            convocatoriaId,
            programaId,
            periodoId,
            usuarioId,
            ahora);

        var duplicado = BorradorPostulacion.Crear(
            postulante.Id,
            convocatoriaId,
            programaId,
            periodoId,
            usuarioId,
            ahora.AddSeconds(1));

        await using (var contexto = _fixture.CrearContexto())
        {
            await new PostulanteRepository(contexto).AgregarAsync(postulante);
            await new BorradorPostulacionRepository(contexto).AgregarAsync(primero);
            await contexto.GuardarCambiosAsync();
        }

        await using (var contexto = _fixture.CrearContexto())
        {
            await new BorradorPostulacionRepository(contexto).AgregarAsync(duplicado);

            var accion = () => contexto.GuardarCambiosAsync();

            await accion.Should()
                .ThrowAsync<ExcepcionConflictoConcurrencia>()
                .Where(ex => ex.Codigo == ExcepcionConflictoConcurrencia.CodigoRestriccionUnicidad);
        }
    }
}
