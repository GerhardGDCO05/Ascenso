# Spec Delta: frontend/gestion-comites

## REMOVED Requirements

### Requirement: Ruta Protegida, Sub-navegación y Control de Acceso RBAC en Comités y Asignaciones (RF-06)
**Reason**: El microservicio `ms-postulaciones` migró `/api/v1/comites-evaluadores` y `/api/v1/asignaciones-evaluacion` a autorización PBAC estricta (`comites:gestionar` y `asignaciones:autorizar_excepcion`); el control RBAC por roles fijos (`COORDINADOR_PROGRAMA`, `DIRECCION`) bloquea roles personalizados OCP y contradice `RN-POS-04` / `RN-POS-06`.
**Migration**: Reemplazado por `Ruta Protegida, Sub-navegación y Control de Acceso PBAC en Comités y Asignaciones (RF-06)` basado en `session.user.permissions` (`PermissionGate`, `tienePermiso`, `tieneAlgunPermiso`).

## ADDED Requirements

### Requirement: Ruta Protegida, Sub-navegación y Control de Acceso PBAC en Comités y Asignaciones (RF-06)
El sistema SHALL proteger la ruta `/comites` exigiendo sesión autenticada sin bloqueo por rol fijo, habilitar la gestión de comités, carga y asignaciones con `comites:gestionar`, habilitar la autorización de Excepción de Evaluador Único con `asignaciones:autorizar_excepcion`, habilitar la consulta de dicha excepción con `comites:gestionar` o `asignaciones:autorizar_excepcion`, y omitir menciones a roles exclusivos en la interfaz.

#### Scenario: Acceso independiente con permiso de autorización de excepción sin gestión de comités
- **GIVEN** un usuario autenticado (con rol base o personalizado) cuyo arreglo `permissions` incluye `asignaciones:autorizar_excepcion` y no incluye `comites:gestionar`
- **WHEN** accede a `/comites`
- **THEN** la interfaz oculta las acciones y consultas de gestión de comités y asignaciones (`comites:gestionar`), habilita directamente el panel independiente de **Excepción de Evaluador Único** para consultar y autorizar excepciones por identificador de postulación, y no muestra menciones a un rol exclusivo
- **AND** evita disparar llamadas no autorizadas a endpoints de gestión de comités o carga.

#### Scenario: Acceso de gestión de comités con consulta de excepción y sin permiso de autorización
- **GIVEN** un usuario autenticado cuyo arreglo `permissions` incluye `comites:gestionar` y no incluye `asignaciones:autorizar_excepcion`
- **WHEN** accede a `/comites`
- **THEN** la interfaz habilita la gestión de comités, miembros, carga, asignaciones y la consulta del estado de **Excepción de Evaluador Único** (`GET .../excepcion-evaluador-unico`)
- **AND** oculta el formulario y la acción de autorizar excepciones (`POST .../excepcion-evaluador-unico`).

#### Scenario: Acceso completo mediante rol personalizado con ambos permisos
- **GIVEN** un usuario autenticado con un rol personalizado sin roles legados cuyo arreglo `permissions` incluye `comites:gestionar` y `asignaciones:autorizar_excepcion`
- **WHEN** navega desde **Evaluación y Comité** hacia `/comites`
- **THEN** el middleware, la barra superior y la sub-navegación permiten el acceso sin bloqueos
- **AND** la interfaz habilita tanto la gestión operativa de comités y asignaciones como la consulta y autorización sincronizada de **Excepción de Evaluador Único**.

#### Scenario: Usuario sin permisos habilitados para comités ni excepciones
- **GIVEN** un usuario autenticado cuyo arreglo `permissions` no incluye `comites:gestionar` ni `asignaciones:autorizar_excepcion`
- **WHEN** visita `/comites`
- **THEN** el sistema presenta un aviso informativo claro en español sin mencionar nombres de rol fijos ni jerga técnica y no dispara mutaciones ni consultas no autorizadas.

## MODIFIED Requirements

### Requirement: Conformación, Consulta y Gestión de Miembros del Comité Evaluador (HU 6.1)
El sistema SHALL permitir al usuario con permiso `comites:gestionar` crear un Comité Evaluador con su Jefatura (`POST /api/v1/comites-evaluadores`), consultarlo por programa y convocatoria (`GET .../programas/{programaBecaId}/convocatorias/{convocatoriaId}`) o por ID (`GET .../{id}`), agregar miembros `INTERNO`/`EXTERNO` (`POST .../{id}/miembros`) y desvincular miembros (`DELETE .../{id}/miembros/{miembroId}`).

