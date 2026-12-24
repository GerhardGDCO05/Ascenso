using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Identidad.Agregados;
using Ascenso.Plataforma.Domain.Identidad.Entidades;
using Ascenso.Plataforma.Domain.Identidad.Enums;
using Ascenso.Plataforma.Domain.Rbac.Servicios;
using Ascenso.Plataforma.Infrastructure.Adapters.Mensajeria.Contratos.Becas;
using Ascenso.Plataforma.Infrastructure.Persistence;
using Ascenso.Plataforma.Infrastructure.Persistence.Repositorios;
using Ascenso.Plataforma.Infrastructure.Persistence.Semilla;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Plataforma.IntegrationTests.RF_EventosAcademicosBecas.ObjectMothers;

/// <summary>
/// Object Mother determinista para sobres de integración y semillas de usuarios/roles en pruebas con PostgreSQL real.
/// </summary>
public static class EventosAcademicosIntegracionMother
{
    public static readonly DateTimeOffset FechaBaseUtc = new(2026, 12, 20, 16, 0, 0, TimeSpan.Zero);
    public static readonly DateOnly FechaLimiteDefecto = new(2026, 12, 28);

    public static async Task<(Guid Coord1Sub, string Coord1Email, Guid Coord2Id, string Coord2Email, Guid CoordInactivoSub)>
        SembrarCoordinadoresEnProgramaAsync(
            PlataformaDbContext dbContext,
            Guid programaBecaId,
            Guid? otroProgramaBecaId = null)
    {
        await InicializadorSemillaRbac.SembrarAsync(dbContext);

        var rolCoordinador = await dbContext.Roles
            .Include(r => r.Permisos)
            .FirstAsync(r => r.Codigo == CatalogoRbacSistema.RolCoordinadorPrograma);

        var rolComite = await dbContext.Roles
            .Include(r => r.Permisos)
            .FirstAsync(r => r.Codigo == CatalogoRbacSistema.RolMiembroComite);

        var coord1Sub = Guid.CreateVersion7();
        var coord1Email = $"coord1.{Guid.NewGuid():N}@ascenso.edu";
        var coord2Id = Guid.CreateVersion7();
        var coord2Email = $"coord2.{Guid.NewGuid():N}@ascenso.edu";
        var coordInactivoSub = Guid.CreateVersion7();

        var persona1 = Persona.Crear(Guid.CreateVersion7(), "Clara", "Rojas", coord1Email, null, null, null, FechaBaseUtc, UsuarioSistema.Id);
        var usuario1 = Usuario.RegistrarInterno(
            Guid.CreateVersion7(),
            persona1,
            TipoUsuario.Interno,
            solicitar2FA: false,
            [new SolicitudAsignacionRol(rolCoordinador, [programaBecaId])],
            [],
            UsuarioSistema.Id,
            FechaBaseUtc);
        usuario1.VincularKeycloakSubject(coord1Sub.ToString("D"));
        usuario1.Activar(UsuarioSistema.Id, FechaBaseUtc);

        // Segundo coordinador activo sin KeycloakSubjectId para verificar respaldo por Usuario.Id
        var persona2 = Persona.Crear(Guid.CreateVersion7(), "Diego", "Méndez", coord2Email, null, null, null, FechaBaseUtc, UsuarioSistema.Id);
        var usuario2 = Usuario.RegistrarInterno(
            coord2Id,
            persona2,
            TipoUsuario.Interno,
            solicitar2FA: false,
            [new SolicitudAsignacionRol(rolCoordinador, [programaBecaId])],
            [],
            UsuarioSistema.Id,
            FechaBaseUtc);
        usuario2.Activar(UsuarioSistema.Id, FechaBaseUtc);

        // Coordinador inactivo del mismo programa (debe ser excluido)
        var personaInactiva = Persona.Crear(
            Guid.CreateVersion7(),
            "Marta",
            "Silva",
            $"inact.{Guid.NewGuid():N}@ascenso.edu",
            null,
            null,
            null,
            FechaBaseUtc,
            UsuarioSistema.Id);
        var usuarioInactivo = Usuario.RegistrarInterno(
            Guid.CreateVersion7(),
            personaInactiva,
            TipoUsuario.Interno,
            solicitar2FA: false,
            [new SolicitudAsignacionRol(rolCoordinador, [programaBecaId])],
            [],
            UsuarioSistema.Id,
            FechaBaseUtc);
        usuarioInactivo.VincularKeycloakSubject(coordInactivoSub.ToString("D"));
        usuarioInactivo.Desactivar(UsuarioSistema.Id, "Baja temporal", FechaBaseUtc);

        // Miembro de comité activo del mismo programa (rol distinto, debe ser excluido)
        var personaComite = Persona.Crear(
            Guid.CreateVersion7(),
            "Nora",
            "Vega",
            $"comite.{Guid.NewGuid():N}@ascenso.edu",
            null,
            null,
            null,
            FechaBaseUtc,
            UsuarioSistema.Id);
        var usuarioComite = Usuario.RegistrarInterno(
            Guid.CreateVersion7(),
            personaComite,
            TipoUsuario.Interno,
            solicitar2FA: false,
            [new SolicitudAsignacionRol(rolComite, [programaBecaId])],
            [],
            UsuarioSistema.Id,
            FechaBaseUtc);
        usuarioComite.Activar(UsuarioSistema.Id, FechaBaseUtc);

        var usuarioRepo = new UsuarioRepository(dbContext);
        await usuarioRepo.AgregarAsync(usuario1);
        await usuarioRepo.AgregarAsync(usuario2);
        await usuarioRepo.AgregarAsync(usuarioInactivo);
        await usuarioRepo.AgregarAsync(usuarioComite);

        if (otroProgramaBecaId.HasValue)
        {
            var personaOtro = Persona.Crear(
                Guid.CreateVersion7(),
                "Pedro",
                "León",
                $"otro.{Guid.NewGuid():N}@ascenso.edu",
                null,
                null,
                null,
                FechaBaseUtc,
                UsuarioSistema.Id);
            var usuarioOtro = Usuario.RegistrarInterno(
                Guid.CreateVersion7(),
                personaOtro,
                TipoUsuario.Interno,
                solicitar2FA: false,
                [new SolicitudAsignacionRol(rolCoordinador, [otroProgramaBecaId.Value])],
                [],
                UsuarioSistema.Id,
                FechaBaseUtc);
            usuarioOtro.Activar(UsuarioSistema.Id, FechaBaseUtc);
            await usuarioRepo.AgregarAsync(usuarioOtro);
        }

        await dbContext.GuardarCambiosAsync();

        return (coord1Sub, coord1Email, coord2Id, coord2Email, coordInactivoSub);
    }

