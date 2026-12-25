# Spec Delta

## MODIFIED Requirements

### Requirement: Mutabilidad restringida en periodo vigente, respeto estricto a elegibilidad de activación, PBAC en Administración y errores humanizados
La sección `/administracion/calendario` SHALL deshabilitar `fechaInicio` al editar un periodo `VIGENTE` (`maxLength` `120`/`32`, `noValidate`), respetar `estadoActivacion.siguientePeriodoProgramado === null`, mostrar banner de solo lectura cuando corresponda, aplicar PBAC en `Administración` incorporando **Recordatorios** (`/administracion/recordatorios`, `mensajeria:atender_postulaciones`), y humanizar alertas sin códigos ni enums crudos.

#### Scenario: Edición de periodo vigente protege la fecha de inicio
- **WHEN** el administrador edita un periodo académico en estado `VIGENTE`
- **THEN** el campo `fechaInicio` permanece deshabilitado con explicación clara y solo permite ajustar la fecha de cierre permitida

#### Scenario: Activación deshabilitada cuando el servidor informa siguientePeriodoProgramado nulo
- **WHEN** `estadoActivacion` devuelve `siguientePeriodoProgramado = null`
- **THEN** ningún periodo `PROGRAMADO` se marca ni se habilita para activación manual

#### Scenario: Navegación PBAC real dentro del módulo Administración
- **WHEN** un usuario autenticado posee uno o más de los permisos administrativos (`calendario:gestionar`, `calendario:activar_periodo`, `roles:gestionar`, `usuarios:asignar_roles` o `mensajeria:atender_postulaciones`)
- **THEN** solo visualiza y accede a las pestañas autorizadas en `AdministracionSubnav`, `Topbar`, `/administracion/page.tsx` y `middleware.ts` (ocultando `AdministracionSubnav` si queda una sola pestaña y ocultando el ítem **Administración** en `Topbar` si carece de todos ellos)

#### Scenario: Perfil con únicamente `mensajeria:atender_postulaciones` accede a Recordatorios desde Administración
- **WHEN** un usuario interno autenticado posee `mensajeria:atender_postulaciones` y carece de permisos de calendario, roles y usuarios internos
- **THEN** el ítem **Administración** del `Topbar` y la redirección inicial de `/administracion` resuelven directamente a `/administracion/recordatorios`
- **AND** `middleware.ts` permite el acceso a `/administracion/recordatorios` y redirige hacia esa ruta si intenta abrir `/administracion/calendario`, `/administracion/roles` o `/administracion/usuarios`.
