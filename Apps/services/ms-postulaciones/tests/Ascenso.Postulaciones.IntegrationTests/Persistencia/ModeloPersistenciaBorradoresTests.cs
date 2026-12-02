using Ascenso.Postulaciones.Domain.Borradores.Agregados;
using Ascenso.Postulaciones.Infrastructure.Persistence;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Ascenso.Postulaciones.IntegrationTests.Persistencia;

public sealed class ModeloPersistenciaBorradoresTests
{
    private static PostulacionesDbContext CrearContextoModelo()
        => new PostulacionesDbContextFactory().CreateDbContext([]);

    [Fact]
    public void Debe_MapearBorradorPostulacionConIndiceUnicoCompuesto_Cuando_SeConstruyeElModelo()
    {
        using var contexto = CrearContextoModelo();
        var entidad = contexto.Model.FindEntityType(typeof(BorradorPostulacion));

        entidad.Should().NotBeNull();
        entidad!.GetSchema().Should().Be(PostulacionesDbContext.Esquema);
        entidad.GetTableName().Should().Be("borradores_postulacion");

        var propiedadId = entidad.FindProperty(nameof(BorradorPostulacion.Id));
        propiedadId.Should().NotBeNull();
        propiedadId!.ValueGenerated.Should().Be(ValueGenerated.Never);
        propiedadId.GetColumnName().Should().Be("id");

        var propiedadVersion = entidad.FindProperty(nameof(BorradorPostulacion.Version));
        propiedadVersion.Should().NotBeNull();
        propiedadVersion!.ValueGenerated.Should().Be(ValueGenerated.Never);
        propiedadVersion.IsConcurrencyToken.Should().BeTrue();

        var indiceUnico = entidad.GetIndexes()
            .SingleOrDefault(i => i.GetDatabaseName() == TraductorExcepcionesPersistencia.IndiceBorradorPostulanteConvocatoriaUnico);

        indiceUnico.Should().NotBeNull();
        indiceUnico!.IsUnique.Should().BeTrue();
        indiceUnico.Properties.Select(p => p.Name).Should().Equal(
            nameof(BorradorPostulacion.PostulanteId),
            nameof(BorradorPostulacion.ConvocatoriaId));
    }
}
