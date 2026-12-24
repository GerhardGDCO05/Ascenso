using System.Reflection;
using System.Text.RegularExpressions;
using Ascenso.Plataforma.Domain.Calendario.Agregados;
using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Identidad.Agregados;

namespace Ascenso.Plataforma.ArchitectureTests.Arquitectura;

public sealed class EncapsulamientoTests
{
    private const BindingFlags PropiedadesDeInstancia =
        BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly;

    [Fact]
    public void Debe_NoExponerSettersPublicos_Cuando_SeInspeccionanLasEntidadesDelDominio()
    {
        var tiposEntidad = EnsambladoDominio()
            .GetTypes()
            .Where(tipo => tipo.IsClass && !tipo.IsAbstract && EsEntidad(tipo));

        foreach (var tipo in tiposEntidad)
        {
            var propiedadesConSetterPublico = tipo
                .GetProperties(PropiedadesDeInstancia)
                .Where(propiedad => propiedad.SetMethod?.IsPublic == true);

            Assert.Empty(propiedadesConSetterPublico);
        }
    }

    [Fact]
    public void Debe_NoExponerColeccionesMutables_Cuando_SeInspeccionanLasPropiedadesPublicas()
    {
        var tiposMutables = new[]
        {
            typeof(List<>),
            typeof(Dictionary<,>),
            typeof(HashSet<>)
        };

        var propiedadesExpuestas = EnsambladoDominio()
            .GetTypes()
            .Where(tipo => tipo.IsPublic)
            .SelectMany(tipo => tipo.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            .Where(propiedad => tiposMutables.Contains(propiedad.PropertyType.GetGenericTypeDefinitionOrSelf()));

        Assert.Empty(propiedadesExpuestas);
    }

    [Theory]
    [InlineData(typeof(PeriodoAcademico), "Calendario", "PeriodoAcademico.cs")]
    [InlineData(typeof(Usuario), "Identidad", "Usuario.cs")]
    public void Debe_CentralizarCambiosDeEstadoEnTransicionarEstado_Cuando_SeInspeccionaAgregado(
        Type tipoAgregado,
        string subcarpeta,
        string nombreArchivo)
    {
        var metodo = tipoAgregado.GetMethod(
            "TransicionarEstado",
            BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.NotNull(metodo);
        Assert.True(metodo!.IsPrivate);

        var rutaArchivo = ObtenerRutaArchivoDominio(subcarpeta, nombreArchivo);
        var codigoSinComentarios = Regex.Replace(
            File.ReadAllText(rutaArchivo),
            @"//.*?$|/\*.*?\*/",
            string.Empty,
            RegexOptions.Multiline | RegexOptions.Singleline);

        var asignacionesEstado = Regex.Matches(codigoSinComentarios, @"(?<![=!<>])\bEstado\s*=(?!=)");
        Assert.Equal(2, asignacionesEstado.Count);
    }

    private static string ObtenerRutaArchivoDominio(string subcarpeta, string nombreArchivo)
    {
        var directorio = new DirectoryInfo(AppContext.BaseDirectory);
        while (directorio is not null)
        {
            var candidato = Path.Combine(
                directorio.FullName,
                "Ascenso.Plataforma.Domain",
                subcarpeta,
                "Agregados",
                nombreArchivo);
            if (File.Exists(candidato))
            {
                return candidato;
            }

            directorio = directorio.Parent;
        }

        throw new FileNotFoundException($"No se encontró {subcarpeta}/Agregados/{nombreArchivo}.");
    }

    private static bool EsEntidad(Type tipo)
        => typeof(EntidadInmutable).IsAssignableFrom(tipo)
            || EsSubtipoDeEntidadAuditable(tipo)
            || typeof(ValueObject).IsAssignableFrom(tipo);

    private static bool EsSubtipoDeEntidadAuditable(Type tipo)
    {
        for (var actual = tipo.BaseType; actual is not null; actual = actual.BaseType)
        {
            if (actual.IsGenericType
                && actual.GetGenericTypeDefinition() == typeof(EntidadAuditable<>))
            {
                return true;
            }
        }

        return false;
    }

    private static Assembly EnsambladoDominio() => typeof(EntidadAuditable).Assembly;
}

internal static class TipoExtensions
{
    public static Type GetGenericTypeDefinitionOrSelf(this Type tipo)
        => tipo.IsGenericType ? tipo.GetGenericTypeDefinition() : tipo;
}
