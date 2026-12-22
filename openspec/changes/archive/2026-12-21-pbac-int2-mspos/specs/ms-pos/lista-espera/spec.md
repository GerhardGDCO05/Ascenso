## MODIFIED Requirements

### Requirement: Promoción manual asistida por el coordinador con verificación fail-closed en MS-PRG y orden FIFO estricto

Únicamente un usuario autenticado con el permiso PBAC `evaluaciones:consolidar` SHALL promover manualmente a un candidato (`ELEGIBLE_POR_VACANTE → PROMOVIDA` o `EN_ESPERA → PROMOVIDA`) respetando estricto orden FIFO por `posicionOrden` y verificando en tiempo real (*fail-closed*) en `MS-PRG` cupos efectivos `>= 1` y presupuesto efectivo `>= montoEstimadoBeca`, registrando `promovidoPorUsuarioId` del token, `fechaPromocion` UTC y `motivoPromocion` opcional (máx. 500 chars).

#### Scenario: Promoción manual exitosa del siguiente candidato en cola con cupo y presupuesto reales en MS-PRG

- **GIVEN** una convocatoria donde el candidato de `posicionOrden = 1` está en `ELEGIBLE_POR_VACANTE` con `montoEstimadoBeca = 1500.00`, y `MS-PRG` responde en tiempo real `cuposDisponiblesEfectivos = 1` y `presupuestoDisponibleEfectivo = 2000.00`
- **WHEN** un usuario autenticado con permiso `evaluaciones:consolidar` confirma la promoción manual (por `entradaListaEsperaId` o mediante promoción del siguiente candidato) con un `motivoPromocion` válido opcional
- **THEN** el sistema responde `200 OK` con la entrada en estado `PROMOVIDA`, `promovidoPorUsuarioId` del token, `fechaPromocion` UTC del servidor, `version` incrementada y `habilitadaParaAdjudicacion = true`
- **AND** una consulta posterior a `GET /internal/v1/postulaciones/{postulacionId}/adjudicable` responde `200 OK` con `adjudicable = true`.

#### Scenario: Rechazo por intento de saltar a un candidato anterior todavía pendiente en cola (orden FIFO)

- **GIVEN** una convocatoria donde la entrada de `posicionOrden = 1` sigue en `EN_ESPERA` o `ELEGIBLE_POR_VACANTE` y la entrada de `posicionOrden = 2` está pendiente
- **WHEN** un usuario con permiso `evaluaciones:consolidar` intenta promover directamente la entrada de `posicionOrden = 2`
- **THEN** el sistema responde `409 Conflict` con `codigo = ORDEN_LISTA_ESPERA_VIOLADO` y no modifica ninguna entrada.

#### Scenario: Rechazo cuando MS-PRG reporta sin cupo disponible o presupuesto insuficiente

- **GIVEN** una convocatoria cuyo siguiente candidato en cola tiene `montoEstimadoBeca = 2000.00`
- **WHEN** un usuario con permiso `evaluaciones:consolidar` solicita su promoción y `MS-PRG` reporta `cuposDisponiblesEfectivos = 0`, o bien `cuposDisponiblesEfectivos >= 1` con `presupuestoDisponibleEfectivo = 1500.00` (`< 2000.00`)
- **THEN** el sistema responde respectivamente `409 Conflict` (`codigo = SIN_CUPO_DISPONIBLE_PROMOCION`) o `422 Unprocessable Entity` (`codigo = PRESUPUESTO_INSUFICIENTE_PROMOCION`)
- **AND** mantiene la entrada sin cambios en su estado anterior.

#### Scenario: Falla cerrada ante indisponibilidad o ausencia de convocatoria/programa en MS-PRG

- **GIVEN** una solicitud de promoción manual válida en orden FIFO
- **WHEN** la consulta a `MS-PRG` falla por timeout, error de red, respuesta inválida o retorna `404` para la convocatoria o el programa
- **THEN** el sistema responde `503 Service Unavailable` (`codigo = DEPENDENCIA_NO_DISPONIBLE`) o `404 Not Found` (`CONVOCATORIA_NO_ENCONTRADA` / `PROGRAMA_NO_ENCONTRADO`), respectivamente, sin promover al candidato.

#### Scenario: Rechazo por entrada inexistente, ya promovida o motivo de promoción demasiado largo

- **GIVEN** un `entradaListaEsperaId` inexistente en la convocatoria, o una entrada ya en estado `PROMOVIDA`, o un `motivoPromocion` superior a 500 caracteres
- **WHEN** un usuario con permiso `evaluaciones:consolidar` invoca la promoción manual
- **THEN** el sistema responde respectivamente `404 Not Found` (`ENTRADA_LISTA_ESPERA_NO_ENCONTRADA`), `409 Conflict` (`ENTRADA_LISTA_ESPERA_YA_PROMOVIDA`) o `400 Bad Request` (`ValidationProblemDetails` en API) / `422 MOTIVO_PROMOCION_INVALIDO` en dominio.

