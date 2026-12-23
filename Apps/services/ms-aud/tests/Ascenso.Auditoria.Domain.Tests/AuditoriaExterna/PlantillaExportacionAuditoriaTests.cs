using Ascenso.Auditoria.Domain.AuditoriaExterna.Agregados;
using Ascenso.Auditoria.Domain.Excepciones;
using Ascenso.Auditoria.Domain.Reportes.Enums;

namespace Ascenso.Auditoria.Domain.Tests.AuditoriaExterna;

public sealed class PlantillaExportacionAuditoriaTests
{
    private static readonly DateTimeOffset _fecha = new(2026, 12, 21, 15, 0, 0, TimeSpan.Zero);
    private static readonly Guid _usuario = Guid.NewGuid();
    private static readonly Guid _periodo = Guid.NewGuid();

    [Fact]
    public void Debe_CrearLaPlantillaActiva_Cuando_LosParametrosSonValidos()
    {
        var programa = Guid.NewGuid();

        var plantilla = PlantillaExportacionAuditoria.Crear(Parametros(programas: [programa, programa]), _usuario, _fecha);

        Assert.True(plantilla.Activa);
        Assert.Equal("Auditoría anual", plantilla.NombrePlantilla);
        Assert.Equal([_periodo], plantilla.PeriodosAcademicosIds);
        Assert.Equal([programa], plantilla.ProgramasIds);
        Assert.Empty(plantilla.DonantesIds);
        Assert.Equal(FormatoExportacion.Excel, plantilla.FormatoPreferido);
        Assert.Equal(_usuario, plantilla.UsuarioCreacionId);
        Assert.Equal(1, plantilla.Version);
    }

    [Fact]
    public void Debe_Rechazar_Cuando_NoIncluyePeriodos()
    {
        var excepcion = Assert.Throws<PlantillaExportacionInvalidaException>(
            () => PlantillaExportacionAuditoria.Crear(Parametros(periodos: []), _usuario, _fecha));

        Assert.Equal("periodosAcademicosIds", excepcion.Campo);
        Assert.Equal(400, excepcion.EstadoHttp);
    }

    [Fact]
    public void Debe_Rechazar_Cuando_NoIncluyeNingunContenido()
    {
        var excepcion = Assert.Throws<PlantillaExportacionInvalidaException>(
            () => PlantillaExportacionAuditoria.Crear(Parametros(resumen: false, nominas: false, respaldos: false), _usuario, _fecha));

        Assert.Equal("contenido", excepcion.Campo);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Debe_Rechazar_Cuando_ElNombreEstaVacio(string nombre)
    {
        var excepcion = Assert.Throws<PlantillaExportacionInvalidaException>(
            () => PlantillaExportacionAuditoria.Crear(Parametros(nombre: nombre), _usuario, _fecha));

        Assert.Equal("nombrePlantilla", excepcion.Campo);
    }

    [Fact]
    public void Debe_Rechazar_Cuando_UnFiltroTieneIdentificadoresVacios()
    {
        var excepcion = Assert.Throws<PlantillaExportacionInvalidaException>(
            () => PlantillaExportacionAuditoria.Crear(Parametros(programas: [Guid.Empty]), _usuario, _fecha));

        Assert.Equal("programasIds", excepcion.Campo);
    }

    [Fact]
    public void Debe_Rechazar_Cuando_ElFormatoNoExiste()
    {
        var excepcion = Assert.Throws<PlantillaExportacionInvalidaException>(
            () => PlantillaExportacionAuditoria.Crear(Parametros(formato: (FormatoExportacion)99), _usuario, _fecha));

        Assert.Equal("formatoPreferido", excepcion.Campo);
    }

    [Fact]
    public void Debe_ReemplazarLosParametrosYSubirLaVersion_Cuando_SeActualiza()
    {
        var plantilla = PlantillaExportacionAuditoria.Crear(Parametros(), _usuario, _fecha);
        var otroUsuario = Guid.NewGuid();

        plantilla.Actualizar(Parametros(nombre: "Auditoría SUDEBAN", formato: FormatoExportacion.Pdf), otroUsuario, _fecha.AddHours(1));

        Assert.Equal("Auditoría SUDEBAN", plantilla.NombrePlantilla);
        Assert.Equal(FormatoExportacion.Pdf, plantilla.FormatoPreferido);
        Assert.Equal(otroUsuario, plantilla.UsuarioModificacionId);
        Assert.Equal(2, plantilla.Version);
    }

    [Fact]
    public void Debe_ImpedirCambios_Cuando_EstaDesactivada()
    {
        var plantilla = PlantillaExportacionAuditoria.Crear(Parametros(), _usuario, _fecha);
        plantilla.Desactivar(_usuario, _fecha.AddHours(1));

        Assert.False(plantilla.Activa);
        Assert.Throws<PlantillaExportacionInactivaException>(() => plantilla.Actualizar(Parametros(), _usuario, _fecha.AddHours(2)));
        Assert.Throws<PlantillaExportacionInactivaException>(() => plantilla.Desactivar(_usuario, _fecha.AddHours(2)));
    }

    private static ParametrosExportacion Parametros(
        string nombre = "Auditoría anual",
        Guid[]? periodos = null,
        Guid[]? programas = null,
        bool resumen = true,
        bool nominas = true,
        bool respaldos = false,
        FormatoExportacion formato = FormatoExportacion.Excel)
        => new(nombre, periodos ?? [_periodo], programas ?? [], null, [], resumen, nominas, respaldos, formato);
}
