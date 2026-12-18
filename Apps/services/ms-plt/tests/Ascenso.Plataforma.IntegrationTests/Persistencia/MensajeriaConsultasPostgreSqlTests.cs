using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Mensajeria.Agregados;
using Ascenso.Plataforma.Domain.Mensajeria.Enums;
using Ascenso.Plataforma.Infrastructure.Persistence.Repositorios;
using FluentAssertions;

namespace Ascenso.Plataforma.IntegrationTests.Persistencia;

[Collection(ColeccionPostgreSql.Nombre)]
public sealed class MensajeriaConsultasPostgreSqlTests
{
    private static readonly DateTimeOffset _instanteBaseUtc = new(2026, 12, 18, 17, 0, 0, TimeSpan.Zero);
    private static readonly Guid _solicitanteId = Guid.Parse("11111111-aaaa-7000-8000-000000000001");
    private static readonly Guid _otroSolicitanteId = Guid.Parse("11111111-aaaa-7000-8000-000000000002");
    private static readonly Guid _equipoId = Guid.Parse("22222222-bbbb-7000-8000-000000000001");
    private static readonly Guid _programaId = Guid.Parse("33333333-cccc-7000-8000-000000000001");

    private readonly PostgreSqlFixture _fixture;

    public MensajeriaConsultasPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task PersistirYConsultarMensajes_ConPostgreSqlReal_RespetaOrdenTitularidadYSincronizacion()
    {
        // Arrange
        var solicitanteId = Guid.CreateVersion7();
        var referenciaId = Guid.CreateVersion7();
        var consulta = Consulta.Crear(
            solicitanteId,
            "POSTULANTE",
            TipoReferenciaConsulta.Postulacion,
            referenciaId,
            _programaId,
            "Duda de elegibilidad",
            "Mensaje 1",
            2000,
            _instanteBaseUtc);
        var m1 = consulta.Mensajes.Single();

        await using (var ctx = _fixture.CrearContexto())
        {
            var repo = new ConsultaRepository(ctx);
            await repo.AgregarAsync(consulta);
            await ctx.GuardarCambiosAsync();
        }

        Guid m2Id;
        Guid m3Id;

        // Act: equipo responde y luego solicitante reabre (RESPONDIDA -> ABIERTA)
        await using (var ctx = _fixture.CrearContexto())
        {
            var repo = new ConsultaRepository(ctx);
            var cargada = await repo.ObtenerPorIdAsync(consulta.Id);
            cargada.Should().NotBeNull();

            var m2 = cargada!.RegistrarRespuestaEquipo(
                _equipoId,
                "COORDINADOR_PROGRAMA",
                "Mensaje 2 equipo",
                2000,
                _instanteBaseUtc.AddMinutes(2));
            await repo.AgregarMensajeAsync(m2);
            await ctx.GuardarCambiosAsync();
            m2Id = m2.Id;
        }

        await using (var ctx = _fixture.CrearContexto())
        {
            var repo = new ConsultaRepository(ctx);
            var cargada = await repo.ObtenerPorIdAsync(consulta.Id);
            cargada!.Estado.Should().Be(EstadoConsulta.Respondida);

            var m3 = cargada.AgregarMensajeSolicitante(
                solicitanteId,
                "POSTULANTE",
                "Mensaje 3 solicitante",
                2000,
                _instanteBaseUtc.AddMinutes(4));
            await repo.AgregarMensajeAsync(m3);
            await ctx.GuardarCambiosAsync();
            m3Id = m3.Id;
        }

        // Assert
        await using (var ctx = _fixture.CrearContexto())
        {
            var repo = new ConsultaRepository(ctx);
            var detalle = await repo.ObtenerPorIdConMensajesAsync(consulta.Id, 50);
            detalle.Should().NotBeNull();
            detalle!.Estado.Should().Be(EstadoConsulta.Abierta);
            detalle.Version.Should().Be(3);
            detalle.Mensajes.Select(m => m.Id).Should().Equal(m1.Id, m2Id, m3Id);

            var sincPorId = await repo.ObtenerMensajesSincronizacionAsync(
                consulta.Id,
                despuesDeFechaUtc: null,
                despuesDeMensajeId: m1.Id,
                limite: 50);
            sincPorId.Select(m => m.Id).Should().Equal(m2Id, m3Id);

            var sincPorFecha = await repo.ObtenerMensajesSincronizacionAsync(
                consulta.Id,
                despuesDeFechaUtc: _instanteBaseUtc.AddMinutes(2),
                despuesDeMensajeId: null,
                limite: 50);
            sincPorFecha.Select(m => m.Id).Should().Equal(m3Id);

            var (listado, total) = await repo.ListarPorSolicitanteAsync(
                solicitanteId,
                EstadoConsulta.Abierta,
                TipoReferenciaConsulta.Postulacion,
                pagina: 1,
                tamanoPagina: 10);
            total.Should().Be(1);
            listado.Should().ContainSingle(c => c.Id == consulta.Id);
        }
    }

