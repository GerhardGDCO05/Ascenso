# ms-pos/conflictos-interes Specification

## Purpose

Gestiona la declaración irreversible de conflictos de interés por evaluadores y coordinadores en `MS-POS` (`RN-POS-06`), cubriendo la invalidación de evaluaciones y reasignación automática o alerta de reemplazo pendiente, el bloqueo y delegación de coordinadores inhabilitados, las consultas por rol, la persistencia íntegra y la trazabilidad de auditoría (`RF-35`).

## Requirements

### Requirement: Registro irreversible de conflicto de interés con motivo obligatorio

`MS-POS` SHALL permitir a `MIEMBRO_COMITE` o `COORDINADOR_PROGRAMA` declarar un `ConflictoInteres` vía `POST /api/v1/postulaciones/{postulacionId}/conflictos-interes` con `motivoJustificado` (10–1000 caracteres tras `trim`). SHALL registrar `usuarioDeclaranteId`, `convocatoriaId` derivada, `rolDeclarante`, `fechaDeclaracion` (UTC), `ipOrigen` desde `RemoteIpAddress` e `irreversible = true`, impidiendo retiro, edición y duplicados en `(usuario_declarante_id, postulacion_id)`.

#### Scenario: Evaluador declara conflicto con motivo válido

- **GIVEN** un `MIEMBRO_COMITE` con una asignación vigente sobre la postulación P
- **WHEN** envía `POST /api/v1/postulaciones/{P}/conflictos-interes` con `motivoJustificado` válido
- **THEN** el sistema responde `201 Created` con `rolDeclarante = EVALUADOR`, `irreversible = true`, `usuarioDeclaranteId` igual al del token y `convocatoriaId` derivada de P
- **AND** la respuesta no expone `ipOrigen`.

#### Scenario: Motivo ausente o fuera de rango

- **GIVEN** un usuario autorizado para declarar
- **WHEN** envía `motivoJustificado` vacío, solo espacios o con menos de 10 o más de 1000 caracteres
- **THEN** el sistema responde `400 Bad Request` con `codigo = VALIDACION_FALLIDA` y no persiste nada.

#### Scenario: ipOrigen proviene del servidor y no del cuerpo

- **GIVEN** una solicitud cuyo cuerpo incluye un campo `ipOrigen` arbitrario y cuya conexión remota es `203.0.113.7`
- **WHEN** se registra el conflicto
- **THEN** el valor persistido de `ipOrigen` es `203.0.113.7` y el campo del cuerpo es ignorado.

#### Scenario: Declaración duplicada del mismo usuario sobre la misma postulación

- **GIVEN** un usuario que ya declaró un `ConflictoInteres` sobre la postulación P
- **WHEN** intenta declarar otro sobre P
- **THEN** el sistema responde `409 Conflict` con `codigo = CONFLICTO_INTERES_YA_DECLARADO` y no altera el conflicto existente.

#### Scenario: Declaraciones simultáneas del mismo usuario sobre la misma postulación

- **GIVEN** dos solicitudes simultáneas del mismo usuario sobre la misma postulación
- **WHEN** ambas confirman en PostgreSQL
- **THEN** exactamente una persiste y la otra responde `409 Conflict` con `codigo = CONFLICTO_INTERES_YA_DECLARADO`.

#### Scenario: Postulación sin contexto de evaluación conocido

- **GIVEN** una `postulacionId` sin asignaciones, sin resultados consolidados y sin registro en `postulaciones.postulaciones` en `MS-POS`
- **WHEN** un usuario autorizado intenta declarar un conflicto
- **THEN** el sistema responde `404 Not Found` con `codigo = POSTULACION_SIN_CONTEXTO_EVALUACION` y no persiste nada.

### Requirement: Rol declarante derivado y validado contra el JWT

