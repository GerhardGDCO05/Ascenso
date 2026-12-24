# Spec Delta: ms-plt/eventos-academicos-becas

## Purpose

Permitir que `MS-PLT` consuma de forma idempotente los eventos de seguimiento académico publicados por `MS-BEC` sobre RabbitMQ para cerrar plazos vigilados de entrega de reportes (`RN-PLT-06`) y emitir alertas y notificaciones de permanencia a coordinadores y beneficiarios sin duplicados ni exposición de PII (`RN-BEC-05`).

## ADDED Requirements

### Requirement: Deduplicación transaccional por identificador de evento de integración

El sistema SHALL consumir los cuatro eventos académicos publicados por `MS-BEC` (`ReporteAcademicoEntregado`, `AlertaReporteAcademicoTardio`, `EvaluacionPermanenciaRegistrada` y `ConsecuenciaPermanenciaAplicada`) desde sus intercambios dedicados y SHALL registrar cada `eventId` procesado con restricción única dentro de la misma transacción de negocio, garantizando que una reentrega con el mismo `eventId` no produzca efectos duplicados aunque cambie el identificador de transporte del mensaje.

#### Scenario: Reentrega del mismo evento con distinto identificador de transporte
- **GIVEN** un evento académico de `MS-BEC` con un `eventId` ya procesado previamente por `MS-PLT`
- **WHEN** el mismo sobre es entregado nuevamente con un `MessageId` de transporte distinto pero igual `eventId`
- **THEN** el sistema detecta la deduplicación por `eventId`, confirma el mensaje sin error y no crea notificaciones, correos ni actualizaciones adicionales

#### Scenario: Fallo transaccional durante el procesamiento inicial
- **GIVEN** un evento académico nuevo cuya transacción de negocio falla antes de confirmarse
- **WHEN** la transacción se revierte y el mensaje es reintentado
- **THEN** el `eventId` no queda persistido tras el fallo y el reintento puede procesar el evento normalmente

### Requirement: Generalización retrocompatible de plazos vigilados y hitos académicos

El sistema SHALL soportar en `PlazoVigilado` el seguimiento de plazos de entrega de reporte académico (`ENTREGA_REPORTE_ACADEMICO`) identificados por `(becaId, periodoAcademicoId)` y SHALL extender los tipos de hito de notificación en mayúsculas para los cuatro hitos académicos, preservando intactas todas las invariantes y comportamientos vigentes de los plazos y notificaciones del comité evaluador.

#### Scenario: Registro de plazo de reporte académico sin campos de comité
- **GIVEN** un plazo vigilado de tipo `ENTREGA_REPORTE_ACADEMICO` con `becaId`, `periodoAcademicoId`, `programaBecaId`, `usuarioDestinatarioId` y `fechaLimite`
- **WHEN** se persiste el plazo vigilado sin `convocatoriaId`, `codigoExpediente` ni `nombrePrograma`
- **THEN** la persistencia es aceptada cumpliendo las restricciones de integridad de base de datos

#### Scenario: Integridad preservada para plazos del comité evaluador
- **GIVEN** un plazo vigilado de tipo `EVALUACION_COMITE`
- **WHEN** se intenta persistir sin `convocatoriaId`, `codigoExpediente` o `nombrePrograma`
- **THEN** el sistema y la base de datos rechazan el registro incompleto sin alterar el flujo existente de comunicación al comité

### Requirement: Cierre de plazo vigilado y confirmación por reporte académico entregado

Al consumir `ReporteAcademicoEntregado`, el sistema SHALL marcar `cumplido = true` todo plazo vigilado activo de tipo `ENTREGA_REPORTE_ACADEMICO` para `(becaId, periodoAcademicoId)` (`RN-PLT-06`). Si existe `postulanteEstudianteId` opcional o `usuarioDestinatarioId` en el plazo cerrado, SHALL emitir la confirmación de recepción; en caso contrario SHALL registrar una advertencia estructurada sin fallar la cola.

#### Scenario: Cierre de plazo vigilado activo y notificación al destinatario asociado
- **GIVEN** un plazo vigilado pendiente de tipo `ENTREGA_REPORTE_ACADEMICO` para `(becaId, periodoAcademicoId)` con un `usuarioDestinatarioId` asociado
- **WHEN** se consume `ReporteAcademicoEntregado` para ese `(becaId, periodoAcademicoId)`
- **THEN** el plazo vigilado queda marcado con `cumplido = true` y `fechaCumplimiento` UTC
- **AND** el proceso de recordatorios preventivos excluye ese plazo en ejecuciones posteriores
- **AND** se genera la notificación de confirmación de recepción para el destinatario

#### Scenario: Reporte entregado sin plazo vigilado previo y sin destinatario opcional en el payload
- **GIVEN** que no existe un plazo vigilado previo para `(becaId, periodoAcademicoId)` y el payload actual de `MS-BEC` omite `postulanteEstudianteId`
- **WHEN** se consume `ReporteAcademicoEntregado`
- **THEN** el sistema persiste la deduplicación por `eventId`, registra una advertencia estructurada indicando que no hubo destinatario resoluble y confirma el mensaje sin enviarlo a la cola de error

### Requirement: Alerta a coordinadores de programa por entrega tardía de reporte académico

