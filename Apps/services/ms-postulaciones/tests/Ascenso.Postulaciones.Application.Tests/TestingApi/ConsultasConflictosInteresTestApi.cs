using Ascenso.Postulaciones.Application.Asignaciones.DTOs;
using Ascenso.Postulaciones.Application.ConflictosInteres.Consultas.ListarConflictosInteres;
using Ascenso.Postulaciones.Application.ConflictosInteres.Consultas.ObtenerConflictosInteresPostulacion;
using Ascenso.Postulaciones.Application.ConflictosInteres.DTOs;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.ConflictosInteres.Agregados;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using FluentAssertions;
using FluentValidation;
using NSubstitute;

namespace Ascenso.Postulaciones.Application.Tests.TestingApi;

/// <summary>
/// Testing API fluida para las consultas de conflictos de interés (por postulación y listado paginado de alertas).
/// </summary>
public sealed class ConsultasConflictosInteresTestApi
{
    private readonly IUsuarioActual _usuarioActual = Substitute.For<IUsuarioActual>();
    private readonly IRolesUsuarioActual _rolesUsuarioActual = Substitute.For<IRolesUsuarioActual>();
    private readonly IConflictoInteresRepository _conflictoRepository = Substitute.For<IConflictoInteresRepository>();

    private readonly List<ConflictoInteres> _conflictosRegistrados = [];

    private Guid _usuarioAutenticadoId = UuidV7.Nuevo();
    private IReadOnlyList<ConflictoInteresDto>? _listaPorPostulacion;
    private PaginaDto<ConflictoInteresDto>? _paginaListado;
    private Exception? _excepcionCapturada;

    public ConsultasConflictosInteresTestApi()
    {
        _usuarioActual.EstaAutenticado.Returns(true);
        _usuarioActual.UsuarioId.Returns(_ => _usuarioAutenticadoId);
        _rolesUsuarioActual.TieneRol(ObtenerConflictosInteresPostulacionQueryHandler.RolCoordinadorPrograma)
            .Returns(false);
        _rolesUsuarioActual.TieneRol(ObtenerConflictosInteresPostulacionQueryHandler.RolDireccion)
            .Returns(false);
    }

    public ConsultasConflictosInteresTestApi DadoEvaluadorAutenticado(Guid usuarioId)
    {
        _usuarioAutenticadoId = usuarioId;
        _rolesUsuarioActual.TieneRol(ObtenerConflictosInteresPostulacionQueryHandler.RolCoordinadorPrograma)
            .Returns(false);
        _rolesUsuarioActual.TieneRol(ObtenerConflictosInteresPostulacionQueryHandler.RolDireccion)
            .Returns(false);
        return this;
    }

    public ConsultasConflictosInteresTestApi DadoCoordinadorAutenticado(Guid usuarioId)
    {
        _usuarioAutenticadoId = usuarioId;
        _rolesUsuarioActual.TieneRol(ObtenerConflictosInteresPostulacionQueryHandler.RolCoordinadorPrograma)
            .Returns(true);
        _rolesUsuarioActual.TieneRol(ObtenerConflictosInteresPostulacionQueryHandler.RolDireccion)
            .Returns(false);
        return this;
    }

    public ConsultasConflictosInteresTestApi DadoDireccionAutenticada(Guid usuarioId)
    {
        _usuarioAutenticadoId = usuarioId;
        _rolesUsuarioActual.TieneRol(ObtenerConflictosInteresPostulacionQueryHandler.RolCoordinadorPrograma)
            .Returns(false);
        _rolesUsuarioActual.TieneRol(ObtenerConflictosInteresPostulacionQueryHandler.RolDireccion)
            .Returns(true);
        return this;
    }

    public ConsultasConflictosInteresTestApi DadoConflictosRegistrados(params ConflictoInteres[] conflictos)
    {
        _conflictosRegistrados.AddRange(conflictos);
        return this;
    }