El sistema `MS-POS` SHALL derivar `rolDeclarante` (`RolConflicto`) exclusivamente desde los permisos PBAC del claim `permissions` del JWT: `evaluaciones:calificar` habilita declarar como `EVALUADOR` y `comites:gestionar` habilita declarar como `COORDINADOR`. El campo opcional `rolDeclarante` del cuerpo SHALL ser obligatorio únicamente cuando el usuario posea ambos permisos y SHALL ser rechazado si el usuario no posee el permiso correspondiente al rol solicitado. Un valor del cuerpo SHALL NOT elevar privilegios ni sustituir los permisos del token.

#### Scenario: Usuario con un solo rol ignora la ambigüedad

- **GIVEN** un usuario cuyo claim `permissions` contiene únicamente `comites:gestionar` (sin `evaluaciones:calificar`)
- **WHEN** declara un conflicto sin `rolDeclarante`
- **THEN** el conflicto se registra con `rolDeclarante = COORDINADOR`.

#### Scenario: Rol solicitado que el usuario no posee

- **GIVEN** un usuario cuyo claim `permissions` contiene únicamente `evaluaciones:calificar` (sin `comites:gestionar`)
- **WHEN** envía `rolDeclarante = COORDINADOR`
- **THEN** el sistema responde `403 Forbidden` con `codigo = ROL_DECLARANTE_NO_AUTORIZADO` y no persiste nada.

#### Scenario: Usuario con ambos roles sin indicar el rol

- **GIVEN** un usuario cuyo claim `permissions` contiene tanto `evaluaciones:calificar` como `comites:gestionar`
- **WHEN** declara un conflicto sin `rolDeclarante`
- **THEN** el sistema responde `422 Unprocessable Entity` con `codigo = ROL_DECLARANTE_REQUERIDO` y no persiste nada.

#### Scenario: Usuario con ambos roles indica uno válido

- **GIVEN** un usuario con `evaluaciones:calificar` y `comites:gestionar` que envía `rolDeclarante = EVALUADOR`
- **WHEN** declara el conflicto
- **THEN** se aplica el flujo de evaluador y el conflicto queda con `rolDeclarante = EVALUADOR`.

### Requirement: Declaración del evaluador con invalidación de su evaluación y reasignación

Cuando un evaluador declara conflicto, `MS-POS` SHALL exigir una `AsignacionEvaluacion` vigente (`PENDIENTE`, `EN_PROGRESO` o `COMPLETADA`; si no, `422 EVALUADOR_SIN_ASIGNACION_VIGENTE`), pasarla a `REASIGNADA_POR_CONFLICTO`, invalidar su `Evaluacion` (`BORRADOR` o `ENVIADA_DEFINITIVA`) a `INVALIDADA_POR_CONFLICTO` conservando puntaje histórico y motivo, y revocar su acceso confidencial. Todo SHALL ejecutarse en una única transacción atómica.

#### Scenario: Evaluador con asignación pendiente sin evaluación

- **GIVEN** un evaluador con asignación `PENDIENTE` y sin `Evaluacion`
- **WHEN** declara el conflicto
- **THEN** su asignación pasa a `REASIGNADA_POR_CONFLICTO` y no se crea ninguna `Evaluacion`.

#### Scenario: Evaluador con borrador en curso

- **GIVEN** un evaluador con asignación `EN_PROGRESO` y una `Evaluacion` en `BORRADOR`
- **WHEN** declara el conflicto
- **THEN** la asignación pasa a `REASIGNADA_POR_CONFLICTO` y la evaluación a `INVALIDADA_POR_CONFLICTO` con `motivoInvalidacion` no vacío.

#### Scenario: Evaluador con evaluación definitiva ya enviada

- **GIVEN** un evaluador con asignación `COMPLETADA` y una `Evaluacion` `ENVIADA_DEFINITIVA` con puntaje `80.00`
- **WHEN** declara el conflicto
- **THEN** la asignación pasa a `REASIGNADA_POR_CONFLICTO`, la evaluación pasa a `INVALIDADA_POR_CONFLICTO` conservando `80.00` como puntaje histórico y deja de contar para la consolidación.

