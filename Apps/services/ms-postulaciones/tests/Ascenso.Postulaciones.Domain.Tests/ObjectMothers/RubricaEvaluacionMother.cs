using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Rubricas.Agregados;

namespace Ascenso.Postulaciones.Domain.Tests.ObjectMothers;

/// <summary>
/// Object Mother para fabricar instancias frescas de <see cref="RubricaEvaluacion"/> en estados clave de negocio.
/// </summary>
public static class RubricaEvaluacionMother
{
    public const string NombrePorDefecto = "Rúbrica Excelencia Académica 2026";

    public static readonly DateTimeOffset FechaBase =
        new(2026, 11, 20, 10, 0, 0, TimeSpan.Zero);

    public static readonly DateTimeOffset FechaBloqueoPorDefecto =
        new(2026, 11, 22, 14, 30, 0, TimeSpan.Zero);

    public static readonly DateTimeOffset FechaClonacionPorDefecto =
        new(2026, 11, 29, 15, 0, 0, TimeSpan.Zero);

    public static RubricaEvaluacion EnBorradorSinCriterios(
        Guid? programaBecaId = null,
        Guid? convocatoriaId = null,
        string nombre = NombrePorDefecto,
        DateTimeOffset? fechaCreacion = null,
        Guid? usuarioCreacionId = null)
        => EnBorrador(
            programaBecaId,
            convocatoriaId,
            nombre,
            conCriteriosCompletos: false,
            fechaCreacion: fechaCreacion,
            usuarioCreacionId: usuarioCreacionId);

    public static RubricaEvaluacion EnBorradorConPesos(
        params decimal[] pesos)
    {
        var autor = UuidV7.Nuevo();
        var rubrica = EnBorradorSinCriterios(usuarioCreacionId: autor);

        for (var i = 0; i < pesos.Length; i++)
        {
            rubrica.AgregarCriterio(
                $"Criterio {i + 1}",
                $"Descripción del criterio {i + 1}.",
                pesos[i],
                0.00m,
                100.00m,
                FechaBase.AddMinutes(i + 1),
                autor);
        }

        return rubrica;
    }

    public static RubricaEvaluacion EnBorrador(
        Guid? programaBecaId = null,
        Guid? convocatoriaId = null,
        string nombre = NombrePorDefecto,
        bool conCriteriosCompletos = true,
        DateTimeOffset? fechaCreacion = null,
        Guid? usuarioCreacionId = null)
    {
        var fecha = fechaCreacion ?? FechaBase;
        var autor = usuarioCreacionId ?? UuidV7.Nuevo();

        var rubrica = RubricaEvaluacion.Crear(
            programaBecaId ?? UuidV7.Nuevo(),
            convocatoriaId ?? UuidV7.Nuevo(),
            nombre,
            fecha,
            autor);

        if (conCriteriosCompletos)
        {
            rubrica.AgregarCriterio(
                "Mérito Académico",
                "Promedio ponderado y trayectoria académica del postulante.",
                60.00m,
                0.00m,
                100.00m,
                fecha.AddMinutes(5),
                autor);

            rubrica.AgregarCriterio(
                "Necesidad Socioeconómica",
                "Situación socioeconómica verificada del núcleo familiar.",
                40.00m,
                0.00m,
                50.00m,
                fecha.AddMinutes(10),
                autor);
        }

        return rubrica;
    }

    public static RubricaEvaluacion Publicada(
        Guid? programaBecaId = null,
        Guid? convocatoriaId = null,
        string nombre = NombrePorDefecto,
        DateTimeOffset? fechaCreacion = null,
        Guid? usuarioCreacionId = null)
    {
        var fecha = fechaCreacion ?? FechaBase;
        var autor = usuarioCreacionId ?? UuidV7.Nuevo();

        var rubrica = EnBorrador(
            programaBecaId,
            convocatoriaId,
            nombre,
            conCriteriosCompletos: true,
            fechaCreacion: fecha,
            usuarioCreacionId: autor);

        rubrica.Publicar(fecha.AddMinutes(20), autor);

        return rubrica;
    }

    public static RubricaEvaluacion PublicadaConHuecoDeOrden(
        Guid? programaBecaId = null,
        Guid? convocatoriaId = null,
        string nombre = NombrePorDefecto,
        DateTimeOffset? fechaCreacion = null,
        Guid? usuarioCreacionId = null)
    {
        var fecha = fechaCreacion ?? FechaBase;
        var autor = usuarioCreacionId ?? UuidV7.Nuevo();

        var rubrica = EnBorradorSinCriterios(
            programaBecaId,
            convocatoriaId,
            nombre,
            fechaCreacion: fecha,
            usuarioCreacionId: autor);

        rubrica.AgregarCriterio(
            "Mérito Académico",
            "Evaluación del historial académico.",
            55.00m,
            0.00m,
            100.00m,
            fecha.AddMinutes(5),
            autor);

        var criterioIntermedio = rubrica.AgregarCriterio(
            "Criterio Temporal",
            "Criterio que será eliminado antes de publicar.",
            15.00m,
            0.00m,
            20.00m,
            fecha.AddMinutes(10),
            autor);

        rubrica.AgregarCriterio(
            "Impacto Comunitario",
            "Participación en proyectos sociales y liderazgo.",
            45.00m,
            0.00m,
            50.00m,
            fecha.AddMinutes(15),
            autor);

        rubrica.EliminarCriterio(criterioIntermedio.Id, fecha.AddMinutes(20), autor);
        rubrica.Publicar(fecha.AddMinutes(25), autor);

        return rubrica;
    }

    public static RubricaEvaluacion Bloqueada(
        MotivoBloqueoRubrica motivo = MotivoBloqueoRubrica.InicioEvaluacion,
        Guid? programaBecaId = null,
        Guid? convocatoriaId = null,
        string nombre = NombrePorDefecto,
        DateTimeOffset? fechaCreacion = null,
        DateTimeOffset? fechaBloqueo = null,
        Guid? usuarioCreacionId = null)
    {
        var fecha = fechaCreacion ?? FechaBase;
        var autor = usuarioCreacionId ?? UuidV7.Nuevo();

        var rubrica = Publicada(
            programaBecaId,
            convocatoriaId,
            nombre,
            fechaCreacion: fecha,
            usuarioCreacionId: autor);

        rubrica.Bloquear(motivo, fechaBloqueo ?? FechaBloqueoPorDefecto, UsuarioSistema.Id);

        return rubrica;
    }

    public static (RubricaEvaluacion Origen, RubricaEvaluacion Clon) ClonDesdePublicada(
        Guid? convocatoriaDestinoId = null,
        Guid? programaBecaDestinoId = null,
        string? nombrePersonalizado = null,
        DateTimeOffset? fechaClonacion = null,
        Guid? usuarioClonacionId = null)
    {
        var origen = Publicada();
        var clon = origen.Clonar(
            convocatoriaDestinoId ?? UuidV7.Nuevo(),
            programaBecaDestinoId,
            nombrePersonalizado,
            fechaClonacion ?? FechaClonacionPorDefecto,
            usuarioClonacionId ?? UuidV7.Nuevo());

        return (origen, clon);
    }

    public static RubricaEvaluacion EnEstadoInmutable(EstadoRubrica estado)
        => estado switch
        {
            EstadoRubrica.Publicada => Publicada(),
            EstadoRubrica.Bloqueada => Bloqueada(),
            _ => throw new ArgumentOutOfRangeException(nameof(estado), estado, "El estado indicado no es inmutable.")
        };
}
