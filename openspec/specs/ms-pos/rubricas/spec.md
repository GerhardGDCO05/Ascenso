# ms-pos/rubricas Specification

## Purpose

Permite al Coordinador de programa definir la rúbrica de evaluación de su programa, con criterios ponderados y rango de calificación, como instrumento de medición cuantitativo que se publica al sumar exactamente 100.00%.

## Requirements

### Requirement: Creación de la rúbrica de evaluación en borrador

El sistema `MS-POS` SHALL permitir al Coordinador de programa crear una `RubricaEvaluacion` con `programaBecaId`, `convocatoriaId` y `nombre` (obligatorio, máximo 200 caracteres), que nace en estado `BORRADOR` sin criterios, asociada al ciclo de postulación indicado. Solo puede existir una rúbrica por combinación de programa y convocatoria.

#### Scenario: Creación exitosa

- **GIVEN** un usuario con rol `COORDINADOR_PROGRAMA`
- **WHEN** envía programa, convocatoria y nombre válidos
- **THEN** el sistema responde `201 Created` con la rúbrica en estado `BORRADOR`, sin criterios y con suma de pesos `0.00`.

#### Scenario: Rechazo por datos obligatorios inválidos

- **GIVEN** una solicitud con nombre vacío, nombre de más de 200 caracteres o identificadores vacíos
- **WHEN** el sistema valida la solicitud
- **THEN** responde `400 Bad Request` y no persiste la rúbrica.

#### Scenario: Rechazo de rúbrica duplicada

- **GIVEN** una rúbrica existente para el mismo programa y convocatoria
- **WHEN** el coordinador intenta crear otra
- **THEN** el sistema responde `409 Conflict` con `codigo = RUBRICA_DUPLICADA`.

### Requirement: Gestión de criterios de evaluación

El sistema `MS-POS` SHALL permitir agregar, editar y eliminar `CriterioEvaluacion` en una rúbrica en `BORRADOR`. Cada criterio tiene `nombre` obligatorio (máximo 200 caracteres), `descripcion` obligatoria (máximo 1000 caracteres), `pesoPorcentual` decimal (`(0, 100.00]`, máx. 2 dec.), `puntajeMinimo` y `puntajeMaximo` decimales (`[0.00, 1000.00]`, máx. 2 dec., `puntajeMinimo < puntajeMaximo`) y `orden` asignado por el sistema.

#### Scenario: Agregar un criterio válido

- **GIVEN** una rúbrica en `BORRADOR`
- **WHEN** el coordinador agrega un criterio con nombre, descripción, peso `30.50` y rango `0` a `10`
- **THEN** el sistema responde `201 Created` con la rúbrica actualizada, el criterio con su `orden` y la suma de pesos recalculada.

#### Scenario: Editar un criterio

- **GIVEN** una rúbrica en `BORRADOR` con un criterio
- **WHEN** el coordinador modifica su nombre, descripción, peso o rango con datos válidos
- **THEN** el sistema responde `200 OK` con la rúbrica actualizada y la suma de pesos recalculada.

#### Scenario: Eliminar un criterio

- **GIVEN** una rúbrica en `BORRADOR` con criterios
- **WHEN** el coordinador elimina uno
- **THEN** el sistema responde `200 OK` con la rúbrica sin ese criterio y la suma de pesos recalculada.

#### Scenario: Rechazo de peso fuera del rango permitido

- **GIVEN** un criterio con peso `0`, negativo, mayor que `100` o con más de 2 decimales
- **WHEN** el sistema valida la solicitud
- **THEN** responde `400 Bad Request` y no modifica la rúbrica.

#### Scenario: Rechazo de rango de puntaje inválido

- **GIVEN** un criterio con `puntajeMinimo` o `puntajeMaximo` negativo, mayor que `1000.00`, con más de 2 decimales, o con `puntajeMinimo >= puntajeMaximo`
- **WHEN** el sistema valida la solicitud
- **THEN** responde `400 Bad Request` y no modifica la rúbrica.

