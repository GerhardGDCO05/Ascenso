# ms-pos/comites Specification

## Purpose

Conformación del comité evaluador de un programa y convocatoria en `MS-POS` (creación con jefatura, miembros internos y externos, desvinculación con historial, consulta y autorización por rol).

## Requirements

### Requirement: Conformación del comité evaluador por programa y convocatoria

El sistema `MS-POS` SHALL permitir al `COORDINADOR_PROGRAMA` crear el `ComiteEvaluador` de un programa y convocatoria con nombre (máximo 200 caracteres) y `jefaturaUsuarioId`, registrando `fechaConformacion` (fecha UTC) y `conformadoPorUsuarioId` (usuario autenticado). El comité SHALL nacer activo con la jefatura como primer miembro (`JEFATURA`, `INTERNO`) y SHALL existir como máximo uno por programa y convocatoria.

#### Scenario: Creación exitosa del comité

- **GIVEN** un `COORDINADOR_PROGRAMA` autenticado y un programa y convocatoria sin comité
- **WHEN** crea el comité con nombre y jefatura válidos
- **THEN** responde `201 Created` con el comité activo, `fechaConformacion` y `conformadoPorUsuarioId` registrados y un único miembro activo con `rol = JEFATURA` y `tipo = INTERNO` correspondiente a la jefatura.

#### Scenario: Comité duplicado para el programa y la convocatoria

- **GIVEN** un programa y convocatoria que ya tienen comité
- **WHEN** se intenta crear otro comité para la misma combinación, incluso de forma simultánea
- **THEN** responde `409 Conflict` con `codigo = COMITE_DUPLICADO` y no se persiste un segundo comité.

#### Scenario: Datos obligatorios inválidos

- **GIVEN** una solicitud con nombre vacío o de más de 200 caracteres, o con identificadores vacíos (`programaBecaId`, `convocatoriaId`, `jefaturaUsuarioId`)
- **WHEN** se envía la creación
- **THEN** responde `400 Bad Request` (`ProblemDetails` con código de validación) y no ejecuta la operación.

### Requirement: Miembros internos y externos del comité

El sistema `MS-POS` SHALL permitir al `COORDINADOR_PROGRAMA` agregar al comité evaluadores `INTERNO` o `EXTERNO` con `rol = EVALUADOR`, registrando `fechaAsignacion` (fecha UTC del servidor) y `activo = true`. Un mismo `usuarioEvaluadorId` SHALL NOT estar activo dos veces en el mismo comité. Un evaluador desvinculado SHALL poder reincorporarse mediante una nueva membresía.

#### Scenario: Agregar evaluador interno

- **GIVEN** un comité existente
- **WHEN** el coordinador agrega un usuario con `tipo = INTERNO`
- **THEN** responde `201 Created` con el comité y el nuevo miembro activo con `rol = EVALUADOR`, `tipo = INTERNO` y `fechaAsignacion`.

#### Scenario: Agregar evaluador externo

- **GIVEN** un comité existente
- **WHEN** el coordinador agrega un usuario con `tipo = EXTERNO`
- **THEN** el comité incluye al miembro activo con `tipo = EXTERNO` y `rol = EVALUADOR`.

#### Scenario: Miembro ya activo en el comité

- **GIVEN** un usuario que ya es miembro activo del comité (incluida la jefatura)
- **WHEN** se intenta agregarlo de nuevo
- **THEN** responde `409 Conflict` con `codigo = MIEMBRO_COMITE_DUPLICADO` y el comité no cambia.

#### Scenario: Tipo de evaluador no válido

- **GIVEN** una solicitud con un `tipo` distinto de `INTERNO` o `EXTERNO`, o con `usuarioEvaluadorId` vacío
- **WHEN** se envía la solicitud
- **THEN** responde `400 Bad Request` y no ejecuta la operación.

#### Scenario: Comité inexistente

- **GIVEN** un identificador de comité que no existe
- **WHEN** se agrega un miembro, se desvincula uno o se consulta
- **THEN** responde `404 Not Found` con `codigo = COMITE_NO_ENCONTRADO`.

#### Scenario: Reincorporación de un miembro desvinculado

- **GIVEN** un evaluador previamente desvinculado del comité
- **WHEN** el coordinador lo agrega de nuevo
- **THEN** se crea una nueva membresía activa y la membresía anterior conserva su `fechaDesvinculacion`.

### Requirement: Desvinculación de miembros con historial

El sistema `MS-POS` SHALL permitir al `COORDINADOR_PROGRAMA` desvincular a un miembro activo del comité marcándolo `activo = false` y registrando `fechaDesvinculacion` (fecha UTC del servidor), sin borrado físico. La jefatura SHALL NOT poder desvincularse. Desvincular a un miembro ya desvinculado SHALL ser idempotente: no cambia la `fechaDesvinculacion` ni la versión del comité y termina sin error.

#### Scenario: Desvinculación exitosa

- **GIVEN** un evaluador activo del comité
- **WHEN** el coordinador lo desvincula
- **THEN** responde `200 OK` con el miembro `activo = false`, `fechaDesvinculacion` registrada y el resto del comité intacto.

#### Scenario: Desvinculación de la jefatura

- **GIVEN** la membresía con `rol = JEFATURA`
- **WHEN** se intenta desvincularla
- **THEN** responde `422 Unprocessable Entity` con `codigo = JEFATURA_NO_DESVINCULABLE` y el comité no cambia.

