# frontend/gestion-calendario-academico Specification

## Purpose
TBD - created by archiving change pantallas-plt-admin-int1-frontend. Update Purpose after archive.

## Requirements

### Requirement: Visualización de secuencia de periodos y periodo académico vigente
El portal SHALL permitir a cualquier usuario interno autenticado consultar en `/administracion/calendario` todos los periodos académicos ordenados por `ordenSecuencia` ascendente, filtrar por estado (`PROGRAMADO`, `VIGENTE`, `FINALIZADO`) y destacar el periodo vigente actual.

#### Scenario: Consulta histórica y filtro por estado
- **GIVEN** un usuario interno autenticado en `/administracion/calendario`
- **WHEN** carga la pantalla o filtra por estado `PROGRAMADO`, `VIGENTE` o `FINALIZADO`
- **THEN** el portal consulta `GET /api/v1/periodos-academicos`, muestra el periodo con `esActual: true` destacado en cabecera y lista la secuencia completa con código, nombre, orden, rango de fechas y estado.

### Requirement: Creación y edición diferenciada según estado del periodo
El portal SHALL restringir las mutaciones de periodos al permiso `calendario:gestionar`, permitiendo edición completa en estado `PROGRAMADO` (incluyendo solapamiento de fechas), extensión de `fechaFin` con motivo obligatorio en estado `VIGENTE` y modo solo lectura e inmutabilidad total en estado `FINALIZADO`.

#### Scenario: Extensión auditada de fechaFin en periodo VIGENTE
- **GIVEN** un usuario con permiso `calendario:gestionar` editando el periodo en estado `VIGENTE`
- **WHEN** conserva inmutables `codigo` y `ordenSecuencia`, extiende `fechaFin` e ingresa un `motivo` obligatorio
- **THEN** el portal envía `PUT /api/v1/periodos-academicos/{id}` con `version` actual y actualiza la vista mostrando el nuevo rango y motivo de extensión, o presenta alerta RFC 7807 ante `409 CONCURRENCY_CONFLICT` o `PERIODO_INMUTABLE`.

#### Scenario: Protección contra eliminación de periodo en uso o no programado
- **GIVEN** un operador con permiso `calendario:gestionar` en el listado de periodos
- **WHEN** solicita eliminar un periodo `PROGRAMADO` y `MS-PLT` responde `204` o `409`
- **THEN** el portal oculta la acción de borrado para periodos `VIGENTE` o `FINALIZADO`, y en periodos `PROGRAMADO` muestra confirmación previa y despliega el error `409` si el periodo ya está en uso.

### Requirement: Alerta preventiva y activación manual atómica con doble confirmación
El portal SHALL mostrar a los usuarios con permiso `calendario:activar_periodo` la alerta preventiva no bloqueante cuando el siguiente periodo `PROGRAMADO` alcanzó su `fechaInicio` sin activarse, y exigir doble confirmación explícita antes de activar manualmente dicho periodo.

#### Scenario: Activación manual exitosa tras doble confirmación
- **GIVEN** un usuario autenticado con 2FA y permiso `calendario:activar_periodo` viendo un siguiente periodo `PROGRAMADO`
- **WHEN** abre el asistente de activación, revisa el periodo saliente (`VIGENTE -> FINALIZADO`) y el periodo entrante (`PROGRAMADO -> VIGENTE`), marca la casilla de segunda confirmación e invoca la acción
- **THEN** el portal envía `POST /api/v1/periodos-academicos/{id}/activar` con `confirmacionExplicita: true`, `versionEntrante` y `versionSaliente`, y refresca el calendario confirmando que solo el nuevo periodo queda en estado `VIGENTE` sin opción de reversión desde `FINALIZADO`.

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