#### Scenario: Rechazo de nombre vacío

- **GIVEN** un criterio sin nombre o solo con espacios
- **WHEN** el sistema valida la solicitud
- **THEN** responde `400 Bad Request` y no modifica la rúbrica.

#### Scenario: Rechazo por descripción vacía o longitudes máximas excedidas

- **GIVEN** un criterio con `descripcion` vacía o solo con espacios, `descripcion` de más de 1000 caracteres, o `nombre` de más de 200 caracteres
- **WHEN** el sistema valida la solicitud
- **THEN** responde `400 Bad Request` y no modifica la rúbrica.

#### Scenario: Rúbrica o criterio inexistente

- **GIVEN** un identificador de rúbrica o de criterio que no existe
- **WHEN** el coordinador intenta consultarlos, editarlos, eliminarlos o publicar
- **THEN** el sistema responde `404 Not Found`.

### Requirement: Cálculo de la suma de pesos

El sistema `MS-POS` SHALL calcular la suma de `pesoPorcentual` de los criterios de la rúbrica con precisión decimal exacta de 2 decimales y exponerla en la consulta junto con `diferenciaPara100` (`100.00 - sumaPesos`, positiva cuando faltan puntos y negativa cuando sobran).

#### Scenario: Suma con decimales

- **GIVEN** una rúbrica con criterios de pesos `33.33`, `33.33` y `33.34`
- **WHEN** se consulta la rúbrica
- **THEN** la suma de pesos es exactamente `100.00` y la diferencia es `0.00`.

#### Scenario: Rúbrica incompleta

- **GIVEN** una rúbrica con criterios de pesos `60.00` y `30.50`
- **WHEN** se consulta la rúbrica
- **THEN** la suma es `90.50` y `diferenciaPara100` es `9.50` (positivo).

### Requirement: Publicación de la rúbrica

El sistema `MS-POS` SHALL publicar una rúbrica únicamente cuando la suma de pesos sea exactamente `100.00`. Al publicar, el estado cambia a `PUBLICADA` y se registra la fecha de publicación. La rúbrica permanece en `BORRADOR` mientras los pesos no sumen `100.00`.

#### Scenario: Publicación exitosa

- **GIVEN** una rúbrica en `BORRADOR` cuyos pesos suman `100.00`
- **WHEN** el coordinador la publica
- **THEN** el sistema responde `200 OK` con estado `PUBLICADA` y fecha de publicación, y la rúbrica queda asociada a la convocatoria del programa.

#### Scenario: Rechazo por suma menor que 100.00 (faltante)

- **GIVEN** una rúbrica en `BORRADOR` cuyos pesos suman `99.99` (`diferenciaPara100 = 0.01`, positivo)
- **WHEN** el coordinador intenta publicarla
- **THEN** el sistema responde `422 Unprocessable Entity` con `codigo = PESOS_INVALIDOS`, el detalle indica `"faltan 0.01"` y la rúbrica permanece en `BORRADOR`.

#### Scenario: Rechazo por suma mayor que 100.00 (exceso)

- **GIVEN** una rúbrica en `BORRADOR` cuyos pesos suman `100.01` (`diferenciaPara100 = -0.01`, negativo)
- **WHEN** el coordinador intenta publicarla
- **THEN** el sistema responde `422 Unprocessable Entity` con `codigo = PESOS_INVALIDOS`, el detalle indica `"excede por 0.01"` y la rúbrica permanece en `BORRADOR`.

#### Scenario: Rechazo de publicación sin criterios

- **GIVEN** una rúbrica en `BORRADOR` sin criterios (`diferenciaPara100 = 100.00`, positivo)
- **WHEN** el coordinador intenta publicarla
- **THEN** el sistema responde `422 Unprocessable Entity` con `codigo = PESOS_INVALIDOS` indicando `"faltan 100.00"`.

### Requirement: Inmutabilidad de la rúbrica publicada o bloqueada

