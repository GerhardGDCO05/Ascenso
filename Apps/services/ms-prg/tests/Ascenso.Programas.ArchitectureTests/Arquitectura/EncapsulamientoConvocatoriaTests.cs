using System.Text.RegularExpressions;
using FluentAssertions;

namespace Ascenso.Programas.ArchitectureTests.Arquitectura;

public sealed partial class EncapsulamientoConvocatoriaTests
{
    [Fact]
    public void Debe_CentralizarTransicionesDeEstadoDeConvocatoria_Cuando_SeInspeccionaElAgregado()
    {
        var raizRepo = LocalizarRaizRepositorio();
        var rutaAgregado = Path.Combine(
            raizRepo,
            "Apps",
            "services",
            "ms-prg",
            "Ascenso.Programas.Domain",
            "Convocatorias",
            "Agregados",
            "Convocatoria.cs");

        File.Exists(rutaAgregado).Should().BeTrue();
        var codigo = File.ReadAllText(rutaAgregado);

        var asignacionesDirectas = AsignacionEstadoRegex().Count(codigo);
        asignacionesDirectas.Should().Be(
            2,
            "el agregado Convocatoria solo debe asignar Estado directamente en el constructor y en TransicionarEstado.");
    }

    private static string LocalizarRaizRepositorio()
    {
        var actual = new DirectoryInfo(AppContext.BaseDirectory);
        while (actual is not null)
        {
            if (Directory.Exists(Path.Combine(actual.FullName, "Apps", "services", "ms-prg")))
            {
                return actual.FullName;
            }

            actual = actual.Parent;
        }

        throw new DirectoryNotFoundException("No se encontró la raíz del repositorio.");
    }

    [GeneratedRegex(@"\bEstado\s*=(?!=)", RegexOptions.CultureInvariant)]
    private static partial Regex AsignacionEstadoRegex();
}
