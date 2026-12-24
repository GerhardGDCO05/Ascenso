# gestion-rubricas Specification

## Purpose

Definir el comportamiento de la pantalla de gestión de Rúbricas de Evaluación en `/rubricas` del portal web Ascenso (`RF-07`: HU 7.1, HU 7.2 y HU 7.3), conectada a `ms-postulaciones` a través del proxy BFF `"postulaciones"` y protegida mediante autenticación OIDC y autorización RBAC por rol.

## Requirements

### Requirement: Ruta Protegida, Sub-navegación y Control de Acceso PBAC en Rúbricas (RF-07)
El sistema SHALL proteger la ruta `/rubricas` exigiendo sesión autenticada sin bloqueo por rol fijo, integrarla bajo **Evaluación y Comité** y la sub-navegación horizontal compartida, permitir la consulta de rúbricas con permiso `rubricas:gestionar` o `evaluaciones:calificar`, habilitar las mutaciones únicamente con `rubricas:gestionar`, y omitir nombres de roles fijos en los textos visibles.

#### Scenario: Acceso en modo solo lectura con permiso de calificación sin gestión de rúbricas
- **GIVEN** un usuario autenticado (con rol base o personalizado) cuyo arreglo `permissions` incluye `evaluaciones:calificar` y no incluye `rubricas:gestionar`
- **WHEN** navega a `/rubricas` y consulta una Rúbrica de Evaluación por su identificador
- **THEN** el sistema invoca `GET /api/proxy/postulaciones/api/v1/rubricas/{id}` y muestra los criterios, pesos porcentuales, escala de puntaje y estado en modo de solo lectura con un aviso neutro sin nombres de rol hardcodeados
- **AND** oculta los controles de crear rúbrica, agregar/editar/eliminar criterios, publicar y clonar.

#### Scenario: Acceso de gestión completa mediante permiso `rubricas:gestionar` sin rol legado
- **GIVEN** un usuario autenticado con un rol personalizado cuyo arreglo `permissions` incluye `rubricas:gestionar` (sin roles legados fijos)
- **WHEN** navega desde **Evaluación y Comité** a `/rubricas`
- **THEN** el middleware, la barra superior y la sub-navegación permiten el acceso sin redirecciones de rechazo
- **AND** la interfaz habilita la consulta, creación, edición de criterios, publicación y clonación de rúbricas.

#### Scenario: Usuario sin permisos habilitados para consultar o gestionar rúbricas
- **GIVEN** un usuario autenticado cuyo arreglo `permissions` no incluye `rubricas:gestionar` ni `evaluaciones:calificar`
- **WHEN** visita `/rubricas`
- **THEN** el sistema muestra un aviso informativo claro en español sin mencionar nombres de rol fijos ni jerga técnica y omite los formularios de consulta y gestión de rúbricas
- **AND** mantiene disponible la navegación hacia **Comités y Asignaciones** si el usuario posee permisos para dicha pestaña.

#### Scenario: Rechazo de autorización desde el backend
- **GIVEN** un usuario autenticado cuyo token vigente no posee el permiso requerido por `ms-postulaciones`
- **WHEN** intenta consultar o mutar una rúbrica y el servicio responde `403` con código `PERMISO_DENEGADO`
- **THEN** la interfaz muestra el detalle del error RFC 7807 mediante una alerta visible sin colapsar la vista ni cerrar los formularios abiertos.

### Requirement: Creación de Rúbrica de Evaluación en Borrador con Selección por Nombre
El sistema SHALL permitir al usuario con permiso `rubricas:gestionar` crear una Rúbrica de Evaluación en estado Borrador mediante `POST /api/v1/rubricas` (con `programaBecaId`, `convocatoriaId` y `nombre` de hasta 200 caracteres), eligiendo Programa de Beca y Convocatoria por nombre o código en buscadores desplegables.

#### Scenario: Creación exitosa de una rúbrica en estado Borrador
- **GIVEN** un usuario autenticado con permiso `rubricas:gestionar` en `/rubricas` que elige un Programa de Beca y una Convocatoria escribiendo su nombre o código en el buscador desplegable y escribe un nombre válido
- **WHEN** confirma la creación de la rúbrica
- **THEN** el sistema envía `POST /api/proxy/postulaciones/api/v1/rubricas`
- **AND** al recibir `201 Created`, carga inmediatamente la rúbrica en estado **Borrador** en el editor principal y la registra en el historial local de rúbricas asociada al nombre de su Programa de Beca y de su Convocatoria.