El sistema `MS-POS` SHALL rechazar con `409 Conflict` y `codigo = RUBRICA_BLOQUEADA` cualquier intento de agregar, editar o eliminar criterios, o de publicar, una rúbrica en estado `PUBLICADA` o `BLOQUEADA`.

#### Scenario: Modificación de una rúbrica publicada

- **GIVEN** una rúbrica en estado `PUBLICADA`
- **WHEN** el coordinador intenta agregar, editar o eliminar un criterio
- **THEN** el sistema responde `409 Conflict` con `codigo = RUBRICA_BLOQUEADA` y no modifica la rúbrica.

#### Scenario: Nueva publicación de una rúbrica publicada o bloqueada

- **GIVEN** una rúbrica en estado `PUBLICADA` o `BLOQUEADA`
- **WHEN** el coordinador intenta publicarla
- **THEN** el sistema responde `409 Conflict` con `codigo = RUBRICA_BLOQUEADA`.

### Requirement: Autorización por rol sobre las rúbricas

El sistema `MS-POS` SHALL exigir autorización PBAC estricta basada exclusivamente en el claim `permissions` del JWT (y usuario autenticado): `rubricas:gestionar` (política `CoordinadorPrograma`) para crear, clonar, agregar, editar o eliminar criterios y publicar rúbricas, y `rubricas:gestionar` OR `evaluaciones:calificar` (política `LecturaRubrica`) para consultar una rúbrica por identificador (`GET /api/v1/rubricas/{id}`). Un usuario autenticado sin el permiso requerido (incluso si porta roles legados como `COORDINADOR_PROGRAMA`, `MIEMBRO_COMITE` o `ADMIN_FINANCIERO` sin el permiso correspondiente) SHALL recibir `403 Forbidden` con `ProblemDetails` y `codigo = PERMISO_DENEGADO` referenciando `"las rúbricas de evaluación"`, sin alterar los demás módulos. Una solicitud sin autenticar SHALL recibir `401 Unauthorized` (prioridad `401` sobre `403`).

#### Scenario: Acceso del coordinador

- **GIVEN** un usuario autenticado con permiso `rubricas:gestionar` en el claim `permissions` (como `COORDINADOR_PROGRAMA` o `DIRECCION`)
- **WHEN** invoca cualquier operación de rúbricas, incluida la clonación
- **THEN** el sistema procesa la solicitud según las reglas de negocio.

#### Scenario: Acceso del administrador financiero

- **GIVEN** un usuario autenticado con rol `ADMIN_FINANCIERO` sin los permisos `rubricas:gestionar` ni `evaluaciones:calificar`
- **WHEN** intenta crear, clonar, editar, publicar o consultar una rúbrica
- **THEN** el sistema responde `403 Forbidden` con `codigo = PERMISO_DENEGADO` y no ejecuta la operación.

#### Scenario: Acceso de un miembro de comité

- **GIVEN** un usuario autenticado con permiso `evaluaciones:calificar` y sin `rubricas:gestionar`
- **WHEN** consulta una rúbrica por identificador (`GET /api/v1/rubricas/{id}`)
- **THEN** el sistema responde `200 OK` con la rúbrica en solo lectura
- **AND** si intenta crear una rúbrica, clonar una rúbrica, agregar, editar o eliminar criterios o publicar, responde `403 Forbidden` con `codigo = PERMISO_DENEGADO` y no ejecuta la operación.

#### Scenario: Acceso con rol personalizado portando rubricas:gestionar (OCP)

- **GIVEN** un usuario autenticado con un rol personalizado nuevo cuyo claim `permissions` incluye `rubricas:gestionar`
- **WHEN** invoca cualquier operación de escritura, clonación o lectura de `api/v1/rubricas`
- **THEN** el sistema concede la autorización sin cambios de código.

#### Scenario: Rol legado sin permiso PBAC y permiso evaluaciones:registrar_propia denegados

