## MODIFIED Requirements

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

## ADDED Requirements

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
