# gestion-evaluaciones Specification

## Purpose

Definir el comportamiento de la pantalla de Evaluaciones en `/evaluaciones` del portal web Ascenso (`RF-08`: HU 8.1 y HU 8.2), conectada a `ms-postulaciones` mediante el proxy BFF `"postulaciones"` y protegida con autenticación OIDC y autorización PBAC estricta (`evaluaciones:calificar` y `comites:gestionar`), preservando evaluación ciega (`RN-PLT-02`) y visibilidad post-cierre (`RN-PLT-05`).

## Requirements

### Requirement: Ruta Protegida, Navegación PBAC y Resolución Dinámica de Entrada a Evaluaciones (RF-08)

El sistema SHALL proteger `/evaluaciones` mediante sesión autenticada sin bloqueo por rol fijo, mostrar la pestaña **Evaluaciones** con `evaluaciones:calificar` o `comites:gestionar`, habilitar **Evaluación y Comité** para los permisos del módulo (incluido `conflictos_interes:gestionar`) y resolver su entrada inicial por prioridad (`/rubricas` → `/comites` → `/evaluaciones` → `/conflictos-interes`).

#### Scenario: Evaluador puro navega desde la barra superior hacia Evaluaciones

- **GIVEN** un usuario autenticado cuyo arreglo de permisos incluye `evaluaciones:calificar` y no incluye `rubricas:gestionar`, `comites:gestionar` ni `asignaciones:autorizar_excepcion`
- **WHEN** visualiza la barra superior del portal y selecciona **Evaluación y Comité**
- **THEN** el enlace de **Evaluación y Comité** resuelve directamente a `/evaluaciones`
- **AND** la pantalla habilita el bloque de Evaluador, mantiene oculto el bloque de Supervisión y muestra la pestaña **Evaluaciones** activa en la sub-navegación.

#### Scenario: Coordinador o supervisor navega hacia Evaluaciones con permiso de supervisión

- **GIVEN** un usuario autenticado cuyo arreglo de permisos incluye `comites:gestionar` (con o sin `rubricas:gestionar`) y no incluye `evaluaciones:calificar`
- **WHEN** navega a `/evaluaciones` desde la sub-navegación de **Evaluación y Comité**
- **THEN** el sistema oculta el bloque de Evaluador sin disparar llamadas a endpoints exclusivos de evaluador y habilita el bloque de Supervisión de Evaluaciones por Postulación.

#### Scenario: Usuario con rol personalizado portando ambos permisos

- **GIVEN** un usuario autenticado con un rol personalizado sin roles legados cuyo arreglo de permisos incluye `evaluaciones:calificar` y `comites:gestionar`
- **WHEN** accede a `/evaluaciones`
- **THEN** la ruta, la barra superior y la sub-navegación permiten el acceso sin bloqueos y presentan tanto el bloque de Evaluador como el bloque de Supervisión sin mencionar nombres de roles fijos en los textos visibles.

#### Scenario: Usuario autenticado sin permisos de evaluación ni supervisión

- **GIVEN** un usuario autenticado cuyo arreglo de permisos no incluye `evaluaciones:calificar` ni `comites:gestionar`
- **WHEN** intenta abrir `/evaluaciones`
- **THEN** el sistema muestra un aviso informativo claro en español sin jerga técnica ni nombres de roles fijos (ofreciendo acceso a otras pantallas del módulo a las que sí tenga permiso, incluido `/conflictos-interes` si posee `conflictos_interes:gestionar`) y omite cualquier consulta no autorizada a `ms-postulaciones`.

#### Scenario: Usuario no autenticado intenta acceder a Evaluaciones

- **GIVEN** un visitante sin sesión válida o con token de refresco expirado
- **WHEN** solicita `/evaluaciones`
- **THEN** el sistema redirige a `/login` preservando la ruta solicitada como destino de retorno.

### Requirement: Bandeja de Mis Asignaciones, Mis Evaluaciones y Garantía de Evaluación Ciega (HU 8.1 / RN-PLT-02)

