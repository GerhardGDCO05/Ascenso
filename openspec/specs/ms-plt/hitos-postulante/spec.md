# ms-plt/hitos-postulante Specification

## Purpose

Avisar automáticamente al postulante y al becario de cada hito de su proceso y recordarle sus plazos antes de que venzan, por correo y bandeja interna, con la acción esperada y sin exponer datos sensibles (RF-29, HU-29A, y RF-30, HU-30A).

## Requirements

### Requirement: Notificación de hitos al postulante y becario

Cuando ocurra un hito del proceso del postulante o becario (postulación, documentos, elegibilidad, oferta, estados de la beca, desembolsos y compromisos), el sistema SHALL generar una `Notificacion` para su usuario por correo y bandeja interna, con título, mensaje, acción esperada y enlace a la sección del portal.

#### Scenario: Postulación recibida

- **GIVEN** un postulante con usuario activo en el proveedor de identidad
- **WHEN** el sistema recibe el evento de postulación recibida
- **THEN** el postulante recibe una notificación con el código de su postulación, la acción esperada y el enlace a su postulación
- **AND** la notificación aparece en su bandeja interna y se envía por correo

#### Scenario: Evento repetido

- **GIVEN** un evento de hito ya procesado
- **WHEN** el mismo evento se entrega nuevamente
- **THEN** no se crea una notificación duplicada ni se reenvía el correo

#### Scenario: Usuario no resuelto o correo caído

- **GIVEN** un postulante cuyo usuario no puede resolverse o un servidor de correo no disponible
- **WHEN** se procesa el hito
- **THEN** la notificación se registra de todas formas y queda marcada como fallida en el canal de correo, sin bloquear el proceso

#### Scenario: Titular aún no conocido

- **GIVEN** un evento de desembolso u oferta cuya beca o postulación aún no tiene titular conocido
- **WHEN** se procesa el evento
- **THEN** el sistema pide reintento al bus sin crear la notificación hasta conocer al titular

#### Scenario: Datos sensibles

- **WHEN** se notifica un desembolso o una decisión
- **THEN** el mensaje no incluye montos, cuentas ni datos personales del postulante

### Requirement: Plazos vigilados del postulante y becario

El sistema SHALL registrar un plazo vigilado al abrirse cada plazo del postulante o becario (subsanación documental, aceptación de oferta, entrega de reporte académico y solicitud de renovación) y SHALL marcarlo cumplido cuando el hecho ocurra o la beca termine.

#### Scenario: Documento observado

- **WHEN** se observa un documento de la postulación con fecha límite de corrección
- **THEN** se registra un plazo de subsanación con esa fecha en hora de Caracas

#### Scenario: Beca activada

- **GIVEN** un calendario académico con fecha límite de reporte y una ventana de renovación configurados en el programa
- **WHEN** la beca pasa a activa
- **THEN** se registran los plazos de entrega de reporte académico y de solicitud de renovación con esas fechas

#### Scenario: Plazo cumplido

- **WHEN** el documento se subsana, la oferta se responde, el reporte se entrega o la renovación se solicita
- **THEN** el plazo correspondiente queda cumplido y no recibe más recordatorios

#### Scenario: Beca revocada o concluida

- **WHEN** la beca se revoca o concluye
- **THEN** todos sus plazos pendientes quedan cerrados

### Requirement: Recordatorios configurables de plazos del postulante y becario

El sistema SHALL enviar recordatorios preventivos de los plazos pendientes en los días de anticipación configurados por programa y tipo de plazo (7 y 2 días por defecto), una sola vez por plazo, destinatario y día de anticipación. El Coordinador de programa SHALL poder consultar y cambiar esos días y activar o desactivar los recordatorios por tipo de plazo, con segundo factor.

#### Scenario: Recordatorio por defecto

- **GIVEN** un plazo pendiente que vence en 7 días y un programa sin configuración propia
- **WHEN** corre el barrido de recordatorios
- **THEN** el destinatario recibe un recordatorio con la fecha límite y la acción esperada

#### Scenario: Recordatorio ya enviado

- **GIVEN** un recordatorio ya enviado para el mismo plazo, destinatario y día de anticipación
- **WHEN** corre de nuevo el barrido
- **THEN** no se envía otra vez

#### Scenario: Recordatorios desactivados

- **GIVEN** un programa con los recordatorios de un tipo de plazo desactivados
- **WHEN** corre el barrido
- **THEN** no se envían recordatorios de ese tipo para el programa

#### Scenario: Tipo de plazo inexistente

- **WHEN** la coordinación consulta o configura un tipo de plazo que no existe
- **THEN** el sistema responde 404 con el código `TIPO_PLAZO_NO_ENCONTRADO`

### Requirement: Revisión de suspensión temporal

MS-PLT SHALL vigilar la fecha de revisión comunicada por MS-BEC y enviar recordatorios configurables al titular mientras el plazo esté pendiente.

#### Scenario: Suspensión con revisión programada

- **WHEN** llega `DesembolsosBecaSuspendidos` con fecha vigente
- **THEN** se abre un único plazo por `suspensionId` para el usuario de identidad del titular
- **AND** solo se genera un recordatorio por anticipación configurada aunque se repita el trabajo

#### Scenario: Reanudación y eventos fuera de orden

- **WHEN** llega `DesembolsosBecaReanudados`
- **THEN** se cierra la revisión de esa suspensión y no se envían más recordatorios
- **AND** una apertura tardía no vuelve a habilitar el plazo

#### Scenario: Revisión sin fecha

- **WHEN** la suspensión es indefinida o corresponde a una pausa con plazo propio
- **THEN** no se registra una fecha ni se genera recordatorio de revisión de suspensión

### Requirement: Revisión de pausa por identificador de pausa

MS-PLT SHALL gestionar la revisión de pausa con la configuración de recordatorios de suspensión y referencia `pausaId`. El expediente de la beca aporta el programa, el periodo y la identidad del postulante para resolver al usuario.

#### Scenario: Alta de revisión

- **WHEN** llega `PausaBecaAprobada` con fecha obligatoria y su suspensión técnica sin fecha
- **THEN** se abre un único plazo por pausa y se envía como máximo un recordatorio por anticipación y usuario
- **AND** la reanudación de la suspensión técnica no cierra la revisión de la pausa

#### Scenario: Cierre definitivo de la revisión

- **WHEN** llega `BecaReactivadaTrasPausa`
- **THEN** la revisión de la pausa queda cerrada incluso si la aprobación llega tarde
- **AND** las reentregas no generan nuevos plazos ni recordatorios
