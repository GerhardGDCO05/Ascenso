using Ascenso.Postulaciones.Domain.Borradores.Agregados;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using Ascenso.Postulaciones.Domain.Postulaciones.Agregados;
using Ascenso.Postulaciones.Domain.Postulantes.Agregados;
using Ascenso.Postulaciones.Domain.Postulantes.ObjetosValor;
using Ascenso.Postulaciones.Infrastructure.Persistence;

namespace Ascenso.Postulaciones.IntegrationTests.Compartido;

/// <summary>
/// Helper reutilizable para crear y sembrar una cadena íntegra
/// <see cref="Postulante"/> → <see cref="BorradorPostulacion"/> → <see cref="Postulacion"/>
/// en PostgreSQL (respetando las FKs <c>ON DELETE RESTRICT</c> y sin reflexión) o en memoria.
/// </summary>
public static class SemillaPostulacionEvaluacionHelper
{
    public static readonly DateTimeOffset FechaBasePorDefecto =
        new(2026, 11, 20, 9, 0, 0, TimeSpan.Zero);

    private static readonly string _hashSha256Valido = new('b', 64);

    public static Postulacion CrearEnMemoria(
        Guid convocatoriaId,
        Guid? programaBecaId = null,
        EstadoPostulacion estado = EstadoPostulacion.EnEvaluacion,
        DateTimeOffset? fechaEnvio = null)
    {
        var (_, _, postulacion) = ConstruirCadena(
            convocatoriaId,
            programaBecaId ?? UuidV7.Nuevo(),
            estado,
            fechaEnvio ?? FechaBasePorDefecto);

        return postulacion;
    }

    public static async Task<Postulacion> SembrarAsync(
        PostulacionesDbContext contexto,
        Guid convocatoriaId,
        Guid? programaBecaId = null,
        EstadoPostulacion estado = EstadoPostulacion.EnEvaluacion,
        DateTimeOffset? fechaEnvio = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(contexto);

        var (postulante, borrador, postulacion) = ConstruirCadena(
            convocatoriaId,
            programaBecaId ?? UuidV7.Nuevo(),
            estado,
            fechaEnvio ?? FechaBasePorDefecto);

        contexto.Postulantes.Add(postulante);
        contexto.BorradoresPostulacion.Add(borrador);
        contexto.Postulaciones.Add(postulacion);
        await contexto.GuardarCambiosAsync(cancellationToken);

        return postulacion;
    }

    private static (Postulante Postulante, BorradorPostulacion Borrador, Postulacion Postulacion) ConstruirCadena(
        Guid convocatoriaId,
        Guid programaBecaId,
        EstadoPostulacion estado,
        DateTimeOffset fechaEnvio)
    {
        var usuarioPostulanteId = UuidV7.Nuevo();
        var actorId = UuidV7.Nuevo();
        var periodoAcademicoId = UuidV7.Nuevo();
        var documentoRequeridoId = UuidV7.Nuevo();
        var sufijo = usuarioPostulanteId.ToString("N")[..12].ToUpperInvariant();
        var numeroDocumentoNumerico = ((uint)usuarioPostulanteId.GetHashCode() % 900_000_000u + 100_000_000u)
            .ToString(System.Globalization.CultureInfo.InvariantCulture);

        var postulante = Postulante.Crear(
            personaId: null,
            usuarioId: usuarioPostulanteId,
            numeroDocumentoIdentidad: $"V-{numeroDocumentoNumerico}",
            nombres: "Postulante",
            apellidos: "Evaluacion",
            datosContacto: new DatosContacto(
                $"postulante.{sufijo.ToLowerInvariant()}@ascenso.test",
                "+584141234567"),
            universidadAliadaId: UuidV7.Nuevo(),
            carreraId: UuidV7.Nuevo(),
            periodoActualId: periodoAcademicoId,
            condicionAcademica: CondicionAcademicaIngreso.Admitido,
            aceptaTratamientoDatos: true,
            fechaRegistro: fechaEnvio.AddHours(-1));

        var borrador = BorradorPostulacion.Crear(
            postulante.Id,
            convocatoriaId,
            programaBecaId,
            periodoAcademicoId,
            usuarioPostulanteId,
            fechaEnvio);

        borrador.RegistrarOReemplazarDocumento(
            documentoRequeridoId,
            "constancia-academica.pdf",
            "application/pdf",
            2048,
            $"borradores/{borrador.Id}/constancia-academica.pdf",
            _hashSha256Valido,
            usuarioPostulanteId,
            fechaEnvio);

        var requisitos = new[]
        {
            new DocumentoRequeridoConvocatoria(
                documentoRequeridoId,
                "CONSTANCIA_ACADEMICA",
                "Constancia académica",
                null,
                Obligatorio: true,
                ["application/pdf"],
                5)
        };

        var postulacion = Postulacion.CrearDesdeBorrador(
            borrador,
            requisitos,
            usuarioPostulanteId,
            fechaEnvio);
        borrador.MarcarComoEnviado(usuarioPostulanteId, fechaEnvio);

        switch (estado)
        {
            case EstadoPostulacion.Recibida:
                break;

            case EstadoPostulacion.EnVerificacion:
                postulacion.HabilitarVerificacionDocumental(
                    EstadoElegibilidadAutomatica.Aprobada,
                    actorId,
                    fechaEnvio.AddMinutes(1));
                break;

            case EstadoPostulacion.EnEvaluacion:
                postulacion.HabilitarVerificacionDocumental(
                    EstadoElegibilidadAutomatica.Aprobada,
                    actorId,
                    fechaEnvio.AddMinutes(1));
                postulacion.AprobarDocumento(
                    documentoRequeridoId,
                    actorId,
                    [documentoRequeridoId],
                    fechaEnvio.AddMinutes(2));
                break;

            case EstadoPostulacion.NoElegible:
                postulacion.HabilitarVerificacionDocumental(
                    EstadoElegibilidadAutomatica.Rechazada,
                    actorId,
                    fechaEnvio.AddMinutes(1));
                break;

            case EstadoPostulacion.Retirada:
                postulacion.RetirarVoluntariamente(
                    usuarioPostulanteId,
                    fechaEnvio.AddMinutes(1));
                break;

            default:
                throw new ArgumentOutOfRangeException(
                    nameof(estado),
                    estado,
                    "Estado de postulación no soportado por SemillaPostulacionEvaluacionHelper.");
        }

        return (postulante, borrador, postulacion);
    }
}
