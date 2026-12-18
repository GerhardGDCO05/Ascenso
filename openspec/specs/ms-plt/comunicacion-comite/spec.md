# ms-plt/comunicacion-comite Specification

## Purpose
Comunicar de forma automática y confidencial al Miembro del comité evaluador sus asignaciones de postulaciones y los recordatorios preventivos antes del cierre del periodo de evaluación, sin exponer datos del postulante (RF-31, HU 31.1 y HU 31.2).

## Requirements

### Requirement: Notificación agrupada de asignación de postulaciones al evaluador

Cuando se asignen postulaciones a un Miembro del comité evaluador (asignación inicial de RF-06 o reasignación por conflicto de interés de RF-39), el sistema SHALL generar automáticamente **una única `Notificacion` agrupada por evaluador y por operación**, por correo y con copia en su bandeja interna, con los `codigoExpediente`, el programa, la fecha límite y el enlace a la rúbrica.

#### Scenario: Asignación de varias postulaciones en una misma operación
- **GIVEN** una operación de asignación que entrega 3 postulaciones al evaluador A y 1 al evaluador B
- **WHEN** el sistema recibe el evento de asignación
- **THEN** el evaluador A recibe una sola notificación con los 3 `codigoExpediente`, el programa, la fecha límite y el enlace a la rúbrica
- **AND** el evaluador B recibe una notificación independiente con su expediente
- **AND** cada notificación queda en la bandeja interna del evaluador y se envía por correo

#### Scenario: Reasignación por conflicto de interés
- **GIVEN** un evaluador que declaró conflicto de interés sobre una postulación y un evaluador sustituto designado
- **WHEN** el sistema recibe la asignación de reasignación por conflicto
- **THEN** el evaluador sustituto recibe la notificación con el `codigoExpediente` reasignado

#### Scenario: Evento de asignación repetido
- **GIVEN** un evento de asignación ya procesado
- **WHEN** el mismo evento se entrega nuevamente
- **THEN** no se crea una notificación duplicada ni se reenvía el correo

#### Scenario: Evaluador sin correo disponible
- **GIVEN** un evaluador cuyo correo no puede resolverse o cuya cuenta no está activa
- **WHEN** se procesa su notificación de asignación
- **THEN** la notificación se conserva en su bandeja interna
- **AND** el envío por correo queda registrado como fallido sin afectar a los demás evaluadores

### Requirement: Confidencialidad de las comunicaciones al comité

Ninguna comunicación enviada a evaluadores (notificación, correo o recordatorio) SHALL contener nombres, cédula, datos socioeconómicos ni ningún otro dato personal del postulante (`RN-PLT-05`). El contenido SHALL limitarse a `codigoExpediente`, nombre del programa, fecha límite, cantidad de pendientes y enlaces de evaluación.

#### Scenario: Contenido sin datos del postulante
- **GIVEN** una asignación o un recordatorio generado para un evaluador
- **WHEN** se compone el título, el mensaje y el correo
- **THEN** el contenido solo incluye identificadores de expediente, programa, fecha límite, conteos y enlaces
- **AND** no aparece ningún dato personal o socioeconómico del postulante

### Requirement: Seguimiento de plazos de evaluación por asignación

El sistema SHALL mantener un plazo vigilado por cada asignación de evaluación, con la fecha límite del periodo de evaluación del programa, y SHALL marcarlo como cumplido de forma individual cuando el evaluador complete esa evaluación (RF-08) o cuando la asignación sea retirada por conflicto de interés (RF-39).

#### Scenario: Evaluación completada
- **GIVEN** un evaluador con 3 asignaciones pendientes
- **WHEN** el sistema recibe la finalización de una de ellas
- **THEN** solo ese plazo queda cumplido y las otras 2 siguen pendientes

#### Scenario: Desasignación por conflicto de interés
- **GIVEN** una asignación pendiente de un evaluador
- **WHEN** el sistema recibe su desasignación por conflicto de interés
- **THEN** el plazo de esa asignación queda cumplido y deja de contar como pendiente

#### Scenario: Aviso de cumplimiento sobre una asignación desconocida
- **GIVEN** un aviso de evaluación completada sin plazo registrado para esa asignación
- **WHEN** el sistema lo procesa
- **THEN** no se produce ningún error ni cambio de datos

### Requirement: Recordatorios preventivos agrupados antes del cierre del periodo de evaluación

El sistema SHALL enviar en segundo plano recordatorios a los evaluadores con postulaciones pendientes, según la anticipación configurada del programa. Cada recordatorio SHALL ser **una única comunicación agrupada** por evaluador, programa, convocatoria y fecha límite, con la cantidad de pendientes, la fecha límite y el enlace al formulario de calificación. Un evaluador SHALL NOT recibir recordatorios sobre asignaciones cumplidas o desasignadas.

#### Scenario: Recordatorio a quien tiene pendientes
- **GIVEN** un programa configurado con anticipación de 5 y 2 días y un evaluador con 3 postulaciones pendientes cuya fecha límite está a 5 días
- **WHEN** se ejecuta el proceso de recordatorios
- **THEN** el evaluador recibe un único recordatorio que indica 3 postulaciones pendientes, la fecha límite y el enlace al formulario de calificación