- **GIVEN** un usuario autenticado con rol `COORDINADOR_PROGRAMA` o `MIEMBRO_COMITE` sin claim `permissions`, o cuyo claim `permissions` contiene únicamente `evaluaciones:registrar_propia`
- **WHEN** intenta consultar o modificar cualquier operación de `api/v1/rubricas`
- **THEN** el sistema responde `403 Forbidden` con `codigo = PERMISO_DENEGADO` y no ejecuta la operación.

#### Scenario: Usuario sin autenticar

- **GIVEN** una solicitud sin token válido
- **WHEN** invoca cualquier operación de rúbricas, incluida la clonación
- **THEN** el sistema responde `401 Unauthorized`.

### Requirement: Consulta de la rúbrica

El sistema `MS-POS` SHALL devolver la rúbrica con `id`, `programaBecaId`, `convocatoriaId`, `nombre`, `estado`, `soloLectura`, `fechaPublicacion`, `motivoBloqueo`, `fechaBloqueo`, la lista de criterios ordenada por `orden`, la suma de pesos, la diferencia respecto de `100.00` y `rubricaOrigenClonadaId` (nulo cuando no fue clonada).

#### Scenario: Consulta exitosa

- **GIVEN** una rúbrica existente (creada desde cero o clonada)
- **WHEN** el coordinador o un miembro de comité la consulta por identificador
- **THEN** el sistema responde `200 OK` con todos sus datos (`soloLectura`, `fechaPublicacion`, `motivoBloqueo`, `fechaBloqueo`), criterios ordenados, suma de pesos, diferencia y `rubricaOrigenClonadaId` (`null` si fue creada desde cero o el identificador de origen si fue clonada).

### Requirement: Bloqueo de la rúbrica publicada

El sistema `MS-POS` SHALL pasar una `RubricaEvaluacion` de `PUBLICADA` a `BLOQUEADA` al iniciar la fase de evaluación del ciclo o al registrarse la primera puntuación (lo que ocurra primero), registrando `motivoBloqueo` y `fechaBloqueo`. La transición es terminal y se aplica en el servidor mediante un caso de uso interno (actor `UsuarioSistema`), sin endpoint HTTP.

#### Scenario: Bloqueo por inicio de la evaluación

- **GIVEN** una rúbrica en estado `PUBLICADA`
- **WHEN** el sistema solicita su bloqueo con motivo `INICIO_EVALUACION`
- **THEN** la rúbrica pasa a `BLOQUEADA` con `motivoBloqueo = INICIO_EVALUACION` y `fechaBloqueo` igual a la fecha del bloqueo.

#### Scenario: Bloqueo por primera calificación

- **GIVEN** una rúbrica en estado `PUBLICADA`
- **WHEN** el sistema solicita su bloqueo con motivo `PRIMERA_CALIFICACION`
- **THEN** la rúbrica pasa a `BLOQUEADA` con `motivoBloqueo = PRIMERA_CALIFICACION` y `fechaBloqueo` registrada.

#### Scenario: Rechazo del bloqueo de una rúbrica en borrador

- **GIVEN** una rúbrica en estado `BORRADOR`
- **WHEN** el sistema solicita su bloqueo
- **THEN** responde con `409 Conflict` y `codigo = RUBRICA_NO_PUBLICADA`, y la rúbrica permanece en `BORRADOR` sin persistir cambios.

#### Scenario: Bloqueo de una rúbrica inexistente

- **GIVEN** un identificador de rúbrica que no existe
- **WHEN** el sistema solicita su bloqueo
- **THEN** el caso de uso falla con rúbrica no encontrada (`404` si se propaga por HTTP) y no persiste cambios.

#### Scenario: Sin endpoint HTTP de bloqueo

- **GIVEN** cualquier usuario autenticado, incluido `COORDINADOR_PROGRAMA`
- **WHEN** intenta bloquear una rúbrica por la API
- **THEN** no existe ninguna ruta que lo permita, por lo que el bloqueo solo lo ejecutan los disparadores internos del sistema.

### Requirement: Bloqueo idempotente y seguro bajo concurrencia