    public static ReporteAcademicoEntregadoMensaje CrearMensajeReporteEntregado(
        Guid eventId,
        Guid correlationId,
        Guid reporteAcademicoId,
        Guid becaId,
        Guid periodoAcademicoId,
        Guid? postulanteEstudianteId = null)
        => new()
        {
            EventId = eventId,
            OccurredAt = FechaBaseUtc,
            CorrelationId = correlationId,
            Producer = "ms-bec",
            AggregateId = becaId,
            AggregateVersion = 1,
            Payload = new ReporteAcademicoEntregadoPayload(
                reporteAcademicoId,
                becaId,
                periodoAcademicoId,
                FechaLimiteDefecto,
                EntregaTardia: false,
                postulanteEstudianteId)
        };

    public static AlertaReporteAcademicoTardioMensaje CrearMensajeAlertaTardia(
        Guid eventId,
        Guid correlationId,
        Guid reporteAcademicoId,
        Guid becaId,
        Guid programaBecaId,
        Guid periodoAcademicoId)
        => new()
        {
            EventId = eventId,
            OccurredAt = FechaBaseUtc,
            CorrelationId = correlationId,
            Producer = "ms-bec",
            AggregateId = becaId,
            AggregateVersion = 1,
            Payload = new AlertaReporteAcademicoTardioPayload(
                reporteAcademicoId,
                becaId,
                programaBecaId,
                periodoAcademicoId,
                FechaLimiteDefecto)
        };

    public static EvaluacionPermanenciaRegistradaMensaje CrearMensajeEvaluacion(
        Guid eventId,
        Guid correlationId,
        Guid evaluacionId,
        Guid reporteAcademicoId,
        Guid becaId,
        bool cumpleCondiciones,
        string? consecuenciaRecomendada,
        Guid? programaBecaId = null)
        => new()
        {
            EventId = eventId,
            OccurredAt = FechaBaseUtc,
            CorrelationId = correlationId,
            Producer = "ms-bec",
            AggregateId = becaId,
            AggregateVersion = 1,
            Payload = new EvaluacionPermanenciaRegistradaPayload(
                evaluacionId,
                reporteAcademicoId,
                becaId,
                cumpleCondiciones,
                consecuenciaRecomendada,
                programaBecaId)
        };

    public static ConsecuenciaPermanenciaAplicadaMensaje CrearMensajeConsecuencia(
        Guid eventId,
        Guid correlationId,
        Guid evaluacionId,
        Guid reporteAcademicoId,
        Guid becaId,
        string consecuenciaAplicada,
        Guid? postulanteEstudianteId = null)
        => new()
        {
            EventId = eventId,
            OccurredAt = FechaBaseUtc,
            CorrelationId = correlationId,
            Producer = "ms-bec",
            AggregateId = becaId,
            AggregateVersion = 1,
            Payload = new ConsecuenciaPermanenciaAplicadaPayload(
                evaluacionId,
                reporteAcademicoId,
                becaId,
                consecuenciaAplicada,
                postulanteEstudianteId)
        };
}