    public async Task<ConsultasConflictosInteresTestApi> CuandoConsultaPorPostulacionAsync(
        Guid postulacionId,
        CancellationToken cancellationToken = default)
    {
        _conflictoRepository
            .ListarPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<ConflictoInteres>>(
                _conflictosRegistrados.Where(c => c.PostulacionId == postulacionId).ToArray()));

        var handler = new ObtenerConflictosInteresPostulacionQueryHandler(
            _usuarioActual,
            _rolesUsuarioActual,
            _conflictoRepository,
            new ObtenerConflictosInteresPostulacionQueryValidator());

        _listaPorPostulacion = null;
        _excepcionCapturada = null;

        try
        {
            _listaPorPostulacion = await handler.HandleAsync(
                new ObtenerConflictosInteresPostulacionQuery(postulacionId),
                cancellationToken);
        }
        catch (Exception ex)
        {
            _excepcionCapturada = ex;
        }

        return this;
    }

    public async Task<ConsultasConflictosInteresTestApi> CuandoListaConflictosAsync(
        Guid? convocatoriaId = null,
        EstadoSeguimientoConflictoInteres? estadoSeguimiento = null,
        int pagina = 1,
        int tamano = 20,
        CancellationToken cancellationToken = default)
    {
        _conflictoRepository
            .ListarPaginadoAsync(
                Arg.Any<Guid?>(),
                Arg.Any<EstadoSeguimientoConflictoInteres?>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                var conv = callInfo.ArgAt<Guid?>(0);
                var est = callInfo.ArgAt<EstadoSeguimientoConflictoInteres?>(1);
                var pag = callInfo.ArgAt<int>(2);
                var tam = callInfo.ArgAt<int>(3);

                var filtrados = _conflictosRegistrados
                    .Where(c => (!conv.HasValue || c.ConvocatoriaId == conv.Value)
                        && (!est.HasValue || c.EstadoSeguimiento == est.Value))
                    .OrderBy(c => c.FechaDeclaracion)
                    .ThenBy(c => c.Id)
                    .ToList();

                var items = filtrados.Skip((pag - 1) * tam).Take(tam).ToArray();
                return Task.FromResult(new PaginaResultado<ConflictoInteres>(items, filtrados.Count));
            });

        var handler = new ListarConflictosInteresQueryHandler(
            _usuarioActual,
            _conflictoRepository,
            new ListarConflictosInteresQueryValidator());

        _paginaListado = null;
        _excepcionCapturada = null;

        try
        {
            _paginaListado = await handler.HandleAsync(
                new ListarConflictosInteresQuery(convocatoriaId, estadoSeguimiento, pagina, tamano),
                cancellationToken);
        }
        catch (Exception ex)
        {
            _excepcionCapturada = ex;
        }

        return this;
    }

    public ConsultasConflictosInteresTestApi EntoncesRecibeConflictosDePostulacionEnOrden(
        params Guid[] idsEsperados)
    {
        _excepcionCapturada.Should().BeNull();
        _listaPorPostulacion.Should().NotBeNull();
        _listaPorPostulacion!.Select(c => c.Id).Should().Equal(idsEsperados);
        return this;
    }

    public ConsultasConflictosInteresTestApi EntoncesRecibePaginaConTotalYOrden(
        int totalEsperado,
        int paginaEsperada,
        int tamanoEsperado,
        params Guid[] idsEsperados)
    {
        _excepcionCapturada.Should().BeNull();
        _paginaListado.Should().NotBeNull();
        _paginaListado!.Total.Should().Be(totalEsperado);
        _paginaListado.Pagina.Should().Be(paginaEsperada);
        _paginaListado.Tamano.Should().Be(tamanoEsperado);
        _paginaListado.Items.Select(c => c.Id).Should().Equal(idsEsperados);
        return this;
    }

    public ConsultasConflictosInteresTestApi EntoncesFallaValidacionConCodigo(string codigoEsperado)
    {
        _excepcionCapturada.Should().BeOfType<ValidationException>();
        var excepcion = (ValidationException)_excepcionCapturada!;
        excepcion.Errors.Should().Contain(e => e.ErrorCode == codigoEsperado);
        return this;
    }
}
