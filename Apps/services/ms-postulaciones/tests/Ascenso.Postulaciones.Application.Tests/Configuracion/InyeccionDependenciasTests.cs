using Ascenso.Postulaciones.Application.Asignaciones.Comandos.AsignarEvaluadoresPostulacion;
using Ascenso.Postulaciones.Application.Asignaciones.Comandos.AutorizarExcepcionEvaluadorUnico;
using Ascenso.Postulaciones.Application.Asignaciones.Consultas.ObtenerAsignacionesPostulacion;
using Ascenso.Postulaciones.Application.Asignaciones.Consultas.ObtenerCargaEvaluadoresComite;
using Ascenso.Postulaciones.Application.Asignaciones.Consultas.ObtenerExcepcionEvaluadorUnico;
using Ascenso.Postulaciones.Application.Asignaciones.Consultas.ObtenerMisAsignaciones;
using Ascenso.Postulaciones.Application.Comites.Comandos.AgregarMiembroComite;
using Ascenso.Postulaciones.Application.Comites.Comandos.CrearComiteEvaluador;
using Ascenso.Postulaciones.Application.Comites.Comandos.DesvincularMiembroComite;
using Ascenso.Postulaciones.Application.Comites.Consultas.ObtenerComiteEvaluador;
using Ascenso.Postulaciones.Application.Comites.Consultas.ObtenerComitePorPrograma;
using Ascenso.Postulaciones.Application.Convocatorias.Consultas.ConsultarConvocatoriasAbiertas;
using Ascenso.Postulaciones.Application.Convocatorias.Consultas.ObtenerConvocatoriaPublica;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.Postulantes.Comandos.ActualizarPerfilSocioeconomico;
using Ascenso.Postulaciones.Application.Postulantes.Comandos.RegistrarPostulante;
using Ascenso.Postulaciones.Application.Postulantes.Consultas.ObtenerMiPerfil;
using Ascenso.Postulaciones.Application.Rubricas.Comandos.AgregarCriterio;
using Ascenso.Postulaciones.Application.Rubricas.Comandos.BloquearRubrica;
using Ascenso.Postulaciones.Application.Rubricas.Comandos.CrearRubrica;
using Ascenso.Postulaciones.Application.Rubricas.Comandos.EditarCriterio;
using Ascenso.Postulaciones.Application.Rubricas.Comandos.EliminarCriterio;
using Ascenso.Postulaciones.Application.Rubricas.Comandos.PublicarRubrica;
using Ascenso.Postulaciones.Application.Rubricas.Consultas.ObtenerRubrica;
using Ascenso.Postulaciones.Domain.Interfaces;
using FluentAssertions;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Ascenso.Postulaciones.Application.Tests.Configuracion;