#### Scenario: Degradación limpia a ingreso manual en lenguaje natural cuando faltan catálogos auxiliares
- **GIVEN** un usuario con permiso `rubricas:gestionar` cuyo token no incluye `programas:leer` ni `convocatorias:leer`, o cuyo catálogo auxiliar responde `403`, error de red o lista vacía
- **WHEN** abre el modal de creación o clonación
- **THEN** el sistema degrada sin mostrar errores bloqueantes, muestra un aviso breve no bloqueante y habilita de forma discreta un campo de **referencia** del Programa de Beca y de la Convocatoria, rotulado en español natural sin los términos `UUID` ni `GUID`
- **AND** mientras el catálogo devuelva opciones no se muestra ningún botón para ingresar identificadores manualmente.

#### Scenario: Intento de crear una rúbrica duplicada para el mismo programa y convocatoria
- **GIVEN** que ya existe una Rúbrica de Evaluación registrada para la misma combinación de Programa de Beca y Convocatoria
- **WHEN** el usuario intenta crear una nueva rúbrica para esa misma combinación y `ms-postulaciones` responde `409` con código `RUBRICA_DUPLICADA`
- **THEN** el modal de creación permanece abierto mostrando la alerta RFC 7807 e indica que puede abrir la rúbrica existente mediante el buscador **Buscar rúbrica por nombre o referencia**.

### Requirement: Consulta de Rúbrica de Evaluación por Referencia
El sistema SHALL permitir consultar una Rúbrica de Evaluación mediante `GET /api/v1/rubricas/{id}` a usuarios con `rubricas:gestionar` o `evaluaciones:calificar`, aceptando una referencia directa cuando la rúbrica no figure en el historial local.

#### Scenario: Consulta de rúbrica inexistente
- **GIVEN** un usuario autorizado en `/rubricas` que ingresa una referencia de rúbrica con formato válido que no está en su historial local
- **WHEN** solicita la carga y `ms-postulaciones` responde `404` con código `RUBRICA_NO_ENCONTRADA`
- **THEN** la interfaz muestra una alerta clara de recurso no encontrado y conserva el estado vacío o la rúbrica previa sin errores de renderizado.

#### Scenario: Entrada del historial local que ya no existe
- **GIVEN** una rúbrica del historial local que fue eliminada o ya no es accesible
- **WHEN** el usuario la elige en la lista desplegable y el servidor responde `404`
- **THEN** la interfaz informa que la rúbrica ya no está disponible y retira la entrada del historial local.

### Requirement: Buscador de Rúbrica por Nombre o Referencia con Historial Local
El sistema SHALL ofrecer en `/rubricas` el campo único **"Buscar rúbrica por nombre o referencia"** con lista desplegable en vivo respaldada por un historial local del navegador y SHALL aceptar una referencia directa cuando la rúbrica no figure en dicho historial.

#### Scenario: Sugerencias en vivo por nombre desde el historial local
- **GIVEN** un historial local con rúbricas creadas, clonadas o abiertas previamente en el mismo navegador
- **WHEN** el usuario enfoca el campo o escribe parte del nombre de la rúbrica, del Programa de Beca o de la Convocatoria
- **THEN** la lista desplegable muestra en vivo solo las coincidencias con su nombre, Programa de Beca y Convocatoria, y al elegir una carga la rúbrica mediante `GET /api/proxy/postulaciones/api/v1/rubricas/{id}`.

#### Scenario: Referencia directa de una rúbrica fuera del historial
- **GIVEN** una rúbrica existente que no figura en el historial local
- **WHEN** el usuario pega una referencia válida en el mismo campo y confirma la búsqueda
- **THEN** el sistema consulta la rúbrica por esa referencia, la muestra y la incorpora al historial local.

#### Scenario: Historial sin datos personales y con degradación segura
- **GIVEN** un navegador que bloquea el almacenamiento local o un historial con datos corruptos
- **WHEN** el usuario abre `/rubricas`
- **THEN** la pantalla opera sin errores con el historial vacío
- **AND** el historial persistido contiene únicamente referencia, nombre, nombre del Programa de Beca y nombre de la Convocatoria, sin datos personales ni tokens.

