using System.Reflection;
using Ascenso.Postulaciones.Domain.Comites.Agregados;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;

namespace Ascenso.Postulaciones.Domain.Tests.ObjectMothers;

/// <summary>
/// Object Mother para crear instancias frescas de <see cref="ComiteEvaluador"/> en estados válidos de negocio.
/// </summary>
public static class ComiteEvaluadorMother
{
    public static readonly DateTimeOffset FechaBasePorDefecto =
        new(2026, 11, 20, 10, 0, 0, TimeSpan.Zero);

    public static ComiteEvaluador ActivoConMiembros(
        Guid? convocatoriaId = null,
        Guid? programaBecaId = null,
        Guid? jefaturaUsuarioId = null,
        Guid? coordinadorId = null,
        DateTimeOffset? fechaConformacion = null,
        params Guid[] evaluadoresAdicionalesIds)
    {
        var fecha = fechaConformacion ?? FechaBasePorDefecto;
        var creador = coordinadorId ?? UuidV7.Nuevo();
        var jefatura = jefaturaUsuarioId ?? UuidV7.Nuevo();

        var comite = ComiteEvaluador.Crear(
            programaBecaId ?? UuidV7.Nuevo(),
            convocatoriaId ?? UuidV7.Nuevo(),
            "Comité Evaluador Excelencia 2026",
            jefatura,
            fecha,
            creador);

        for (var indice = 0; indice < evaluadoresAdicionalesIds.Length; indice++)
        {
            comite.AgregarMiembro(
                evaluadoresAdicionalesIds[indice],
                TipoEvaluador.Externo,
                fecha.AddMinutes(indice + 1),
                creador);
        }

        return comite;
    }

    public static ComiteEvaluador Inactivo(
        Guid? convocatoriaId = null,
        Guid? jefaturaUsuarioId = null,
        params Guid[] evaluadoresAdicionalesIds)
    {
        var comite = ActivoConMiembros(
            convocatoriaId: convocatoriaId,
            jefaturaUsuarioId: jefaturaUsuarioId,
            evaluadoresAdicionalesIds: evaluadoresAdicionalesIds);

        var propiedad = typeof(ComiteEvaluador)
            .GetProperty(nameof(ComiteEvaluador.Activo), BindingFlags.Instance | BindingFlags.Public)!;
        propiedad.SetValue(comite, false);

        return comite;
    }
}
