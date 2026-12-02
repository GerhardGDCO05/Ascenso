using Ascenso.Postulaciones.Domain.Asignaciones.Agregados;
using Ascenso.Postulaciones.Domain.Asignaciones.Servicios;
using Ascenso.Postulaciones.Domain.Comites.Agregados;
using Ascenso.Postulaciones.Domain.ConflictosInteres.Agregados;
using Ascenso.Postulaciones.Domain.ConflictosInteres.ObjetosValor;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Evaluaciones.Agregados;
using Ascenso.Postulaciones.Domain.Excepciones;

namespace Ascenso.Postulaciones.Domain.ConflictosInteres.Servicios;

/// <summary>
/// Servicio de dominio puro que coordina el registro irreversible de conflictos de interés
/// para evaluadores y coordinadores (RN-POS-06).
/// </summary>
public static class ServicioRegistroConflictoInteres
{
    public static RolConflicto ResolverRolDeclarante(
        bool esMiembroComite,
        bool esCoordinador,
        RolConflicto? rolSolicitado)
    {
        if (rolSolicitado.HasValue && !Enum.IsDefined(rolSolicitado.Value))
        {
            throw new ConflictoInteresInvalidoException("El rol declarante solicitado no es válido.");
        }

        if (!esMiembroComite && !esCoordinador)
        {
            throw new RolDeclaranteNoAutorizadoException();
        }

        if (rolSolicitado.HasValue)
        {
            var poseeRol = rolSolicitado.Value switch
            {
                RolConflicto.Evaluador => esMiembroComite,
                RolConflicto.Coordinador => esCoordinador,
                _ => false
            };

            if (!poseeRol)
            {
                throw new RolDeclaranteNoAutorizadoException();
            }

            return rolSolicitado.Value;
        }

        if (esMiembroComite && esCoordinador)
        {
            throw new RolDeclaranteRequeridoException();
        }

        return esMiembroComite ? RolConflicto.Evaluador : RolConflicto.Coordinador;
    }

    public static ResultadoRegistroConflicto RegistrarDeEvaluador(
        Guid postulacionId,
        Guid convocatoriaId,
        Guid usuarioDeclaranteId,
        string motivoJustificado,
        string? ipOrigen,
        ComiteEvaluador? comite,
        IReadOnlyCollection<AsignacionEvaluacion> asignacionesVigentes,
        Evaluacion? evaluacionDeclarante,
        IReadOnlyDictionary<Guid, int> cargaPorMiembro,
        IReadOnlyCollection<Guid> usuariosConConflictoEnPostulacion,
        DateTimeOffset ahora)
    {
        ArgumentNullException.ThrowIfNull(asignacionesVigentes);
        ArgumentNullException.ThrowIfNull(cargaPorMiembro);
        ArgumentNullException.ThrowIfNull(usuariosConConflictoEnPostulacion);

        if (ahora == default)
        {
            throw new ArgumentException("La fecha de declaración es obligatoria.", nameof(ahora));
        }

        if (usuarioDeclaranteId == Guid.Empty)
        {
            throw new ArgumentException("El usuario declarante es obligatorio.", nameof(usuarioDeclaranteId));
        }

        if (postulacionId == Guid.Empty)
        {
            throw new ConflictoInteresInvalidoException("El identificador de la postulación es obligatorio.");
        }

        if (convocatoriaId == Guid.Empty)
        {
            throw new ConflictoInteresInvalidoException("El identificador de la convocatoria es obligatorio.");
        }

        var motivoNormalizado = ConflictoInteres.NormalizarYValidarMotivo(motivoJustificado);
        var ipNormalizada = ConflictoInteres.NormalizarYValidarIpOrigen(ipOrigen);

        var asignacionDeclarante = asignacionesVigentes.FirstOrDefault(asignacion =>
            asignacion.PostulacionId == postulacionId
            && asignacion.UsuarioEvaluadorId == usuarioDeclaranteId
            && asignacion.Estado != EstadoAsignacionEvaluacion.ReasignadaPorConflicto)
            ?? throw new EvaluadorSinAsignacionVigenteException();

        if (asignacionDeclarante.ConvocatoriaId != convocatoriaId)
        {
            throw new ConflictoInteresInvalidoException(
                "La asignación vigente del evaluador no corresponde a la convocatoria indicada.");
        }

        if (evaluacionDeclarante is not null
            && evaluacionDeclarante.AsignacionEvaluacionId != asignacionDeclarante.Id)
        {
            throw new ConflictoInteresInvalidoException(
                "La evaluación proporcionada no corresponde a la asignación del evaluador declarante.");
        }

        asignacionDeclarante.ReasignarPorConflicto(ahora, usuarioDeclaranteId);
        evaluacionDeclarante?.InvalidarPorConflicto(motivoNormalizado, ahora, usuarioDeclaranteId);

        var excluidos = new HashSet<Guid>(usuariosConConflictoEnPostulacion)
        {
            usuarioDeclaranteId
        };

        AsignacionEvaluacion? asignacionReemplazo = null;
        if (comite is not null && comite.Activo && comite.Id == asignacionDeclarante.ComiteEvaluadorId)
        {
            asignacionReemplazo = ServicioAsignacionEvaluadores.ProponerReemplazo(
                comite,
                postulacionId,
                asignacionesVigentes,
                cargaPorMiembro,
                excluidos,
                ahora,
                asignacionDeclarante.FechaLimiteEvaluacion,
                usuarioDeclaranteId);
        }

        var conflicto = ConflictoInteres.Registrar(
            postulacionId,
            convocatoriaId,
            usuarioDeclaranteId,
            RolConflicto.Evaluador,
            motivoNormalizado,
            ipNormalizada,
            ahora,
            asignacionDeclarante.Id,
            asignacionReemplazo?.Id);

        return new ResultadoRegistroConflicto(
            conflicto,
            asignacionDeclarante,
            evaluacionDeclarante,
            asignacionReemplazo);
    }

    public static ResultadoRegistroConflicto RegistrarDeCoordinador(
        Guid postulacionId,
        Guid convocatoriaId,
        Guid usuarioDeclaranteId,
        string motivoJustificado,
        string? ipOrigen,
        DateTimeOffset ahora)
    {
        var conflicto = ConflictoInteres.Registrar(
            postulacionId,
            convocatoriaId,
            usuarioDeclaranteId,
            RolConflicto.Coordinador,
            motivoJustificado,
            ipOrigen,
            ahora);

        return new ResultadoRegistroConflicto(
            conflicto,
            asignacionReasignada: null,
            evaluacionInvalidada: null,
            asignacionReemplazo: null);
    }
}