#### Scenario: Evaluador sin asignación vigente sobre la postulación

- **GIVEN** un `MIEMBRO_COMITE` sin asignación vigente sobre la postulación P (o con la asignación ya `REASIGNADA_POR_CONFLICTO`)
- **WHEN** intenta declarar un conflicto sobre P
- **THEN** el sistema responde `422 Unprocessable Entity` con `codigo = EVALUADOR_SIN_ASIGNACION_VIGENTE` y no persiste nada.

#### Scenario: Acceso del evaluador tras declarar

- **GIVEN** un evaluador que declaró conflicto sobre P
- **WHEN** intenta guardar un borrador, enviar o consultar evaluaciones de coevaluadores de P
- **THEN** recibe el rechazo ya definido para asignaciones `REASIGNADA_POR_CONFLICTO` (`AsignacionNoEvaluable` / acceso denegado) sin revelar datos de P.

### Requirement: Reasignación automática transaccional o alerta de reemplazo pendiente

En la misma transacción, `MS-POS` SHALL intentar crear una `AsignacionEvaluacion` `PENDIENTE` para un miembro activo del mismo comité (excluyendo declarante, conflictuados y ya vigentes, priorizando menor carga abierta) heredando `fechaLimiteEvaluacion`. Si hay reemplazo, `estadoSeguimiento = REEMPLAZADO` con `asignacionReemplazoId`; sin candidato elegible o con fecha límite vencida, SHALL NOT abortar y SHALL persistir en `REEMPLAZO_PENDIENTE`.

#### Scenario: Reasignación automática con candidato elegible

- **GIVEN** un comité con miembros activos A (declarante, asignado), B (asignado) y C (sin carga y sin conflicto)
- **WHEN** A declara el conflicto
- **THEN** se crea una asignación `PENDIENTE` para C con la misma `fechaLimiteEvaluacion` y el conflicto queda `REEMPLAZADO` con `asignacionReemplazoId` informado.

#### Scenario: El candidato con conflicto propio no es reasignable

- **GIVEN** un miembro C con un `ConflictoInteres` previo sobre la misma postulación y un miembro D elegible
- **WHEN** A declara el conflicto
- **THEN** el reemplazo recae en D y nunca en C.

#### Scenario: Selección balanceada del reemplazo

- **GIVEN** dos candidatos elegibles con cargas abiertas 3 y 1
- **WHEN** el declarante registra el conflicto
- **THEN** se asigna el candidato con carga 1.

#### Scenario: Sin candidato elegible

- **GIVEN** un comité sin otros miembros activos elegibles
- **WHEN** el evaluador declara el conflicto
- **THEN** el sistema responde `201 Created` con `estadoSeguimiento = REEMPLAZO_PENDIENTE`, la asignación y la evaluación del declarante quedan invalidadas y no se crea ninguna asignación nueva.

#### Scenario: Fecha límite vencida

- **GIVEN** una asignación reasignada cuya `fechaLimiteEvaluacion` ya pasó
- **WHEN** el evaluador declara el conflicto
- **THEN** el conflicto queda `REEMPLAZO_PENDIENTE` sin intentar crear asignación nueva.

#### Scenario: Reemplazo simultáneo del mismo candidato por dos declaraciones

- **GIVEN** dos evaluadores de la misma postulación que declaran a la vez y cuyo mejor candidato coincide
- **WHEN** ambas transacciones confirman
- **THEN** ninguna deja datos parciales: la que pierde la carrera responde `409 Conflict` con `codigo = CONFLICTO_CONCURRENCIA` y puede reintentarse.

### Requirement: Consolidación cerrada bloquea la declaración del evaluador