El sistema `MS-POS` SHALL tratar el bloqueo de una rúbrica ya `BLOQUEADA` como una operación idempotente: no modifica `motivoBloqueo`, `fechaBloqueo` ni la auditoría, no persiste cambios y termina sin error. Ante dos solicitudes de bloqueo simultáneas sobre la misma rúbrica `PUBLICADA`, SHALL producirse un único cambio efectivo (conservando el motivo y la fecha de la solicitud ganadora) y ambas solicitudes SHALL terminar sin error.

#### Scenario: Bloqueo repetido de una rúbrica bloqueada

- **GIVEN** una rúbrica `BLOQUEADA` por `INICIO_EVALUACION` en una fecha determinada
- **WHEN** el sistema solicita de nuevo su bloqueo (con el mismo u otro motivo)
- **THEN** termina sin error y `motivoBloqueo`, `fechaBloqueo` y la versión de la rúbrica no cambian.

#### Scenario: Dos bloqueos simultáneos

- **GIVEN** una rúbrica `PUBLICADA` y dos solicitudes de bloqueo que la leen antes de que cualquiera confirme su cambio
- **WHEN** ambas intentan confirmar
- **THEN** exactamente una produce el cambio a `BLOQUEADA`, la otra detecta el conflicto, relee el estado y termina sin error, y la rúbrica queda con un solo motivo y una sola fecha de bloqueo.

#### Scenario: Conflicto de concurrencia ajeno al bloqueo

- **GIVEN** un conflicto de concurrencia al confirmar el bloqueo, tras el cual la rúbrica releída no está `BLOQUEADA`
- **WHEN** el caso de uso evalúa el resultado
- **THEN** propaga el conflicto (`409`) en lugar de ocultarlo.

### Requirement: Mensaje explicativo ante modificación de una rúbrica no editable

El sistema `MS-POS` SHALL rechazar con `409 Conflict` y `codigo = RUBRICA_BLOQUEADA` cualquier intento de modificar una rúbrica no editable, con un mensaje que explica el motivo: para una rúbrica `PUBLICADA` indica que está publicada y que los cambios requieren una rúbrica nueva; para una rúbrica `BLOQUEADA` indica «bloqueada desde {fecha} por {motivo}» (fecha en UTC y motivo en texto legible) y que los cambios requieren una rúbrica nueva.

#### Scenario: Modificación de una rúbrica publicada

- **GIVEN** una rúbrica `PUBLICADA`
- **WHEN** el coordinador intenta agregar, editar o eliminar un criterio
- **THEN** responde `409 Conflict`, `codigo = RUBRICA_BLOQUEADA` y un mensaje que indica que la rúbrica está publicada.

#### Scenario: Modificación de una rúbrica bloqueada

- **GIVEN** una rúbrica `BLOQUEADA` el `2026-11-22` por `INICIO_EVALUACION`
- **WHEN** el coordinador intenta agregar, editar, eliminar un criterio o publicar
- **THEN** responde `409 Conflict`, `codigo = RUBRICA_BLOQUEADA` y un mensaje que contiene la fecha de bloqueo y el motivo, sin modificar la rúbrica.

### Requirement: Consulta de la rúbrica en solo lectura con indicador de inalterabilidad

El sistema `MS-POS` SHALL incluir en la consulta de la rúbrica los campos `motivoBloqueo` y `fechaBloqueo` (nulos si no está bloqueada) y `soloLectura`, que es `true` cuando `estado` es distinto de `BORRADOR` y `false` en `BORRADOR`. La consulta SHALL estar disponible para coordinadores y evaluadores (miembros de comité) y nunca altera el estado de la rúbrica.

#### Scenario: Consulta de una rúbrica bloqueada

- **GIVEN** una rúbrica `BLOQUEADA` por `PRIMERA_CALIFICACION`
- **WHEN** un `COORDINADOR_PROGRAMA` o un `MIEMBRO_COMITE` la consulta
- **THEN** responde `200 OK` con `estado = BLOQUEADA`, `motivoBloqueo = PRIMERA_CALIFICACION`, `fechaBloqueo` y `soloLectura = true`.

