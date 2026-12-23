using Ascenso.Auditoria.Domain.Historial.Agregados;
using Ascenso.Auditoria.Domain.Historial.ObjetosValor;
using Ascenso.Auditoria.Domain.Historial.Servicios;

namespace Ascenso.Auditoria.Domain.Tests.Historial;

public sealed class DetectorDobleBeneficioTests
{
    private static readonly Guid _periodo = Guid.NewGuid();
    private static readonly DateTimeOffset _fecha = new(2026, 10, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Debe_Alertar_Cuando_HayDosBecasActivasEnElMismoPeriodo()
    {
        var primera = Beca("ACTIVA");
        var segunda = Beca("ACTIVA");

        var alerta = Assert.Single(DetectorDobleBeneficio.Detectar([primera, segunda]));

        Assert.Equal(_periodo, alerta.PeriodoAcademicoId);
        Assert.Equal(new[] { primera.BecaId, segunda.BecaId }.Order(), alerta.BecaIds);
        Assert.Equal(2, alerta.ProgramaBecaIds.Count);
    }

    [Fact]
    public void Debe_NoAlertar_Cuando_UnaDeLasBecasYaNoEstaActiva()
    {
        Assert.Empty(DetectorDobleBeneficio.Detectar([Beca("ACTIVA"), Beca("CONCLUIDA"), Beca("SUSPENDIDA")]));
    }

    [Fact]
    public void Debe_NoAlertar_Cuando_LasBecasActivasSonDePeriodosDistintos()
    {
        Assert.Empty(DetectorDobleBeneficio.Detectar([Beca("ACTIVA"), Beca("ACTIVA", Guid.NewGuid())]));
    }

    [Fact]
    public void Debe_NoAlertar_Cuando_LaPersonaNoTieneBecas()
    {
        Assert.Empty(DetectorDobleBeneficio.Detectar([]));
    }

    [Fact]
    public void Debe_RegistrarLaConsultaConRolesOrdenadosYFechaUtc_Cuando_SeCreaLaConstancia()
    {
        var consultor = Guid.NewGuid();
        var postulante = Guid.NewGuid();

        var registro = RegistroAccesoConsulta.Registrar(
            consultor,
            ["DIRECCION", " COORDINADOR_PROGRAMA ", ""],
            postulante,
            "periodoId=*",
            new DateTimeOffset(2026, 12, 20, 20, 0, 0, TimeSpan.FromHours(-4)));

        Assert.Equal(consultor, registro.UsuarioAutorId);
        Assert.Equal(postulante, registro.PostulanteConsultadoId);
        Assert.Equal("COORDINADOR_PROGRAMA,DIRECCION", registro.RolesConsultor);
        Assert.Equal(RegistroAccesoConsulta.RecursoHistorialBecario, registro.Recurso);
        Assert.Equal(new DateTimeOffset(2026, 12, 21, 0, 0, 0, TimeSpan.Zero), registro.FechaCreacion);
    }

    [Fact]
    public void Debe_RecortarLosFiltros_Cuando_ExcedenLaLongitudMaxima()
    {
        var registro = RegistroAccesoConsulta.Registrar(
            Guid.NewGuid(), [], null, new string('f', 900), DateTimeOffset.UtcNow);

        Assert.Equal(RegistroAccesoConsulta.LongitudMaximaFiltros, registro.Filtros.Length);
    }

    private static EstadoBecaVigente Beca(string estado, Guid? periodo = null)
        => new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), periodo ?? _periodo, estado, _fecha);
}