`MS-POS` SHALL rechazar con `409 CONSOLIDACION_CERRADA` sin persistir cambios la declaración de un evaluador si el `ResultadoConsolidadoRanking` está `CONFIRMADO` (RF-09) o tiene decisión de caso límite (`TieneDecisionCasoLimite = true`, RF-10). Si está `PROVISIONAL` sin decisión de caso límite, SHALL eliminarlo en la misma transacción y SHALL solicitar `IntentarConsolidarAutomaticamenteAsync` tras el commit.

#### Scenario: Ranking confirmado

- **GIVEN** una postulación cuyo ranking está `CONFIRMADO` y un evaluador con evaluación `ENVIADA_DEFINITIVA`
- **WHEN** el evaluador declara conflicto
- **THEN** responde `409 Conflict` con `codigo = CONSOLIDACION_CERRADA`, la evaluación sigue `ENVIADA_DEFINITIVA`, la asignación sigue `COMPLETADA` y no existe `ConflictoInteres` nuevo.

#### Scenario: Consolidación provisional con decisión formal de caso límite

- **GIVEN** una postulación con consolidación `PROVISIONAL` que ya cuenta con una decisión de caso límite de RF-10
- **WHEN** un evaluador declara conflicto
- **THEN** responde `409 Conflict` con `codigo = CONSOLIDACION_CERRADA` y no persiste cambios.

#### Scenario: Consolidación provisional sin decisión de caso límite

- **GIVEN** una postulación con consolidación `PROVISIONAL` (sin decisión de caso límite) calculada con la evaluación del declarante
- **WHEN** el evaluador declara conflicto
- **THEN** el resultado provisional previo se elimina en la misma transacción de la declaración y el recálculo automático se solicita una vez tras el commit, excluyendo la evaluación invalidada (sin dejar un resultado provisional obsoleto si quedan menos de dos evaluaciones definitivas o una asignación pendiente).

### Requirement: Declaración del coordinador con bloqueo real de facultades

`MS-POS` SHALL registrar el conflicto de un coordinador en `DELEGACION_PENDIENTE` (`usuarioReemplazoDelegadoId = null`, `tipoDelegado = null`), sin alterar asignaciones ni evaluaciones. Desde ese instante SHALL denegar con `403 CONFLICTO_INTERES_DECISOR` resolver casos límite (RF-10) que incluyan esa postulación y autorizar `excepcion-evaluador-unico` sobre ella mediante el adaptador real de `IVerificadorConflictoInteresDecisor`. SHALL NOT bloquear otras postulaciones.

#### Scenario: Registro de conflicto de coordinador

- **GIVEN** un `COORDINADOR_PROGRAMA` sin conflicto previo sobre P
- **WHEN** declara el conflicto
- **THEN** responde `201 Created` con `rolDeclarante = COORDINADOR`, `estadoSeguimiento = DELEGACION_PENDIENTE`, `usuarioReemplazoDelegadoId = null` y `tipoDelegado = null`, y las asignaciones de P no cambian.

#### Scenario: Bloqueo en la resolución de caso límite (RF-10)

- **GIVEN** un coordinador con conflicto declarado sobre una postulación del grupo afectado por un caso límite activo
- **WHEN** intenta resolver ese caso límite
- **THEN** responde `403 Forbidden` con `codigo = CONFLICTO_INTERES_DECISOR` y no persiste cambios.

#### Scenario: Bloqueo en la excepción de evaluador único

- **GIVEN** un coordinador con conflicto declarado sobre P
- **WHEN** intenta autorizar `excepcion-evaluador-unico` sobre P
- **THEN** responde `403 Forbidden` con `codigo = CONFLICTO_INTERES_DECISOR` y no crea la excepción.

#### Scenario: El bloqueo no se extiende a otras postulaciones

- **GIVEN** un coordinador con conflicto declarado sobre P y ninguno sobre Q
- **WHEN** autoriza una excepción de evaluador único sobre Q
- **THEN** la operación procede con normalidad.

### Requirement: Delegación dedicada del coordinador inhabilitado

