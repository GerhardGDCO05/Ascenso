using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Postulaciones.Application.Asignaciones.DTOs;
using Ascenso.Postulaciones.Application.Auditoria.Eventos;
using Ascenso.Postulaciones.Application.Auditoria.Interfaces;
using Ascenso.Postulaciones.Application.ConflictosInteres.DTOs;
using Ascenso.Postulaciones.Domain.Asignaciones.Agregados;
using Ascenso.Postulaciones.Domain.Comites.Agregados;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Infrastructure.Persistence.Repositorios;
using Ascenso.Postulaciones.IntegrationTests.Persistencia;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Ascenso.Postulaciones.IntegrationTests.Controllers;

[Collection(ColeccionPostgreSql.Nombre)]
public sealed class ConflictosInteresControllerTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _fabricaBase;
    private readonly PostgreSqlFixture _fixture;

    public ConflictosInteresControllerTests(
        WebApplicationFactory<Program> fabricaBase,
        PostgreSqlFixture fixture)
    {
        _fabricaBase = fabricaBase;
        _fixture = fixture;
    }

    [Fact]
    public async Task Debe_PersistirIpOrigenDesdeRemoteIpAddressIgnorandoBodyYNoExponerIpEnRespuestas_Cuando_SeRegistraYConsultaPorHttp()
    {
        var ahora = new DateTimeOffset(2026, 11, 29, 15, 0, 0, TimeSpan.Zero);
        var convocatoriaId = Guid.CreateVersion7();
        var postulacionId = Guid.CreateVersion7();
        var coordinadorId = Guid.CreateVersion7();
        var evaluadorA = Guid.CreateVersion7();
        var evaluadorB = Guid.CreateVersion7();
        var evaluadorC = Guid.CreateVersion7();

        await SembrarComiteYAsignacionesAsync(
            convocatoriaId,
            postulacionId,
            coordinadorId,
            [evaluadorA, evaluadorB, evaluadorC],
            [evaluadorA, evaluadorB],
            ahora);

        var publicadorAuditoria = new PublicadorAuditoriaEnMemoria();

        using var fabrica = FabricaApiConflictosInteres.Crear(
            _fabricaBase,
            _fixture,
            new ProveedorTiempoFijo(ahora.AddMinutes(10)),
            publicadorAuditoria: publicadorAuditoria);

        // Enviar IPv4 mapeada en IPv6 (::ffff:203.0.113.7 -> debe normalizarse a 203.0.113.7)
        // y un campo ipOrigen falso en el cuerpo JSON que DEBE ser ignorado.
        using var clienteEvaluador = FabricaApiConflictosInteres.CrearClienteAutenticado(
            fabrica,
            evaluadorA,
            ["MIEMBRO_COMITE"],
            ipRemota: "::ffff:203.0.113.7");

        var respuestaRegistro = await clienteEvaluador.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes",
            new
            {
                motivoJustificado = "Vínculo académico directo con el postulante.",
                ipOrigen = "198.51.100.99"
            });

        respuestaRegistro.StatusCode.Should().Be(HttpStatusCode.Created);
        respuestaRegistro.Headers.Location.Should().NotBeNull();
        respuestaRegistro.Headers.Location!.ToString()
            .Should().Contain($"/api/v1/postulaciones/{postulacionId}/conflictos-interes");

        var jsonRegistro = await respuestaRegistro.Content.ReadAsStringAsync();
        jsonRegistro.Should().NotContain("ipOrigen", because: "ninguna respuesta HTTP debe exponer ipOrigen");
        jsonRegistro.Should().NotContain("203.0.113.7");
        jsonRegistro.Should().NotContain("198.51.100.99");

        var dtoRegistro = JsonSerializer.Deserialize<ConflictoInteresDto>(jsonRegistro, _opcionesJson);
        dtoRegistro.Should().NotBeNull();
        dtoRegistro!.RolDeclarante.Should().Be("EVALUADOR");
        dtoRegistro.EstadoSeguimiento.Should().Be("REEMPLAZADO");
        dtoRegistro.Irreversible.Should().BeTrue();
        dtoRegistro.UsuarioDeclaranteId.Should().Be(evaluadorA);
        dtoRegistro.ConvocatoriaId.Should().Be(convocatoriaId);
        dtoRegistro.AsignacionReemplazoId.Should().NotBeNull();

        // Confirmar en PostgreSQL real que ip_origen persistido es la IP normalizada de la conexión
        await using (var contextoVerificar = _fixture.CrearContexto())
        {
            var persistido = await new ConflictoInteresRepository(contextoVerificar)
                .ObtenerPorIdAsync(dtoRegistro.Id);
            persistido.Should().NotBeNull();
            persistido!.IpOrigen.Should().Be("203.0.113.7");
        }

        // Registrar también un conflicto de coordinador sobre la misma postulación
        using var clienteCoordinador = FabricaApiConflictosInteres.CrearClienteAutenticado(
            fabrica,
            coordinadorId,
            ["COORDINADOR_PROGRAMA"],
            ipRemota: "203.0.113.8");

        var respCoord = await clienteCoordinador.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes",
            new { motivoJustificado = "Parentesco familiar cercano con el candidato." });
        respCoord.StatusCode.Should().Be(HttpStatusCode.Created);

        // Consulta por postulación: evaluador A solo ve el suyo; coordinador ve ambos; ninguna expone ipOrigen
        var respConsultaEvaluador = await clienteEvaluador.GetAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes");
        respConsultaEvaluador.StatusCode.Should().Be(HttpStatusCode.OK);
        var jsonConsultaEval = await respConsultaEvaluador.Content.ReadAsStringAsync();
        jsonConsultaEval.Should().NotContain("ipOrigen");
        var listaEval = JsonSerializer.Deserialize<List<ConflictoInteresDto>>(jsonConsultaEval, _opcionesJson)!;
        listaEval.Should().ContainSingle(c => c.UsuarioDeclaranteId == evaluadorA);

        var respConsultaCoord = await clienteCoordinador.GetAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes");
        respConsultaCoord.StatusCode.Should().Be(HttpStatusCode.OK);
        var jsonConsultaCoord = await respConsultaCoord.Content.ReadAsStringAsync();
        jsonConsultaCoord.Should().NotContain("ipOrigen");
        var listaCoord = JsonSerializer.Deserialize<List<ConflictoInteresDto>>(jsonConsultaCoord, _opcionesJson)!;
        listaCoord.Should().HaveCount(2);

        // Listado paginado de alertas tampoco expone ipOrigen
        var respAlertas = await clienteCoordinador.GetAsync(
            $"/api/v1/conflictos-interes?convocatoriaId={convocatoriaId}&estadoSeguimiento=DELEGACION_PENDIENTE&pagina=1&tamano=10");
        respAlertas.StatusCode.Should().Be(HttpStatusCode.OK);
        var jsonAlertas = await respAlertas.Content.ReadAsStringAsync();
        jsonAlertas.Should().NotContain("ipOrigen");
        var pagina = JsonSerializer.Deserialize<PaginaDto<ConflictoInteresDto>>(jsonAlertas, _opcionesJson)!;
        pagina.Total.Should().Be(1);
        pagina.Items.Should().ContainSingle(c => c.UsuarioDeclaranteId == coordinadorId);

        // Delegación por DIRECCION tampoco expone ipOrigen y audita la IP del actor (no la del declarante)
        var conflictoCoordId = pagina.Items[0].Id;
        var delegadoId = Guid.CreateVersion7();
        var direccionId = Guid.CreateVersion7();
        using var clienteDireccion = FabricaApiConflictosInteres.CrearClienteAutenticado(
            fabrica,
            direccionId,
            ["DIRECCION"],
            ipRemota: "::ffff:203.0.113.42");

        var respDelegacion = await clienteDireccion.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes/{conflictoCoordId}/delegacion",
            new { usuarioDelegadoId = delegadoId, tipoDelegado = "DIRECCION" });
        respDelegacion.StatusCode.Should().Be(HttpStatusCode.OK);
        var jsonDelegacion = await respDelegacion.Content.ReadAsStringAsync();
        jsonDelegacion.Should().NotContain("ipOrigen");
        jsonDelegacion.Should().NotContain("203.0.113.42");
        var dtoDelegado = JsonSerializer.Deserialize<ConflictoInteresDto>(jsonDelegacion, _opcionesJson)!;
        dtoDelegado.EstadoSeguimiento.Should().Be("DELEGADO");
        dtoDelegado.UsuarioReemplazoDelegadoId.Should().Be(delegadoId);
        dtoDelegado.TipoDelegado.Should().Be("DIRECCION");

        publicadorAuditoria.EventosDelegacion.Should().ContainSingle();
        var eventoDelegacion = publicadorAuditoria.EventosDelegacion[0];
        eventoDelegacion.UsuarioActorId.Should().Be(direccionId);
        eventoDelegacion.IpOrigen.Should().Be("203.0.113.42");

        await using (var contextoInmutabilidad = _fixture.CrearContexto())
        {
            var conflictoCoordPersistido = await new ConflictoInteresRepository(contextoInmutabilidad)
                .ObtenerPorIdAsync(conflictoCoordId);
            conflictoCoordPersistido!.IpOrigen.Should().Be("203.0.113.8");
        }
    }

    [Fact]
    public async Task Debe_RetornarCodigosHttpYProblemDetailsExactos_ParaErrores400_403_404_409_422()
    {
        var ahora = new DateTimeOffset(2026, 11, 29, 16, 0, 0, TimeSpan.Zero);
        var convocatoriaId = Guid.CreateVersion7();
        var postulacionId = Guid.CreateVersion7();
        var postulacionInexistenteId = Guid.CreateVersion7();
        var coordinadorId = Guid.CreateVersion7();
        var evaluadorA = Guid.CreateVersion7();
        var evaluadorSinAsignacion = Guid.CreateVersion7();

        await SembrarComiteYAsignacionesAsync(
            convocatoriaId,
            postulacionId,
            coordinadorId,
            [evaluadorA, evaluadorSinAsignacion],
            [evaluadorA],
            ahora);

        using var fabrica = FabricaApiConflictosInteres.Crear(
            _fabricaBase,
            _fixture,
            new ProveedorTiempoFijo(ahora.AddMinutes(10)));

        // 400 VALIDACION_FALLIDA: motivo ausente ({}), vacío (""), solo espacios ("   "), corto y tamano = 101
        using var clienteCoord = FabricaApiConflictosInteres.CrearClienteAutenticado(
            fabrica,
            coordinadorId,
            ["COORDINADOR_PROGRAMA"]);

        var respMotivoAusente = await clienteCoord.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes",
            new { });
        respMotivoAusente.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        await VerificarCodigoErrorAsync(respMotivoAusente, "VALIDACION_FALLIDA");

        var respMotivoVacio = await clienteCoord.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes",
            new { motivoJustificado = string.Empty });
        respMotivoVacio.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        await VerificarCodigoErrorAsync(respMotivoVacio, "VALIDACION_FALLIDA");

        var respMotivoEspacios = await clienteCoord.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes",
            new { motivoJustificado = "   " });
        respMotivoEspacios.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        await VerificarCodigoErrorAsync(respMotivoEspacios, "VALIDACION_FALLIDA");

        var respMotivoCorto = await clienteCoord.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes",
            new { motivoJustificado = "   corto   " });
        respMotivoCorto.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        await VerificarCodigoErrorAsync(respMotivoCorto, "VALIDACION_FALLIDA");

        var respTamanoInvalido = await clienteCoord.GetAsync("/api/v1/conflictos-interes?tamano=101");
        respTamanoInvalido.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        await VerificarCodigoErrorAsync(respTamanoInvalido, "VALIDACION_FALLIDA");

        // 403 ROL_DECLARANTE_NO_AUTORIZADO: MIEMBRO_COMITE intenta declarar como COORDINADOR
        using var clienteEvalA = FabricaApiConflictosInteres.CrearClienteAutenticado(
            fabrica,
            evaluadorA,
            ["MIEMBRO_COMITE"]);

        var respRolNoAutorizado = await clienteEvalA.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes",
            new { motivoJustificado = "Motivo válido pero con rol no poseído.", rolDeclarante = "COORDINADOR" });
        respRolNoAutorizado.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await VerificarCodigoErrorAsync(respRolNoAutorizado, "ROL_DECLARANTE_NO_AUTORIZADO");

        // 422 ROL_DECLARANTE_REQUERIDO: usuario con ambos roles sin especificar rolDeclarante
        using var clienteAmbosRoles = FabricaApiConflictosInteres.CrearClienteAutenticado(
            fabrica,
            Guid.CreateVersion7(),
            ["MIEMBRO_COMITE", "COORDINADOR_PROGRAMA"]);

        var respRolRequerido = await clienteAmbosRoles.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes",
            new { motivoJustificado = "Motivo válido sin indicar el rol declarante." });
        respRolRequerido.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await VerificarCodigoErrorAsync(respRolRequerido, "ROL_DECLARANTE_REQUERIDO");

        // 404 POSTULACION_SIN_CONTEXTO_EVALUACION
        var respSinContexto = await clienteCoord.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionInexistenteId}/conflictos-interes",
            new { motivoJustificado = "Postulación desconocida sin contexto local." });
        respSinContexto.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await VerificarCodigoErrorAsync(respSinContexto, "POSTULACION_SIN_CONTEXTO_EVALUACION");

        // 422 EVALUADOR_SIN_ASIGNACION_VIGENTE
        using var clienteSinAsig = FabricaApiConflictosInteres.CrearClienteAutenticado(
            fabrica,
            evaluadorSinAsignacion,
            ["MIEMBRO_COMITE"]);

        var respSinAsig = await clienteSinAsig.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes",
            new { motivoJustificado = "Intento de declarar sin asignación vigente." });
        respSinAsig.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await VerificarCodigoErrorAsync(respSinAsig, "EVALUADOR_SIN_ASIGNACION_VIGENTE");

        // 409 CONFLICTO_INTERES_YA_DECLARADO
        var respPrimero = await clienteCoord.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes",
            new { motivoJustificado = "Declaración válida inicial del coordinador." });
        respPrimero.StatusCode.Should().Be(HttpStatusCode.Created);

        var respDuplicado = await clienteCoord.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes",
            new { motivoJustificado = "Segunda declaración duplicada sobre la misma postulación." });
        respDuplicado.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await VerificarCodigoErrorAsync(respDuplicado, "CONFLICTO_INTERES_YA_DECLARADO");

        // 404 CONFLICTO_INTERES_NO_ENCONTRADO en delegación
        using var clienteDireccion = FabricaApiConflictosInteres.CrearClienteAutenticado(
            fabrica,
            Guid.CreateVersion7(),
            ["DIRECCION"]);

        var respNoEncontrado = await clienteDireccion.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes/{Guid.CreateVersion7()}/delegacion",
            new { usuarioDelegadoId = Guid.CreateVersion7(), tipoDelegado = "DIRECCION" });
        respNoEncontrado.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await VerificarCodigoErrorAsync(respNoEncontrado, "CONFLICTO_INTERES_NO_ENCONTRADO");
    }

    private async Task SembrarComiteYAsignacionesAsync(
        Guid convocatoriaId,
        Guid postulacionId,
        Guid coordinadorId,
        Guid[] usuariosMiembros,
        Guid[] usuariosAsignados,
        DateTimeOffset ahora)
    {
        var comite = ComiteEvaluador.Crear(
            Guid.CreateVersion7(),
            convocatoriaId,
            "Comité HTTP Conflictos",
            usuariosMiembros[0],
            ahora.AddHours(-2),
            coordinadorId);

        for (var i = 1; i < usuariosMiembros.Length; i++)
        {
            comite.AgregarMiembro(usuariosMiembros[i], TipoEvaluador.Interno, ahora.AddHours(-1), coordinadorId);
        }

        await using var contexto = _fixture.CrearContexto();
        contexto.ComitesEvaluadores.Add(comite);

        foreach (var usuarioEval in usuariosAsignados)
        {
            var miembro = comite.Miembros.Single(m => m.UsuarioEvaluadorId == usuarioEval);
            contexto.AsignacionesEvaluacion.Add(AsignacionEvaluacion.Crear(
                comite,
                miembro.Id,
                postulacionId,
                ahora.AddMinutes(-30),
                ahora.AddDays(5),
                coordinadorId));
        }

        await contexto.GuardarCambiosAsync();
    }

    private static async Task VerificarCodigoErrorAsync(HttpResponseMessage respuesta, string codigoEsperado)
    {
        using var documento = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        documento.RootElement.GetProperty("codigo").GetString().Should().Be(codigoEsperado);
    }

    private static readonly JsonSerializerOptions _opcionesJson = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private sealed class ProveedorTiempoFijo(DateTimeOffset instanteUtc) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => instanteUtc;
    }

    private sealed class PublicadorAuditoriaEnMemoria : IPublicadorAuditoria
    {
        public List<EventoConflictoInteresRegistrado> EventosRegistro { get; } = [];

        public List<EventoDelegadoConflictoAsignado> EventosDelegacion { get; } = [];

        public Task PublicarConflictoInteresRegistradoAsync(
            EventoConflictoInteresRegistrado evento,
            CancellationToken cancellationToken = default)
        {
            EventosRegistro.Add(evento);
            return Task.CompletedTask;
        }

        public Task PublicarDelegadoConflictoAsignadoAsync(
            EventoDelegadoConflictoAsignado evento,
            CancellationToken cancellationToken = default)
        {
            EventosDelegacion.Add(evento);
            return Task.CompletedTask;
        }

        public Task PublicarPostulacionRecibidaAsync(
            EventoAuditoriaPostulacionRecibida evento,
            CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }
}
