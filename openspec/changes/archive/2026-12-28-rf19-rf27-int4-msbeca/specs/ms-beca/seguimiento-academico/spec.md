# Seguimiento académico Specification

## Purpose

Definir el registro de reportes académicos, la evaluación de permanencia y la aplicación de consecuencias en `MS-BEC` para RF-24 y RF-25, distinguiendo las integraciones externas pendientes de aceptación.

## ADDED Requirements

### Requirement: Registro de reportes académicos con autorización por actor

`MS-BEC` SHALL aceptar el registro de reportes académicos del `BECARIO` propietario de la beca o de un `ENLACE_UNIVERSIDAD` autorizado para el vínculo universidad-beca. La ruta universitaria SHALL fallar cerrada con `403` mientras el servicio propietario no permita verificar identidad y vínculo. La ausencia de propiedad o rol SHALL rechazarse sin persistir ni publicar eventos.

#### Scenario: Becario propietario registra un reporte

- **GIVEN** una beca vigente del `postulante_id` autenticado con rol `BECARIO`
- **WHEN** el becario envía un reporte académico válido para el periodo vigente
- **THEN** `MS-BEC` responde `201` y persiste el reporte con fuente `BECARIO`
- **AND** encola los eventos correspondientes en la misma transacción local

#### Scenario: Enlace con convenio vigente registra sin consultar la cartera

- **GIVEN** un enlace con `sub` y `universidad_id` únicos y una beca cuya adjudicación acredita esa universidad
- **WHEN** busca el código exacto en Reportes y MS-PRG confirma el programa activo, la universidad activa, el convenio vigente, el vínculo y el enlace si está asignado
- **THEN** obtiene solo los identificadores de beca, programa, periodo y universidad
- **AND** el POST revalida la autorización y persiste la fuente `UNIVERSIDAD` sin abrir los listados generales

#### Scenario: Duplicado de un reporte del periodo

- **GIVEN** una entrega ya registrada para la beca y el periodo
- **WHEN** se repite el mismo contenido y clave
- **THEN** se conserva la respuesta original y con otra clave se rechaza con `409`
- **AND** no se duplica el reporte ni la alerta ni el hecho institucional

#### Scenario: Resultado académico proyectado en auditoría

- **WHEN** se registra un reporte académico
- **THEN** el hecho `RESULTADO_ACADEMICO_REGISTRADO` lleva el mismo `eventId` que la entrega, la beca y su promedio de 0 a 20
- **AND** la entrega y la alerta para MS-PLT omiten el promedio

#### Scenario: Enlace universitaria sin vínculo verificable

- **GIVEN** un usuario con rol `ENLACE_UNIVERSIDAD` y un identificador de universidad enviado en el formulario
- **WHEN** intenta cargar un reporte para una beca sin vínculo universidad-beca verificable por el servicio propietario
- **THEN** `MS-BEC` responde `403`
- **AND** no persiste el reporte ni conserva el archivo subido

#### Scenario: Usuario sin propiedad ni rol autorizado

- **GIVEN** un usuario autenticado que no es propietario de la beca y no tiene rol habilitado para reportar
- **WHEN** intenta registrar un reporte académico
- **THEN** `MS-BEC` responde `403`
- **AND** no crea registros ni eventos

### Requirement: Validación del soporte y de la fecha límite oficial

El reporte académico SHALL exigir un PDF de hasta 5 MB con firma `%PDF-` y hash SHA-256 coincidente. `MS-BEC` SHALL obtener `fechaLimiteReporteAcademico` del calendario académico oficial de `MS-PRG` para el programa y periodo y rechazar con `422` si falta la fecha. El almacenamiento SHALL compensarse si falla el registro local.

#### Scenario: PDF o hash inválido

- **WHEN** se envía un archivo que no es PDF, supera 5 MB o cuyo hash SHA-256 no coincide
- **THEN** `MS-BEC` responde `400`
- **AND** no persiste el reporte ni conserva el archivo

#### Scenario: Soporte separado para las horas de servicio

