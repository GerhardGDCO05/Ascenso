# frontend/gestion-rubricas Specification (Delta)

## Purpose

Definir el comportamiento de la pantalla de gestión de Rúbricas de Evaluación en `/rubricas` del portal web Ascenso (`RF-07`: HU 7.1, HU 7.2 y HU 7.3), conectada a `ms-postulaciones` a través del proxy BFF `"postulaciones"` y protegida mediante autenticación OIDC y autorización RBAC por rol.

## ADDED Requirements

### Requirement: Ruta Protegida, Sub-navegación y Control de Acceso RBAC en Rúbricas (RF-07)
El sistema SHALL proteger la ruta `/rubricas` exigiendo sesión autenticada, integrarla bajo la entrada principal **Evaluación y Comité** y la sub-navegación horizontal compartida (*Rúbricas* y *Comités y Asignaciones*), permitir la consulta de rúbricas a usuarios con rol `COORDINADOR_PROGRAMA` o `MIEMBRO_COMITE`, y habilitar las acciones de creación, edición de criterios, publicación y clonación exclusivamente a usuarios con rol `COORDINADOR_PROGRAMA`.

#### Scenario: Acceso de Miembro del Comité en modo lectura
- **GIVEN** un usuario autenticado con rol `MIEMBRO_COMITE` (sin rol `COORDINADOR_PROGRAMA`) que navega a `/rubricas`
- **WHEN** consulta una Rúbrica de Evaluación por su identificador
- **THEN** el sistema carga `GET /api/proxy/postulaciones/api/v1/rubricas/{id}` y muestra los criterios, pesos, escala de puntaje y estado de la rúbrica en modo de solo lectura
- **AND** oculta los controles de crear rúbrica, agregar/editar/eliminar criterios, publicar y clonar.

#### Scenario: Rechazo de autorización desde el backend
- **GIVEN** un usuario autenticado cuyo token no posee el rol requerido por `ms-postulaciones`
- **WHEN** intenta consultar o mutar una rúbrica y el servicio responde `403` con código `PERMISO_DENEGADO`
- **THEN** la interfaz muestra el detalle del error RFC 7807 mediante una alerta visible sin colapsar la vista ni cerrar los formularios abiertos.

### Requirement: Creación en Borrador y Consulta de Rúbrica de Evaluación (HU 7.1)
El sistema SHALL permitir al `COORDINADOR_PROGRAMA` crear una Rúbrica de Evaluación en estado `BORRADOR` mediante `POST /api/v1/rubricas` (indicando `programaBecaId`, `convocatoriaId` y `nombre` de hasta 200 caracteres), consultar una rúbrica existente por identificador mediante `GET /api/v1/rubricas/{id}`, y mantener un directorio reciente en memoria de sesión indexado por programa y convocatoria para retomar rúbricas creadas, consultadas o clonadas.

#### Scenario: Creación exitosa de una rúbrica en estado BORRADOR
- **GIVEN** un usuario con rol `COORDINADOR_PROGRAMA` en `/rubricas` que selecciona un Programa de Beca y una Convocatoria (desde el selector auxiliar o ingresando un UUID válido) y escribe un nombre válido
- **WHEN** confirma la creación de la rúbrica
- **THEN** el sistema envía `POST /api/proxy/postulaciones/api/v1/rubricas`
- **AND** al recibir `201 Created`, carga inmediatamente la rúbrica en estado `BORRADOR` en el editor principal y la registra en el historial reciente en memoria asociado a su programa y convocatoria.

#### Scenario: Intento de crear una rúbrica duplicada para el mismo programa y convocatoria
- **GIVEN** que ya existe una Rúbrica de Evaluación registrada para la misma combinación de `programaBecaId` y `convocatoriaId`
- **WHEN** el usuario intenta crear una nueva rúbrica para esa misma combinación y `ms-postulaciones` responde `409` con código `RUBRICA_DUPLICADA`
- **THEN** el modal de creación permanece abierto mostrando la alerta RFC 7807 con el error `RUBRICA_DUPLICADA` e indica que puede abrir la rúbrica existente mediante su identificador.

#### Scenario: Consulta de rúbrica inexistente
- **GIVEN** un usuario autenticado en `/rubricas` que ingresa un UUID válido en el buscador de rúbricas
- **WHEN** solicita la carga y `ms-postulaciones` responde `404` con código `RUBRICA_NO_ENCONTRADA`
- **THEN** la interfaz muestra una alerta clara de recurso no encontrado y conserva el estado vacío o la rúbrica previa sin errores de renderizado.

