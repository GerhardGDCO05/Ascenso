using Ascenso.Becas.Application.Correlacion;
using Ascenso.Becas.Application.Otorgamiento.Puertos;
using Ascenso.Becas.Application.Pausas.Puertos;
using Ascenso.Becas.Application.Renovacion.Puertos;
using Ascenso.Becas.Application.SeguimientoAcademico.Puertos;
using Ascenso.Becas.Infrastructure.Adapters.Clientes;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Becas.IntegrationTests.Clientes;

public sealed class RegistroClientesContratosPropuestosTests
{
    [Fact]
    public void MantieneDoblesDeFalloCerradoSiNoSeConfirmaronLosContratos()
    {
        using var proveedor = CrearProveedor(false);
        using var ambito = proveedor.CreateScope();

        ambito.ServiceProvider.GetRequiredService<ICalendarioAcademicoPrograma>()
            .Should().BeOfType<CalendarioAcademicoProgramaNoDisponible>();
        ambito.ServiceProvider.GetRequiredService<IPlanDesembolsoPrograma>()
            .Should().BeOfType<PlanDesembolsoProgramaNoDisponible>();
        ambito.ServiceProvider.GetRequiredService<IPlanNuevoPeriodoPrograma>()
            .Should().BeOfType<PlanNuevoPeriodoProgramaNoDisponible>();
        ambito.ServiceProvider.GetRequiredService<IVentanaRenovacionPrograma>()
            .Should().BeOfType<VentanaRenovacionProgramaNoDisponible>();
        ambito.ServiceProvider.GetRequiredService<IPeriodoSiguienteRenovacionPrograma>()
            .Should().BeOfType<PeriodoSiguienteRenovacionProgramaNoDisponible>();
        ambito.ServiceProvider.GetRequiredService<IPresupuestoRenovacionPrograma>()
            .Should().BeOfType<PresupuestoRenovacionProgramaNoDisponible>();
        ambito.ServiceProvider.GetRequiredService<ILiberacionCupoPrograma>()
            .Should().BeOfType<LiberacionCupoProgramaNoDisponible>();
        ambito.ServiceProvider.GetRequiredService<IConfiguracionPausaPrograma>()
            .Should().BeOfType<PoliticaPausaProgramaNoDisponible>();
    }

    [Fact]
    public void HabilitaAdaptadoresSoloConConfirmacionExplicita()
    {
        using var proveedor = CrearProveedor(true, tokenProgramas: true);
        using var ambito = proveedor.CreateScope();

        ambito.ServiceProvider.GetRequiredService<ICalendarioAcademicoPrograma>()
            .Should().BeOfType<CalendarioAcademicoProgramaClient>();
        ambito.ServiceProvider.GetRequiredService<IPlanDesembolsoPrograma>()
            .Should().BeOfType<PlanDesembolsoProgramaClient>();
        ambito.ServiceProvider.GetRequiredService<IPlanNuevoPeriodoPrograma>()
            .Should().BeOfType<PlanNuevoPeriodoProgramaClient>();
        ambito.ServiceProvider.GetRequiredService<IVentanaRenovacionPrograma>()
            .Should().BeOfType<VentanaRenovacionProgramaClient>();
        ambito.ServiceProvider.GetRequiredService<IPeriodoSiguienteRenovacionPrograma>()
            .Should().BeOfType<PeriodoSiguienteRenovacionProgramaClient>();
        ambito.ServiceProvider.GetRequiredService<IPresupuestoRenovacionPrograma>()
            .Should().BeOfType<PresupuestoRenovacionProgramaClient>();
        ambito.ServiceProvider.GetRequiredService<ILiberacionCupoPrograma>()
            .Should().BeOfType<LiberacionCupoProgramaClient>();
    }