### Requirement: Selección de Programa de Beca y Convocatoria por Nombre o Código en Rúbricas
El sistema SHALL permitir elegir el Programa de Beca y la Convocatoria en la creación, clonación y filtros de rúbricas escribiendo su nombre o código en un buscador desplegable en vivo alimentado por los catálogos auxiliares existentes.

#### Scenario: Autocompletado por nombre o código
- **GIVEN** catálogos auxiliares de Programas de Beca y Convocatorias cargados correctamente
- **WHEN** el usuario enfoca el campo o escribe parte del nombre o del código
- **THEN** la lista muestra en vivo las opciones coincidentes con nombre y código legible y permite elegirlas con el ratón o con las teclas `ArrowUp`, `ArrowDown`, `Enter` y `Escape`
- **AND** la Convocatoria ofrecida se restringe al Programa de Beca elegido cuando este se haya seleccionado.

### Requirement: Lenguaje Ubicuo Estricto y Estados Legibles en Rúbricas
El sistema SHALL presentar en `/rubricas` y sus modales únicamente términos oficiales del dominio en español, con el eyebrow uniforme **"Evaluación y Comité"**, estados en español natural y sin códigos internos ni jerga técnica visibles.

#### Scenario: Eyebrows, títulos y estados sin códigos internos
- **GIVEN** cualquier estado de la pantalla de rúbricas, incluidos los modales de creación, criterio, publicación, clonación y eliminación
- **WHEN** se renderiza la interfaz
- **THEN** ningún texto visible contiene `RF-`, `HU `, `RN-`, `DEC-`, `UUID`, `GUID`, `DTO` ni estados en formato `UPPER_SNAKE`
- **AND** los estados se muestran como **Borrador**, **Publicada** y **Bloqueada**, y las identificaciones técnicas se presentan como "Referencia" acotada cuando no exista un nombre.

#### Scenario: Mensajes de validación en español natural
- **GIVEN** un formulario de rúbrica con una referencia o un campo obligatorio inválido
- **WHEN** el usuario intenta enviar
- **THEN** el mensaje de validación indica qué debe elegir o corregir (por ejemplo "Selecciona un Programa de Beca de la lista") sin mencionar identificadores técnicos.

### Requirement: Gestión de Criterios, Indicador de Suma de Pesos y Publicación (HU 7.1)
El sistema SHALL permitir al usuario con permiso `rubricas:gestionar` agregar (`POST /api/v1/rubricas/{id}/criterios`), editar (`PUT /api/v1/rubricas/{id}/criterios/{criterioId}`) y eliminar (`DELETE /api/v1/rubricas/{id}/criterios/{criterioId}`) Criterios de Evaluación en rúbricas editables, mostrar `sumaPesos` y `diferenciaPara100` en tiempo real, y publicar mediante `POST /api/v1/rubricas/{id}/publicar` con confirmación explícita.

#### Scenario: Edición de criterios con actualización inmediata de suma de pesos
- **GIVEN** una Rúbrica de Evaluación editable cargada en `/rubricas` por un usuario con permiso `rubricas:gestionar`
- **WHEN** agrega, edita o elimina un Criterio de Evaluación con nombre (<= 200 caracteres), descripción (<= 1000 caracteres), peso porcentual (`> 0` y `<= 100.00`, máximo 2 decimales) y rango de puntaje (`0.00 <= puntajeMinimo < puntajeMaximo <= 1000.00`)
- **THEN** el sistema invoca el endpoint correspondiente de criterios en `/api/proxy/postulaciones/api/v1/rubricas/{id}/criterios*`
- **AND** actualiza la tabla ordenada de criterios y el indicador visual de suma de pesos (`sumaPesos` y `diferenciaPara100`) reflejando si la suma alcanzó exactamente `100.00%`.

#### Scenario: Publicación exitosa cuando la suma de pesos equivale a 100.00%
- **GIVEN** una rúbrica en estado `BORRADOR` cuyos criterios suman exactamente `100.00%` abierta por un usuario con permiso `rubricas:gestionar`
- **WHEN** pulsa **Publicar Rúbrica** y confirma la acción en el diálogo de confirmación
- **THEN** el sistema envía `POST /api/proxy/postulaciones/api/v1/rubricas/{id}/publicar`
- **AND** actualiza el estado mostrado a `PUBLICADA` junto con su `fechaPublicacion`, habilitando la acción de clonación.