### Requirement: Gestión de Criterios, Indicador de Suma de Pesos y Publicación (HU 7.1)
El sistema SHALL permitir agregar (`POST /api/v1/rubricas/{id}/criterios`), editar (`PUT /api/v1/rubricas/{id}/criterios/{criterioId}`) y eliminar (`DELETE /api/v1/rubricas/{id}/criterios/{criterioId}`) Criterios de Evaluación en rúbricas editables, mostrar un indicador en tiempo real de `sumaPesos` respecto a `100.00%` y `diferenciaPara100`, y publicar la rúbrica mediante `POST /api/v1/rubricas/{id}/publicar` con confirmación explícita.

#### Scenario: Edición de criterios con actualización inmediata de suma de pesos
- **GIVEN** una Rúbrica de Evaluación editable cargada en `/rubricas` por un `COORDINADOR_PROGRAMA`
- **WHEN** agrega, edita o elimina un Criterio de Evaluación con nombre (<= 200 caracteres), descripción (<= 1000 caracteres), peso porcentual (`> 0` y `<= 100.00`, máximo 2 decimales) y rango de puntaje (`0.00 <= puntajeMinimo < puntajeMaximo <= 1000.00`)
- **THEN** el sistema invoca el endpoint correspondiente de criterios en `/api/proxy/postulaciones/api/v1/rubricas/{id}/criterios*`
- **AND** actualiza la tabla ordenada de criterios y el indicador visual de suma de pesos (`sumaPesos` y `diferenciaPara100`) reflejando si la suma alcanzó exactamente `100.00%`.

#### Scenario: Publicación exitosa cuando la suma de pesos equivale a 100.00%
- **GIVEN** una rúbrica en estado `BORRADOR` cuyos criterios suman exactamente `100.00%`
- **WHEN** el coordinador pulsa **Publicar Rúbrica** y confirma la acción en el diálogo de confirmación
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
- **AND** deshabilita u oculta los botones de agregar, editar o eliminar criterios y de publicar, manteniendo disponible la clonación para `COORDINADOR_PROGRAMA`.

#### Scenario: Manejo de bloqueo concurrente durante una mutación
- **GIVEN** un coordinador que tenía abierta una rúbrica en estado editable antes de que se iniciara la evaluación
- **WHEN** intenta editar o eliminar un criterio y `ms-postulaciones` responde `409` con código `RUBRICA_BLOQUEADA`
- **THEN** la interfaz muestra el error RFC 7807 en el formulario sin cerrarlo abruptamente y ofrece recargar la rúbrica para reflejar su estado `BLOQUEADA`.

### Requirement: Clonación de Rúbrica de Evaluación hacia Otra Convocatoria (HU 7.3)
El sistema SHALL permitir al `COORDINADOR_PROGRAMA` clonar una Rúbrica de Evaluación en estado `PUBLICADA` o `BLOQUEADA` hacia una convocatoria destino (con programa de beca destino y nombre opcionales) mediante `POST /api/v1/rubricas/{rubricaOrigenId}/clonar`, generando una nueva rúbrica independiente en estado `BORRADOR`.

#### Scenario: Clonación exitosa de una rúbrica publicada o bloqueada
- **GIVEN** una rúbrica en estado `PUBLICADA` o `BLOQUEADA` abierta por un `COORDINADOR_PROGRAMA`
- **WHEN** abre el modal de clonación, especifica una `convocatoriaDestinoId` válida (y opcionalmente `programaBecaDestinoId` y `nombre`) y confirma
- **THEN** el sistema envía `POST /api/proxy/postulaciones/api/v1/rubricas/{rubricaOrigenId}/clonar`
- **AND** al recibir `201 Created`, carga el nuevo clon en estado `BORRADOR`, muestra su referencia `rubricaOrigenClonadaId` y lo incorpora al directorio reciente de la sesión.

#### Scenario: Error al intentar clonar hacia una convocatoria ya ocupada o desde borrador
- **GIVEN** el modal de clonación abierto en `/rubricas`
- **WHEN** `ms-postulaciones` responde `409` (`RUBRICA_DUPLICADA`) o `422` (`RUBRICA_ORIGEN_NO_CLONABLE`)
- **THEN** el modal permanece abierto mostrando el detalle RFC 7807 para que el usuario ajuste la convocatoria destino o revise el estado de la rúbrica origen.