public sealed class InyeccionDependenciasTests
{
    [Fact]
    public void Debe_ResolverLosHandlersYValidadores_Cuando_SeRegistraLaAplicacion()
    {
        var servicios = new ServiceCollection();

        servicios.AddSingleton(Substitute.For<IUsuarioActual>());
        servicios.AddSingleton(Substitute.For<IPostulanteRepository>());
        servicios.AddSingleton(Substitute.For<IRubricaRepository>());
        servicios.AddSingleton(Substitute.For<IComiteEvaluadorRepository>());
        servicios.AddSingleton(Substitute.For<IAsignacionEvaluacionRepository>());
        servicios.AddSingleton(Substitute.For<IExcepcionEvaluadorUnicoRepository>());
        servicios.AddSingleton(Substitute.For<IPeriodoAcademicoClient>());
        servicios.AddSingleton(Substitute.For<ICatalogoAcademicoClient>());
        servicios.AddSingleton(Substitute.For<IConvocatoriasClient>());
        servicios.AddSingleton(Substitute.For<IUnitOfWork>());
        servicios.AddSingleton(TimeProvider.System);

        servicios.AgregarAplicacionPostulaciones();

        using var proveedor = servicios.BuildServiceProvider();
        using var alcance = proveedor.CreateScope();

        alcance.ServiceProvider.GetRequiredService<RegistrarPostulanteCommandHandler>()
            .Should().NotBeNull();
        alcance.ServiceProvider.GetRequiredService<ActualizarPerfilSocioeconomicoCommandHandler>()
            .Should().NotBeNull();
        alcance.ServiceProvider.GetRequiredService<ObtenerMiPerfilQueryHandler>()
            .Should().NotBeNull();
        alcance.ServiceProvider.GetRequiredService<CrearRubricaCommandHandler>()
            .Should().NotBeNull();
        alcance.ServiceProvider.GetRequiredService<AgregarCriterioCommandHandler>()
            .Should().NotBeNull();
        alcance.ServiceProvider.GetRequiredService<EditarCriterioCommandHandler>()
            .Should().NotBeNull();
        alcance.ServiceProvider.GetRequiredService<EliminarCriterioCommandHandler>()
            .Should().NotBeNull();
        alcance.ServiceProvider.GetRequiredService<PublicarRubricaCommandHandler>()
            .Should().NotBeNull();
        alcance.ServiceProvider.GetRequiredService<BloquearRubricaCommandHandler>()
            .Should().NotBeNull();
        alcance.ServiceProvider.GetRequiredService<ObtenerRubricaQueryHandler>()
            .Should().NotBeNull();
        alcance.ServiceProvider.GetRequiredService<CrearComiteEvaluadorCommandHandler>()
            .Should().NotBeNull();
        alcance.ServiceProvider.GetRequiredService<AgregarMiembroComiteCommandHandler>()
            .Should().NotBeNull();
        alcance.ServiceProvider.GetRequiredService<DesvincularMiembroComiteCommandHandler>()
            .Should().NotBeNull();
        alcance.ServiceProvider.GetRequiredService<ObtenerComiteEvaluadorQueryHandler>()
            .Should().NotBeNull();
        alcance.ServiceProvider.GetRequiredService<ObtenerComitePorProgramaQueryHandler>()
            .Should().NotBeNull();
        alcance.ServiceProvider.GetRequiredService<AsignarEvaluadoresPostulacionCommandHandler>()
            .Should().NotBeNull();
        alcance.ServiceProvider.GetRequiredService<ObtenerAsignacionesPostulacionQueryHandler>()
            .Should().NotBeNull();
        alcance.ServiceProvider.GetRequiredService<ObtenerCargaEvaluadoresComiteQueryHandler>()
            .Should().NotBeNull();
        alcance.ServiceProvider.GetRequiredService<ObtenerMisAsignacionesQueryHandler>()
            .Should().NotBeNull();
        alcance.ServiceProvider.GetRequiredService<AutorizarExcepcionEvaluadorUnicoCommandHandler>()
            .Should().NotBeNull();
        alcance.ServiceProvider.GetRequiredService<ObtenerExcepcionEvaluadorUnicoQueryHandler>()
            .Should().NotBeNull();
        alcance.ServiceProvider.GetRequiredService<ConsultarConvocatoriasAbiertasQueryHandler>()
            .Should().NotBeNull();
        alcance.ServiceProvider.GetRequiredService<ObtenerConvocatoriaPublicaQueryHandler>()
            .Should().NotBeNull();

        var validadoresRegistro = alcance.ServiceProvider
            .GetServices<IValidator<RegistrarPostulanteCommand>>();

        validadoresRegistro.Should().ContainSingle(
            validador => validador is RegistrarPostulanteCommandValidator);

        var validadoresSocioeconomicos = alcance.ServiceProvider
            .GetServices<IValidator<ActualizarPerfilSocioeconomicoCommand>>();

        validadoresSocioeconomicos.Should().ContainSingle(
            validador => validador is ActualizarPerfilSocioeconomicoCommandValidator);

        var validadoresFamiliares = alcance.ServiceProvider
            .GetServices<IValidator<DatosMiembroFamiliarCommand>>();

        validadoresFamiliares.Should().ContainSingle(
            validador => validador is DatosMiembroFamiliarCommandValidator);

        var validadoresCrearRubrica = alcance.ServiceProvider
            .GetServices<IValidator<CrearRubricaCommand>>();

        validadoresCrearRubrica.Should().ContainSingle(
            validador => validador is CrearRubricaCommandValidator);

        var validadoresAgregarCriterio = alcance.ServiceProvider
            .GetServices<IValidator<AgregarCriterioCommand>>();

        validadoresAgregarCriterio.Should().ContainSingle(
            validador => validador is AgregarCriterioCommandValidator);

        var validadoresEditarCriterio = alcance.ServiceProvider
            .GetServices<IValidator<EditarCriterioCommand>>();

        validadoresEditarCriterio.Should().ContainSingle(
            validador => validador is EditarCriterioCommandValidator);

        var validadoresCrearComite = alcance.ServiceProvider
            .GetServices<IValidator<CrearComiteEvaluadorCommand>>();

        validadoresCrearComite.Should().ContainSingle(
            validador => validador is CrearComiteEvaluadorCommandValidator);

        var validadoresAgregarMiembro = alcance.ServiceProvider
            .GetServices<IValidator<AgregarMiembroComiteCommand>>();

        validadoresAgregarMiembro.Should().ContainSingle(
            validador => validador is AgregarMiembroComiteCommandValidator);

        var validadoresDesvincularMiembro = alcance.ServiceProvider
            .GetServices<IValidator<DesvincularMiembroComiteCommand>>();

        validadoresDesvincularMiembro.Should().ContainSingle(
            validador => validador is DesvincularMiembroComiteCommandValidator);

        var validadoresAsignarEvaluadores = alcance.ServiceProvider
            .GetServices<IValidator<AsignarEvaluadoresPostulacionCommand>>();

        validadoresAsignarEvaluadores.Should().ContainSingle(
            validador => validador is AsignarEvaluadoresPostulacionCommandValidator);

        var validadoresObtenerAsignaciones = alcance.ServiceProvider
            .GetServices<IValidator<ObtenerAsignacionesPostulacionQuery>>();

        validadoresObtenerAsignaciones.Should().ContainSingle(
            validador => validador is ObtenerAsignacionesPostulacionQueryValidator);

        var validadoresObtenerCarga = alcance.ServiceProvider
            .GetServices<IValidator<ObtenerCargaEvaluadoresComiteQuery>>();

        validadoresObtenerCarga.Should().ContainSingle(
            validador => validador is ObtenerCargaEvaluadoresComiteQueryValidator);

        var validadoresMisAsignaciones = alcance.ServiceProvider
            .GetServices<IValidator<ObtenerMisAsignacionesQuery>>();

        validadoresMisAsignaciones.Should().ContainSingle(
            validador => validador is ObtenerMisAsignacionesQueryValidator);

        var validadoresAutorizarExcepcion = alcance.ServiceProvider
            .GetServices<IValidator<AutorizarExcepcionEvaluadorUnicoCommand>>();

        validadoresAutorizarExcepcion.Should().ContainSingle(
            validador => validador is AutorizarExcepcionEvaluadorUnicoCommandValidator);

        var validadoresObtenerExcepcion = alcance.ServiceProvider
            .GetServices<IValidator<ObtenerExcepcionEvaluadorUnicoQuery>>();

        validadoresObtenerExcepcion.Should().ContainSingle(
            validador => validador is ObtenerExcepcionEvaluadorUnicoQueryValidator);

        var validadoresObtenerConvocatoriaPublica = alcance.ServiceProvider
            .GetServices<IValidator<ObtenerConvocatoriaPublicaQuery>>();

        validadoresObtenerConvocatoriaPublica.Should().ContainSingle(
            validador => validador is ObtenerConvocatoriaPublicaQueryValidator);
    }
}