#### Scenario: Desvinculación repetida

- **GIVEN** un miembro ya desvinculado en una fecha determinada
- **WHEN** se solicita de nuevo su desvinculación
- **THEN** responde `200 OK` sin error y `fechaDesvinculacion` y la versión del comité no cambian.

#### Scenario: Miembro inexistente en el comité

- **GIVEN** un identificador de miembro que no pertenece al comité
- **WHEN** se solicita su desvinculación
- **THEN** responde `404 Not Found` con `codigo = MIEMBRO_COMITE_NO_ENCONTRADO`.

### Requirement: Consulta del comité evaluador

El sistema `MS-POS` SHALL permitir al `COORDINADOR_PROGRAMA` consultar un comité por su identificador y por programa y convocatoria, incluyendo todos sus miembros (activos y desvinculados) con `tipo`, `rol`, fechas y `activo`. Los códigos de enumeración se exponen en mayúsculas (`INTERNO`, `EXTERNO`, `JEFATURA`, `EVALUADOR`).

#### Scenario: Consulta por identificador

- **GIVEN** un comité con miembros activos y desvinculados
- **WHEN** el coordinador consulta `GET /api/v1/comites-evaluadores/{id}`
- **THEN** responde `200 OK` con el comité y todos sus miembros.

#### Scenario: Consulta por programa y convocatoria

- **GIVEN** un programa y convocatoria con comité
- **WHEN** el coordinador consulta por programa y convocatoria
- **THEN** responde `200 OK` con ese comité; si no existe, `404 Not Found` con `codigo = COMITE_NO_ENCONTRADO`.

### Requirement: Autorización por rol sobre los comités evaluadores

El sistema `MS-POS` SHALL exigir autorización PBAC estricta con el permiso `comites:gestionar` en el claim `permissions` (política `GestionComitesEvaluadores`, usuario autenticado) para crear, consultar y modificar comités evaluadores en `api/v1/comites-evaluadores`. Todo usuario autenticado sin `comites:gestionar` —incluidos roles legados como `COORDINADOR_PROGRAMA`, `DIRECCION`, `ADMIN_FINANCIERO` o `MIEMBRO_COMITE` que no porten dicho permiso— SHALL recibir `403 Forbidden` con `codigo = PERMISO_DENEGADO` en formato `ProblemDetails` referenciando `"los comités evaluadores"` y la operación no se ejecuta. Una solicitud sin autenticar SHALL recibir `401 Unauthorized`. Los endpoints de `Postulantes` y `Rubricas` SHALL mantener su comportamiento.

#### Scenario: Coordinador autorizado

- **GIVEN** un usuario autenticado cuyo claim `permissions` incluye `comites:gestionar`
- **WHEN** invoca cualquier endpoint de comités
- **THEN** la autorización se concede.

#### Scenario: Rol financiero denegado

- **GIVEN** un usuario autenticado con rol `ADMIN_FINANCIERO` sin el permiso `comites:gestionar`
- **WHEN** intenta crear, consultar, agregar o desvincular miembros
- **THEN** responde `403 Forbidden` con `codigo = PERMISO_DENEGADO` y no ejecuta la operación.

#### Scenario: Miembro del comité denegado

- **GIVEN** un usuario autenticado con rol `MIEMBRO_COMITE` (con o sin `evaluaciones:calificar`) sin el permiso `comites:gestionar`
- **WHEN** intenta consultar o modificar un comité
- **THEN** responde `403 Forbidden` con `codigo = PERMISO_DENEGADO`.

#### Scenario: Acceso con rol personalizado portando comites:gestionar (OCP)

- **GIVEN** un usuario autenticado con un rol personalizado nuevo cuyo claim `permissions` incluye `comites:gestionar`
- **WHEN** invoca cualquier endpoint de `api/v1/comites-evaluadores`
- **THEN** la autorización se concede y la operación se ejecuta.

#### Scenario: Rol legado sin claim permissions denegado

- **GIVEN** un usuario autenticado con rol `COORDINADOR_PROGRAMA` o `DIRECCION` sin el permiso `comites:gestionar` en `permissions`
- **WHEN** intenta crear, consultar, agregar o desvincular miembros de un comité
- **THEN** responde `403 Forbidden` con `codigo = PERMISO_DENEGADO` y no ejecuta la operación.

#### Scenario: Sin autenticación

- **GIVEN** una solicitud sin token válido
- **WHEN** invoca un endpoint de comités
- **THEN** responde `401 Unauthorized`.

### Requirement: Persistencia íntegra del comité y sus miembros

El sistema `MS-POS` SHALL persistir el comité y sus miembros en el esquema `postulaciones` (`comites_evaluadores`, `miembros_comite`) con auditoría `timestamptz` y fechas de negocio `date`. La base de datos SHALL imponer por sí misma la unicidad por programa y convocatoria, una sola membresía activa por usuario, una sola jefatura activa, los valores válidos de `tipo` y `rol`, la coherencia entre `activo` y `fecha_desvinculacion` y que la jefatura sea `INTERNO`.

#### Scenario: Violación de unicidad por programa y convocatoria

- **GIVEN** un comité persistido para un programa y convocatoria
- **WHEN** se inserta otro comité para la misma combinación
- **THEN** PostgreSQL rechaza la operación por `ux_comites_programa_convocatoria`, traducida a `COMITE_DUPLICADO`.