#### Scenario: Creación y consulta de un Comité Evaluador por programa y convocatoria
- **GIVEN** un usuario autenticado con permiso `comites:gestionar` en `/comites` que selecciona un Programa de Beca y una Convocatoria (o ingresa sus UUIDs válidos)
- **WHEN** consulta el comité o, al recibir `404 COMITE_NO_ENCONTRADO`, completa el modal de conformación con nombre del comité y `jefaturaUsuarioId`
- **THEN** el sistema invoca `GET /api/proxy/postulaciones/api/v1/comites-evaluadores/programas/{programaBecaId}/convocatorias/{convocatoriaId}` o `POST /api/proxy/postulaciones/api/v1/comites-evaluadores`
- **AND** muestra la ficha del comité con su versión, fecha de conformación, Jefatura y tabla de miembros activos e inactivos.

#### Scenario: Degradación limpia a ingreso manual de UUID cuando faltan permisos de catálogos auxiliares
- **GIVEN** un usuario con permiso `comites:gestionar` cuyo token no incluye `programas:leer` ni `convocatorias:leer`
- **WHEN** utiliza el buscador por programa y convocatoria o abre el modal de conformación y `MS-PRG` responde `403`
- **THEN** el sistema degrada silenciosamente sin bloquear la pantalla y habilita los campos manuales de UUID para Programa de Beca y Convocatoria.

#### Scenario: Incorporación y desvinculación de miembros del comité
- **GIVEN** un Comité Evaluador activo cargado en `/comites` por un usuario con permiso `comites:gestionar`
- **WHEN** agrega un nuevo evaluador seleccionando tipo `INTERNO` o `EXTERNO` (`POST .../miembros`) o confirma la desvinculación de un miembro evaluador (`DELETE .../miembros/{miembroId}`)
- **THEN** la tabla de miembros y los contadores se refrescan con el comité actualizado, mostrando la fecha de desvinculación y estado inactivo del miembro desvinculado
- **AND** si el backend responde `409 MIEMBRO_COMITE_DUPLICADO` o `422 JEFATURA_NO_DESVINCULABLE`, la interfaz exhibe la alerta RFC 7807 sin cerrar el diálogo ni perder datos.

### Requirement: Consulta de Carga de Evaluadores y Asignación a Postulaciones en Evaluación (HU 6.2)
El sistema SHALL permitir al usuario con permiso `comites:gestionar` visualizar la carga abierta de evaluadores del comité (`GET /api/v1/asignaciones-evaluacion/comites/{comiteId}/carga`), consultar asignaciones por postulación (`GET .../postulaciones/{postulacionId}`) y asignar evaluadores (`POST /api/v1/asignaciones-evaluacion`) en modo manual o automático balanceado con `fechaLimiteEvaluacion` obligatoria.

#### Scenario: Visualización de carga y asignación exitosa de evaluadores
- **GIVEN** un Comité Evaluador cargado con su tabla de carga abierta desde `GET .../comites/{comiteId}/carga` y un `postulacionId` válido en estado `EN_EVALUACION` para un usuario con permiso `comites:gestionar`
- **WHEN** elige el modo de asignación (manual con `usuariosEvaluadoresIds` o automático balanceado con `cantidadEvaluadores`), define `fechaLimiteEvaluacion` y envía el formulario
- **THEN** el sistema envía `POST /api/proxy/postulaciones/api/v1/asignaciones-evaluacion` sin combinar ambos modos en la misma solicitud
- **AND** al recibir `201 Created`, muestra las asignaciones creadas, agrega la postulación al historial reciente en memoria y refresca automáticamente la carga de evaluadores del comité.

#### Scenario: Manejo de postulación fuera de estado EN_EVALUACION y conflictos de dominio
- **GIVEN** un usuario con permiso `comites:gestionar` intentando asignar evaluadores a una postulación en `/comites`
- **WHEN** `ms-postulaciones` responde `409` (`POSTULACION_NO_EN_EVALUACION`, `ASIGNACION_DUPLICADA`), `404` (`POSTULACION_NO_ENCONTRADA`) o `422` (`EVALUACIONES_INSUFICIENTES`, `EVALUADOR_CON_CONFLICTO_INTERES`, `EVALUADOR_NO_MIEMBRO_ACTIVO`, `ASIGNACION_INVALIDA`)
- **THEN** el sistema mantiene los datos ingresados en el formulario y muestra el mensaje y código de error exacto mediante una alerta RFC 7807 clara.

