# Plazos y notificaciones Specification

## Purpose

Definir los hitos de comunicación y los plazos vigilados que `MS-BEC` publica para `MS-PLT` en sus aportes a RF-29 y RF-30, incluyendo apertura y cierre idempotentes y ausencia de datos sensibles.

## ADDED Requirements

### Requirement: Hitos comunicables con acción esperada y correlación

`MS-BEC` SHALL publicar los hitos comunicables de oferta, compromiso, pago, ciclo de vida, reporte académico, renovación y pausa mediante `EventoIntegracion` con `eventId`, `correlationId` y `accionEsperada` de un catálogo controlado. El texto, plantilla, canal, destinatario e idempotencia del aviso SHALL pertenecer a `MS-PLT`. Los hitos no SHALL incluir correo, cuenta bancaria, motivo libre ni texto de plantilla.

#### Scenario: Hito con acción esperada permitida

- **WHEN** `MS-BEC` publica un hito de oferta, pago, suspensión, renovación o pausa
- **THEN** el sobre incluye `eventId`, `correlationId` y un valor `accionEsperada` del catálogo acordado
- **AND** el payload no contiene datos personales sensibles ni texto libre de motivo

#### Scenario: Pausa aprobada y suspensión asociada

- **GIVEN** una pausa aprobada que también genera la suspensión de la beca
- **WHEN** `MS-BEC` encola `PausaBecaAprobada` y `DesembolsosBecaSuspendidos`
- **THEN** ambos eventos comparten `correlationId` pero conservan sus propios `eventId`
- **AND** solo `PausaBecaAprobada` lleva `fechaRevisionObligatoria` y el evento de suspensión no abre un plazo duplicado

### Requirement: Apertura de plazos vigilados con fechas oficiales

`MS-BEC` SHALL publicar el hito de activación para el plazo del reporte académico y la apertura de plazos vigilados de ventana de renovación y fechas de revisión de suspensiones o pausas con claves lógicas estables por tipo y referencia. Las fechas de reporte y renovación SHALL provenir de las fuentes oficiales de `MS-PRG`; una fecha ausente o no confirmada SHALL impedir la apertura del plazo y no generar una fecha inventada.

#### Scenario: Apertura del plazo de reporte académico

- **GIVEN** un calendario académico oficial con `fechaLimiteReporteAcademico` para el programa y periodo
- **WHEN** corresponde vigilar el plazo del reporte de una beca
- **THEN** `MS-BEC` publica la activación en `HechoHistorialBecario` con beca, programa, periodo y postulante. MS-PLT resuelve al destinatario y consulta la fecha oficial en MS-PRG para abrir `ENTREGA_REPORTE_ACADEMICO`
- **AND** la clave lógica es estable para esa beca y tipo de plazo

#### Scenario: Apertura del plazo de ventana de renovación

- **GIVEN** una ventana oficial activa con `ventanaRenovacionFin`
- **WHEN** se publica el plazo de renovación de una beca
- **THEN** el plazo identifica la beca, el periodo solicitado y la fecha de vencimiento oficial
- **AND** no se usa el código textual del periodo inventado localmente

#### Scenario: Fecha oficial ausente

- **GIVEN** que no se puede obtener la fecha límite oficial de reporte o renovación
- **WHEN** se intenta abrir el plazo vigilado
- **THEN** `MS-BEC` no publica ningún plazo
- **AND** falla cerrado sin fecha sustituta

### Requirement: Plazos de revisión de suspensión y pausa sin duplicados

Una suspensión directa con `fechaRevisionProgramada` SHALL abrir un plazo de revisión identificado por `suspensionId`. Una suspensión indefinida o causada por pausa no SHALL inventar plazo propio de suspensión. La aprobación de pausa SHALL abrir el plazo con `pausaId` y `fechaRevisionObligatoria`; el evento de suspensión asociado SHALL llevar la fecha de revisión en `null` para evitar duplicidad.

#### Scenario: Suspensión directa con fecha de revisión

- **GIVEN** una suspensión manual con `fechaRevisionProgramada`
- **WHEN** `MS-BEC` publica los eventos de suspensión
- **THEN** el plazo de revisión se abre con referencia `suspensionId` y esa fecha
- **AND** el cierre se vincula a `DesembolsosBecaReanudados` con el mismo `suspensionId`

#### Scenario: Suspensión indefinida

- **GIVEN** una suspensión con `esIndefinida = true` y sin fecha de revisión
- **WHEN** `MS-BEC` publica `DesembolsosBecaSuspendidos`
- **THEN** el payload lleva `fechaRevisionProgramada = null`
- **AND** no se abre ningún plazo de revisión inventado

#### Scenario: Pausa aprobada con revisión obligatoria

- **GIVEN** una pausa aprobada con `fechaRevisionObligatoria`
- **WHEN** se publican los eventos de pausa y suspensión asociados
- **THEN** solo `PausaBecaAprobada` abre el plazo con referencia `pausaId`
- **AND** `BecaReactivadaTrasPausa` permite cerrar ese mismo plazo con `pausaId`

### Requirement: Cierre idempotente de plazos vigilados

