## REMOVED Requirements

### Requirement: Supervisión de Evaluaciones Definitivas e Invalidadas por Postulación (HU 8.1)
**Reason**: Exige ingresar el identificador técnico de la postulación (UUID) y no contempla la confidencialidad ni la degradación de un selector por código.
**Migration**: Reemplazado por "Supervisión de Evaluaciones Definitivas e Invalidadas por Código de Postulación".

## ADDED Requirements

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
