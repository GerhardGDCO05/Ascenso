## ADDED Requirements

### Requirement: Registro irreversible de conflicto de interés con motivo obligatorio

El sistema `MS-POS` SHALL permitir a un usuario autenticado con rol `MIEMBRO_COMITE` o `COORDINADOR_PROGRAMA` declarar un `ConflictoInteres` sobre una postulación mediante `POST /api/v1/postulaciones/{postulacionId}/conflictos-interes`, exigiendo `motivoJustificado` (texto con entre 10 y 1000 caracteres tras `trim`). El `ConflictoInteres` SHALL registrar `usuarioDeclaranteId` (usuario autenticado), `convocatoriaId` (derivada de la postulación en el servidor), `rolDeclarante`, `fechaDeclaracion` (UTC), `ipOrigen` (obtenida en el servidor desde `HttpContext.Connection.RemoteIpAddress`, nunca del cuerpo) e `irreversible = true`. El conflicto SHALL ser irreversible: no existe operación de retiro ni edición, y un mismo `usuarioDeclaranteId` SHALL NOT declarar dos conflictos sobre la misma `postulacionId`, garantizado por un índice único en PostgreSQL sobre `(usuario_declarante_id, postulacion_id)`.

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

- **GIVEN** una `postulacionId` sin asignaciones ni resultados consolidados en `MS-POS`
- **WHEN** un usuario autorizado intenta declarar un conflicto
- **THEN** el sistema responde `404 Not Found` con `codigo = POSTULACION_SIN_CONTEXTO_EVALUACION` y no persiste nada.

### Requirement: Rol declarante derivado y validado contra el JWT

El sistema `MS-POS` SHALL derivar `rolDeclarante` desde los roles reales del JWT: `MIEMBRO_COMITE` implica `EVALUADOR` y `COORDINADOR_PROGRAMA` implica `COORDINADOR`. El campo opcional `rolDeclarante` del cuerpo SHALL ser obligatorio únicamente cuando el usuario posea ambos roles y SHALL ser rechazado si el usuario no posee el rol solicitado. Un valor del cuerpo SHALL NOT elevar privilegios ni sustituir al rol del token.

#### Scenario: Usuario con un solo rol ignora la ambigüedad

- **GIVEN** un usuario con únicamente el rol `COORDINADOR_PROGRAMA`
- **WHEN** declara un conflicto sin `rolDeclarante`
- **THEN** el conflicto se registra con `rolDeclarante = COORDINADOR`.

#### Scenario: Rol solicitado que el usuario no posee

- **GIVEN** un usuario con únicamente el rol `MIEMBRO_COMITE`
- **WHEN** envía `rolDeclarante = COORDINADOR`
- **THEN** el sistema responde `403 Forbidden` con `codigo = ROL_DECLARANTE_NO_AUTORIZADO` y no persiste nada.

#### Scenario: Usuario con ambos roles sin indicar el rol

- **GIVEN** un usuario con los roles `MIEMBRO_COMITE` y `COORDINADOR_PROGRAMA`
- **WHEN** declara un conflicto sin `rolDeclarante`
- **THEN** el sistema responde `422 Unprocessable Entity` con `codigo = ROL_DECLARANTE_REQUERIDO` y no persiste nada.

#### Scenario: Usuario con ambos roles indica uno válido

- **GIVEN** un usuario con ambos roles y `rolDeclarante = EVALUADOR`
- **WHEN** declara el conflicto
- **THEN** se aplica el flujo de evaluador y el conflicto queda con `rolDeclarante = EVALUADOR`.

### Requirement: Declaración del evaluador con invalidación de su evaluación y reasignación

El sistema `MS-POS` SHALL, cuando un evaluador declara un conflicto, exigir que tenga una `AsignacionEvaluacion` vigente (`PENDIENTE`, `EN_PROGRESO` o `COMPLETADA`) sobre la postulación (`422 EVALUADOR_SIN_ASIGNACION_VIGENTE` en caso contrario), llevar esa asignación a `REASIGNADA_POR_CONFLICTO`, invalidar su `Evaluacion` en `BORRADOR` o `ENVIADA_DEFINITIVA` a `INVALIDADA_POR_CONFLICTO` conservando su puntaje histórico y registrando el motivo, y revocar su acceso confidencial a la postulación. Todo SHALL ocurrir en una única transacción atómica.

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