#### Scenario: Rechazo de publicación cuando los pesos no suman 100.00%
- **GIVEN** una rúbrica en estado `BORRADOR` cuya suma de pesos difiere de `100.00%`
- **WHEN** el indicador alerta la diferencia faltante o excedente, o el backend responde `422` con código `PESOS_INVALIDOS` al intentar publicar
- **THEN** la interfaz muestra la alerta con el detalle del error RFC 7807 sin perder los criterios configurados y mantiene la rúbrica en estado `BORRADOR`.

### Requirement: Vista de Solo Lectura para Rúbrica Bloqueada (HU 7.2)
El sistema SHALL presentar en modo de solo lectura toda Rúbrica de Evaluación cuyo estado sea `BLOQUEADA` (o `soloLectura === true`), exhibiendo un aviso prominente con el motivo de bloqueo (`INICIO_EVALUACION` o `PRIMERA_CALIFICACION`) y la fecha de bloqueo (`fechaBloqueo`), y deshabilitando toda creación, edición o eliminación de criterios así como la publicación.

#### Scenario: Visualización de una rúbrica bloqueada
- **GIVEN** una Rúbrica de Evaluación en estado `BLOQUEADA` con `soloLectura: true`, `motivoBloqueo` y `fechaBloqueo`
- **WHEN** un usuario autorizado la carga en `/rubricas`
- **THEN** la pantalla muestra un banner informativo indicando el motivo legible del bloqueo y la fecha/hora de bloqueo
- **AND** deshabilita u oculta los botones de agregar, editar o eliminar criterios y de publicar, manteniendo disponible la clonación únicamente para usuarios con permiso `rubricas:gestionar`.

#### Scenario: Manejo de bloqueo concurrente durante una mutación
- **GIVEN** un usuario con permiso `rubricas:gestionar` que tenía abierta una rúbrica en estado editable antes de que se iniciara la evaluación
- **WHEN** intenta editar o eliminar un criterio y `ms-postulaciones` responde `409` con código `RUBRICA_BLOQUEADA`
- **THEN** la interfaz muestra el error RFC 7807 en el formulario sin cerrarlo abruptamente y ofrece recargar la rúbrica para reflejar su estado `BLOQUEADA`.

### Requirement: Clonación de Rúbrica de Evaluación hacia Otra Convocatoria (HU 7.3)
El sistema SHALL permitir al usuario con permiso `rubricas:gestionar` clonar una Rúbrica de Evaluación en estado `PUBLICADA` o `BLOQUEADA` hacia una convocatoria destino (con programa de beca destino y nombre opcionales) mediante `POST /api/v1/rubricas/{rubricaOrigenId}/clonar`, generando una nueva rúbrica independiente en estado `BORRADOR`.

#### Scenario: Clonación exitosa de una rúbrica publicada o bloqueada
- **GIVEN** una rúbrica en estado `PUBLICADA` o `BLOQUEADA` abierta por un usuario con permiso `rubricas:gestionar`
- **WHEN** abre el modal de clonación, especifica una `convocatoriaDestinoId` válida (y opcionalmente `programaBecaDestinoId` y `nombre`) y confirma
- **THEN** el sistema envía `POST /api/proxy/postulaciones/api/v1/rubricas/{rubricaOrigenId}/clonar`
- **AND** al recibir `201 Created`, carga el nuevo clon en estado `BORRADOR`, muestra su referencia `rubricaOrigenClonadaId` y lo incorpora al directorio reciente de la sesión.

#### Scenario: Error al intentar clonar hacia una convocatoria ya ocupada o desde borrador
- **GIVEN** el modal de clonación abierto en `/rubricas`
- **WHEN** `ms-postulaciones` responde `409` (`RUBRICA_DUPLICADA`) o `422` (`RUBRICA_ORIGEN_NO_CLONABLE`)
- **THEN** el modal permanece abierto mostrando el detalle RFC 7807 para que el usuario ajuste la convocatoria destino o revise el estado de la rúbrica origen.