El sistema SHALL mostrar a usuarios con `evaluaciones:calificar` sus asignaciones (`GET /api/v1/asignaciones-evaluacion/mis-asignaciones`) y evaluaciones propias (`GET /api/v1/evaluaciones/mis-evaluaciones`) con indicadores resumen, filtros por estado, paginación, resolución *best-effort* de convocatoria y aviso de **Evaluación Ciega** sin PII del postulante ni coevaluadores.

#### Scenario: Carga inicial de asignaciones y evaluaciones propias con evaluación ciega

- **GIVEN** un usuario autenticado con permiso `evaluaciones:calificar` que ingresa a `/evaluaciones`
- **WHEN** se cargan sus bandejas mediante `GET /api/proxy/postulaciones/api/v1/asignaciones-evaluacion/mis-asignaciones` y `GET /api/proxy/postulaciones/api/v1/evaluaciones/mis-evaluaciones`
- **THEN** la interfaz muestra indicadores resumen de carga y avance, el banner de evaluación ciega, y las listas paginadas con estado, convocatoria (nombre/código resuelto o referencia acotada si no hay acceso al catálogo auxiliar), fechas límite/envío y puntaje ponderado cuando exista
- **AND** no exhibe nombre, documento de identidad ni información socioeconómica del postulante.

#### Scenario: Filtrado por estado y cambio de página en las bandejas del evaluador

- **GIVEN** un evaluador con múltiples asignaciones o evaluaciones en distintos estados
- **WHEN** selecciona un filtro de estado específico o navega a otra página de resultados
- **THEN** el sistema solicita al backend la página y filtro correspondientes reiniciando a la página 1 al cambiar el filtro y actualiza la tabla mostrando estados de carga y estado vacío cuando no haya coincidencias.

#### Scenario: Degradación limpia cuando el evaluador no tiene acceso a catálogos auxiliares de convocatorias

- **GIVEN** un evaluador con permiso `evaluaciones:calificar` cuyo token no posee `convocatorias:leer` en `MS-PRG`
- **WHEN** la resolución auxiliar de nombres de convocatoria falla o retorna vacía
- **THEN** la pantalla continúa operando sin alertas bloqueantes mostrando el identificador acotado de la convocatoria en cada asignación y evaluación.

### Requirement: Calificación por Criterios, Carga Automática de Rúbrica, Guardado de Borrador y Envío Definitivo (HU 8.1 / RN-POS-05)

El sistema SHALL abrir un panel lateral de calificación que cargue el borrador existente (`GET /api/v1/evaluaciones/asignaciones/{id}`) y los criterios de la rúbrica (`GET /api/v1/rubricas/{rubricaId}`), valide puntajes y comentarios 1:1 con el backend, muestre en vivo el puntaje ponderado estimado `[0.00, 100.00]` y permita guardar borrador o confirmar el envío definitivo irreversible.

#### Scenario: Apertura de una asignación pendiente sin borrador previo con carga automática de rúbrica

- **GIVEN** una asignación propia en estado `PENDIENTE` que incluye un `rubricaEvaluacionId` válido y aún no tiene borrador registrado
- **WHEN** el evaluador abre el panel de calificación y `GET /api/proxy/postulaciones/api/v1/evaluaciones/asignaciones/{asignacionEvaluacionId}` responde `404` con código `EVALUACION_NO_ENCONTRADA`
- **THEN** el panel trata el `404` como estado neutro (*"Sin borrador guardado aún"*), carga automáticamente la rúbrica mediante `GET /api/proxy/postulaciones/api/v1/rubricas/{rubricaEvaluacionId}` y muestra todos los criterios con sus pesos porcentuales, rangos `[puntajeMinimo, puntajeMaximo]` y aviso del bloqueo automático de rúbrica al registrar la primera calificación (`RN-POS-05`).

#### Scenario: Asignación cuya convocatoria aún no tiene rúbrica disponible

- **GIVEN** una asignación propia sin borrador previo cuyo campo `rubricaEvaluacionId` es `null`
- **WHEN** el evaluador abre el panel de calificación
- **THEN** la interfaz muestra un estado informativo claro en español indicando que la convocatoria aún no tiene una Rúbrica de Evaluación disponible y deshabilita las acciones de guardado y envío sin provocar errores de red ni de renderizado.