`MS-POS` SHALL permitir asignar una única vez el delegado vía `POST /api/v1/postulaciones/{postulacionId}/conflictos-interes/{conflictoId}/delegacion` con `usuarioDelegadoId` y `tipoDelegado` (`COORDINADOR` | `DIRECCION`), para `DIRECCION` o `COORDINADOR_PROGRAMA` sin conflicto ni igual al declarante. SHALL pasar a `DELEGADO`, registrar `fechaDelegacion` y `delegadoPorUsuarioId`, y SHALL NOT designar al declarante ni a otro usuario con conflicto sobre la postulación.

#### Scenario: Dirección asigna delegado

- **GIVEN** un conflicto de coordinador en `DELEGACION_PENDIENTE` y un usuario `DIRECCION`
- **WHEN** asigna `usuarioDelegadoId = U` con `tipoDelegado = DIRECCION`
- **THEN** responde `200 OK` con el conflicto en `DELEGADO`, `usuarioReemplazoDelegadoId = U` y `tipoDelegado = DIRECCION`.

#### Scenario: Otro coordinador sin conflicto asigna delegado

- **GIVEN** un conflicto de coordinador en `DELEGACION_PENDIENTE` y otro `COORDINADOR_PROGRAMA` sin conflicto sobre P
- **WHEN** designa `tipoDelegado = COORDINADOR`
- **THEN** responde `200 OK` y el conflicto queda `DELEGADO`.

#### Scenario: El coordinador inhabilitado intenta delegarse a sí mismo o a otro

- **GIVEN** el coordinador declarante del conflicto
- **WHEN** invoca la delegación sobre su propio conflicto
- **THEN** responde `403 Forbidden` con `codigo = CONFLICTO_INTERES_DECISOR` y el conflicto sigue en `DELEGACION_PENDIENTE`.

#### Scenario: Delegación ya asignada

- **GIVEN** un conflicto en `DELEGADO`
- **WHEN** se intenta asignar otro delegado
- **THEN** responde `409 Conflict` con `codigo = DELEGACION_YA_ASIGNADA` y conserva el delegado original.

#### Scenario: Delegación sobre conflicto de evaluador

- **GIVEN** un conflicto con `rolDeclarante = EVALUADOR`
- **WHEN** se intenta asignar delegado
- **THEN** responde `422 Unprocessable Entity` con `codigo = CONFLICTO_NO_REQUIERE_DELEGACION`.

#### Scenario: Delegado inválido

- **GIVEN** un conflicto de coordinador en `DELEGACION_PENDIENTE`
- **WHEN** el delegado propuesto es el propio declarante o tiene conflicto declarado sobre P
- **THEN** responde `422 Unprocessable Entity` con `codigo = DELEGADO_INVALIDO` y no persiste cambios.

#### Scenario: Delegación sobre conflicto inexistente o de otra postulación

- **GIVEN** un `conflictoId` inexistente o que pertenece a otra postulación
- **WHEN** se invoca la delegación
- **THEN** responde `404 Not Found` con `codigo = CONFLICTO_INTERES_NO_ENCONTRADO`.

#### Scenario: Delegaciones simultáneas

- **GIVEN** dos usuarios que delegan el mismo conflicto a la vez
- **WHEN** ambos confirman
- **THEN** exactamente uno persiste y el otro responde `409 Conflict` (`DELEGACION_YA_ASIGNADA` o `CONFLICTO_CONCURRENCIA`).

### Requirement: Consulta de conflictos y alertas de reemplazo pendiente