El sistema `MS-POS` SHALL intentar, dentro de la misma transacción de la declaración, crear una nueva `AsignacionEvaluacion` en `PENDIENTE` para un miembro activo del mismo comité mediante `ServicioAsignacionEvaluadores`, excluyendo al declarante, a cualquier evaluador con `ConflictoInteres` sobre la postulación y a los evaluadores ya vigentes, y priorizando menor carga abierta. La nueva asignación SHALL heredar `fechaLimiteEvaluacion` de la asignación reasignada. Si no existe candidato elegible, o la fecha límite heredada ya no es posterior al instante actual, el sistema SHALL NOT abortar la declaración: SHALL persistir el conflicto con `estadoSeguimiento = REEMPLAZO_PENDIENTE`; si hay reemplazo, `estadoSeguimiento = REEMPLAZADO` y `asignacionReemplazoId` informa la nueva asignación.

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

El sistema `MS-POS` SHALL rechazar con `409 Conflict` y `codigo = CONSOLIDACION_CERRADA` la declaración de un evaluador cuando el `ResultadoConsolidadoRanking` de la postulación esté en `CONFIRMADO` (RF-09) o posea una decisión formal de caso límite (`TieneDecisionCasoLimite = true`, RF-10), sin persistir cambios. Cuando el resultado esté `PROVISIONAL` sin decisión de caso límite, SHALL eliminar ese resultado provisional dentro de la misma transacción del conflicto y SHALL solicitar `IntentarConsolidarAutomaticamenteAsync` una vez tras confirmar la transacción (recreando un `PROVISIONAL` limpio si quedan al menos dos evaluaciones definitivas y ninguna asignación pendiente, o dejándola sin resultado consolidado en caso contrario para que `ConfirmarRanking` bloquee correctamente).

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

El sistema `MS-POS` SHALL registrar la declaración de un coordinador con `estadoSeguimiento = DELEGACION_PENDIENTE`, `usuarioReemplazoDelegadoId = null` y `tipoDelegado = null`, sin alterar asignaciones ni evaluaciones. Desde ese instante el sistema SHALL denegar con `403 Forbidden` y `codigo = CONFLICTO_INTERES_DECISOR` al coordinador declarante cualquier intento de resolver casos límite de ranking (RF-10) que incluyan esa postulación y de autorizar una excepción de evaluador único sobre esa postulación, usando el adaptador real del puerto `IVerificadorConflictoInteresDecisor`. Una declaración sobre la postulación P SHALL NOT bloquear al mismo coordinador sobre otras postulaciones.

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

El sistema `MS-POS` SHALL permitir asignar una única vez el delegado de un conflicto de coordinador mediante `POST /api/v1/postulaciones/{postulacionId}/conflictos-interes/{conflictoId}/delegacion` con `usuarioDelegadoId` y `tipoDelegado` (`COORDINADOR` | `DIRECCION`), autorizado para `DIRECCION` o `COORDINADOR_PROGRAMA` siempre que el invocador no sea el coordinador inhabilitado ni tenga conflicto declarado sobre esa postulación. La operación SHALL llevar el conflicto a `DELEGADO`, SHALL registrar `fechaDelegacion` y `delegadoPorUsuarioId`, y SHALL NOT permitir designar al propio declarante ni a un usuario con conflicto declarado sobre esa postulación.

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

El sistema `MS-POS` SHALL exponer `GET /api/v1/postulaciones/{postulacionId}/conflictos-interes` y `GET /api/v1/conflictos-interes?convocatoriaId=&estadoSeguimiento=&pagina=&tamano=` (paginado, `1 <= tamano <= 100`, orden `fechaDeclaracion ASC`). `COORDINADOR_PROGRAMA` y `DIRECCION` SHALL ver todos los conflictos; `MIEMBRO_COMITE` SHALL ver únicamente los propios en la consulta por postulación y SHALL NOT acceder al listado paginado. Las respuestas SHALL NOT incluir `ipOrigen`.

#### Scenario: Coordinador consulta alertas de reemplazo pendiente

- **GIVEN** tres conflictos de una convocatoria, uno `REEMPLAZO_PENDIENTE`
- **WHEN** el coordinador filtra por `estadoSeguimiento = REEMPLAZO_PENDIENTE`
- **THEN** recibe solo ese conflicto con `total = 1`.