#### Scenario: Validación cliente y cálculo visual en vivo del puntaje ponderado estimado

- **GIVEN** el panel de calificación abierto con los criterios de una rúbrica cargada
- **WHEN** el evaluador ingresa puntajes por criterio y comentarios
- **THEN** la interfaz valida que cada puntaje ingresado pertenezca al intervalo cerrado `[puntajeMinimo, puntajeMaximo]` del criterio con máximo 2 decimales, que cada comentario de criterio no supere `1000` caracteres y que los comentarios generales no superen `2000` caracteres
- **AND** actualiza en vivo el progreso de criterios calificados y el puntaje total ponderado estimado en escala `[0.00, 100.00]` usando la fórmula normalizada por rango y peso porcentual, aclarando que el puntaje oficial definitivo es calculado por el servidor al enviar.

#### Scenario: Guardado exitoso de borrador parcial o completo

- **GIVEN** un evaluador con al menos un criterio calificado válidamente en una asignación `PENDIENTE` o `EN_PROGRESO`
- **WHEN** pulsa **Guardar borrador**
- **THEN** el sistema envía `PUT /api/proxy/postulaciones/api/v1/evaluaciones/asignaciones/{asignacionEvaluacionId}/borrador` con las calificaciones válidas y comentarios generales
- **AND** al recibir `201 Created` o `200 OK`, actualiza la evaluación en el panel, refresca las bandejas de asignaciones y evaluaciones e informa el guardado exitoso.

#### Scenario: Envío definitivo irreversible con confirmación explícita

- **GIVEN** un evaluador que completó el 100 % de los criterios de la rúbrica con puntajes válidos
- **WHEN** pulsa **Enviar evaluación definitiva** y confirma la advertencia de irreversibilidad en el diálogo modal
- **THEN** el sistema ejecuta `PUT .../borrador` seguido de `POST /api/proxy/postulaciones/api/v1/evaluaciones/asignaciones/{asignacionEvaluacionId}/enviar`
- **AND** al recibir `200 OK`, cambia el panel a modo solo lectura mostrando el estado `ENVIADA_DEFINITIVA`, la fecha de envío y el `puntajeTotalPonderado` oficial, y refresca las bandejas.

#### Scenario: Manejo de errores de negocio o disponibilidad sin perder los datos del formulario

- **GIVEN** el panel de calificación o el diálogo de confirmación de envío abiertos
- **WHEN** el backend responde `400`, `403`, `409` (`RUBRICA_NO_PUBLICADA`, `PLAZO_EVALUACION_VENCIDO`, `PERIODO_REVISION_CERRADO`, `PERIODO_REVISION_NO_INICIADO`, `CONVOCATORIA_CANCELADA`, `EVALUACION_YA_ENVIADA`, `EVALUACION_INVALIDADA`), `422` (`PUNTAJE_FUERA_DE_RANGO`, `EVALUACION_INCOMPLETA`) o `503` (`DEPENDENCIA_NO_DISPONIBLE`)
- **THEN** el panel y el diálogo permanecen abiertos preservando todas las puntuaciones y comentarios ingresados y muestran la alerta RFC 7807 correspondiente.

#### Scenario: Modo solo lectura para evaluaciones cerradas o asignaciones reasignadas

- **GIVEN** una evaluación en estado `ENVIADA_DEFINITIVA` o `INVALIDADA_POR_CONFLICTO`, o una asignación en estado `REASIGNADA_POR_CONFLICTO`
- **WHEN** el evaluador abre el panel de calificación
- **THEN** todos los campos se presentan en modo de solo lectura y se ocultan o deshabilitan los controles de guardar borrador y enviar evaluación definitiva.

### Requirement: Consulta Anonimizada de Coevaluadores Post-Cierre (HU 8.2 / RN-PLT-05)

El sistema SHALL permitir al evaluador con `evaluaciones:calificar` consultar las evaluaciones definitivas anonimizadas de sus coevaluadores (`GET /api/v1/evaluaciones/postulaciones/{postulacionId}/coevaluadores`), sin exponer `evaluadorId` ni PII, y tratando `409 PERIODO_REVISION_ABIERTO` y `403 EVALUACION_CONFIDENCIAL` como estados informativos neutros.