El sistema `MS-POS` SHALL exponer `GET /api/v1/postulaciones/{postulacionId}/conflictos-interes` y `GET /api/v1/conflictos-interes?convocatoriaId=&estadoSeguimiento=&pagina=&tamano=` (paginado, `1 <= tamano <= 100`, orden `fechaDeclaracion ASC`). Todo usuario con el permiso `conflictos_interes:gestionar` SHALL ver todos los conflictos de la postulación y acceder al listado paginado; un usuario con únicamente `evaluaciones:calificar` (sin `conflictos_interes:gestionar`) SHALL ver únicamente sus propias declaraciones (`usuarioDeclaranteId == sub`) en la consulta por postulación y SHALL NOT acceder al listado paginado. Las respuestas SHALL NOT incluir `ipOrigen`.

#### Scenario: Coordinador consulta alertas de reemplazo pendiente

- **GIVEN** tres conflictos de una convocatoria, uno `REEMPLAZO_PENDIENTE`, y un usuario autenticado con `conflictos_interes:gestionar`
- **WHEN** filtra por `estadoSeguimiento = REEMPLAZO_PENDIENTE` en `GET /api/v1/conflictos-interes`
- **THEN** recibe solo ese conflicto con `total = 1`.

#### Scenario: Evaluador solo ve su propio conflicto

- **GIVEN** conflictos de los evaluadores A y B sobre la postulación P, y que A porta `evaluaciones:calificar` sin `conflictos_interes:gestionar`
- **WHEN** A consulta `GET /api/v1/postulaciones/{P}/conflictos-interes`
- **THEN** recibe únicamente el suyo.

#### Scenario: Evaluador no accede al listado paginado

- **GIVEN** un usuario autenticado con `evaluaciones:calificar` sin `conflictos_interes:gestionar`
- **WHEN** consulta `GET /api/v1/conflictos-interes`
- **THEN** responde `403 Forbidden` con `codigo = PERMISO_DENEGADO`.

#### Scenario: Tamaño de página inválido

- **GIVEN** un usuario autenticado con `conflictos_interes:gestionar`
- **WHEN** solicita `tamano = 101`
- **THEN** responde `400 Bad Request` con `codigo = VALIDACION_FALLIDA`.

### Requirement: Autorización por rol sobre los conflictos de interés

El sistema `MS-POS` SHALL aplicar autorización PBAC estricta mediante el claim `permissions` del JWT (usuario autenticado), respondiendo `401 Unauthorized` sin token y `403 Forbidden` con `ProblemDetails` (`codigo = PERMISO_DENEGADO`, recurso `"los conflictos de interés"`) cuando falte el permiso requerido:
- `POST /api/v1/postulaciones/{postulacionId}/conflictos-interes` (`RegistroConflictoInteres`) → `evaluaciones:calificar` OR `comites:gestionar` (sin aceptar `evaluaciones:registrar_propia`; preserva el `403` para `DIRECCION`, que solo porta `conflictos_interes:gestionar`).
- `GET /api/v1/postulaciones/{postulacionId}/conflictos-interes` (`ConsultaConflictosInteresPostulacion`) → `evaluaciones:calificar` OR `conflictos_interes:gestionar`.
- `GET /api/v1/conflictos-interes` (`ListadoAlertasConflictosInteres`) y `POST /api/v1/postulaciones/{postulacionId}/conflictos-interes/{conflictoId}/delegacion` (`GestionDelegacionConflictoInteres`) → `conflictos_interes:gestionar`.

#### Scenario: Sin autenticación

- **GIVEN** una solicitud sin token
- **WHEN** invoca cualquier endpoint de conflictos de interés
- **THEN** responde `401 Unauthorized`.

#### Scenario: Rol sin permiso para registrar

- **GIVEN** un usuario `DIRECCION` (o cualquier usuario) cuyo claim `permissions` incluye `conflictos_interes:gestionar` pero NO incluye `evaluaciones:calificar` ni `comites:gestionar`
- **WHEN** intenta registrar un conflicto
- **THEN** responde `403 Forbidden` con `codigo = PERMISO_DENEGADO`.

#### Scenario: Acceso con rol personalizado portando los permisos PBAC correspondientes (OCP)

