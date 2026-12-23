using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Rbac.Agregados;
using Ascenso.Plataforma.Domain.Rbac.Entidades;

namespace Ascenso.Plataforma.Domain.Rbac.Servicios;

/// <summary>
/// Catálogo oficial y determinista de permisos atómicos (<c>recurso:accion</c>)
/// y de los 9 roles base protegidos de la plataforma (RF-37 / RN-PLT-01).
/// </summary>
public static class CatalogoRbacSistema
{
    public static readonly DateTimeOffset FechaSemillaUtc = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    // Códigos oficiales de los 9 roles base del realm (6 internos con 2FA + 3 sin 2FA obligatorio)
    public const string RolDireccion = "DIRECCION";
    public const string RolCoordinadorPrograma = "COORDINADOR_PROGRAMA";
    public const string RolMiembroComite = "MIEMBRO_COMITE";
    public const string RolAdminFinanciero = "ADMIN_FINANCIERO";
    public const string RolAuditorInterno = "AUDITOR_INTERNO";
    public const string RolAuditorExterno = "AUDITOR_EXTERNO";
    public const string RolEnlaceUniversidad = "ENLACE_UNIVERSIDAD";
    public const string RolPostulante = "POSTULANTE";
    public const string RolBecario = "BECARIO";

    // Permisos atómicos oficiales en formato recurso:accion
    public const string PermisoConvocatoriasCrear = "convocatorias:crear";
    public const string PermisoConvocatoriasLeer = "convocatorias:leer";
    public const string PermisoConvocatoriasEditar = "convocatorias:editar";
    public const string PermisoConvocatoriasPublicar = "convocatorias:publicar";
    public const string PermisoConvocatoriasCerrar = "convocatorias:cerrar";

    public const string PermisoProgramasCrear = "programas:crear";
    public const string PermisoProgramasLeer = "programas:leer";
    public const string PermisoProgramasEditar = "programas:editar";
    public const string PermisoProgramasAsignarCupos = "programas:asignar_cupos";

    public const string PermisoPostulacionesCrear = "postulaciones:crear";
    public const string PermisoPostulacionesLeerPropias = "postulaciones:leer_propias";
    public const string PermisoPostulacionesLeerTodas = "postulaciones:leer_todas";
    public const string PermisoPostulacionesRevisarDocumentos = "postulaciones:revisar_documentos";

    public const string PermisoEvaluacionesCalificar = "evaluaciones:calificar";
    public const string PermisoEvaluacionesRegistrarPropia = "evaluaciones:registrar_propia";
    public const string PermisoEvaluacionesAprobarBeca = "evaluaciones:aprobar_beca";
    public const string PermisoEvaluacionesRechazarBeca = "evaluaciones:rechazar_beca";
    public const string PermisoRubricasGestionar = "rubricas:gestionar";
    public const string PermisoComitesGestionar = "comites:gestionar";
    public const string PermisoAsignacionesAutorizarExcepcion = "asignaciones:autorizar_excepcion";
    public const string PermisoEvaluacionesLeerResultados = "evaluaciones:leer_resultados";
    public const string PermisoEvaluacionesConsolidar = "evaluaciones:consolidar";
    public const string PermisoConflictosInteresGestionar = "conflictos_interes:gestionar";

    public const string PermisoDesembolsosConfirmar = "desembolsos:confirmar";
    public const string PermisoMensajeriaAtenderPostulaciones = "mensajeria:atender_postulaciones";
    public const string PermisoMensajeriaAtenderBecas = "mensajeria:atender_becas";
    public const string PermisoCalendarioGestionar = "calendario:gestionar";
    public const string PermisoCalendarioActivarPeriodo = "calendario:activar_periodo";
    public const string PermisoAuditoriaLeer = "auditoria:leer";
    public const string PermisoHistorialLeerPropio = "historial:leer_propio";
    public const string PermisoHistorialLeer = "historial:leer";
    public const string PermisoReportesLeerInstitucional = "reportes:leer_institucional";
    public const string PermisoReportesLeerImpactoDonante = "reportes:leer_impacto_donante";
    public const string PermisoReportesExportarImpactoDonante = "reportes:exportar_impacto_donante";
    public const string PermisoConsentimientoGestionarPropio = "consentimiento:gestionar_propio";
    public const string PermisoAuditoriaExportarExterna = "auditoria:exportar_externa";
    public const string PermisoRolesGestionar = "roles:gestionar";
    public const string PermisoUsuariosAsignarRoles = "usuarios:asignar_roles";