#### Scenario: Visualización de evaluaciones definitivas de coevaluadores tras el cierre de revisión

- **GIVEN** un evaluador con asignación vigente cuya convocatoria ya cerró el periodo de revisión
- **WHEN** solicita ver las evaluaciones de coevaluadores de la postulación
- **THEN** el sistema invoca `GET /api/proxy/postulaciones/api/v1/evaluaciones/postulaciones/{postulacionId}/coevaluadores`
- **AND** muestra la fecha de cierre de revisión y cada evaluación definitiva de forma anonimizada (por ejemplo *Coevaluador 1*, *Coevaluador 2*) con su puntaje ponderado, comentarios y desglose por criterio, o un estado vacío informativo si ningún coevaluador registró evaluación definitiva.

#### Scenario: Periodo de revisión aún abierto o acceso confidencial tratado como estado neutro

- **GIVEN** un evaluador que intenta consultar coevaluadores de una postulación antes del cierre formal del periodo de revisión o sobre una asignación reasignada por conflicto
- **WHEN** `ms-postulaciones` responde `409` con código `PERIODO_REVISION_ABIERTO` o `403` con código `EVALUACION_CONFIDENCIAL`
- **THEN** la interfaz muestra una tarjeta informativa neutra explicando la regla de confidencialidad o que las evaluaciones de pares estarán disponibles tras el cierre del periodo de revisión, sin mostrar un error crítico roto.

#### Scenario: Errores de convocatoria cancelada o servicio no disponible en coevaluadores

- **GIVEN** una consulta de coevaluadores en curso
- **WHEN** `ms-postulaciones` responde `409` (`CONVOCATORIA_CANCELADA`), `404` (`CONVOCATORIA_NO_ENCONTRADA`) o `503` (`DEPENDENCIA_NO_DISPONIBLE`)
- **THEN** la interfaz muestra el detalle mediante una alerta RFC 7807 visible y permite reintentar la consulta.

### Requirement: Supervisión de Evaluaciones Definitivas e Invalidadas por Código de Postulación

El sistema SHALL habilitar a usuarios con `comites:gestionar` la consulta de evaluaciones definitivas e invalidadas de una postulación elegida por su código mediante un buscador desplegable (`GET /api/v1/evaluaciones/postulaciones/{postulacionId}`), conservando un historial reciente en `localStorage` y mostrando puntajes, fechas, comentarios y desglose por criterio sin borradores privados ni datos del postulante.

#### Scenario: Consulta exitosa de evaluaciones de una postulación con historial local
- **GIVEN** un usuario autenticado con permiso `comites:gestionar` en el bloque de Supervisión de `/evaluaciones`
- **WHEN** elige una postulación escribiendo parte de su código en el buscador desplegable y ejecuta la consulta
- **THEN** el sistema invoca `GET /api/proxy/postulaciones/api/v1/evaluaciones/postulaciones/{postulacionId}`, registra la postulación en el historial reciente almacenado en `localStorage` (solo referencia y código) y muestra cada evaluación **Enviada definitiva** o **Invalidada por conflicto** con su puntaje total ponderado, fechas, comentarios, motivo de invalidación cuando corresponda y desglose por criterio.

#### Scenario: Postulación sin evaluaciones enviadas o invalidadas
- **GIVEN** una postulación válida que todavía no cuenta con evaluaciones definitivas ni invalidadas
- **WHEN** el supervisor la consulta y el backend responde `200 OK` con una lista vacía
- **THEN** la interfaz muestra un estado vacío informativo aclarando que los borradores en curso permanecen privados hasta su envío definitivo.

#### Scenario: Degradación a referencia de postulación y manejo de errores RFC 7807 en supervisión
- **GIVEN** el buscador del bloque de Supervisión en `/evaluaciones` cuyo listado de postulaciones del equipo responde `403` o falla
- **WHEN** el usuario ingresa una referencia con formato inválido o el backend de evaluaciones responde `400`/`403` (`PERMISO_DENEGADO`)
- **THEN** el sistema muestra un aviso breve no bloqueante y mantiene un campo de **referencia de postulación** con historial reciente, valida en cliente antes de invocar la API o muestra una alerta RFC 7807 clara conservando el texto ingresado y el historial reciente.