    [Fact]
    public void NoHabilitaPlanSoloConAcuerdoDeMsPrg()
    {
        using var proveedor = CrearProveedor(true, false);
        using var ambito = proveedor.CreateScope();

        ambito.ServiceProvider.GetRequiredService<IPlanDesembolsoPrograma>()
            .Should().BeOfType<PlanDesembolsoProgramaNoDisponible>();
        ambito.ServiceProvider.GetRequiredService<IPlanNuevoPeriodoPrograma>()
            .Should().BeOfType<PlanNuevoPeriodoProgramaNoDisponible>();
    }

    [Theory]
    [InlineData(false, true, typeof(CuentaInstitucionalProgramaNoDisponible))]
    [InlineData(true, false, typeof(CuentaInstitucionalProgramaNoDisponible))]
    [InlineData(true, true, typeof(CuentaInstitucionalProgramaClient))]
    public void CuentaInstitucionalRequiereContratoYToken(bool confirmar, bool token, Type tipo)
    {
        using var proveedor = CrearProveedor(confirmar, tokenProgramas: token);
        using var ambito = proveedor.CreateScope();
        Assert.IsType(tipo, ambito.ServiceProvider.GetRequiredService<ICuentaInstitucionalPrograma>());
    }

    private static ServiceProvider CrearProveedor(bool confirmar,
        bool confirmarPeriodo = true, bool tokenProgramas = false)
    {
        var valores = new Dictionary<string, string?>
        {
            ["Clientes:Postulaciones:BaseUrl"] = "http://localhost:5121/",
            ["Clientes:Postulaciones:UsaServiceToken"] = "false",
            ["Clientes:Programas:BaseUrl"] = "http://localhost:5122/",
            ["Clientes:Programas:UsaServiceToken"] = tokenProgramas.ToString(),
            ["Clientes:Programas:CuentaInstitucionalContratoConfirmado"] = confirmar.ToString(),
            ["Clientes:Plataforma:BaseUrl"] = "http://localhost:5123/",
            ["Clientes:Plataforma:UsaServiceToken"] = "false"
        };
        if (confirmar)
        {
            valores["Clientes:Programas:CalendarioAcademicoContratoConfirmado"] = "true";
            valores["Clientes:Programas:PlanDesembolsosContratoConfirmado"] = "true";
            valores["Clientes:Programas:PlanRenovacionContratoConfirmado"] = "true";
            if (confirmarPeriodo)
                valores["Clientes:Plataforma:PeriodoPorIdContratoConfirmado"] = "true";
            valores["Clientes:Programas:VentanaRenovacionContratoConfirmado"] = "true";
            valores["Clientes:Programas:PeriodoSiguienteContratoConfirmado"] = "true";
            valores["Clientes:Programas:PresupuestoRenovacionContratoConfirmado"] = "true";
            valores["Clientes:Programas:LiberacionCupoOcupadoContratoConfirmado"] = "true";
        }

        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(valores)
            .Build();
        var servicios = new ServiceCollection();
        servicios.AddScoped<ICorrelacionContexto, CorrelacionFija>();
        servicios.AddScoped<ICalendarioAcademicoPrograma,
            CalendarioAcademicoProgramaNoDisponible>();
        servicios.AddScoped<IPlanDesembolsoPrograma,
            PlanDesembolsoProgramaNoDisponible>();
        servicios.AddScoped<IPlanNuevoPeriodoPrograma,
            PlanNuevoPeriodoProgramaNoDisponible>();
        servicios.AddScoped<IVentanaRenovacionPrograma,
            VentanaRenovacionProgramaNoDisponible>();
        servicios.AddScoped<IPeriodoSiguienteRenovacionPrograma,
            PeriodoSiguienteRenovacionProgramaNoDisponible>();
        servicios.AddScoped<IPresupuestoRenovacionPrograma,
            PresupuestoRenovacionProgramaNoDisponible>();
        servicios.AddScoped<ILiberacionCupoPrograma,
            LiberacionCupoProgramaNoDisponible>();
        servicios.AgregarClientes(configuracion);
        return servicios.BuildServiceProvider();
    }

    private sealed class CorrelacionFija : ICorrelacionContexto
    {
        public string CorrelationId => "correlacion-prueba";
    }
}