    private static readonly HashSet<string> _rolesCon2FaObligatorio = new(StringComparer.Ordinal)
    {
        RolDireccion,
        RolCoordinadorPrograma,
        RolMiembroComite,
        RolAdminFinanciero,
        RolAuditorInterno,
        RolAuditorExterno
    };

    private static readonly HashSet<string> _rolesConAlcanceProgramaObligatorio = new(StringComparer.Ordinal)
    {
        RolCoordinadorPrograma,
        RolMiembroComite
    };

    public static bool EsRolCon2FaObligatorio(string codigoRol)
        => !string.IsNullOrWhiteSpace(codigoRol)
            && _rolesCon2FaObligatorio.Contains(codigoRol.Trim().ToUpperInvariant());

    public static bool EsRolConAlcanceProgramaObligatorio(string codigoRol)
        => !string.IsNullOrWhiteSpace(codigoRol)
            && _rolesConAlcanceProgramaObligatorio.Contains(codigoRol.Trim().ToUpperInvariant());

    public static IReadOnlyList<Permiso> CrearPermisosSemilla()
    {
        var actor = UsuarioSistema.Id;
        var fecha = FechaSemillaUtc;

        return
        [
            Permiso.Crear(new Guid("01950000-0000-7000-8000-000000000101"), PermisoConvocatoriasCrear, "Crear convocatorias", "Permite crear borradores de convocatorias.", "Programas", false, fecha, actor),
            Permiso.Crear(new Guid("01950000-0000-7000-8000-000000000102"), PermisoConvocatoriasLeer, "Consultar convocatorias", "Permite consultar convocatorias publicadas o internas.", "Programas", false, fecha, actor),
            Permiso.Crear(new Guid("01950000-0000-7000-8000-000000000103"), PermisoConvocatoriasEditar, "Editar convocatorias", "Permite modificar convocatorias en borrador.", "Programas", false, fecha, actor),
            Permiso.Crear(new Guid("01950000-0000-7000-8000-000000000104"), PermisoConvocatoriasPublicar, "Publicar convocatorias", "Permite publicar convocatorias oficialmente.", "Programas", true, fecha, actor),
            Permiso.Crear(new Guid("01950000-0000-7000-8000-000000000105"), PermisoConvocatoriasCerrar, "Cerrar convocatorias", "Permite cerrar convocatorias activas.", "Programas", true, fecha, actor),

            Permiso.Crear(new Guid("01950000-0000-7000-8000-000000000106"), PermisoProgramasCrear, "Crear programas", "Permite crear programas de becas.", "Programas", true, fecha, actor),
            Permiso.Crear(new Guid("01950000-0000-7000-8000-000000000107"), PermisoProgramasLeer, "Consultar programas", "Permite consultar el catálogo de programas.", "Programas", false, fecha, actor),
            Permiso.Crear(new Guid("01950000-0000-7000-8000-000000000108"), PermisoProgramasEditar, "Editar programas", "Permite editar configuración de programas.", "Programas", true, fecha, actor),
            Permiso.Crear(new Guid("01950000-0000-7000-8000-000000000109"), PermisoProgramasAsignarCupos, "Asignar cupos", "Permite asignar cupos por programa y convocatoria.", "Programas", true, fecha, actor),

            Permiso.Crear(new Guid("01950000-0000-7000-8000-000000000110"), PermisoPostulacionesCrear, "Crear postulaciones", "Permite iniciar y enviar postulaciones propias.", "Postulaciones", false, fecha, actor),
            Permiso.Crear(new Guid("01950000-0000-7000-8000-000000000111"), PermisoPostulacionesLeerPropias, "Consultar postulaciones propias", "Permite consultar el estado de las postulaciones propias.", "Postulaciones", false, fecha, actor),
            Permiso.Crear(new Guid("01950000-0000-7000-8000-000000000112"), PermisoPostulacionesLeerTodas, "Consultar todas las postulaciones", "Permite consultar expedientes de postulaciones del programa.", "Postulaciones", false, fecha, actor),
            Permiso.Crear(new Guid("01950000-0000-7000-8000-000000000113"), PermisoPostulacionesRevisarDocumentos, "Revisar documentos de postulaciones", "Permite aprobar, rechazar y reabrir subsanaciones documentales.", "Postulaciones", false, fecha, actor),

            Permiso.Crear(new Guid("01950000-0000-7000-8000-000000000114"), PermisoEvaluacionesCalificar, "Calificar postulaciones", "Permite calificar expedientes asignados en comité.", "Evaluaciones", false, fecha, actor),
            Permiso.Crear(new Guid("01950000-0000-7000-8000-000000000115"), PermisoEvaluacionesRegistrarPropia, "Registrar evaluación propia", "Permite registrar puntuación propia sin ver puntuaciones de otros evaluadores antes del cierre.", "Evaluaciones", false, fecha, actor),
            Permiso.Crear(new Guid("01950000-0000-7000-8000-000000000116"), PermisoEvaluacionesAprobarBeca, "Aprobar otorgamiento de beca", "Permite aprobar el otorgamiento formal de una beca.", "Evaluaciones", true, fecha, actor),
            Permiso.Crear(new Guid("01950000-0000-7000-8000-000000000117"), PermisoEvaluacionesRechazarBeca, "Rechazar otorgamiento de beca", "Permite rechazar el otorgamiento formal de una beca.", "Evaluaciones", true, fecha, actor),
            Permiso.Crear(new Guid("01950000-0000-7000-8000-000000000118"), PermisoRubricasGestionar, "Gestionar rúbricas de evaluación", "Permite configurar criterios y ponderaciones de rúbricas (excluido de Finanzas).", "Evaluaciones", true, fecha, actor),

            Permiso.Crear(new Guid("01950000-0000-7000-8000-000000000119"), PermisoDesembolsosConfirmar, "Confirmar desembolsos", "Permite confirmar y ejecutar desembolsos financieros de becas.", "Finanzas", true, fecha, actor),
            Permiso.Crear(new Guid("01950000-0000-7000-8000-000000000120"), PermisoMensajeriaAtenderPostulaciones, "Atender mensajería de postulaciones", "Permite responder consultas de postulantes.", "Mensajeria", false, fecha, actor),
            Permiso.Crear(new Guid("01950000-0000-7000-8000-000000000121"), PermisoMensajeriaAtenderBecas, "Atender mensajería de becas", "Permite responder consultas de becarios y enlaces universitarios.", "Mensajeria", false, fecha, actor),
            Permiso.Crear(new Guid("01950000-0000-7000-8000-000000000122"), PermisoCalendarioGestionar, "Gestionar calendario y plazos", "Permite administrar hitos de calendario y periodos académicos.", "Calendario", false, fecha, actor),
            Permiso.Crear(new Guid("01950000-0000-7000-8000-000000000123"), PermisoAuditoriaLeer, "Consultar auditoría", "Permite consultar registros inmutables de auditoría.", "Auditoria", true, fecha, actor),
            Permiso.Crear(new Guid("01950000-0000-7000-8000-000000000124"), PermisoRolesGestionar, "Gestionar roles y permisos", "Permite crear, modificar y eliminar roles personalizados y su matriz de permisos.", "Identidad", true, fecha, actor),
            Permiso.Crear(new Guid("01950000-0000-7000-8000-000000000125"), PermisoUsuariosAsignarRoles, "Asignar roles a usuarios", "Permite asignar o revocar roles sobre usuarios internos.", "Identidad", true, fecha, actor),
            Permiso.Crear(new Guid("01950000-0000-7000-8000-000000000126"), PermisoCalendarioActivarPeriodo, "Activar periodo académico vigente", "Permite activar manualmente el siguiente periodo académico institucional.", "Calendario", true, fecha, actor),
            Permiso.Crear(new Guid("01950000-0000-7000-8000-000000000127"), PermisoComitesGestionar, "Gestionar comités evaluadores", "Permite conformar comités evaluadores y gestionar asignaciones de evaluación.", "Evaluaciones", true, fecha, actor),
            Permiso.Crear(new Guid("01950000-0000-7000-8000-000000000128"), PermisoAsignacionesAutorizarExcepcion, "Autorizar excepción de evaluador único", "Permite autorizar excepciones de evaluador único conforme a RN-POS-04 y RN-POS-06.", "Evaluaciones", true, fecha, actor),
            Permiso.Crear(new Guid("01950000-0000-7000-8000-000000000129"), PermisoEvaluacionesLeerResultados, "Consultar resultados de evaluaciones", "Permite consultar resultados, puntuaciones consolidadas y ranking de evaluaciones.", "Evaluaciones", false, fecha, actor),
            Permiso.Crear(new Guid("01950000-0000-7000-8000-000000000130"), PermisoEvaluacionesConsolidar, "Consolidar evaluaciones y ranking", "Permite consolidar calificaciones, resolver empates y gestionar lista de espera.", "Evaluaciones", true, fecha, actor),
            Permiso.Crear(new Guid("01950000-0000-7000-8000-000000000131"), PermisoConflictosInteresGestionar, "Gestionar conflictos de interés", "Permite registrar y administrar conflictos de interés y delegaciones en evaluación.", "Evaluaciones", true, fecha, actor),

            // MS-AUD (int5): historial, reportería, consentimiento y auditoría externa.
            Permiso.Crear(new Guid("01950000-0000-7000-8000-000000000132"), PermisoHistorialLeerPropio, "Consultar historial propio", "Permite al becario consultar su propio historial integral (HU-28A).", "Auditoria", false, fecha, actor),
            Permiso.Crear(new Guid("01950000-0000-7000-8000-000000000133"), PermisoHistorialLeer, "Consultar historial de becarios", "Permite consultar el historial integral de cualquier becario (HU-28B).", "Auditoria", true, fecha, actor),
            Permiso.Crear(new Guid("01950000-0000-7000-8000-000000000134"), PermisoReportesLeerInstitucional, "Consultar panel institucional", "Permite consultar el panel de indicadores institucionales (HU-34A).", "Reportes", false, fecha, actor),
            Permiso.Crear(new Guid("01950000-0000-7000-8000-000000000135"), PermisoReportesLeerImpactoDonante, "Consultar impacto para donantes", "Permite consultar el reporte anonimizado de impacto por donante (HU-33A).", "Reportes", false, fecha, actor),
            Permiso.Crear(new Guid("01950000-0000-7000-8000-000000000136"), PermisoReportesExportarImpactoDonante, "Exportar impacto para donantes", "Permite exportar el reporte de impacto en PDF o Excel con sello institucional (HU-33B).", "Reportes", true, fecha, actor),
            Permiso.Crear(new Guid("01950000-0000-7000-8000-000000000137"), PermisoConsentimientoGestionarPropio, "Gestionar consentimiento propio", "Permite al becario otorgar o revocar el consentimiento de uso de sus datos (HU-33A).", "Auditoria", false, fecha, actor),
            Permiso.Crear(new Guid("01950000-0000-7000-8000-000000000138"), PermisoAuditoriaExportarExterna, "Exportar para auditoría externa", "Permite definir plantillas y generar paquetes para entes reguladores o auditores externos (HU-36A/HU-36B).", "Auditoria", true, fecha, actor)
        ];
    }

