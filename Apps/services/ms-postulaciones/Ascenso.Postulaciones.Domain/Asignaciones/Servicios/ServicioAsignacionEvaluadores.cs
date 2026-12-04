using Ascenso.Postulaciones.Domain.Asignaciones.Agregados;
using Ascenso.Postulaciones.Domain.Comites.Agregados;
using Ascenso.Postulaciones.Domain.Comites.Entidades;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;

namespace Ascenso.Postulaciones.Domain.Asignaciones.Servicios;

/// <summary>
/// Servicio de dominio puro para asignar atómicamente una postulación a evaluadores activos
/// de un comité, cumpliendo el mínimo de evaluadores vigentes independientes (RN-POS-04)
/// y el balanceo determinista por carga abierta.
/// </summary>
public static class ServicioAsignacionEvaluadores
{
    public const int MinimoEvaluadoresVigentes = 2;

    public const int MinimoEvaluadoresConExcepcion = 1;

    public static IReadOnlyList<AsignacionEvaluacion> Asignar(
        ComiteEvaluador comite,
        Guid postulacionId,
        IReadOnlyCollection<Guid>? usuariosSolicitados,
        int? cantidad,
        IReadOnlyCollection<AsignacionEvaluacion> vigentes,
        IReadOnlyDictionary<Guid, int> cargaPorMiembro,
        DateTimeOffset ahora,
        DateTimeOffset fechaLimite,
        Guid usuarioAsignaId,
        int minimoEvaluadores = MinimoEvaluadoresVigentes,
        IReadOnlyCollection<Guid>? usuariosExcluidos = null)
    {
        ArgumentNullException.ThrowIfNull(comite);
        ArgumentNullException.ThrowIfNull(vigentes);
        ArgumentNullException.ThrowIfNull(cargaPorMiembro);

        if (minimoEvaluadores is not (MinimoEvaluadoresConExcepcion or MinimoEvaluadoresVigentes))
        {
            throw new ArgumentOutOfRangeException(
                nameof(minimoEvaluadores),
                minimoEvaluadores,
                "El mínimo de evaluadores vigentes debe ser 1 (con excepción) o 2.");
        }

        if (ahora == default)
        {
            throw new ArgumentException(
                "La fecha de asignación es obligatoria.",
                nameof(ahora));
        }

        if (usuarioAsignaId == Guid.Empty)
        {
            throw new ArgumentException(
                "El usuario que realiza la asignación es obligatorio.",
                nameof(usuarioAsignaId));
        }

        if (!comite.Activo)
        {
            throw new ComiteInactivoException();
        }

        if (postulacionId == Guid.Empty)
        {
            throw new AsignacionEvaluacionInvalidaException(
                "El identificador de la postulación es obligatorio.");
        }

        if (fechaLimite == default || fechaLimite <= ahora)
        {
            throw new AsignacionEvaluacionInvalidaException(
                "La fecha límite de evaluación debe ser posterior a la fecha de asignación.");
        }

        var tieneUsuarios = usuariosSolicitados is { Count: > 0 };
        var tieneCantidad = cantidad.HasValue;

        if (tieneUsuarios == tieneCantidad)
        {
            throw new AsignacionEvaluacionInvalidaException(
                "Debe indicar una lista de evaluadores o una cantidad para selección automática, pero no ambos.");
        }

        if (tieneCantidad && cantidad!.Value <= 0)
        {
            throw new AsignacionEvaluacionInvalidaException(
                "La cantidad de evaluadores a asignar debe ser mayor que cero.");
        }

        var asignacionesVigentes = vigentes
            .Where(asignacion => asignacion.Estado != EstadoAsignacionEvaluacion.ReasignadaPorConflicto)
            .ToList();

        if (asignacionesVigentes.Any(asignacion => asignacion.PostulacionId != postulacionId))
        {
            throw new AsignacionEvaluacionInvalidaException(
                "Las asignaciones vigentes proporcionadas no corresponden a la postulación indicada.");
        }

        if (asignacionesVigentes.Any(asignacion => asignacion.ComiteEvaluadorId != comite.Id))
        {
            throw new AsignacionEvaluacionInvalidaException(
                "La postulación ya tiene asignaciones vigentes en un comité evaluador diferente.");
        }

        var evaluadoresVigentes = asignacionesVigentes
            .Select(asignacion => asignacion.UsuarioEvaluadorId)
            .ToHashSet();

        var excluidosPorConflicto = usuariosExcluidos is { Count: > 0 }
            ? new HashSet<Guid>(usuariosExcluidos)
            : [];

        var miembrosSeleccionados = tieneUsuarios
            ? SeleccionarManual(comite, usuariosSolicitados!, evaluadoresVigentes, excluidosPorConflicto)
            : SeleccionarAutomatico(comite, cantidad!.Value, evaluadoresVigentes, excluidosPorConflicto, cargaPorMiembro);

        if (asignacionesVigentes.Count + miembrosSeleccionados.Count < minimoEvaluadores)
        {
            throw new EvaluadoresInsuficientesException();
        }

        var nuevasAsignaciones = new List<AsignacionEvaluacion>(miembrosSeleccionados.Count);
        foreach (var miembro in miembrosSeleccionados)
        {
            nuevasAsignaciones.Add(AsignacionEvaluacion.Crear(
                comite,
                miembro.Id,
                postulacionId,
                ahora,
                fechaLimite,
                usuarioAsignaId));
        }

        return nuevasAsignaciones.AsReadOnly();
    }

