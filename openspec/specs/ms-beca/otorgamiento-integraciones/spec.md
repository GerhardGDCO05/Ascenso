# ms-beca/otorgamiento-integraciones Specification

## Purpose

Especificar las integraciones necesarias para cerrar el otorgamiento y la respuesta formal de ofertas de beca (`RF-15` y `RF-16`) en `MS-BEC`: aprovisionamiento de permisos M2M en Keycloak hacia `MS-PRG`, desacoplamiento de la aceptación respecto al plan de desembolsos de `RF-19`, publicación de eventos `DecisionAuditable` y `HechoReportable` hacia `MS-AUD` vía Outbox, y manejo explícito de reservas expiradas (`409 TRANSICION_ESTADO_RESERVA_INVALIDA`) al confirmar con `MS-PRG`.

## Requirements

### Requirement: Aprovisionamiento de permisos M2M de MS-BEC para consumir MS-PRG en Keycloak

El realm compartido `deploy/keycloak/ascenso-realm.json` SHALL incluir la cuenta de servicio `service-account-ms-bec-internal` con `programas:leer` y `programas:asignar_cupos` en `ascenso-permissions`, preservando los `defaultClientScopes` vigentes de `ms-bec-internal` y manteniendo sincronizado el fixture derivado en `ms-becas` vía `scripts/generar-realm-local.py`.

#### Scenario: Token de servicio de ms-bec-internal autorizado para MS-PRG y MS-POS

- **GIVEN** el realm compartido `deploy/keycloak/ascenso-realm.json` y el fixture local derivado para `MS-BEC`
- **WHEN** `ms-bec-internal` obtiene un token mediante `client_credentials`
- **THEN** el claim `permissions` incluye `"programas:leer"` y `"programas:asignar_cupos"` para consumir `/internal/v1/programas/{id}/condiciones` y `/reservas/{confirmar|activar|liberar}` en `MS-PRG`
- **AND** el token conserva los scopes `becas.internal.read`, `postulaciones.internal.read` y `postulaciones.internal.write`
- **AND** `python scripts/generar-realm-local.py --check` finaliza con código de salida `0`.

### Requirement: Aceptación de oferta desacoplada del plan oficial de desembolsos de RF-19

Al aceptar una oferta vigente (`RF-16`), `MS-BEC` SHALL consultar `IPlanDesembolsoPrograma`: si devuelve un plan válido, SHALL crear el `CalendarioDesembolso` en la misma transacción; si devuelve `null` (contrato de `RF-19` no disponible), SHALL activar la reserva en `MS-PRG`, pasar la oferta a `ACEPTADA` y la beca a `ACTIVA`, cancelar el job de expiración y encolar los eventos sin exigir calendario.

#### Scenario: Aceptación exitosa cuando el plan oficial de desembolsos no está disponible (RF-19 pendiente)

- **GIVEN** una oferta en estado `PENDIENTE_RESPUESTA` dentro del plazo de vigencia, un postulante propietario sin doble beneficio, `MS-PRG` respondiendo `200 OK` a `/reservas/{reservaId}/activar` e `IPlanDesembolsoPrograma` retornando `null`
- **WHEN** el postulante invoca `POST /api/v1/becas/ofertas/{ofertaId}/aceptar`
- **THEN** el sistema responde `200 OK`, la oferta pasa a `ACEPTADA`, la beca pasa a `ACTIVA`, la reserva en `MS-PRG` queda `ACTIVADA`, se cancela el job de expiración en Hangfire y no se crea un calendario ficticio
- **AND** un reintento posterior tras caída parcial reconoce la beca ya `ACTIVA` sin exigir calendario confirmado cuando la intención original no contenía plan.

#### Scenario: Aceptación exitosa cuando el plan oficial de desembolsos sí está disponible

- **GIVEN** una oferta en estado `PENDIENTE_RESPUESTA` dentro del plazo y `IPlanDesembolsoPrograma` devolviendo un `PlanDesembolsoPrograma` válido para la beca y el periodo
- **WHEN** el postulante acepta la oferta
- **THEN** el sistema valida el plan, activa la reserva en `MS-PRG`, transiciona la oferta a `ACEPTADA` y la beca a `ACTIVA`, y persiste el `CalendarioDesembolso` junto con los eventos `DesembolsoProgramado` en la misma transacción local.

### Requirement: Publicación de DecisionAuditable hacia MS-AUD en el ciclo de otorgamiento

`MS-BEC` SHALL publicar `EventoIntegracion<DecisionAuditable>` (namespace `Ascenso.Contratos.Auditoria`) al exchange `Ascenso.Auditoria:DecisionAuditable` vía Outbox en cada emisión (`OTORGAMIENTO`), aceptación (`ACTIVACION`) y cierre por rechazo, anulación o expiración (`CIERRE_OFERTA`, según `DEC-03`), con todos sus campos obligatorios y sin alterar `HechoHistorialBecario`.

#### Scenario: Emisión de oferta publica DecisionAuditable con tipoAccion OTORGAMIENTO