    public static IReadOnlyList<Rol> CrearRolesSemilla(IReadOnlyCollection<Permiso> permisosCatalogo)
    {
        ArgumentNullException.ThrowIfNull(permisosCatalogo);

        var porCodigo = permisosCatalogo.ToDictionary(p => p.Codigo, StringComparer.Ordinal);
        var actor = UsuarioSistema.Id;
        var fecha = FechaSemillaUtc;

        Permiso[] Seleccionar(params string[] codigos)
            => codigos.Select(c => porCodigo[c]).ToArray();

        return
        [
            Rol.CrearDeSistema(
                new Guid("01950000-0000-7000-8000-000000000201"),
                RolDireccion,
                "Dirección",
                "Dirección de la Fundación con gobierno integral de programas, roles, permisos y auditoría.",
                exige2FA: true,
                Seleccionar(
                    PermisoConvocatoriasCrear,
                    PermisoConvocatoriasLeer,
                    PermisoConvocatoriasEditar,
                    PermisoConvocatoriasPublicar,
                    PermisoConvocatoriasCerrar,
                    PermisoProgramasCrear,
                    PermisoProgramasLeer,
                    PermisoProgramasEditar,
                    PermisoProgramasAsignarCupos,
                    PermisoPostulacionesLeerTodas,
                    PermisoPostulacionesRevisarDocumentos,
                    PermisoEvaluacionesAprobarBeca,
                    PermisoEvaluacionesRechazarBeca,
                    PermisoRubricasGestionar,
                    PermisoAsignacionesAutorizarExcepcion,
                    PermisoEvaluacionesLeerResultados,
                    PermisoEvaluacionesConsolidar,
                    PermisoConflictosInteresGestionar,
                    PermisoDesembolsosConfirmar,
                    PermisoMensajeriaAtenderPostulaciones,
                    PermisoMensajeriaAtenderBecas,
                    PermisoCalendarioGestionar,
                    PermisoCalendarioActivarPeriodo,
                    PermisoAuditoriaLeer,
                    PermisoRolesGestionar,
                    PermisoUsuariosAsignarRoles,
                    PermisoHistorialLeer,
                    PermisoReportesLeerInstitucional,
                    PermisoReportesLeerImpactoDonante,
                    PermisoReportesExportarImpactoDonante,
                    PermisoAuditoriaExportarExterna),
                fecha,
                actor),

            Rol.CrearDeSistema(
                new Guid("01950000-0000-7000-8000-000000000202"),
                RolCoordinadorPrograma,
                "Coordinador de Programa",
                "Gestiona convocatorias, rúbricas, revisión documental y acompañamiento de sus programas.",
                exige2FA: true,
                Seleccionar(
                    PermisoConvocatoriasCrear,
                    PermisoConvocatoriasLeer,
                    PermisoConvocatoriasEditar,
                    PermisoConvocatoriasPublicar,
                    PermisoConvocatoriasCerrar,
                    PermisoProgramasLeer,
                    PermisoProgramasEditar,
                    PermisoProgramasAsignarCupos,
                    PermisoPostulacionesLeerTodas,
                    PermisoPostulacionesRevisarDocumentos,
                    PermisoEvaluacionesAprobarBeca,
                    PermisoEvaluacionesRechazarBeca,
                    PermisoRubricasGestionar,
                    PermisoComitesGestionar,
                    PermisoAsignacionesAutorizarExcepcion,
                    PermisoEvaluacionesLeerResultados,
                    PermisoEvaluacionesConsolidar,
                    PermisoConflictosInteresGestionar,
                    PermisoMensajeriaAtenderPostulaciones,
                    PermisoMensajeriaAtenderBecas,
                    PermisoCalendarioGestionar,
                    PermisoHistorialLeer,
                    PermisoReportesLeerImpactoDonante,
                    PermisoReportesExportarImpactoDonante),
                fecha,
                actor),

            Rol.CrearDeSistema(
                new Guid("01950000-0000-7000-8000-000000000203"),
                RolMiembroComite,
                "Miembro de Comité Evaluador",
                "Evalúa expedientes asignados registrando únicamente su puntuación propia hasta el cierre.",
                exige2FA: true,
                Seleccionar(
                    PermisoConvocatoriasLeer,
                    PermisoProgramasLeer,
                    PermisoEvaluacionesCalificar,
                    PermisoEvaluacionesRegistrarPropia),
                fecha,
                actor),

            Rol.CrearDeSistema(
                new Guid("01950000-0000-7000-8000-000000000204"),
                RolAdminFinanciero,
                "Administrador Financiero",
                "Gestiona confirmaciones de desembolsos y seguimiento financiero sin acceso a rúbricas ni roles.",
                exige2FA: true,
                Seleccionar(
                    PermisoConvocatoriasLeer,
                    PermisoProgramasLeer,
                    PermisoDesembolsosConfirmar,
                    PermisoMensajeriaAtenderBecas,
                    PermisoCalendarioGestionar,
                    PermisoHistorialLeer,
                    PermisoReportesLeerImpactoDonante,
                    PermisoAuditoriaExportarExterna),
                fecha,
                actor),

            Rol.CrearDeSistema(
                new Guid("01950000-0000-7000-8000-000000000205"),
                RolAuditorInterno,
                "Auditor Interno",
                "Consulta en modo solo lectura expedientes y registros inmutables de auditoría.",
                exige2FA: true,
                Seleccionar(
                    PermisoConvocatoriasLeer,
                    PermisoProgramasLeer,
                    PermisoPostulacionesLeerTodas,
                    PermisoEvaluacionesLeerResultados,
                    PermisoAuditoriaLeer),
                fecha,
                actor),

            Rol.CrearDeSistema(
                new Guid("01950000-0000-7000-8000-000000000206"),
                RolAuditorExterno,
                "Auditor Externo",
                "Consulta en modo solo lectura la trazabilidad de auditoría y programas.",
                exige2FA: true,
                Seleccionar(
                    PermisoConvocatoriasLeer,
                    PermisoProgramasLeer,
                    PermisoAuditoriaLeer,
                    PermisoAuditoriaExportarExterna),
                fecha,
                actor),

            Rol.CrearDeSistema(
                new Guid("01950000-0000-7000-8000-000000000207"),
                RolEnlaceUniversidad,
                "Enlace Universitario",
                "Representante institucional de universidad aliada para coordinación académica.",
                exige2FA: false,
                Seleccionar(
                    PermisoConvocatoriasLeer,
                    PermisoProgramasLeer,
                    PermisoMensajeriaAtenderBecas),
                fecha,
                actor),

            Rol.CrearDeSistema(
                new Guid("01950000-0000-7000-8000-000000000208"),
                RolPostulante,
                "Postulante",
                "Aspirante a beca que gestiona sus propias postulaciones y soportes.",
                exige2FA: false,
                Seleccionar(
                    PermisoConvocatoriasLeer,
                    PermisoProgramasLeer,
                    PermisoPostulacionesCrear,
                    PermisoPostulacionesLeerPropias),
                fecha,
                actor),

            Rol.CrearDeSistema(
                new Guid("01950000-0000-7000-8000-000000000209"),
                RolBecario,
                "Becario",
                "Beneficiario activo de una beca con acceso a sus postulaciones y mensajería de beca.",
                exige2FA: false,
                Seleccionar(
                    PermisoConvocatoriasLeer,
                    PermisoProgramasLeer,
                    PermisoPostulacionesLeerPropias,
                    PermisoMensajeriaAtenderBecas,
                    PermisoHistorialLeerPropio,
                    PermisoConsentimientoGestionarPropio),
                fecha,
                actor)
        ];
    }
}