#### Scenario: Consulta de una rúbrica publicada

- **GIVEN** una rúbrica `PUBLICADA`
- **WHEN** se consulta
- **THEN** responde `200 OK` con `soloLectura = true`, `motivoBloqueo = null` y `fechaBloqueo = null`.

#### Scenario: Consulta de una rúbrica en borrador

- **GIVEN** una rúbrica `BORRADOR`
- **WHEN** el coordinador la consulta
- **THEN** responde `200 OK` con `soloLectura = false`, `motivoBloqueo = null` y `fechaBloqueo = null`.

### Requirement: Coherencia persistida del bloqueo

El sistema `MS-POS` SHALL garantizar en la base de datos que `motivoBloqueo` y `fechaBloqueo` sean ambos no nulos si y solo si el estado es `BLOQUEADA`, y ambos nulos en `BORRADOR` y `PUBLICADA`.

#### Scenario: Estado bloqueado sin motivo o sin fecha

- **GIVEN** una fila con estado `BLOQUEADA` y `motivo_bloqueo` o `fecha_bloqueo` nulos
- **WHEN** se intenta persistir
- **THEN** la restricción `CHECK` rechaza la operación.

#### Scenario: Estado no bloqueado con datos de bloqueo

- **GIVEN** una fila con estado `BORRADOR` o `PUBLICADA` y `motivo_bloqueo` o `fecha_bloqueo` no nulos
- **WHEN** se intenta persistir
- **THEN** la restricción `CHECK` rechaza la operación.

### Requirement: Clonación de una rúbrica como plantilla para una nueva convocatoria

El sistema `MS-POS` SHALL permitir al Coordinador de programa clonar una `RubricaEvaluacion` en estado `PUBLICADA` o `BLOQUEADA` hacia una convocatoria destino (del mismo programa por defecto o de otro `programaBecaDestinoId` opcional), creando una nueva rúbrica en `BORRADOR` con `rubricaOrigenClonadaId`, `fechaPublicacion`, `motivoBloqueo` y `fechaBloqueo` nulos, y una copia independiente de sus criterios.

#### Scenario: Clonación exitosa de una rúbrica publicada en el mismo programa

- **GIVEN** una rúbrica en estado `PUBLICADA` con criterios cuyos pesos suman `100.00`
- **WHEN** un `COORDINADOR_PROGRAMA` solicita clonarla para una nueva convocatoria sin enviar `programaBecaDestinoId` ni `nombre`
- **THEN** el sistema responde `201 Created` con una nueva rúbrica en estado `BORRADOR`, `soloLectura = false`, `programaBecaId` igual al de la rúbrica origen, `convocatoriaId` igual a la convocatoria destino, `nombre` heredado de la rúbrica origen, `rubricaOrigenClonadaId` igual al identificador de la rúbrica origen, `fechaPublicacion = null`, `motivoBloqueo = null`, `fechaBloqueo = null`, y todos los criterios copiados con nuevos identificadores y los mismos nombre, descripción, peso porcentual, rango de puntaje y orden.

#### Scenario: Clonación exitosa de una rúbrica bloqueada hacia otro programa con nombre personalizado

- **GIVEN** una rúbrica en estado `BLOQUEADA` con motivo y fecha de bloqueo registrados
- **WHEN** un `COORDINADOR_PROGRAMA` solicita clonarla indicando `programaBecaDestinoId`, `convocatoriaDestinoId` y un `nombre` personalizado válido
- **THEN** el sistema responde `201 Created` con una nueva rúbrica en estado `BORRADOR` asociada al programa y convocatoria destino, con el nombre personalizado normalizado, `rubricaOrigenClonadaId` apuntando a la rúbrica origen, `fechaPublicacion = null`, `motivoBloqueo = null` y `fechaBloqueo = null`.

#### Scenario: Rechazo por rúbrica origen en estado borrador