#### Scenario: Violación de unicidad de membresía activa

- **GIVEN** un usuario con membresía activa en un comité
- **WHEN** se inserta otra membresía activa del mismo usuario en el comité
- **THEN** PostgreSQL rechaza la operación por el índice parcial, traducida a `MIEMBRO_COMITE_DUPLICADO`.

#### Scenario: Violación de restricciones CHECK

- **GIVEN** una fila de miembro con `activo = false` sin `fecha_desvinculacion`, con `activo = true` y `fecha_desvinculacion`, con `tipo` o `rol` inválidos, o con `rol = JEFATURA` y `tipo = EXTERNO`
- **WHEN** se intenta persistir
- **THEN** PostgreSQL rechaza la operación por la restricción `CHECK` correspondiente.

#### Scenario: Recarga fiel del agregado

- **GIVEN** un comité persistido con miembros internos, externos y desvinculados
- **WHEN** se recarga desde la base de datos
- **THEN** conserva `tipo`, `rol`, fechas, `activo`, `Version` y la jefatura.

### Requirement: Asignación de una postulación a evaluadores del comité

El sistema `MS-POS` SHALL permitir al `COORDINADOR_PROGRAMA` asignar una postulación existente, perteneciente a la convocatoria del comité y en estado `EN_EVALUACION` (`RN-POS-04`), a evaluadores activos de un `ComiteEvaluador` en una operación atómica, con `fechaLimiteEvaluacion` futura. Cada `AsignacionEvaluacion` SHALL nacer `PENDIENTE` con la `convocatoriaId` del comité. Tras la operación la postulación SHALL tener al menos 2 asignaciones vigentes de evaluadores distintos del mismo comité (RN-POS-04), salvo que exista una excepción de evaluador único autorizada para esa postulación, caso en que el mínimo efectivo SHALL ser 1; si no se cumple el mínimo efectivo, no se persiste nada.

#### Scenario: Asignación manual a dos evaluadores

- **GIVEN** un comité con al menos dos miembros activos y una postulación sin asignaciones
- **WHEN** el coordinador asigna la postulación indicando dos `usuariosEvaluadoresIds` distintos y una fecha límite futura
- **THEN** responde `201 Created` con dos asignaciones en `PENDIENTE`, con `convocatoriaId` del comité, `miembroComiteId` y `usuarioEvaluadorId` de cada evaluador y `fechaAsignacion` del servidor.

#### Scenario: Menos de dos evaluadores resultantes

- **GIVEN** una postulación sin asignaciones vigentes y sin excepción de evaluador único
- **WHEN** el coordinador solicita un solo evaluador (o dos veces el mismo usuario)
- **THEN** responde `422 Unprocessable Entity` con `codigo = EVALUACIONES_INSUFICIENTES` y no se persiste ninguna asignación.

#### Scenario: Un solo evaluador con excepción autorizada en modo manual

- **GIVEN** una postulación sin asignaciones vigentes y con excepción de evaluador único autorizada
- **WHEN** el coordinador asigna un único evaluador activo del comité
- **THEN** responde `201 Created` con una asignación `PENDIENTE`.

#### Scenario: Un solo evaluador con excepción autorizada en modo automático

- **GIVEN** una postulación con excepción autorizada y un comité con miembros activos
- **WHEN** el coordinador solicita `cantidadEvaluadores = 1`
- **THEN** se selecciona el miembro elegible de menor carga y responde `201 Created` con una asignación `PENDIENTE`.

#### Scenario: La excepción no relaja otras reglas

- **GIVEN** una postulación con excepción autorizada
- **WHEN** el coordinador no indica ningún evaluador, o indica un usuario que no es miembro activo del comité o ya vigente
- **THEN** responde con el mismo error que sin excepción (`400`, `EVALUADOR_NO_MIEMBRO_ACTIVO` o `ASIGNACION_DUPLICADA`) y no se persiste nada.

#### Scenario: Evaluador adicional sobre una postulación ya asignada

- **GIVEN** una postulación con dos asignaciones vigentes
- **WHEN** el coordinador asigna un tercer evaluador activo del mismo comité
- **THEN** responde `201 Created` con la nueva asignación `PENDIENTE` y la postulación conserva sus asignaciones anteriores.

#### Scenario: Comité distinto al de las asignaciones vigentes

- **GIVEN** una postulación con asignaciones vigentes de un comité
- **WHEN** el coordinador intenta asignarla con otro comité
- **THEN** responde `422 Unprocessable Entity` con `codigo = ASIGNACION_INVALIDA` y no se persiste nada.

#### Scenario: Datos de entrada inválidos

- **GIVEN** una solicitud con `comiteId` o `postulacionId` vacíos, `fechaLimiteEvaluacion` vacía, identificadores de evaluador vacíos, o `cantidadEvaluadores` menor que 1 sin lista de evaluadores
- **WHEN** se envía la asignación
- **THEN** responde `400 Bad Request` (`ProblemDetails` de validación) y no ejecuta la operación.

#### Scenario: Fecha límite no futura

- **GIVEN** una `fechaLimiteEvaluacion` igual o anterior al instante de la asignación
- **WHEN** el coordinador asigna la postulación
- **THEN** responde `422 Unprocessable Entity` con `codigo = ASIGNACION_INVALIDA` y no se persiste nada.

#### Scenario: Comité inexistente o inactivo