- **GIVEN** un reporte que declara horas de servicio positivas
- **WHEN** el titular o el enlace adjunta la constancia de servicio
- **THEN** MS-BEC valida por separado el PDF, tamaño y SHA-256 de cada archivo y conserva referencias estables
- **AND** si el registro falla compensa ambos archivos y si el programa exige horas no acepta omitir su valor

#### Scenario: Fecha límite oficial ausente

- **GIVEN** que `MS-PRG` no devuelve una fecha límite vigente para el programa y periodo
- **WHEN** el becario intenta registrar el reporte
- **THEN** `MS-BEC` responde `422` y falla cerrado
- **AND** no inventa una fecha ni crea el reporte

#### Scenario: Fallo local después de subir el archivo

- **GIVEN** un PDF ya almacenado en el almacenamiento de archivos
- **WHEN** falla el comando que registra el reporte
- **THEN** `MS-BEC` elimina el archivo subido
- **AND** no persiste el reporte

### Requirement: Entrega tardía y alerta al coordinador

`MS-BEC` SHALL marcar `entregaTardia = true` cuando la fecha de entrega supere `fechaLimitePeriodo`, encolar `ReporteAcademicoEntregado` y emitir `AlertaReporteAcademicoTardio` para el coordinador. Una entrega puntual SHALL conservar `entregaTardia = false` y no generar alerta. El reporte SHALL conservar su periodo y fecha límite aunque `MS-PLT` ya informe otro periodo actual.

#### Scenario: Entrega posterior a la fecha límite

- **GIVEN** un reporte con fecha de entrega posterior a `fechaLimitePeriodo`
- **WHEN** el reporte se registra correctamente
- **THEN** el reporte queda con `entregaTardia = true`
- **AND** el Outbox encola `ReporteAcademicoEntregado` y `AlertaReporteAcademicoTardio`

#### Scenario: Entrega dentro del plazo

- **GIVEN** un reporte con fecha de entrega igual o anterior a `fechaLimitePeriodo`
- **WHEN** el reporte se registra correctamente
- **THEN** el reporte queda con `entregaTardia = false`
- **AND** no se encola `AlertaReporteAcademicoTardio`

#### Scenario: Periodo actual avanzado tras el cierre del periodo

- **GIVEN** que `MS-PLT` informa un periodo académico actual distinto del periodo del reporte
- **WHEN** el becario registra un reporte válido para el periodo de su beca con fecha límite oficial
- **THEN** `MS-BEC` conserva el periodo informado y su fecha límite oficial
- **AND** no rechaza la entrega solo por el cambio de periodo actual

### Requirement: Evaluación de permanencia contra snapshot inmutable

`MS-BEC` SHALL evaluar el reporte contra el snapshot inmutable de condiciones de permanencia de la oferta o de la beca sucesora, nunca contra la configuración vigente del programa. La evaluación SHALL registrar el resultado por condición y la consecuencia recomendada. Si falta el snapshot o el reporte no corresponde al periodo vigente, SHALL fallar cerrado con `422` o `409` según corresponda.

#### Scenario: Evaluación con snapshot de la oferta

- **GIVEN** una beca con condiciones de permanencia fotografiadas al otorgar y un reporte de su periodo vigente
- **WHEN** el coordinador evalúa el reporte
- **THEN** `MS-BEC` calcula el resultado contra el snapshot y persiste la evaluación
- **AND** encola `EvaluacionPermanenciaRegistrada` sin calificaciones ni identidad personal

#### Scenario: Snapshot de condiciones ausente

- **GIVEN** una beca sin snapshot de condiciones de permanencia ni oferta con snapshot
- **WHEN** se intenta evaluar el reporte
- **THEN** `MS-BEC` responde `422` y no registra evaluación

#### Scenario: Reporte de un periodo anterior al vigente

- **GIVEN** un reporte de un periodo que ya no es el periodo vigente de la beca
- **WHEN** se intenta evaluar el reporte
- **THEN** `MS-BEC` rechaza la operación con conflicto
- **AND** no persiste evaluación nueva

### Requirement: Confirmación de evaluación por coordinador