Al consumir `AlertaReporteAcademicoTardio`, el sistema SHALL resolver todos los usuarios activos con rol `COORDINADOR_PROGRAMA` asignados al `programaBecaId` informado en el evento y SHALL emitir una notificación interna y su copia por correo electrónico para cada coordinador (`RN-BEC-05`), sin incluir datos personales ni calificaciones del estudiante.

#### Scenario: Alerta entregada a todos los coordinadores activos del programa
- **GIVEN** un programa de becas con dos coordinadores activos y uno inactivo en las asignaciones de roles de plataforma
- **WHEN** se consume `AlertaReporteAcademicoTardio` con ese `programaBecaId`, `becaId`, `reporteAcademicoId`, `periodoAcademicoId` y `fechaLimitePeriodo`
- **THEN** el sistema genera una notificación interna de tipo `ALERTA_REPORTE_ACADEMICO_TARDIO` y despacha correo únicamente a los dos coordinadores activos
- **AND** el contenido de la alerta no contiene nombres, cédulas ni calificaciones del becario

#### Scenario: Programa sin coordinadores activos asignados
- **GIVEN** un `programaBecaId` que no tiene usuarios activos con rol `COORDINADOR_PROGRAMA` asignados
- **WHEN** se consume `AlertaReporteAcademicoTardio`
- **THEN** el sistema registra la deduplicación por `eventId`, emite una advertencia estructurada y confirma el mensaje sin fallar la cola

### Requirement: Procesamiento tolerante de evaluación de permanencia registrada

Al consumir `EvaluacionPermanenciaRegistrada`, si `cumpleCondiciones` es `false` y el payload incluye `programaBecaId` opcional, el sistema SHALL alertar a los coordinadores activos de ese programa; si `programaBecaId` está ausente, SHALL registrar la deduplicación y una advertencia estructurada sin fallar. Si `cumpleCondiciones` es `true`, el sistema SHALL registrar únicamente la deduplicación sin emitir notificaciones.

#### Scenario: Evaluación con incumplimiento y programa informado
- **GIVEN** un programa con coordinadores activos asignados en plataforma
- **WHEN** se consume `EvaluacionPermanenciaRegistrada` con `cumpleCondiciones = false`, `consecuenciaRecomendada = "SUSPENSION"` y `programaBecaId` presente
- **THEN** los coordinadores activos del programa reciben una notificación de tipo `EVALUACION_PERMANENCIA_INCUMPLIMIENTO` con la consecuencia recomendada y los identificadores de beca y evaluación

#### Scenario: Evaluación con incumplimiento sin programa en el payload actual
- **GIVEN** un mensaje `EvaluacionPermanenciaRegistrada` con `cumpleCondiciones = false` y sin el campo opcional `programaBecaId`
- **WHEN** el consumidor procesa el evento
- **THEN** el sistema registra el `eventId` como procesado, emite una advertencia estructurada y confirma el mensaje sin producir error

#### Scenario: Evaluación favorable sin ruido de notificaciones
- **GIVEN** un mensaje `EvaluacionPermanenciaRegistrada` con `cumpleCondiciones = true`
- **WHEN** el consumidor procesa el evento
- **THEN** el sistema registra la deduplicación por `eventId` y no crea notificaciones ni envía correos

### Requirement: Procesamiento idempotente y sin duplicados de consecuencia de permanencia aplicada

Al consumir `ConsecuenciaPermanenciaAplicada`, el sistema SHALL procesar el evento de forma idempotente sin alterar estados propios de becas. Para `LLAMADO_ATENCION` SHALL notificar al destinatario cuando `postulanteEstudianteId` opcional esté presente; para `SUSPENSION` y `REVOCACION` SHALL aplicar deduplicación adicional por `(correlationId, becaId)` para evitar notificaciones dobles con eventos de ciclo de vida de beca.

#### Scenario: Consecuencia de llamado de atención con destinatario opcional presente
- **GIVEN** un evento `ConsecuenciaPermanenciaAplicada` con `consecuenciaAplicada = "LLAMADO_ATENCION"` y `postulanteEstudianteId` presente
- **WHEN** el consumidor procesa el evento
- **THEN** el sistema crea una notificación de tipo `CONSECUENCIA_PERMANENCIA_APLICADA` para ese destinatario y despacha el correo correspondiente

#### Scenario: Consecuencia de llamado de atención sin destinatario opcional en el payload actual
- **GIVEN** un evento `ConsecuenciaPermanenciaAplicada` con `consecuenciaAplicada = "LLAMADO_ATENCION"` que omite `postulanteEstudianteId`
- **WHEN** el consumidor procesa el evento
- **THEN** el sistema registra el `eventId` como procesado, registra una advertencia estructurada y confirma el mensaje sin fallar

#### Scenario: Deduplicación por correlación y beca en suspensión o revocación
- **GIVEN** un evento previo ya registrado para la pareja `(correlationId, becaId)` correspondiente a una consecuencia o transición de ciclo de vida de tipo `SUSPENSION` o `REVOCACION`
- **WHEN** se recibe `ConsecuenciaPermanenciaAplicada` con distinto `eventId` pero misma pareja `(correlationId, becaId)`
- **THEN** el sistema registra el `eventId` como procesado y omite emitir una segunda notificación duplicada