- **GIVEN** un `comiteId` inexistente, o de un comité con `activo = false`
- **WHEN** el coordinador asigna la postulación
- **THEN** responde `404 Not Found` con `codigo = COMITE_NO_ENCONTRADO` o `422 Unprocessable Entity` con `codigo = COMITE_INACTIVO`, respectivamente.

#### Scenario: Postulación inexistente

- **GIVEN** un comité existente y un `postulacionId` que no corresponde a ninguna postulación registrada
- **WHEN** el coordinador intenta asignar evaluadores a esa postulación
- **THEN** responde `404 Not Found` con `codigo = POSTULACION_NO_ENCONTRADA` y no se persiste ninguna asignación ni se notifica a evaluadores.

#### Scenario: Postulación en convocatoria distinta a la del comité

- **GIVEN** un comité existente y una postulación perteneciente a una convocatoria diferente a la del comité
- **WHEN** el coordinador intenta asignar evaluadores del comité a esa postulación
- **THEN** responde `422 Unprocessable Entity` con `codigo = ASIGNACION_INVALIDA` y no se persiste ninguna asignación ni se notifica a evaluadores.

#### Scenario: Postulación fuera de estado EN_EVALUACION

- **GIVEN** un comité existente y una postulación de su misma convocatoria cuyo estado es distinto de `EN_EVALUACION` (por ejemplo `RECIBIDA`, `EN_VERIFICACION` o `NO_ELEGIBLE`)
- **WHEN** el coordinador intenta asignar evaluadores a esa postulación
- **THEN** responde `409 Conflict` con `codigo = POSTULACION_NO_EN_EVALUACION` y no se persiste ninguna asignación ni se notifica a evaluadores.

### Requirement: Evaluador activo perteneciente al comité

El sistema `MS-POS` SHALL asignar únicamente a usuarios con una membresía activa (`activo = true`) en el comité indicado; los miembros `INTERNO` y `EXTERNO` son elegibles. Un usuario no miembro, o cuya membresía fue desvinculada, SHALL ser rechazado. El evaluador SHALL ser independiente: un mismo `usuarioEvaluadorId` SHALL NOT aparecer dos veces en una misma solicitud ni estar vigente dos veces para la misma postulación.

#### Scenario: Usuario que no es miembro activo del comité

- **GIVEN** un `usuarioEvaluadorId` que no pertenece al comité o cuya membresía está desvinculada
- **WHEN** el coordinador lo incluye en la asignación
- **THEN** responde `422 Unprocessable Entity` con `codigo = EVALUADOR_NO_MIEMBRO_ACTIVO` y no se persiste ninguna asignación de la solicitud.

#### Scenario: Evaluador externo elegible

- **GIVEN** un miembro activo `EXTERNO` del comité
- **WHEN** el coordinador lo asigna junto con otro miembro activo
- **THEN** la asignación del evaluador externo se crea en `PENDIENTE`.

#### Scenario: Evaluador repetido en la misma solicitud

- **GIVEN** una solicitud con el mismo `usuarioEvaluadorId` dos veces
- **WHEN** se envía la asignación
- **THEN** el evaluador cuenta una sola vez y, si el total resultante es menor que 2, responde `422` con `codigo = EVALUACIONES_INSUFICIENTES`.

### Requirement: No duplicar evaluador vigente por postulación y concurrencia

El sistema `MS-POS` SHALL impedir que un evaluador tenga dos asignaciones vigentes para la misma postulación, incluso ante solicitudes simultáneas, garantizándolo con un índice único parcial en PostgreSQL (`postulacion_id`, `usuario_evaluador_id` para estados distintos de `REASIGNADA_POR_CONFLICTO`). Un evaluador con asignación `REASIGNADA_POR_CONFLICTO` SHALL NOT bloquear una nueva asignación de ese usuario por los mecanismos del sistema.

#### Scenario: Evaluador ya vigente en la postulación

- **GIVEN** una postulación con una asignación vigente del evaluador A
- **WHEN** el coordinador intenta asignar de nuevo al evaluador A
- **THEN** responde `409 Conflict` con `codigo = ASIGNACION_DUPLICADA` y no se persiste ninguna asignación de la solicitud.

#### Scenario: Dos solicitudes simultáneas con el mismo evaluador

- **GIVEN** dos coordinadores que asignan la misma postulación al mismo evaluador a la vez
- **WHEN** ambas confirman en la base de datos
- **THEN** exactamente una se persiste y la otra responde `409 Conflict` con `codigo = ASIGNACION_DUPLICADA`.

### Requirement: Selección balanceada de evaluadores

El sistema `MS-POS` SHALL permitir al coordinador delegar la selección omitiendo `usuariosEvaluadoresIds` e indicando `cantidadEvaluadores` (mínimo 2). El sistema SHALL elegir miembros activos no vigentes en la postulación con menor carga (asignaciones del comité `PENDIENTE` o `EN_PROGRESO`), con desempate determinista por `fechaAsignacion` de la membresía y `miembroComiteId`.

#### Scenario: Selección por menor carga

- **GIVEN** un comité con tres evaluadores activos con 0, 1 y 3 asignaciones abiertas
- **WHEN** el coordinador solicita `cantidadEvaluadores = 2` sin lista explícita
- **THEN** se asignan los evaluadores con 0 y 1 asignaciones abiertas.

#### Scenario: Empate de carga determinista