La evaluación SHALL requerir coordinador con 2FA y alcance de programa, y SHALL permanecer sin consecuencia aplicable hasta confirmación explícita con motivo de decisión y siguiente paso. Un `LLAMADO_ATENCION` no SHALL cambiar el estado de la beca. `SUSPENSION` y `REVOCACION` SHALL exigir evaluación confirmada y coincidir con la consecuencia recomendada.

#### Scenario: Confirmación de evaluación con justificación

- **GIVEN** una evaluación registrada por un coordinador autorizado
- **WHEN** el coordinador confirma la evaluación con motivo de decisión y siguiente paso
- **THEN** la evaluación queda confirmada
- **AND** habilita únicamente la consecuencia recomendada

#### Scenario: Becario intenta confirmar la evaluación

- **GIVEN** un usuario con rol `BECARIO`
- **WHEN** intenta confirmar o aplicar una evaluación de permanencia
- **THEN** `MS-BEC` responde `403` y no modifica la evaluación ni la beca

#### Scenario: Consecuencia distinta de la recomendada

- **GIVEN** una evaluación confirmada cuya consecuencia recomendada es `LLAMADO_ATENCION`
- **WHEN** se intenta aplicar `SUSPENSION` o `REVOCACION`
- **THEN** `MS-BEC` rechaza la operación con conflicto
- **AND** no cambia el estado de la beca

### Requirement: Aplicación de consecuencias académicas

`MS-BEC` SHALL aplicar únicamente la consecuencia confirmada. `LLAMADO_ATENCION` SHALL registrarse sin transición de estado de beca; `SUSPENSION` SHALL crear la suspensión de RF-21 con cuotas suspendidas y movimiento financiero confirmado; `REVOCACION` SHALL cancelar cuotas futuras, liberar saldo y cupo y registrar la transición real en `HistorialEstadoBeca`.

#### Scenario: Llamado de atención sin transición de beca

- **GIVEN** una evaluación confirmada con consecuencia `LLAMADO_ATENCION`
- **WHEN** el coordinador aplica la consecuencia
- **THEN** la evaluación queda marcada como aplicada y se encola `ConsecuenciaPermanenciaAplicada`
- **AND** no se crea una transición en `HistorialEstadoBeca` ni cambia el estado de la beca

#### Scenario: Suspensión académica con cuotas y movimiento financiero

- **GIVEN** una beca `ACTIVA` con evaluación confirmada que recomienda `SUSPENSION`
- **WHEN** se aplica la consecuencia y `MS-PRG` confirma el movimiento de suspensión
- **THEN** la beca pasa a `SUSPENDIDA` y se crea `SuspensionDesembolso` de tipo `INCUMPLIMIENTO_ACADEMICO`
- **AND** las cuotas programadas quedan suspendidas y se encolan los eventos de consecuencia, beca y calendario

#### Scenario: Revocación académica con OTP válido

- **GIVEN** una beca `ACTIVA` o `SUSPENDIDA` con evaluación confirmada que recomienda `REVOCACION` y una autorización OTP válida
- **WHEN** el coordinador aplica la consecuencia con el código OTP
- **THEN** `MS-BEC` consume el OTP, revoca la beca y cancela las cuotas futuras vigentes
- **AND** exige el acuse del movimiento financiero de revocación antes del commit local
- **AND** registra la transición real de la beca y encola los eventos

#### Scenario: Suspensión académica sin motivo o requisitos aprobados

- **GIVEN** una evaluación confirmada que recomienda `SUSPENSION` sin motivo o sin siguiente paso para el becario
- **WHEN** se intenta aplicar la consecuencia
- **THEN** `MS-BEC` rechaza la operación con conflicto
- **AND** la beca y sus cuotas permanecen sin cambio

### Requirement: OTP y conciliación en la revocación académica

La revocación académica SHALL exigir OTP `REVOCAR_BECA` ligado a la beca y la huella de la justificación aprobada. Antes de consumir el código, SHALL validar estado, periodo y cuotas y guardar un intento durable sin código. Un rechazo inequívoco de OTP SHALL liberar el intento; un consumo ambiguo o fallo financiero posterior SHALL bloquear nuevos intentos hasta conciliar el recibo con `MS-PLT`.