#### Scenario: Evaluador sin pendientes
- **GIVEN** un evaluador que envió el 100 % de sus evaluaciones o fue desasignado por conflicto de todas sus postulaciones
- **WHEN** se ejecuta el proceso de recordatorios en un día configurado
- **THEN** no recibe recordatorio alguno

#### Scenario: Recordatorio con pendientes parciales
- **GIVEN** un evaluador con 3 asignaciones de las cuales 1 ya fue completada
- **WHEN** se ejecuta el proceso de recordatorios en un día configurado
- **THEN** el recordatorio indica 2 postulaciones pendientes

#### Scenario: Día no configurado
- **GIVEN** un evaluador con pendientes cuyo cierre está a un número de días que no coincide con ninguno de los configurados
- **WHEN** se ejecuta el proceso de recordatorios
- **THEN** no se envía recordatorio

#### Scenario: Programa sin configuración explícita
- **GIVEN** un programa sin configuración de recordatorios guardada
- **WHEN** se ejecuta el proceso de recordatorios
- **THEN** se aplica la anticipación por defecto de 5 y 2 días

#### Scenario: Programa con recordatorios desactivados
- **GIVEN** un programa cuya configuración de recordatorios está inactiva
- **WHEN** se ejecuta el proceso de recordatorios
- **THEN** no se envía ningún recordatorio de ese programa

### Requirement: Idempotencia de los recordatorios (`RN-PLT-06`)

El sistema SHALL garantizar que un mismo recordatorio, identificado por tipo de plazo de evaluación del comité, convocatoria, evaluador y días de anticipación, se envíe como máximo una vez, incluso ante reejecuciones o ejecuciones concurrentes del proceso.

#### Scenario: Reejecución del proceso el mismo día
- **GIVEN** un recordatorio ya enviado hoy a un evaluador para una convocatoria con 2 días de anticipación
- **WHEN** el proceso de recordatorios se ejecuta de nuevo
- **THEN** no se crea ni se envía un recordatorio duplicado

#### Scenario: Ejecuciones concurrentes
- **GIVEN** dos ejecuciones simultáneas del proceso de recordatorios
- **WHEN** ambas intentan enviar el mismo recordatorio
- **THEN** solo una lo registra y envía

### Requirement: Configuración de días de anticipación por programa

El Coordinador de programa (o Dirección) autenticado con segundo factor y con el permiso `mensajeria:atender_postulaciones` SHALL poder consultar y definir, para cada programa, los días de anticipación de los recordatorios del comité evaluador y activarlos o desactivarlos. Los días SHALL ser enteros entre 1 y 30, sin repetidos y al menos uno. Quien no posea el permiso SHALL recibir `403` y quien no acredite segundo factor SHALL recibir `401`.

#### Scenario: Configuración válida
- **GIVEN** un Coordinador autenticado con 2FA y el permiso requerido
- **WHEN** define los días 5 y 2 para un programa existente
- **THEN** el sistema guarda la configuración y la devuelve al consultarla

#### Scenario: Días inválidos
- **GIVEN** un Coordinador autorizado
- **WHEN** envía una lista vacía, con valores fuera de 1–30 o con duplicados
- **THEN** el sistema rechaza la solicitud con `400 DIAS_ANTICIPACION_INVALIDOS` sin modificar la configuración

#### Scenario: Programa inexistente
- **GIVEN** un Coordinador autorizado
- **WHEN** configura recordatorios para un programa que no existe
- **THEN** el sistema responde `404 PROGRAMA_NO_ENCONTRADO`

#### Scenario: Sin permiso o sin segundo factor
- **GIVEN** un usuario sin el permiso `mensajeria:atender_postulaciones`, o sin 2FA activo
- **WHEN** intenta consultar o modificar la configuración
- **THEN** recibe `403` o `401 SEGUNDO_FACTOR_REQUERIDO` respectivamente

### Requirement: Bandeja interna propia del evaluador

Todo usuario autenticado con segundo factor SHALL poder listar (paginado, con filtro de no leídas) y marcar como leídas únicamente sus propias notificaciones. Una notificación ajena o inexistente SHALL responder `404 NOTIFICACION_NO_ENCONTRADA`, sin revelar su existencia.

#### Scenario: Listado de notificaciones propias
- **GIVEN** un evaluador con notificaciones leídas y no leídas, y otro usuario con notificaciones propias
- **WHEN** el evaluador consulta su bandeja con el filtro de no leídas
- **THEN** recibe únicamente sus notificaciones no leídas, ordenadas de la más reciente a la más antigua y paginadas

#### Scenario: Marcar como leída
- **GIVEN** una notificación no leída del evaluador
- **WHEN** la marca como leída
- **THEN** queda registrada como leída con su fecha de lectura

#### Scenario: Notificación de otro usuario
- **GIVEN** una notificación perteneciente a otro usuario
- **WHEN** el evaluador intenta marcarla como leída
- **THEN** el sistema responde `404 NOTIFICACION_NO_ENCONTRADA` y no modifica la notificación

#### Scenario: Sin segundo factor
- **GIVEN** un usuario autenticado sin evidencia de segundo factor
- **WHEN** consulta su bandeja
- **THEN** recibe `401 SEGUNDO_FACTOR_REQUERIDO`