- **GIVEN** una postulación adjudicable cuya emisión de oferta se confirma exitosamente en `FinalizadorEmisionOferta`
- **WHEN** se persiste la beca `OTORGADA` y la oferta `PENDIENTE_RESPUESTA` en la transacción local
- **THEN** el Outbox encola `EventoIntegracion<DecisionAuditable>` hacia `Ascenso.Auditoria:DecisionAuditable` con `producer = "ms-bec"`, `tipoAccion = "OTORGAMIENTO"`, `entidadAfectada = "OfertaBeca"`, `idEntidadAfectada = ofertaId`, `estadoNuevo = "OTORGADA"`, `becaId`, `programaBecaId`, `postulanteEstudianteId` y `operacionCriticaConOtp = false`
- **AND** se conserva intacta la publicación de `OfertaBecaEmitida` y `HechoHistorialBecario`.

#### Scenario: Aceptación de oferta publica DecisionAuditable con tipoAccion ACTIVACION

- **GIVEN** una oferta aceptada exitosamente por el postulante propietario
- **WHEN** se confirma la transición `OTORGADA → ACTIVA` en la transacción local
- **THEN** el Outbox encola `EventoIntegracion<DecisionAuditable>` con `tipoAccion = "ACTIVACION"`, `entidadAfectada = "Beca"`, `idEntidadAfectada = becaId`, `estadoAnterior = "OTORGADA"`, `estadoNuevo = "ACTIVA"`, `becaId`, `programaBecaId` y `postulanteEstudianteId`.

#### Scenario: Rechazo, anulación y expiración publican DecisionAuditable con tipoAccion CIERRE_OFERTA (DEC-03)

- **GIVEN** una oferta pendiente que es rechazada por el postulante, anulada por coordinación o expirada por el job de Hangfire
- **WHEN** se confirma el cierre local de la oferta y la beca (`OTORGADA → REVOCADA`)
- **THEN** el Outbox encola `EventoIntegracion<DecisionAuditable>` con `tipoAccion = "CIERRE_OFERTA"` (nunca `"REVOCACION"`, conforme a `DEC-03`), `estadoAnterior = "OTORGADA"`, `estadoNuevo = "REVOCADA"`, `motivoJustificado` no vacío y `rolAutor = "SISTEMA"` en el caso de expiración automática.

### Requirement: Publicación de HechoReportable BECA_ACTIVADA hacia MS-AUD al activar la beca

`MS-BEC` SHALL declarar `HechoReportable` en el namespace `Ascenso.Contratos.Auditoria` y configurar el exchange `Ascenso.Auditoria:HechoReportable` en MassTransit con Outbox transaccional. Al activarse una beca por aceptación de oferta (`RF-16`), SHALL encolar `EventoIntegracion<HechoReportable>` con `tipoHecho = "BECA_ACTIVADA"`, `programaBecaId`, `periodoAcademicoId`, `becaId` y `postulanteEstudianteId`, sin incluir PII ni montos socioeconómicos (`RN-AUD-02`).

#### Scenario: Activación de beca encola HechoReportable BECA_ACTIVADA

- **GIVEN** una oferta aceptada que transiciona la beca a estado `ACTIVA`
- **WHEN** se confirma la transacción local en `FinalizadorAceptacionOferta`
- **THEN** el Outbox encola `EventoIntegracion<HechoReportable>` hacia `Ascenso.Auditoria:HechoReportable` con `producer = "ms-bec"`, `tipoHecho = "BECA_ACTIVADA"`, `programaBecaId`, `periodoAcademicoId`, `becaId` y `postulanteEstudianteId`
- **AND** no incluye nombre, documento, correo ni ingreso familiar del estudiante.

### Requirement: Manejo explícito de reserva vencida al confirmar en MS-PRG

Cuando `MS-PRG` responda `409 Conflict` (`TRANSICION_ESTADO_RESERVA_INVALIDA`) al invocar `/reservas/{reservaId}/confirmar`, `MS-BEC` SHALL traducirlo a `ReservaPresupuestoRechazadaException` con estado `409` y código `TRANSICION_ESTADO_RESERVA_INVALIDA` en lugar de `503 DEPENDENCIA_NO_DISPONIBLE`, propagando el rechazo de negocio sin persistir la beca.

#### Scenario: Reserva expirada antes de confirmar responde 409 de negocio

- **GIVEN** una reserva creada en `MS-PRG` que expiró antes de ejecutarse `/confirmar` y provoca que `MS-PRG` responda `409 Conflict` con `codigo = "TRANSICION_ESTADO_RESERVA_INVALIDA"`
- **WHEN** `ProgramasClient.ConfirmarReservaAsync` procesa la respuesta
- **THEN** lanza `ReservaPresupuestoRechazadaException` con `Codigo = "TRANSICION_ESTADO_RESERVA_INVALIDA"` y `CodigoHttp = 409`
- **AND** la API devuelve `409 Conflict` con `ProblemDetails` y `codigo = "TRANSICION_ESTADO_RESERVA_INVALIDA"` sin persistir la beca ni ocultar el error como `503`.