- **GIVEN** un usuario con rol personalizado portando `evaluaciones:calificar` o `comites:gestionar` para declarar, o `conflictos_interes:gestionar` para consultar todos, listar alertas y delegar
- **WHEN** invoca el endpoint correspondiente
- **THEN** la autorización se concede y la operación se ejecuta sin requerir nombres de rol fijos.

#### Scenario: Roles legados sin claim permissions y permiso evaluaciones:registrar_propia denegados

- **GIVEN** un usuario autenticado con rol `COORDINADOR_PROGRAMA`, `MIEMBRO_COMITE` o `DIRECCION` sin el claim `permissions` requerido (o portando únicamente `evaluaciones:registrar_propia`)
- **WHEN** invoca cualquiera de los 4 endpoints de conflictos de interés
- **THEN** responde `403 Forbidden` con `codigo = PERMISO_DENEGADO`.

### Requirement: Persistencia íntegra e inmutabilidad del conflicto

`MS-POS` SHALL persistir en `postulaciones.conflictos_interes` con `timestamptz`, enums `VARCHAR` mayúsculas con `CHECK`, `CHECK` de coherencia entre `rol_declarante`, `estado_seguimiento` y delegación, `irreversible = true`, FKs sin cascada hacia asignaciones, índice único `(usuario_declarante_id, postulacion_id)` y `version` para concurrencia optimista (`409 CONFLICTO_CONCURRENCIA`). `motivoJustificado`, `rolDeclarante`, `fechaDeclaracion` e `ipOrigen` SHALL NOT modificarse tras el registro.

#### Scenario: Violación de coherencia a nivel de base de datos

- **GIVEN** una fila con `rol_declarante = EVALUADOR` y `tipo_delegado` informado
- **WHEN** se intenta insertar directamente
- **THEN** PostgreSQL la rechaza por `CHECK`.

#### Scenario: Inmutabilidad del motivo

- **GIVEN** un conflicto persistido
- **WHEN** se asigna posteriormente un delegado o se cierra un reemplazo pendiente
- **THEN** `motivoJustificado`, `rolDeclarante`, `fechaDeclaracion` e `ipOrigen` conservan su valor original.

### Requirement: Evento de auditoría RF-35 sin PII mediante puerto temporal

Tras confirmar la transacción, `MS-POS` SHALL publicar por `IPublicadorAuditoria` un evento por cada registro y delegación con `accion`, ids relevantes, `rolDeclarante`, `motivoJustificado`, `ipOrigen`, `estadoSeguimiento` y `fechaUtc`. El payload SHALL NOT incluir PII socioeconómica del postulante (`RN-PLT-05`). Mientras no exista transporte hacia `MS-AUD` (`DEC-08`), el adaptador SHALL ser *no-op*; un fallo del publicador SHALL NOT revertir la operación confirmada.

#### Scenario: Evento emitido tras registrar el conflicto

- **GIVEN** una declaración válida de evaluador
- **WHEN** la transacción confirma
- **THEN** se publica exactamente un evento `CONFLICTO_INTERES_REGISTRADO` con `motivoJustificado`, `ipOrigen` e ids relevantes y sin datos personales del postulante.

#### Scenario: Sin evento ante rechazo

- **GIVEN** una declaración rechazada (duplicada, `CONSOLIDACION_CERRADA` o sin asignación)
- **WHEN** el sistema responde con error
- **THEN** no se publica ningún evento de auditoría.

#### Scenario: Evento emitido tras delegación

- **GIVEN** una delegación exitosa
- **WHEN** la transacción confirma
- **THEN** se publica un evento `DELEGADO_CONFLICTO_ASIGNADO` con el usuario actor, el delegado y el tipo de delegado.

#### Scenario: Fallo del publicador tras el commit

- **GIVEN** un publicador que lanza una excepción
- **WHEN** se registra un conflicto válido
- **THEN** el conflicto permanece persistido, la respuesta es `201 Created` y el fallo queda registrado en el log.