- **GIVEN** evaluadores activos con la misma carga
- **WHEN** se solicita selección automática repetida sobre el mismo estado
- **THEN** se elige siempre en el mismo orden (`fechaAsignacion` de la membresía, luego `miembroComiteId`).

#### Scenario: Miembros elegibles insuficientes

- **GIVEN** un comité con un solo miembro elegible para la postulación
- **WHEN** el coordinador solicita selección automática de 2 evaluadores
- **THEN** responde `422 Unprocessable Entity` con `codigo = EVALUACIONES_INSUFICIENTES` y no se persiste nada.

### Requirement: Consulta de asignaciones por postulación y carga por evaluador

El sistema `MS-POS` SHALL permitir al `COORDINADOR_PROGRAMA` consultar las asignaciones de una postulación (todos los estados, ordenadas por `fechaAsignacion` e `id`; lista vacía si no tiene) y la carga por evaluador de un comité (miembros activos con su cantidad de asignaciones abiertas, incluidos los de carga cero).

#### Scenario: Asignaciones de una postulación

- **GIVEN** una postulación con asignaciones
- **WHEN** el coordinador consulta `GET /api/v1/asignaciones-evaluacion/postulaciones/{postulacionId}`
- **THEN** responde `200 OK` con todas las asignaciones, incluidos `usuarioEvaluadorId`, `estado`, fechas y `version`.

#### Scenario: Carga por evaluador del comité

- **GIVEN** un comité existente
- **WHEN** el coordinador consulta la carga del comité
- **THEN** responde `200 OK` con cada miembro activo y su número de asignaciones abiertas, y `404 COMITE_NO_ENCONTRADO` si el comité no existe.

### Requirement: Asignaciones propias del evaluador con evaluación ciega

El sistema `MS-POS` SHALL permitir al usuario autenticado con permiso `evaluaciones:calificar` consultar sus propias asignaciones paginadas con filtro opcional por `estado`, incluyendo de forma aditiva `rubricaEvaluacionId` (`null` si la convocatoria no tiene comité o rúbrica vinculada) y omitiendo la identidad del postulante y de los coevaluadores (`RN-POS-04`).

#### Scenario: El evaluador ve solo sus asignaciones

- **GIVEN** asignaciones de varios evaluadores, donde una convocatoria del evaluador autenticado cuenta con un comité evaluador y una Rúbrica de Evaluación asociada
- **WHEN** el evaluador autenticado consulta `GET /api/v1/asignaciones-evaluacion/mis-asignaciones`
- **THEN** responde `200 OK` solo con las asignaciones de su propio usuario, con el total para paginar, `pagina` desde 1, `tamano` máximo 100, orden por `fechaLimiteEvaluacion` e `id`, y los campos `asignacionEvaluacionId`, `postulacionId`, `convocatoriaId`, `estado`, `fechaAsignacion`, `fechaLimiteEvaluacion` y `rubricaEvaluacionId` con el identificador de la rúbrica vigente para esa convocatoria
- **AND** omite cualquier campo que revele la identidad del postulante o de los coevaluadores.

#### Scenario: Asignación perteneciente a una convocatoria sin comité o sin rúbrica vinculada

- **GIVEN** un evaluador autenticado con una asignación propia cuya convocatoria todavía no tiene comité recuperable o no tiene una Rúbrica de Evaluación creada
- **WHEN** consulta `GET /api/v1/asignaciones-evaluacion/mis-asignaciones`
- **THEN** el sistema responde `200 OK` sin fallar la consulta y retorna `rubricaEvaluacionId` igual a `null` para dicha asignación, conservando íntegros los demás campos de evaluación ciega.

#### Scenario: Reutilización de resolución de rúbrica por convocatoria dentro de la misma página

- **GIVEN** un evaluador autenticado con múltiples asignaciones en la misma página que comparten el mismo `convocatoriaId`
- **WHEN** consulta `GET /api/v1/asignaciones-evaluacion/mis-asignaciones`
- **THEN** todas las asignaciones de esa convocatoria reciben el mismo `rubricaEvaluacionId` resuelto una sola vez por cada `convocatoriaId` distinto de la página actual.

#### Scenario: Filtro y paginación

- **GIVEN** un evaluador con asignaciones en distintos estados
- **WHEN** consulta con `estado = PENDIENTE`, `pagina` y `tamano`
- **THEN** recibe solo las `PENDIENTE` de esa página con su correspondiente `rubricaEvaluacionId`; un `tamano` mayor que 100, una `pagina` menor que 1 o un `estado` inválido responden `400 Bad Request`.

### Requirement: Autorización de la asignación de evaluación

El sistema `MS-POS` SHALL exigir autorización PBAC estricta mediante el claim `permissions` (usuario autenticado): `comites:gestionar` (política `GestionAsignacionesEvaluacion`) para `POST /api/v1/asignaciones-evaluacion`, `GET /api/v1/asignaciones-evaluacion/postulaciones/{postulacionId}` y `GET /api/v1/asignaciones-evaluacion/comites/{comiteId}/carga`, y `evaluaciones:calificar` (política `ConsultaMisAsignaciones`, sin aceptar `evaluaciones:registrar_propia`) para `GET /api/v1/asignaciones-evaluacion/mis-asignaciones`. Cualquier usuario autenticado sin el permiso requerido (incluidos roles legados sin claim `permissions` o `ADMIN_FINANCIERO`) SHALL recibir `403 Forbidden` con `codigo = PERMISO_DENEGADO` en `ProblemDetails` referenciando `"las asignaciones de evaluación"`; sin token SHALL responder `401 Unauthorized`.