`MS-BEC` SHALL publicar el cierre de un plazo cuando ocurra el hecho que lo cumple o lo cancela: entrega de reporte académico, solicitud de renovación, conclusión de la beca, reanudación de suspensión o reactivación de pausa. El cierre SHALL usar la misma clave lógica del plazo abierto, ser idempotente y no permitir recordatorios posteriores por duplicados o reintentos.

#### Scenario: Reporte entregado cierra su plazo

- **GIVEN** un plazo de reporte académico abierto para una beca y periodo
- **WHEN** se registra el reporte académico correspondiente
- **THEN** `MS-BEC` publica el cierre del plazo con estado `CUMPLIDO`
- **AND** un reintento del mismo cierre no genera un segundo cierre ni recordatorios nuevos

#### Scenario: Renovación solicitada cumple el plazo de ventana

- **GIVEN** un plazo de ventana de renovación abierto para una beca y periodo solicitado
- **WHEN** se registra la solicitud de renovación
- **THEN** `MS-BEC` publica el cierre `CUMPLIDO` asociado a la misma clave lógica
- **AND** la conclusión por vencimiento no abre un plazo duplicado

#### Scenario: Reanudación o reactivación cierra el plazo de revisión

- **GIVEN** un plazo de revisión abierto por suspensión directa o por pausa
- **WHEN** se reanuda la beca o se reactiva la pausa con la misma referencia
- **THEN** `MS-BEC` publica el cierre correspondiente con la misma clave lógica
- **AND** un cierre repetido no duplica efectos en `MS-PLT`

### Requirement: Contrato de plazos y resolución del destinatario en MS-PLT

`MS-BEC` SHALL publicar apertura y cierre de plazos mediante el contrato que `MS-PLT` acepte, sea un evento consolidado de plazo o la correspondencia explícita con los hitos existentes. `MS-BEC` SHALL enviar `postulanteEstudianteId`, `becaId`, `programaBecaId` y periodo, sin asumir que equivale a `usuarioDestinatarioId`; `MS-PLT` SHALL resolver el usuario destinatario autorizado y respetar la unicidad por tipo de plazo, referencia y días de anticipación.

#### Scenario: Contrato de plazo acordado con MS-PLT

- **GIVEN** el contrato de apertura y cierre de plazos aceptado por `MS-PLT`
- **WHEN** `MS-BEC` publica un plazo
- **THEN** el payload contiene los identificadores y la fecha de vencimiento requeridos por el contrato
- **AND** no incluye un `usuarioDestinatarioId` calculado localmente por `MS-BEC`

#### Scenario: Destinatario resuelto por MS-PLT

- **GIVEN** un evento de plazo con `postulanteEstudianteId`
- **WHEN** `MS-PLT` procesa el plazo
- **THEN** resuelve el usuario destinatario autorizado mediante su propio contrato de identidad
- **AND** no requiere que `MS-BEC` conozca el identificador de usuario destinatario

#### Scenario: Reentrega con el mismo eventId

- **GIVEN** un evento de plazo ya procesado por `MS-PLT` con un `eventId`
- **WHEN** el mismo sobre se reentrega
- **THEN** `MS-PLT` lo confirma sin crear otro plazo ni otro correo
- **AND** el evento repetido no genera recordatorios duplicados

### Requirement: Idempotencia verificada de extremo a extremo en consumidores

La idempotencia de historial, notificación y plazos SHALL verificarse con los consumidores reales además de las pruebas locales: un duplicado por `eventId` no SHALL generar dos correos, dos plazos ni dos filas de auditoría. Las pruebas de `MS-BEC` con WireMock o dobles no SHALL declarar aceptado el contrato de `MS-PLT` o `MS-AUD`.

#### Scenario: Duplicado de notificación no duplica correo ni plazo

- **GIVEN** un mensaje de notificación o plazo procesado por `MS-PLT`
- **WHEN** se reenvía el mismo `eventId`
- **THEN** `MS-PLT` no genera un segundo correo ni un segundo plazo
- **AND** no envía el mensaje a una cola de error por el duplicado

#### Scenario: Duplicado de auditoría no duplica fila

- **GIVEN** un mensaje de auditoría procesado por `MS-AUD`
- **WHEN** se reenvía el mismo `eventId`
- **THEN** `MS-AUD` confirma el mensaje sin insertar otra fila de auditoría ni de historial
- **AND** las colas de error permanecen sin mensajes nuevos

#### Scenario: Acuse de reporte con identidad de usuario diferente

- **GIVEN** un titular cuyo identificador de postulante difiere del de usuario
- **WHEN** MS-PLT consume `ReporteAcademicoEntregado` y recibe una reentrega con el mismo `eventId`
- **THEN** resuelve al usuario mediante Keycloak y genera un único acuse para esa cuenta
- **AND** cierra los plazos de la beca y periodo correspondientes sin enviar recordatorios posteriores

#### Scenario: Reporte sin cuenta resoluble

- **GIVEN** un reporte sin usuario resuelto ni destinatario válido en los plazos correspondientes
- **WHEN** MS-PLT procesa la entrega
- **THEN** conserva el cierre y la deduplicación, registra una advertencia y no usa el identificador de postulante como cuenta