    [Fact]
    public async Task GuardarCambiosConcurrentes_SobreMismaConsulta_Lanza409ConcurrencyConflict()
    {
        // Arrange
        var consulta = Consulta.Crear(
            _solicitanteId,
            "POSTULANTE",
            TipoReferenciaConsulta.Postulacion,
            Guid.CreateVersion7(),
            _programaId,
            "Consulta concurrencia",
            "Mensaje inicial",
            2000,
            _instanteBaseUtc);

        await using (var ctx = _fixture.CrearContexto())
        {
            var repo = new ConsultaRepository(ctx);
            await repo.AgregarAsync(consulta);
            await ctx.GuardarCambiosAsync();
        }

        await using var ctx1 = _fixture.CrearContexto();
        await using var ctx2 = _fixture.CrearContexto();
        var repo1 = new ConsultaRepository(ctx1);
        var repo2 = new ConsultaRepository(ctx2);

        var c1 = (await repo1.ObtenerPorIdAsync(consulta.Id))!;
        var c2 = (await repo2.ObtenerPorIdAsync(consulta.Id))!;

        var msg1 = c1.AgregarMensajeSolicitante(_solicitanteId, "POSTULANTE", "Concurrente 1", 2000, _instanteBaseUtc.AddMinutes(1));
        await repo1.AgregarMensajeAsync(msg1);
        await ctx1.GuardarCambiosAsync();

        var msg2 = c2.AgregarMensajeSolicitante(_solicitanteId, "POSTULANTE", "Concurrente 2", 2000, _instanteBaseUtc.AddMinutes(2));
        await repo2.AgregarMensajeAsync(msg2);

        // Act & Assert
        var accion = () => ctx2.GuardarCambiosAsync();
        await accion.Should().ThrowAsync<ExcepcionConflictoConcurrencia>()
            .Where(ex => ex.EstadoHttp == 409 && ex.Codigo == ExcepcionConflictoConcurrencia.CodigoError);
    }

    [Fact]
    public async Task ListarPorSolicitante_AislaConsultasDeTerceros()
    {
        // Arrange
        var solicitanteUnico = Guid.CreateVersion7();
        var consultaPropia = Consulta.Crear(
            solicitanteUnico,
            "BECARIO",
            TipoReferenciaConsulta.Beca,
            Guid.CreateVersion7(),
            _programaId,
            "Consulta propia",
            "Mensaje",
            2000,
            _instanteBaseUtc);
        var consultaAjena = Consulta.Crear(
            _otroSolicitanteId,
            "BECARIO",
            TipoReferenciaConsulta.Beca,
            Guid.CreateVersion7(),
            _programaId,
            "Consulta ajena",
            "Mensaje",
            2000,
            _instanteBaseUtc);

        await using (var ctx = _fixture.CrearContexto())
        {
            var repo = new ConsultaRepository(ctx);
            await repo.AgregarAsync(consultaPropia);
            await repo.AgregarAsync(consultaAjena);
            await ctx.GuardarCambiosAsync();
        }

        // Act & Assert
        await using (var ctx = _fixture.CrearContexto())
        {
            var repo = new ConsultaRepository(ctx);
            var (elementos, total) = await repo.ListarPorSolicitanteAsync(
                solicitanteUnico,
                estado: null,
                tipoReferencia: TipoReferenciaConsulta.Beca,
                pagina: 1,
                tamanoPagina: 10);

            total.Should().Be(1);
            elementos.Should().ContainSingle(c => c.Id == consultaPropia.Id);
        }
    }

    [Fact]
    public async Task ObtenerMensajesSincronizacion_ConMismaFechaEnvio_DesempataPorIdSinOmitirNiDuplicar()
    {
        // Arrange
        var solicitanteId = Guid.CreateVersion7();
        var consulta = Consulta.Crear(
            solicitanteId,
            "POSTULANTE",
            TipoReferenciaConsulta.Postulacion,
            Guid.CreateVersion7(),
            _programaId,
            "Empate de timestamp",
            "Mensaje A",
            2000,
            _instanteBaseUtc);

        var msgB = consulta.AgregarMensajeSolicitante(
            solicitanteId,
            "POSTULANTE",
            "Mensaje B mismo instante",
            2000,
            _instanteBaseUtc);
        var msgC = consulta.AgregarMensajeSolicitante(
            solicitanteId,
            "POSTULANTE",
            "Mensaje C mismo instante",
            2000,
            _instanteBaseUtc);

        await using (var ctx = _fixture.CrearContexto())
        {
            var repo = new ConsultaRepository(ctx);
            await repo.AgregarAsync(consulta);
            await ctx.GuardarCambiosAsync();
        }

        // Act
        await using var ctxConsulta = _fixture.CrearContexto();
        var repoConsulta = new ConsultaRepository(ctxConsulta);
        var todos = await repoConsulta.ObtenerMensajesSincronizacionAsync(
            consulta.Id,
            despuesDeFechaUtc: null,
            despuesDeMensajeId: null,
            limite: 10);

        todos.Should().HaveCount(3);
        todos.Select(m => m.Id).Should().Contain([msgB.Id, msgC.Id]);

        var posterioresAlPrimero = await repoConsulta.ObtenerMensajesSincronizacionAsync(
            consulta.Id,
            despuesDeFechaUtc: null,
            despuesDeMensajeId: todos[0].Id,
            limite: 10);

        // Assert
        posterioresAlPrimero.Select(m => m.Id).Should().Equal(todos[1].Id, todos[2].Id);
    }
}