#### Scenario: Rol no permitido

- **GIVEN** un usuario autenticado sin el permiso PBAC requerido: rol legado (`COORDINADOR_PROGRAMA`, `MIEMBRO_COMITE`, `ADMIN_FINANCIERO`) sin claim `permissions`, usuario con `evaluaciones:calificar` en endpoints de `comites:gestionar`, usuario con `comites:gestionar` en `mis-asignaciones`, o usuario con únicamente `evaluaciones:registrar_propia`
- **WHEN** invoca el endpoint
- **THEN** responde `403 Forbidden` con `codigo = PERMISO_DENEGADO`.

#### Scenario: Acceso concedido con rol personalizado portando el permiso PBAC (OCP)

- **GIVEN** un usuario con rol personalizado y permiso `comites:gestionar` para gestión/consultas de asignaciones, o con rol personalizado y permiso `evaluaciones:calificar` para `mis-asignaciones`
- **WHEN** invoca el endpoint correspondiente de `api/v1/asignaciones-evaluacion`
- **THEN** la autorización se concede y la operación se ejecuta.

#### Scenario: Sin autenticación

- **GIVEN** una solicitud sin token válido
- **WHEN** invoca cualquier endpoint de asignaciones
- **THEN** responde `401 Unauthorized`.

### Requirement: Persistencia e integridad de las asignaciones

El sistema `MS-POS` SHALL persistir las asignaciones en `postulaciones.asignaciones_evaluacion` con fechas `timestamptz`, `CHECK` de estado y de `fecha_limite_evaluacion > fecha_asignacion`, claves foráneas sin cascada e índice único parcial de evaluador vigente por postulación. Los conflictos de `Version` SHALL responder `409 Conflict`.

#### Scenario: Violación de restricciones en la base de datos

- **GIVEN** una inserción con estado fuera de catálogo, fecha límite no posterior a la asignación o evaluador vigente duplicado
- **WHEN** se confirma en PostgreSQL
- **THEN** la base de datos la rechaza y la infraestructura traduce el índice único a `ASIGNACION_DUPLICADA`.

#### Scenario: Desvinculación de un miembro con asignaciones

- **GIVEN** un miembro desvinculado (baja lógica de HU 6.1) con asignaciones previas
- **WHEN** se consulta su historial de asignaciones
- **THEN** las asignaciones se conservan sin alteración (la membresía no se borra físicamente).

### Requirement: Autorización de la excepción de evaluador único

El sistema `MS-POS` SHALL permitir al `COORDINADOR_PROGRAMA` o a `DIRECCION` (delegación ante conflicto de interés del coordinador según `RN-POS-06`) autorizar, con `justificacion` obligatoria de 10 a 1000 caracteres, una excepción de evaluador único para una postulación existente en estado `EN_EVALUACION` (`RN-POS-04`), manteniendo activo el bloqueo por conflicto de interés del decisor (`IVerificadorConflictoInteresDecisor`). El autorizador SHALL salir del usuario autenticado y la fecha UTC del servidor. SHALL existir como máximo una excepción por postulación y solo mientras tenga menos de 2 asignaciones vigentes.

#### Scenario: Autorización exitosa

- **GIVEN** una postulación con menos de 2 asignaciones vigentes y sin excepción
- **WHEN** el coordinador autoriza la excepción con una justificación válida
- **THEN** responde `201 Created` con la excepción (`id`, `postulacionId`, `justificacion`, `usuarioAutorizadorId` del token, `fechaAutorizacion` UTC del servidor) y un `Location` hacia la consulta de la excepción.

#### Scenario: Justificación ausente o inválida

- **GIVEN** una solicitud con `justificacion` vacía, solo espacios, menor de 10 o mayor de 1000 caracteres, o con `postulacionId` vacío
- **WHEN** el coordinador autoriza la excepción
- **THEN** responde `400 Bad Request` (`ProblemDetails`) y no se persiste nada; si la regla llega al dominio, el código es `JUSTIFICACION_REQUERIDA`.

#### Scenario: Excepción ya autorizada

- **GIVEN** una postulación que ya tiene una excepción autorizada
- **WHEN** el coordinador intenta autorizarla de nuevo (también con solicitudes simultáneas)
- **THEN** responde `409 Conflict` con `codigo = EXCEPCION_YA_AUTORIZADA`, la excepción original no cambia y no se genera una segunda fila.

#### Scenario: Excepción innecesaria

- **GIVEN** una postulación con 2 o más asignaciones vigentes
- **WHEN** el coordinador intenta autorizar la excepción
- **THEN** responde `422 Unprocessable Entity` con `codigo = EXCEPCION_NO_APLICABLE` y no se persiste nada.

#### Scenario: Usuario no autenticado en la capa de aplicación

- **GIVEN** un contexto sin usuario autenticado
- **WHEN** se ejecuta el comando
- **THEN** se rechaza con `NoAutenticadoException` sin persistir.

#### Scenario: Postulación inexistente al autorizar excepción

- **GIVEN** un `postulacionId` que no corresponde a ninguna postulación registrada
- **WHEN** el coordinador o Dirección intenta autorizar la excepción de evaluador único
- **THEN** responde `404 Not Found` con `codigo = POSTULACION_NO_ENCONTRADA` y no se persiste ninguna excepción.