### Requirement: Autorización y Verificación de Excepción de Evaluador Único (HU 6.3)
El sistema SHALL habilitar la autorización de una **Excepción de Evaluador Único** (`POST /api/v1/asignaciones-evaluacion/postulaciones/{postulacionId}/excepcion-evaluador-unico`, justificación entre 10 y 1000 caracteres) para usuarios con permiso `asignaciones:autorizar_excepcion`, y habilitar la consulta de su estado (`GET .../excepcion-evaluador-unico`) para usuarios con `comites:gestionar` o `asignaciones:autorizar_excepcion`.

#### Scenario: Autorización exitosa de Excepción de Evaluador Único por DIRECCION
- **GIVEN** un usuario autenticado cuyo arreglo `permissions` incluye `asignaciones:autorizar_excepcion` (incluyendo perfiles de Dirección, Coordinación o roles personalizados) en el panel de **Excepción de Evaluador Único** de `/comites`
- **WHEN** ingresa un `postulacionId` válido, redacta una justificación de al menos 10 caracteres y confirma la autorización en el diálogo de confirmación
- **THEN** el sistema envía `POST /api/proxy/postulaciones/api/v1/asignaciones-evaluacion/postulaciones/{postulacionId}/excepcion-evaluador-unico`
- **AND** al recibir `201 Created`, muestra el comprobante de la excepción autorizada (`id`, `usuarioAutorizadorId`, `fechaAutorizacion`, `justificacion`) y sincroniza la vista de asignaciones si el usuario también posee `comites:gestionar`.

#### Scenario: Autorización exitosa mediante rol personalizado sin roles legados
- **GIVEN** un usuario autenticado con un rol personalizado cuyo arreglo `permissions` incluye `asignaciones:autorizar_excepcion` (sin roles legados fijos) en `/comites`
- **WHEN** completa una justificación válida y confirma la autorización
- **THEN** la interfaz habilita el panel sin mostrar menciones a roles exclusivos y registra la excepción mediante `POST /api/proxy/postulaciones/api/v1/asignaciones-evaluacion/postulaciones/{postulacionId}/excepcion-evaluador-unico`.

#### Scenario: Consulta independiente del estado de Excepción de Evaluador Único con manejo neutro de 404
- **GIVEN** un usuario autenticado con permiso `asignaciones:autorizar_excepcion` o `comites:gestionar` en el panel de **Excepción de Evaluador Único**
- **WHEN** consulta una postulación válida mediante `GET /api/proxy/postulaciones/api/v1/asignaciones-evaluacion/postulaciones/{postulacionId}/excepcion-evaluador-unico`
- **THEN** si el backend responde `200 OK`, la interfaz muestra el detalle vigente de la excepción autorizada
- **AND** si el backend responde `404` (`EXCEPCION_NO_ENCONTRADA`), la interfaz informa de manera neutra que la postulación no registra excepción y mantiene el mínimo estándar de 2 evaluadores sin exhibir un error crítico.

#### Scenario: Validación de justificación y errores de dominio al autorizar excepción
- **GIVEN** un usuario con permiso `asignaciones:autorizar_excepcion` intentando autorizar una Excepción de Evaluador Único
- **WHEN** intenta enviar una justificación vacía o menor a 10 caracteres, o `ms-postulaciones` responde `400` (`JUSTIFICACION_REQUERIDA`), `403` (`CONFLICTO_INTERES_DECISOR` o `PERMISO_DENEGADO`), `404` (`POSTULACION_NO_ENCONTRADA`), `409` (`POSTULACION_NO_EN_EVALUACION`, `EXCEPCION_YA_AUTORIZADA`) o `422` (`EXCEPCION_NO_APLICABLE`)
- **THEN** la interfaz previene el envío inválido en cliente o muestra la alerta RFC 7807 correspondiente manteniendo abierto el diálogo y preservando la justificación redactada.

#### Scenario: Visualización de excepción autorizada habilitando asignación de 1 evaluador
- **GIVEN** un usuario con permiso `comites:gestionar` que consulta una postulación en el panel de asignaciones de `/comites`
- **WHEN** `GET /api/proxy/postulaciones/api/v1/asignaciones-evaluacion/postulaciones/{postulacionId}/excepcion-evaluador-unico` retorna `200 OK`
- **THEN** la interfaz muestra el estado de **Excepción de Evaluador Único autorizada** y permite enviar el formulario de asignación con `1` solo evaluador en lugar de exigir el mínimo estándar de `2`.