#### Scenario: Evaluador solo ve su propio conflicto

- **GIVEN** conflictos de los evaluadores A y B sobre P
- **WHEN** A consulta los conflictos de P
- **THEN** recibe únicamente el suyo.

#### Scenario: Evaluador no accede al listado paginado

- **GIVEN** un `MIEMBRO_COMITE`
- **WHEN** consulta `GET /api/v1/conflictos-interes`
- **THEN** responde `403 Forbidden` con `codigo = PERMISO_DENEGADO`.

#### Scenario: Tamaño de página inválido

- **GIVEN** un coordinador autenticado
- **WHEN** solicita `tamano = 101`
- **THEN** responde `400 Bad Request` con `codigo = VALIDACION_FALLIDA`.

### Requirement: Autorización por rol sobre los conflictos de interés

El sistema `MS-POS` SHALL responder `401 Unauthorized` sin token y `403 Forbidden` con `codigo = PERMISO_DENEGADO` cuando el rol no corresponda: registro para `MIEMBRO_COMITE` y `COORDINADOR_PROGRAMA`; consulta por postulación para `MIEMBRO_COMITE` (solo propios), `COORDINADOR_PROGRAMA` y `DIRECCION`; listado de alertas y delegación para `COORDINADOR_PROGRAMA` y `DIRECCION`. El sistema SHALL preservar el esquema de autorización por roles vigente (sin migrar a PBAC).

#### Scenario: Sin autenticación

- **GIVEN** una solicitud sin token
- **WHEN** invoca cualquier endpoint de conflictos de interés
- **THEN** responde `401 Unauthorized`.

#### Scenario: Rol sin permiso para registrar

- **GIVEN** un usuario `DIRECCION` sin rol de comité ni coordinador
- **WHEN** intenta registrar un conflicto
- **THEN** responde `403 Forbidden` con `codigo = PERMISO_DENEGADO`.

### Requirement: Persistencia íntegra e inmutabilidad del conflicto

El sistema `MS-POS` SHALL persistir los conflictos en `postulaciones.conflictos_interes` con fechas `timestamptz`, enumeraciones en `VARCHAR` mayúsculas con `CHECK`, `CHECK` de coherencia entre `rol_declarante`, `estado_seguimiento` y delegación, `irreversible = true` obligatorio, claves foráneas sin cascada hacia las asignaciones, el índice único `(usuario_declarante_id, postulacion_id)` y `version` para concurrencia optimista (`409 CONFLICTO_CONCURRENCIA`). El `motivoJustificado`, `rolDeclarante`, `fechaDeclaracion` e `ipOrigen` SHALL NOT modificarse tras el registro.

#### Scenario: Violación de coherencia a nivel de base de datos

- **GIVEN** una fila con `rol_declarante = EVALUADOR` y `tipo_delegado` informado
- **WHEN** se intenta insertar directamente
- **THEN** PostgreSQL la rechaza por `CHECK`.

#### Scenario: Inmutabilidad del motivo

- **GIVEN** un conflicto persistido
- **WHEN** se asigna posteriormente un delegado o se cierra un reemplazo pendiente
- **THEN** `motivoJustificado`, `rolDeclarante`, `fechaDeclaracion` e `ipOrigen` conservan su valor original.

### Requirement: Evento de auditoría RF-35 sin PII mediante puerto temporal

El sistema `MS-POS` SHALL publicar, después de confirmar la transacción, un evento de auditoría por cada registro de conflicto y por cada delegación a través del puerto `IPublicadorAuditoria`, con `accion`, `conflictoInteresId`, `postulacionId`, `convocatoriaId`, `usuarioActorId`, `rolDeclarante`, `motivoJustificado`, `ipOrigen`, `estadoSeguimiento`, ids de asignaciones involucradas y `fechaUtc`. El payload SHALL NOT contener nombres, cédula, ingresos ni datos socioeconómicos del postulante (`RN-PLT-05`). Hasta que exista el transporte hacia `MS-AUD` (`DEC-08`), el adaptador registrado SHALL ser *no-op*; un fallo del publicador SHALL NOT revertir ni ocultar la declaración ya confirmada.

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