#### Scenario: OTP rechazado de forma inequívoca

- **GIVEN** un intento de revocación académica con autorización OTP y una respuesta `OTP_EXPIRADO` o `OTP_BLOQUEADO` de `MS-PLT`
- **WHEN** `MS-BEC` procesa el rechazo
- **THEN** la beca y las cuotas permanecen sin cambio
- **AND** el intento se libera para permitir una nueva solicitud con otro código

#### Scenario: Respuesta OTP ambigua o fallo financiero posterior

- **GIVEN** un intento de revocación académica que consumió o pudo consumir el OTP y no obtuvo confirmación financiera
- **WHEN** se intenta reejecutar la revocación u otro código para la misma evaluación
- **THEN** `MS-BEC` rechaza el nuevo intento con conflicto
- **AND** exige conciliar el recibo original con `MS-PLT` sin reintentar automáticamente el OTP

### Requirement: Consultas de reportes y evaluaciones

Las consultas de reporte y evaluación SHALL exigir autorización de propiedad o alcance de programa y devolver `200`, `403` o `404` según corresponda. La URL de lectura del comprobante SHALL resolverse solo tras autorizar la consulta.

#### Scenario: Becario consulta su reporte

- **GIVEN** un becario propietario de la beca y un reporte registrado
- **WHEN** consulta el reporte o su evaluación
- **THEN** `MS-BEC` responde `200` con los datos autorizados
- **AND** solo entonces resuelve la URL de lectura del comprobante

#### Scenario: El titular entiende la evaluación y el siguiente paso

- **WHEN** el becario consulta su reporte en Mis becas tras una decisión
- **THEN** ve cada condición con su valor requerido y obtenido, el resultado y el siguiente paso
- **AND** puede distinguir una recomendación de una consecuencia aplicada y consultar el resultado tras una suspensión o revocación

#### Scenario: Consulta de un reporte de otra beca

- **GIVEN** un reporte asociado a una beca ajena al usuario
- **WHEN** el usuario intenta consultarlo indicando su propia beca como ruta
- **THEN** `MS-BEC` responde `404` o `403` sin revelar datos del reporte

### Requirement: Eventos de seguimiento académico sin PII y contrato acordado

`MS-BEC` SHALL publicar por Outbox `ReporteAcademicoEntregado`, `AlertaReporteAcademicoTardio`, `EvaluacionPermanenciaRegistrada` y `ConsecuenciaPermanenciaAplicada` con sobre `EventoIntegracion`, sin notas, identidad civil ni datos socioeconómicos. Los campos aditivos `postulanteEstudianteId` en reporte y consecuencia y `programaBecaId` en evaluación SHALL acordarse con `MS-PLT` y `MS-AUD` antes de declarar cerrado el contrato.

#### Scenario: Evento de reporte sin datos académicos ni personales

- **WHEN** se registra un reporte académico
- **THEN** el payload de `ReporteAcademicoEntregado` contiene solo identificadores, `fechaLimitePeriodo` y `entregaTardia`
- **AND** no contiene promedio, materias, nombre ni documento del estudiante

#### Scenario: Campos aditivos acordados con consumidores

- **GIVEN** que `MS-PLT` y `MS-AUD` aceptan los campos aditivos propuestos
- **WHEN** `MS-BEC` publica `ReporteAcademicoEntregado`, `EvaluacionPermanenciaRegistrada` o `ConsecuenciaPermanenciaAplicada`
- **THEN** el payload incluye `postulanteEstudianteId` o `programaBecaId` según el evento
- **AND** el sobre conserva el mismo `eventId` del hecho de dominio para deduplicación

#### Scenario: Reentrega del mismo hecho por Outbox

- **GIVEN** un evento de seguimiento ya publicado con un `eventId`
- **WHEN** el Outbox lo reentrega por una caída del broker
- **THEN** el sobre mantiene el mismo `eventId` y `correlationId`
- **AND** el consumidor puede confirmar la reentrega sin duplicar efectos