#### Scenario: Postulación fuera de estado EN_EVALUACION al autorizar excepción

- **GIVEN** una postulación registrada cuyo estado es distinto de `EN_EVALUACION` (por ejemplo `RECIBIDA`, `EN_VERIFICACION` o `NO_ELEGIBLE`)
- **WHEN** el coordinador o Dirección intenta autorizar la excepción de evaluador único
- **THEN** responde `409 Conflict` con `codigo = POSTULACION_NO_EN_EVALUACION` y no se persiste ninguna excepción.

### Requirement: Consulta de la excepción de evaluador único

El sistema `MS-POS` SHALL permitir a todo usuario autenticado con permiso `comites:gestionar` OR `asignaciones:autorizar_excepcion` consultar la excepción de evaluador único de una postulación (`GET /api/v1/asignaciones-evaluacion/postulaciones/{postulacionId}/excepcion-evaluador-unico`), incluyendo quién la autorizó, cuándo (UTC) y su justificación.

#### Scenario: Postulación con excepción

- **GIVEN** una postulación con excepción autorizada y un usuario autenticado con permiso `comites:gestionar` o con permiso `asignaciones:autorizar_excepcion` (incluido un usuario que siga la cabecera `Location` tras su propio `201 Created`)
- **WHEN** consulta `GET /api/v1/asignaciones-evaluacion/postulaciones/{postulacionId}/excepcion-evaluador-unico`
- **THEN** responde `200 OK` con `id`, `postulacionId`, `justificacion`, `usuarioAutorizadorId` y `fechaAutorizacion`.

#### Scenario: Postulación sin excepción

- **GIVEN** una postulación sin excepción y un usuario con `comites:gestionar` o `asignaciones:autorizar_excepcion`
- **WHEN** la consulta
- **THEN** responde `404 Not Found` con `codigo = EXCEPCION_NO_ENCONTRADA`.

### Requirement: Autorización por rol de la excepción de evaluador único

El endpoint de autorización de la excepción (`POST /api/v1/asignaciones-evaluacion/postulaciones/{postulacionId}/excepcion-evaluador-unico`, política `AutorizacionExcepcionEvaluadorUnico`) SHALL exigir autorización PBAC estricta con el permiso `asignaciones:autorizar_excepcion` (manteniendo activo `IVerificadorConflictoInteresDecisor` conforme a `RN-POS-06`). El endpoint de consulta (`GET /api/v1/asignaciones-evaluacion/postulaciones/{postulacionId}/excepcion-evaluador-unico`, política `ConsultaExcepcionEvaluadorUnico`) SHALL exigir `comites:gestionar` OR `asignaciones:autorizar_excepcion`, evitando `403 Forbidden` cuando un autorizador sin `comites:gestionar` (como `DIRECCION`) sigue el `Location` de su propio `201 Created`. Cualquier usuario autenticado sin el permiso requerido SHALL recibir `403 Forbidden` con `ProblemDetails` y `codigo = PERMISO_DENEGADO` referenciando `"las asignaciones de evaluación"`; sin token SHALL responder `401 Unauthorized`.

#### Scenario: Delegación a Dirección para autorizar la excepción

- **GIVEN** un usuario autenticado con rol `DIRECCION` (o rol personalizado) que porta `asignaciones:autorizar_excepcion` (sin `comites:gestionar`) y sin conflicto de interés sobre la postulación
- **WHEN** invoca `POST /api/v1/asignaciones-evaluacion/postulaciones/{postulacionId}/excepcion-evaluador-unico` con justificación válida y luego sigue la cabecera `Location` con `GET`
- **THEN** la autorización se concede y responde `201 Created` seguido de `200 OK` en la consulta; si tiene conflicto de interés declarado sobre la postulación, el `POST` responde `403 Forbidden` con `codigo = CONFLICTO_INTERES_DECISOR`.

#### Scenario: Roles no permitidos

- **GIVEN** un usuario autenticado solo con rol legado (`COORDINADOR_PROGRAMA`, `DIRECCION`, `MIEMBRO_COMITE` o `ADMIN_FINANCIERO`) sin claim `permissions`, o con `comites:gestionar` sin `asignaciones:autorizar_excepcion` intentando `POST`, o solo con `evaluaciones:calificar` intentando `POST` o `GET`
- **WHEN** intenta autorizar o consultar la excepción
- **THEN** responde `403 Forbidden` con `codigo = PERMISO_DENEGADO`.

#### Scenario: Acceso con rol personalizado portando asignaciones:autorizar_excepcion o comites:gestionar (OCP)

- **GIVEN** un usuario con rol personalizado portando `asignaciones:autorizar_excepcion` (para `POST` y `GET`) o portando `comites:gestionar` (para `GET`)
- **WHEN** invoca el endpoint correspondiente
- **THEN** la autorización se concede sin cambios de código.

#### Scenario: Sin autenticación

- **GIVEN** una solicitud sin token
- **WHEN** invoca cualquiera de los dos endpoints
- **THEN** responde `401 Unauthorized`.

### Requirement: Trazabilidad permanente e inmutable de la excepción

La autorización de excepción de evaluador único SHALL ser un registro append-only que nunca se edita ni se elimina de forma silenciosa (RF-35, RN-AUD-01). La persistencia SHALL almacenar las fechas como `timestamptz`, imponer un único registro por `postulacionId`, exigir una justificación no vacía mediante `CHECK` y rechazar `UPDATE` y `DELETE` mediante un trigger de PostgreSQL.

