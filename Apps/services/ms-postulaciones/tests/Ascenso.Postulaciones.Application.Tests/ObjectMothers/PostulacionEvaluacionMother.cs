using Ascenso.Postulaciones.Domain.Borradores.Agregados;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using Ascenso.Postulaciones.Domain.Postulaciones.Agregados;

namespace Ascenso.Postulaciones.Application.Tests.ObjectMothers;

/// <summary>
/// Object Mother para crear instancias frescas de <see cref="Postulacion"/> mediante
/// métodos públicos de dominio (sin reflexión) para pruebas de evaluación y asignaciones.
/// </summary>
public static class PostulacionEvaluacionMother
{
    public static readonly DateTimeOffset FechaBasePorDefecto =
        new(2026, 11, 20, 9, 0, 0, TimeSpan.Zero);

    private static readonly string _hashSha256Valido = new('a', 64);

    public static Postulacion EnEvaluacion(
        Guid? convocatoriaId = null,
        Guid? programaBecaId = null,
        DateTimeOffset? fechaEnvio = null)
        => EnEstado(EstadoPostulacion.EnEvaluacion, convocatoriaId, programaBecaId, fechaEnvio);

    public static Postulacion EnEstado(
        EstadoPostulacion estado,
        Guid? convocatoriaId = null,
        Guid? programaBecaId = null,
        DateTimeOffset? fechaEnvio = null)
    {
        var fecha = fechaEnvio ?? FechaBasePorDefecto;
        var postulanteId = UuidV7.Nuevo();
        var usuarioPostulanteId = UuidV7.Nuevo();
        var actorId = UuidV7.Nuevo();
        var convocatoria = convocatoriaId ?? UuidV7.Nuevo();
        var programa = programaBecaId ?? UuidV7.Nuevo();
        var periodoAcademicoId = UuidV7.Nuevo();
        var documentoRequeridoId = UuidV7.Nuevo();

        var borrador = BorradorPostulacion.Crear(
            postulanteId,
            convocatoria,
            programa,
            periodoAcademicoId,
            usuarioPostulanteId,
            fecha);

        borrador.RegistrarOReemplazarDocumento(
            documentoRequeridoId,
            "constancia-academica.pdf",
            "application/pdf",
            2048,
            $"borradores/{borrador.Id}/constancia-academica.pdf",
            _hashSha256Valido,
            usuarioPostulanteId,
            fecha);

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
            fecha);
        borrador.MarcarComoEnviado(usuarioPostulanteId, fecha);

        switch (estado)
        {
            case EstadoPostulacion.Recibida:
                return postulacion;

            case EstadoPostulacion.EnVerificacion:
                postulacion.HabilitarVerificacionDocumental(
                    EstadoElegibilidadAutomatica.Aprobada,
                    actorId,
                    fecha.AddMinutes(1));
                return postulacion;

            case EstadoPostulacion.EnEvaluacion:
                postulacion.HabilitarVerificacionDocumental(
                    EstadoElegibilidadAutomatica.Aprobada,
                    actorId,
                    fecha.AddMinutes(1));
                postulacion.AprobarDocumento(
                    documentoRequeridoId,
                    actorId,
                    [documentoRequeridoId],
                    fecha.AddMinutes(2));
                return postulacion;

            case EstadoPostulacion.NoElegible:
                postulacion.HabilitarVerificacionDocumental(
                    EstadoElegibilidadAutomatica.Rechazada,
                    actorId,
                    fecha.AddMinutes(1));
                return postulacion;

            case EstadoPostulacion.Retirada:
                postulacion.RetirarVoluntariamente(
                    usuarioPostulanteId,
                    fecha.AddMinutes(1));
                return postulacion;

            default:
                throw new ArgumentOutOfRangeException(
                    nameof(estado),
                    estado,
                    "Estado de postulación no soportado por PostulacionEvaluacionMother.");
        }
    }
}
