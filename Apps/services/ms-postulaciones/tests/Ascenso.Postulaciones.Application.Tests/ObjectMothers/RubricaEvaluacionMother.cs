using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Rubricas.Agregados;

namespace Ascenso.Postulaciones.Application.Tests.ObjectMothers;

/// <summary>
/// Object Mother para fabricar instancias frescas de <see cref="RubricaEvaluacion"/> en pruebas de Aplicación.
/// </summary>
public static class RubricaEvaluacionMother
{
    public const string NombrePorDefecto = "Rúbrica Excelencia Académica 2026";

    public static readonly DateTimeOffset FechaBase =
        new(2026, 11, 20, 10, 0, 0, TimeSpan.Zero);

    public static readonly DateTimeOffset FechaBloqueoPorDefecto =
        new(2026, 11, 21, 16, 0, 0, TimeSpan.Zero);

    public static RubricaEvaluacion EnBorradorSinCriterios(
        Guid? programaBecaId = null,
        Guid? convocatoriaId = null,
        string nombre = NombrePorDefecto)
        => RubricaEvaluacion.Crear(
            programaBecaId ?? UuidV7.Nuevo(),
            convocatoriaId ?? UuidV7.Nuevo(),
            nombre,
            FechaBase,
            UuidV7.Nuevo());

    public static RubricaEvaluacion EnBorradorConPesosIncompletos(
        Guid? programaBecaId = null,
        Guid? convocatoriaId = null,
        string nombre = NombrePorDefecto)
    {
        var autor = UuidV7.Nuevo();
        var rubrica = RubricaEvaluacion.Crear(
            programaBecaId ?? UuidV7.Nuevo(),
            convocatoriaId ?? UuidV7.Nuevo(),
            nombre,
            FechaBase,
            autor);

        rubrica.AgregarCriterio(
            "Mérito Académico",
            "Promedio ponderado y trayectoria académica.",
            60.00m,
            0.00m,
            100.00m,
            FechaBase.AddMinutes(5),
            autor);

        return rubrica;
    }

    public static RubricaEvaluacion EnBorrador(
        Guid? programaBecaId = null,
        Guid? convocatoriaId = null,
        string nombre = NombrePorDefecto)
    {
        var autor = UuidV7.Nuevo();
        var rubrica = RubricaEvaluacion.Crear(
            programaBecaId ?? UuidV7.Nuevo(),
            convocatoriaId ?? UuidV7.Nuevo(),
            nombre,
            FechaBase,
            autor);

        rubrica.AgregarCriterio(
            "Mérito Académico",
            "Promedio ponderado y trayectoria académica.",
            60.00m,
            0.00m,
            100.00m,
            FechaBase.AddMinutes(5),
            autor);

        rubrica.AgregarCriterio(
            "Necesidad Socioeconómica",
            "Evaluación socioeconómica del núcleo familiar.",
            40.00m,
            0.00m,
            50.00m,
            FechaBase.AddMinutes(10),
            autor);

        return rubrica;
    }

    public static RubricaEvaluacion Publicada(
        Guid? programaBecaId = null,
        Guid? convocatoriaId = null,
        string nombre = NombrePorDefecto)
    {
        var rubrica = EnBorrador(programaBecaId, convocatoriaId, nombre);
        rubrica.Publicar(FechaBase.AddMinutes(20), rubrica.UsuarioCreacionId);
        return rubrica;
    }

    public static RubricaEvaluacion Bloqueada(
        MotivoBloqueoRubrica motivo = MotivoBloqueoRubrica.InicioEvaluacion,
        Guid? programaBecaId = null,
        Guid? convocatoriaId = null,
        string nombre = NombrePorDefecto,
        DateTimeOffset? fechaBloqueo = null)
    {
        var rubrica = Publicada(programaBecaId, convocatoriaId, nombre);
        rubrica.Bloquear(motivo, fechaBloqueo ?? FechaBloqueoPorDefecto, UsuarioSistema.Id);
        return rubrica;
    }

    public static RubricaEvaluacion ClonadaDesdePublicada(
        Guid? convocatoriaDestinoId = null,
        Guid? programaBecaDestinoId = null,
        string? nombrePersonalizado = null)
    {
        var origen = Publicada();
        return origen.Clonar(
            convocatoriaDestinoId ?? UuidV7.Nuevo(),
            programaBecaDestinoId,
            nombrePersonalizado,
            FechaBase.AddDays(1),
            UuidV7.Nuevo());
    }
}