---

### Requirement: Autorización por rol y token interno sobre la lista de espera

El sistema `MS-POS` SHALL exigir autorización PBAC estricta en el claim `permissions` (usuario autenticado) para todos los endpoints públicos de `api/v1/lista-espera`: `evaluaciones:leer_resultados` (política `ConsultaListaEspera`) para `GET /api/v1/lista-espera/convocatorias/{convocatoriaId}` y `GET /api/v1/lista-espera/convocatorias/{convocatoriaId}/siguiente`, y `evaluaciones:consolidar` (política `GestionListaEspera`) para `POST .../vacantes-liberadas`, `POST .../entradas/{entradaListaEsperaId}/promover` y `POST .../promover-siguiente`. Para el endpoint interno `POST /internal/v1/lista-espera/convocatorias/{convocatoriaId}/vacantes-liberadas` (`RegistroVacanteListaEsperaInterna`), SHALL preservar sin cambios la autorización existente (`COORDINADOR_PROGRAMA` o token de servicio interno `postulaciones.internal.write` / `postulaciones:escribir`). Todo usuario autenticado sin el permiso requerido (incluidos roles legados sin claim `permissions`) SHALL recibir `403 Forbidden` con `codigo = PERMISO_DENEGADO` en `ProblemDetails` referenciando `"la lista de espera de postulaciones"`; sin token SHALL responder `401 Unauthorized`.

#### Scenario: Dirección consulta lista de espera en solo lectura y es denegada en mutaciones

- **GIVEN** un usuario autenticado con permiso `evaluaciones:leer_resultados` y sin `evaluaciones:consolidar` (por ejemplo `AUDITOR_INTERNO`, un rol personalizado de lectura o `DIRECCION` sin `evaluaciones:consolidar`)
- **WHEN** consulta la lista de espera o el siguiente candidato de una convocatoria
- **THEN** el sistema autoriza la consulta
- **AND** cuando intenta registrar una vacante liberada o promover a un candidato por API pública sin `evaluaciones:consolidar`, el sistema responde `403 Forbidden` con `codigo = PERMISO_DENEGADO` en `ProblemDetails`
- **AND** si el usuario de `DIRECCION` (o un rol personalizado) porta `evaluaciones:consolidar` (asignación oficial en `MS-PLT`/Keycloak), las mutaciones públicas son autorizadas por PBAC estricto sin depender del nombre de rol.

#### Scenario: Miembro de comité y administrador financiero denegados en todos los endpoints de lista de espera

- **GIVEN** un usuario autenticado con rol `MIEMBRO_COMITE` o `ADMIN_FINANCIERO` sin los permisos `evaluaciones:leer_resultados` ni `evaluaciones:consolidar`
- **WHEN** invoca cualquier endpoint de lectura o escritura de lista de espera (público o interno)
- **THEN** el sistema responde `403 Forbidden` con `codigo = PERMISO_DENEGADO` en `ProblemDetails`.

#### Scenario: Acceso con rol personalizado portando evaluaciones:leer_resultados o evaluaciones:consolidar (OCP)

- **GIVEN** un usuario autenticado con un rol personalizado cuyo claim `permissions` incluye `evaluaciones:leer_resultados` para lecturas o `evaluaciones:consolidar` para `POST .../vacantes-liberadas`, `POST .../entradas/{entradaId}/promover` y `POST .../promover-siguiente`
- **WHEN** invoca los endpoints públicos correspondientes de `api/v1/lista-espera`
- **THEN** el sistema autoriza la operación sin depender del nombre de rol.

#### Scenario: Roles legados sin claim permissions denegados en endpoints públicos

- **GIVEN** un usuario autenticado con rol `COORDINADOR_PROGRAMA` o `DIRECCION` sin el claim `permissions` requerido
- **WHEN** invoca cualquier endpoint público de lectura o escritura de `api/v1/lista-espera`
- **THEN** el sistema responde `403 Forbidden` con `codigo = PERMISO_DENEGADO` en `ProblemDetails`.

#### Scenario: Token de servicio interno autorizado exclusivamente en el registro interno de vacante liberada

- **GIVEN** un token JWT de servicio con scope `postulaciones.internal.write` (o permiso `postulaciones:escribir`)
- **WHEN** invoca el endpoint interno de registro de vacante liberada
- **THEN** el sistema autoriza la operación
- **AND** si ese mismo token intenta invocar la promoción manual o las consultas públicas sin el permiso PBAC público requerido, o si un token solo con `postulaciones.internal.read` invoca el registro interno de vacante, recibe `403 Forbidden` con `codigo = PERMISO_DENEGADO`.

#### Scenario: Solicitud sin autenticación en endpoints de lista de espera

- **GIVEN** una solicitud sin token JWT válido
- **WHEN** invoca cualquier endpoint público o interno de lista de espera
- **THEN** el sistema responde `401 Unauthorized`.