#### Scenario: Confidencialidad en las sugerencias de postulación
- **GIVEN** un listado de postulaciones del equipo que incluye datos personales del postulante
- **WHEN** el buscador muestra sugerencias, historial y resultados de la consulta
- **THEN** solo se exhiben código de postulación, estado legible y fecha de envío, sin nombre, documento ni correo del postulante.

### Requirement: Lenguaje Ubicuo Estricto y Estados Legibles en Evaluaciones
El sistema SHALL presentar en `/evaluaciones` y sus paneles, drawers y modales únicamente términos oficiales del dominio en español, con el eyebrow uniforme **"Evaluación y Comité"**, estados en español natural y sin códigos internos ni jerga técnica visibles.

#### Scenario: Interfaz de evaluaciones sin códigos internos
- **GIVEN** cualquier estado de `/evaluaciones`, incluidos el panel de calificación, el diálogo de confirmación de envío, el panel de coevaluadores y el bloque de Supervisión
- **WHEN** se renderiza la interfaz
- **THEN** ningún texto visible contiene `RF-`, `HU `, `RN-`, `DEC-`, `UUID`, `GUID`, `DTO` ni estados `UPPER_SNAKE`
- **AND** el aviso de **Evaluación Ciega** se presenta sin citar códigos de regla de negocio.

#### Scenario: Estados legibles en filtros, tablas e indicadores
- **GIVEN** las bandejas Mis Asignaciones y Mis Evaluaciones, sus filtros y el bloque de Supervisión
- **WHEN** se muestran estados de asignación (`PENDIENTE`, `EN_PROGRESO`, `COMPLETADA`, `REASIGNADA_POR_CONFLICTO`), de evaluación (`BORRADOR`, `ENVIADA_DEFINITIVA`, `INVALIDADA_POR_CONFLICTO`) o de rúbrica
- **THEN** todos los `<option>`, badges, mensajes y títulos usan su etiqueta en español natural (por ejemplo **Pendiente**, **En progreso**, **Completada**, **Reasignada por conflicto**, **Borrador**, **Enviada definitiva**, **Invalidada por conflicto**).

#### Scenario: Referencias técnicas sustituidas por datos legibles
- **GIVEN** una asignación o evaluación cuya convocatoria o postulación se muestra en pantalla
- **WHEN** el catálogo auxiliar resuelve el nombre de la convocatoria o la postulación dispone de código
- **THEN** la interfaz muestra el nombre o el código legible y solo recurre a una "Referencia" acotada cuando no exista otro dato, sin etiquetas que mencionen identificadores técnicos.

### Requirement: Declaración Irreversible y Consulta Bajo Demanda de Conflicto de Interés del Evaluador en Evaluaciones (RF-39 / HU 39.1)

El sistema SHALL habilitar **Declarar conflicto** (`rolDeclarante: "EVALUADOR"`) en **Mis Asignaciones** y en el panel de calificación para asignaciones en `PENDIENTE`, `EN_PROGRESO` o `COMPLETADA` (oculta en `REASIGNADA_POR_CONFLICTO`), refrescando ambas bandejas tras declarar, y ofrecer **Ver conflicto** bajo demanda sin consultas N+1 en filas `REASIGNADA_POR_CONFLICTO`.

#### Scenario: Evaluador declara un conflicto de interés desde Mis Asignaciones o desde el panel de calificación