    public static AsignacionEvaluacion? ProponerReemplazo(
        ComiteEvaluador comite,
        Guid postulacionId,
        IReadOnlyCollection<AsignacionEvaluacion> vigentes,
        IReadOnlyDictionary<Guid, int> cargaPorMiembro,
        IReadOnlyCollection<Guid>? usuariosExcluidos,
        DateTimeOffset ahora,
        DateTimeOffset fechaLimite,
        Guid usuarioAsignaId)
    {
        ArgumentNullException.ThrowIfNull(comite);
        ArgumentNullException.ThrowIfNull(vigentes);
        ArgumentNullException.ThrowIfNull(cargaPorMiembro);

        if (ahora == default)
        {
            throw new ArgumentException(
                "La fecha de asignación es obligatoria.",
                nameof(ahora));
        }

        if (usuarioAsignaId == Guid.Empty)
        {
            throw new ArgumentException(
                "El usuario que realiza la asignación es obligatorio.",
                nameof(usuarioAsignaId));
        }

        if (postulacionId == Guid.Empty)
        {
            throw new AsignacionEvaluacionInvalidaException(
                "El identificador de la postulación es obligatorio.");
        }

        if (!comite.Activo || fechaLimite == default || fechaLimite <= ahora)
        {
            return null;
        }

        var asignacionesVigentes = vigentes
            .Where(asignacion => asignacion.Estado != EstadoAsignacionEvaluacion.ReasignadaPorConflicto)
            .ToList();

        if (asignacionesVigentes.Any(asignacion => asignacion.PostulacionId != postulacionId))
        {
            throw new AsignacionEvaluacionInvalidaException(
                "Las asignaciones vigentes proporcionadas no corresponden a la postulación indicada.");
        }

        if (asignacionesVigentes.Any(asignacion => asignacion.ComiteEvaluadorId != comite.Id))
        {
            return null;
        }

        var evaluadoresExcluidos = asignacionesVigentes
            .Select(asignacion => asignacion.UsuarioEvaluadorId)
            .ToHashSet();

        if (usuariosExcluidos is not null)
        {
            foreach (var usuarioExcluido in usuariosExcluidos)
            {
                evaluadoresExcluidos.Add(usuarioExcluido);
            }
        }

        var candidatos = OrdenarCandidatos(comite, evaluadoresExcluidos, cargaPorMiembro);
        if (candidatos.Count == 0)
        {
            return null;
        }

        return AsignacionEvaluacion.Crear(
            comite,
            candidatos[0].Id,
            postulacionId,
            ahora,
            fechaLimite,
            usuarioAsignaId);
    }

    private static List<MiembroComite> SeleccionarManual(
        ComiteEvaluador comite,
        IReadOnlyCollection<Guid> usuariosSolicitados,
        HashSet<Guid> evaluadoresVigentes,
        HashSet<Guid> excluidosPorConflicto)
    {
        var miembrosActivosPorUsuario = comite.Miembros
            .Where(miembro => miembro.Activo)
            .ToDictionary(miembro => miembro.UsuarioEvaluadorId);

        var vistos = new HashSet<Guid>();
        var seleccionados = new List<MiembroComite>();

        foreach (var usuarioId in usuariosSolicitados)
        {
            if (usuarioId == Guid.Empty)
            {
                throw new AsignacionEvaluacionInvalidaException(
                    "Los identificadores de los evaluadores no pueden estar vacíos.");
            }

            if (!vistos.Add(usuarioId))
            {
                continue;
            }

            if (!miembrosActivosPorUsuario.TryGetValue(usuarioId, out var miembro))
            {
                throw new EvaluadorNoMiembroActivoException();
            }

            if (excluidosPorConflicto.Contains(usuarioId))
            {
                throw new EvaluadorConConflictoInteresException();
            }

            if (evaluadoresVigentes.Contains(usuarioId))
            {
                throw new AsignacionDuplicadaException();
            }

            seleccionados.Add(miembro);
        }

        return seleccionados;
    }

    private static List<MiembroComite> SeleccionarAutomatico(
        ComiteEvaluador comite,
        int cantidad,
        HashSet<Guid> evaluadoresVigentes,
        HashSet<Guid> excluidosPorConflicto,
        IReadOnlyDictionary<Guid, int> cargaPorMiembro)
    {
        var noElegibles = new HashSet<Guid>(evaluadoresVigentes);
        noElegibles.UnionWith(excluidosPorConflicto);

        var candidatos = OrdenarCandidatos(comite, noElegibles, cargaPorMiembro);

        if (candidatos.Count < cantidad)
        {
            throw new EvaluadoresInsuficientesException(
                "No hay suficientes evaluadores activos elegibles en el comité para completar la asignación.");
        }

        return candidatos.Take(cantidad).ToList();
    }

    private static List<MiembroComite> OrdenarCandidatos(
        ComiteEvaluador comite,
        HashSet<Guid> evaluadoresExcluidos,
        IReadOnlyDictionary<Guid, int> cargaPorMiembro)
        => comite.Miembros
            .Where(miembro => miembro.Activo && !evaluadoresExcluidos.Contains(miembro.UsuarioEvaluadorId))
            .OrderBy(miembro => cargaPorMiembro.TryGetValue(miembro.Id, out var carga) ? carga : 0)
            .ThenBy(miembro => miembro.FechaAsignacion)
            .ThenBy(miembro => miembro.Id)
            .ToList();
}