#### Scenario: Violación de unicidad por postulación

- **GIVEN** una excepción persistida para una postulación
- **WHEN** se intenta insertar otra para la misma postulación
- **THEN** la base de datos rechaza la fila y `TraductorExcepcionesPersistencia` la traduce a `EXCEPCION_YA_AUTORIZADA` (`409`).

#### Scenario: Justificación vacía en la base de datos

- **GIVEN** una inserción directa con justificación vacía o de solo espacios
- **WHEN** se confirma
- **THEN** la base de datos rechaza la fila por la restricción `CHECK`.

#### Scenario: Intento de modificar o borrar

- **GIVEN** una excepción persistida
- **WHEN** se ejecuta un `UPDATE` o `DELETE` sobre su fila
- **THEN** PostgreSQL rechaza la operación y la fila permanece idéntica.

#### Scenario: Recarga fiel

- **GIVEN** una excepción persistida
- **WHEN** se recarga con otro `DbContext`
- **THEN** conserva `postulacionId`, `justificacion`, `usuarioAutorizadorId`, `fechaAutorizacion` en UTC y `correlacionId`.

### Requirement: Transición de asignación a reasignada por conflicto desde cualquier estado vigente

El sistema `MS-POS` SHALL permitir que una `AsignacionEvaluacion` en `PENDIENTE`, `EN_PROGRESO` o `COMPLETADA` pase a `REASIGNADA_POR_CONFLICTO` exclusivamente por la declaración de un `ConflictoInteres` del evaluador asignado (`RN-POS-06`, invalidación de la evaluación previa, incluida la ya enviada). `REASIGNADA_POR_CONFLICTO` SHALL ser terminal y SHALL NOT admitir transiciones posteriores.

#### Scenario: Asignación completada reasignada por conflicto

- **GIVEN** una asignación `COMPLETADA`
- **WHEN** su evaluador declara conflicto de interés sobre la postulación
- **THEN** la asignación pasa a `REASIGNADA_POR_CONFLICTO` y deja de contar como vigente.

#### Scenario: Asignación ya reasignada no admite nuevas transiciones

- **GIVEN** una asignación `REASIGNADA_POR_CONFLICTO`
- **WHEN** se intenta iniciarla, completarla o reasignarla de nuevo
- **THEN** el dominio rechaza la operación con `AsignacionNoEvaluable` y no cambia su estado.

### Requirement: Exclusión de evaluadores con conflicto de interés en la asignación

El sistema `MS-POS` SHALL excluir de toda asignación (manual, automática o reemplazo) a usuarios con `ConflictoInteres` declarado sobre la postulación (`RN-POS-04`), prevaleciendo sobre la re-asignabilidad tras `REASIGNADA_POR_CONFLICTO` cuando el origen fue su propio conflicto. Una solicitud manual que incluya un evaluador con conflicto SHALL rechazarse completa con `422 EVALUADOR_CON_CONFLICTO_INTERES`.

#### Scenario: Asignación manual de un evaluador con conflicto

- **GIVEN** un evaluador A con conflicto declarado sobre P
- **WHEN** el coordinador incluye a A en la asignación de P
- **THEN** responde `422` con `codigo = EVALUADOR_CON_CONFLICTO_INTERES` y no se persiste ninguna asignación de la solicitud.

#### Scenario: Selección automática omite a los evaluadores con conflicto

- **GIVEN** un comité con tres miembros elegibles de los cuales uno tiene conflicto sobre P
- **WHEN** el coordinador solicita selección automática de dos evaluadores
- **THEN** solo se asignan los dos miembros sin conflicto.

#### Scenario: Selección automática sin suficientes evaluadores sin conflicto

- **GIVEN** un comité donde, descartados los miembros con conflicto, no hay suficientes elegibles
- **WHEN** el coordinador solicita selección automática
- **THEN** responde `422` con `codigo = EVALUACIONES_INSUFICIENTES` y no se persiste nada.

### Requirement: Cierre de reemplazos pendientes al completar la asignación

El sistema `MS-POS` SHALL, cuando cualquier asignación nueva de RF-06 (manual o automática) cree nuevas asignaciones vigentes sobre una postulación con conflictos en `REEMPLAZO_PENDIENTE`, vincular cada nueva asignación al conflicto pendiente más antiguo (orden `fechaDeclaracion ASC`) llevándolo a `REEMPLAZADO` con `asignacionReemplazoId`, dentro de la misma transacción, sin exceder la cantidad de asignaciones nuevas creadas.

#### Scenario: Asignación manual cierra un reemplazo pendiente

- **GIVEN** un conflicto de evaluador en `REEMPLAZO_PENDIENTE` y un nuevo miembro elegible
- **WHEN** el coordinador asigna a ese miembro a la postulación
- **THEN** el conflicto pasa a `REEMPLAZADO` con `asignacionReemplazoId` igual a la nueva asignación.

#### Scenario: Más asignaciones nuevas que conflictos pendientes

- **GIVEN** un único conflicto `REEMPLAZO_PENDIENTE` y dos asignaciones nuevas
- **WHEN** se confirma la asignación
- **THEN** solo el conflicto pendiente se cierra y la segunda asignación no altera ningún otro conflicto.