- **GIVEN** una rúbrica origen en estado `BORRADOR`
- **WHEN** un `COORDINADOR_PROGRAMA` intenta clonarla
- **THEN** el sistema responde `422 Unprocessable Entity` con `codigo = RUBRICA_ORIGEN_NO_CLONABLE` y no persiste ninguna rúbrica nueva.

#### Scenario: Rechazo por rúbrica origen inexistente

- **GIVEN** un identificador de rúbrica origen que no existe
- **WHEN** un `COORDINADOR_PROGRAMA` intenta clonarla
- **THEN** el sistema responde `404 Not Found` con `codigo = RUBRICA_NO_ENCONTRADA` y no persiste cambios.

#### Scenario: Rechazo por rúbrica duplicada en programa y convocatoria destino

- **GIVEN** una rúbrica origen `PUBLICADA` o `BLOQUEADA` y una rúbrica ya existente para la combinación `(programaDestinoId, convocatoriaDestinoId)` (incluida la misma pareja programa y convocatoria de origen)
- **WHEN** un `COORDINADOR_PROGRAMA` intenta clonarla hacia ese destino
- **THEN** el sistema responde `409 Conflict` con `codigo = RUBRICA_DUPLICADA` y no persiste cambios.

#### Scenario: Rechazo por datos de clonación inválidos

- **GIVEN** una solicitud de clonación con `convocatoriaDestinoId` vacío, `programaBecaDestinoId` presente pero vacío, o `nombre` presente pero vacío, solo espacios o mayor a `200` caracteres
- **WHEN** el sistema valida la solicitud
- **THEN** responde `400 Bad Request` con `codigo = VALIDACION_FALLIDA` y no persiste cambios.

### Requirement: Independencia y publicación de la rúbrica clonada

El sistema `MS-POS` SHALL garantizar que editar, agregar o eliminar criterios en una rúbrica clonada no altere la rúbrica origen ni sus criterios, y que la publicación de la rúbrica clonada exija nuevamente la suma exacta de pesos igual a `100.00`.

#### Scenario: Edición de la rúbrica clonada sin afectar la rúbrica original

- **GIVEN** una rúbrica clonada en estado `BORRADOR` a partir de una rúbrica origen `PUBLICADA` o `BLOQUEADA`
- **WHEN** el coordinador agrega, edita o elimina criterios en la rúbrica clonada
- **THEN** solo cambia la rúbrica clonada y la rúbrica origen conserva intactos su estado, sus criterios, sus pesos y sus fechas.

#### Scenario: Publicación de la rúbrica clonada exige suma exacta de 100.00

- **GIVEN** una rúbrica clonada cuyos criterios fueron modificados de modo que la suma de pesos es distinta de `100.00`
- **WHEN** el coordinador intenta publicarla
- **THEN** el sistema responde `422 Unprocessable Entity` con `codigo = PESOS_INVALIDOS` y la rúbrica clonada permanece en `BORRADOR`
- **AND** cuando el coordinador ajusta los criterios para que sumen exactamente `100.00` y vuelve a publicarla, responde `200 OK` con estado `PUBLICADA`.

### Requirement: Coherencia persistida de la referencia de clonación

El sistema `MS-POS` SHALL garantizar en la base de datos que `rubricaOrigenClonadaId`, cuando no es nulo, apunte a una rúbrica existente distinta de sí misma y no permita el borrado en cascada de rúbricas clonadas al eliminar la rúbrica origen.

#### Scenario: Rechazo de auto-referencia de clonación

- **GIVEN** una fila de rúbrica cuyo `rubrica_origen_clonada_id` es igual a su propio `id`
- **WHEN** se intenta persistir en la base de datos
- **THEN** la restricción `CHECK` rechaza la operación.

#### Scenario: Protección de integridad referencial sin cascada

- **GIVEN** una rúbrica origen que tiene al menos una rúbrica clonada apuntando a su identificador
- **WHEN** se intenta eliminar físicamente la rúbrica origen en la base de datos
- **THEN** la clave foránea rechaza la eliminación sin borrar en cascada las rúbricas clonadas.
