# Spec Delta

## ADDED Requirements

### Requirement: Mutabilidad restringida en periodo vigente, respeto estricto a elegibilidad de activación, PBAC en Administración y errores humanizados
La sección `/administracion/calendario` SHALL deshabilitar `fechaInicio` al editar un periodo `VIGENTE` (alineando `maxLength` `120`/`32`, límites `min`/`max` y `noValidate`), respetar literalmente `estadoActivacion.siguientePeriodoProgramado === null`, mostrar banner superior de solo lectura cuando corresponda, aplicar PBAC real en `AdministracionSubnav`, `Topbar`, `/administracion/page.tsx` y `middleware.ts`, y humanizar las 12 alertas `ProblemAlert` del módulo sin UUIDs ni enums crudos.

#### Scenario: Edición de periodo vigente protege la fecha de inicio
- **WHEN** el administrador edita un periodo académico en estado `VIGENTE`
- **THEN** el campo `fechaInicio` permanece deshabilitado con explicación clara y solo permite ajustar la fecha de cierre permitida

#### Scenario: Activación deshabilitada cuando el servidor informa siguientePeriodoProgramado nulo
- **WHEN** `estadoActivacion` devuelve `siguientePeriodoProgramado = null`
- **THEN** ningún periodo `PROGRAMADO` se marca ni se habilita para activación manual

#### Scenario: Navegación PBAC real dentro del módulo Administración
- **WHEN** un usuario autenticado posee únicamente uno de los permisos administrativos (`calendario:gestionar`, `roles:gestionar` o `usuarios:asignar_roles`)
- **THEN** solo visualiza y accede a las pestañas autorizadas (ocultando `AdministracionSubnav` si queda una sola pestaña y ocultando el ítem en `Topbar` si no tiene ninguno)