- **GIVEN** un usuario autenticado con permiso `evaluaciones:calificar` visualizando una asignación propia en estado `PENDIENTE`, `EN_PROGRESO` o `COMPLETADA` en **Mis Asignaciones** o en el panel lateral de calificación
- **WHEN** selecciona **Declarar conflicto**, revisa la advertencia explícita de irreversibilidad e invalidación de su evaluación, ingresa un motivo justificado de entre `10` y `1000` caracteres tras recortar espacios y confirma el registro
- **THEN** el sistema envía `POST /api/proxy/postulaciones/api/v1/postulaciones/{postulacionId}/conflictos-interes` con `{ motivoJustificado, rolDeclarante: "EVALUADOR" }`
- **AND** al recibir `201 Created`, cierra el modal, informa el registro exitoso y refresca automáticamente **Mis Asignaciones** y **Mis Evaluaciones** reflejando la asignación en `REASIGNADA_POR_CONFLICTO` y cualquier evaluación previa en `INVALIDADA_POR_CONFLICTO` en modo de solo lectura.

#### Scenario: Ocultamiento de Declarar conflicto y consulta bajo demanda Ver conflicto en filas reasignadas

- **GIVEN** un evaluador con una asignación en estado `REASIGNADA_POR_CONFLICTO` en la tabla **Mis Asignaciones**
- **WHEN** visualiza la tabla y pulsa la acción **Ver conflicto** en dicha fila
- **THEN** la acción **Declarar conflicto** permanece oculta para esa asignación y la carga inicial de la tabla no dispara consultas por fila hacia el endpoint de conflictos de interés
- **AND** únicamente al pulsar **Ver conflicto**, el sistema invoca `GET /api/proxy/postulaciones/api/v1/postulaciones/{postulacionId}/conflictos-interes`, selecciona el conflicto del usuario autenticado (`usuarioDeclaranteId === session.user.id`, con respaldo al primer elemento) y muestra su detalle en el panel sin exponer PII del postulante ni dirección IP de origen.

#### Scenario: Preservación de datos ante error de negocio al declarar conflicto como evaluador

- **GIVEN** un evaluador con el modal de declaración de conflicto abierto desde `/evaluaciones`
- **WHEN** `ms-postulaciones` responde `409` (`CONFLICTO_INTERES_YA_DECLARADO`, `CONSOLIDACION_CERRADA` o `CONFLICTO_CONCURRENCIA`), `422` (`EVALUADOR_SIN_ASIGNACION_VIGENTE`, `ROL_DECLARANTE_REQUERIDO`), `404` (`POSTULACION_SIN_CONTEXTO_EVALUACION`), `403` (`ROL_DECLARANTE_NO_AUTORIZADO`, `PERMISO_DENEGADO`) o `400` (`VALIDACION_FALLIDA`)
- **THEN** el modal permanece abierto conservando el motivo escrito y presenta el mensaje correspondiente en español natural sin metadatos técnicos crudos.

### Requirement: Declaración Contextual de Conflicto de Interés desde Supervisión de Evaluaciones (RF-39 / HU 39.2)

El sistema SHALL mostrar en el bloque de Supervisión de Evaluaciones por Postulación de `/evaluaciones` (protegido con `comites:gestionar`), cuando exista una postulación consultada, el botón contextual **Declarar conflicto** que abra el modal reutilizable de declaración irreversible con la postulación precargada y enviando `rolDeclarante: "COORDINADOR"`.

#### Scenario: Declaración contextual de conflicto de interés sobre una postulación consultada en Supervisión

- **GIVEN** un usuario autenticado con permiso `comites:gestionar` que ha consultado una postulación válida en el bloque de Supervisión de `/evaluaciones`
- **WHEN** pulsa el botón contextual **Declarar conflicto**, ingresa un motivo justificado válido (`10` a `1000` caracteres tras recortar espacios) y confirma la declaración irreversible
- **THEN** el modal presenta la postulación consultada precargada y envía `POST /api/proxy/postulaciones/api/v1/postulaciones/{postulacionId}/conflictos-interes` con `{ motivoJustificado, rolDeclarante: "COORDINADOR" }`
- **AND** al recibir `201 Created`, cierra el modal e informa que el conflicto quedó registrado en estado pendiente de delegación.

#### Scenario: Ocultamiento del botón contextual cuando no hay postulación consultada

- **GIVEN** el bloque de Supervisión de `/evaluaciones` sin ninguna postulación consultada todavía
- **WHEN** el usuario visualiza el panel de Supervisión
- **THEN** el botón contextual **Declarar conflicto** no se muestra hasta que exista una postulación consultada.
