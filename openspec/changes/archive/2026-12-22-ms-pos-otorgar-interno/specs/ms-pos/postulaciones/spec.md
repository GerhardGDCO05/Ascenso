# Spec Delta

## ADDED Requirements

### Requirement: Otorgamiento interno de postulación adjudicable

El sistema `MS-POS` SHALL exponer `POST /internal/v1/postulaciones/{postulacionId:guid}/otorgar` sin cuerpo JSON para transicionar una `Postulacion` adjudicable de `EN_EVALUACION` a `OTORGADA` (`RF-15`). SHALL exigir `Idempotency-Key` no vacío tras `Trim()` (máximo 128 caracteres), aceptar `X-Correlation-Id` opcional (o usar `postulacionId`), validar existencia (`404`), registrar historial y `PostulacionOtorgada` y responder `204 No Content`.

#### Scenario: Otorgamiento exitoso de postulación confirmada dentro de cupo con correlación explícita

- **GIVEN** una `Postulacion` existente en estado `EN_EVALUACION` cuyo resultado consolidado tiene ranking `CONFIRMADO` y clasificación `DENTRO_DE_CUPO`, y un llamador interno autorizado
- **WHEN** invoca `POST /internal/v1/postulaciones/{postulacionId}/otorgar` con `Idempotency-Key: otorgar-<ofertaId>` y un `X-Correlation-Id` con `Guid` válido no vacío
- **THEN** el sistema responde `204 No Content`, transiciona la postulación a `OTORGADA`, registra `HistorialEstadoPostulacion` (`EN_EVALUACION → OTORGADA`, `motivo = "Otorgamiento confirmado por MS-BEC [Idempotency-Key: otorgar-<ofertaId>]"`, `correlacionId = X-Correlation-Id`, actor resuelto y fecha UTC) y registra el evento puro de dominio `PostulacionOtorgada`.

#### Scenario: Otorgamiento exitoso de postulación promovida desde lista de espera sin X-Correlation-Id válido

- **GIVEN** una `Postulacion` existente en estado `EN_EVALUACION` cuyo resultado consolidado está en ranking `CONFIRMADO` con clasificación `LISTA_DE_ESPERA` y su `EntradaListaEspera` se encuentra promovida (`EstaPromovida == true`)
- **WHEN** un llamador interno autorizado invoca `POST /internal/v1/postulaciones/{postulacionId}/otorgar` con `Idempotency-Key` válida y sin `X-Correlation-Id` (o con un valor que no sea `Guid` válido)
- **THEN** el sistema responde `204 No Content`, transiciona la postulación a `OTORGADA` y persiste `HistorialEstadoPostulacion` utilizando `postulacionId` como `correlacionId`.

#### Scenario: Rechazo por encabezado Idempotency-Key ausente, vacío o mayor a 128 caracteres

- **GIVEN** un llamador interno autorizado y un `postulacionId` válido
- **WHEN** invoca `POST /internal/v1/postulaciones/{postulacionId}/otorgar` omitiendo `Idempotency-Key`, enviando solo espacios o enviando una clave con más de 128 caracteres tras `Trim()`
- **THEN** el sistema responde `400 Bad Request` con `ProblemDetails` de validación (`codigo = IDEMPOTENCY_KEY_REQUERIDA` cuando falta o está vacía, o código de validación cuando supera 128 caracteres) sin consultar ni modificar la postulación.

#### Scenario: Rechazo cuando la postulación no existe

- **GIVEN** un `postulacionId` que no corresponde a ninguna `Postulacion` registrada
- **WHEN** un llamador interno autorizado invoca `POST /internal/v1/postulaciones/{postulacionId}/otorgar` con una `Idempotency-Key` válida
- **THEN** el sistema responde `404 Not Found` con `ProblemDetails` y `codigo = POSTULACION_NO_ENCONTRADA`.

### Requirement: Idempotencia sin tabla adicional al otorgar una postulación

Cuando una `Postulacion` ya se encuentra en estado `OTORGADA`, `MS-POS` SHALL verificar en `HistorialEstadoPostulacion` si la transición hacia `OTORGADA` registra exactamente la misma `Idempotency-Key` mediante el formato determinista `Otorgamiento confirmado por MS-BEC [Idempotency-Key: <clave>]`. Si coincide, SHALL responder `204 No Content` sin mutar la entidad ni incrementar `Version`; si no coincide, SHALL responder `409 Conflict` con `codigo = POSTULACION_YA_OTORGADA`.

#### Scenario: Reintento idempotente con la misma Idempotency-Key sobre postulación ya otorgada

- **GIVEN** una `Postulacion` que ya transicionó a `OTORGADA` con `Idempotency-Key: otorgar-oferta-1` y versión `V`
- **WHEN** se reintenta `POST /internal/v1/postulaciones/{postulacionId}/otorgar` con la misma clave `otorgar-oferta-1`
- **THEN** el sistema responde `204 No Content` sin ejecutar escrituras en base de datos, conservando `Estado = OTORGADA`, la misma `Version = V` y un único registro de historial hacia `OTORGADA`.

#### Scenario: Rechazo con conflicto al intentar otorgar con distinta Idempotency-Key

- **GIVEN** una `Postulacion` que ya transicionó a `OTORGADA` con `Idempotency-Key: otorgar-oferta-1`
- **WHEN** se invoca `POST /internal/v1/postulaciones/{postulacionId}/otorgar` con una clave diferente `otorgar-oferta-2` (o con un prefijo/subcadena distinta)
- **THEN** el sistema responde `409 Conflict` con `ProblemDetails` y `codigo = POSTULACION_YA_OTORGADA`, sin alterar el agregado ni su historial.

### Requirement: Guardas de estado, adjudicabilidad y concurrencia optimista al otorgar

Si la `Postulacion` está en un estado distinto de `EN_EVALUACION` y `OTORGADA`, `MS-POS` SHALL responder `409 Conflict` (`TRANSICION_INVALIDA`). En `EN_EVALUACION`, SHALL aplicar la regla compartida de adjudicabilidad (`Confirmado && DentroDeCupo`, o `Confirmado && ListaDeEspera && EstaPromovida`) y rechazar con `422 Unprocessable Entity` (`POSTULACION_NO_OTORGABLE`) si no se cumple. Ante colisión de `Version` al persistir, SHALL responder `409 Conflict` (`CONFLICTO_CONCURRENCIA`).

#### Scenario: Rechazo por transición inválida desde un estado distinto de En Evaluación y Otorgada

- **GIVEN** una `Postulacion` en estado `RECIBIDA`, `EN_VERIFICACION`, `NO_ELEGIBLE`, `RECHAZADA` o `RETIRADA`
- **WHEN** un llamador interno autorizado solicita su otorgamiento con `Idempotency-Key` válida
- **THEN** el sistema responde `409 Conflict` con `ProblemDetails` y `codigo = TRANSICION_INVALIDA` sin alterar el estado de la postulación.

#### Scenario: Rechazo con 422 cuando la postulación en evaluación no es adjudicable

- **GIVEN** una `Postulacion` en estado `EN_EVALUACION` que carece de resultado consolidado, tiene ranking en estado `PROVISIONAL`, o está en `LISTA_DE_ESPERA` sin promoción (`EstaPromovida == false`)
- **WHEN** un llamador interno autorizado solicita su otorgamiento con `Idempotency-Key` válida
- **THEN** el sistema responde `422 Unprocessable Entity` con `ProblemDetails` y `codigo = POSTULACION_NO_OTORGABLE` sin transicionar la postulación ni guardar cambios.

#### Scenario: Conflicto de concurrencia optimista ante modificaciones simultáneas

- **GIVEN** una `Postulacion` adjudicable en estado `EN_EVALUACION` con versión `V` cargada simultáneamente por dos transacciones concurrentes
- **WHEN** la primera transacción confirma un cambio incrementando `Version` y la segunda intenta persistir el otorgamiento con la versión obsoleta `V`
- **THEN** el sistema detecta la colisión optimista y responde `409 Conflict` con `ProblemDetails` y `codigo = CONFLICTO_CONCURRENCIA`.

### Requirement: Autorización M2M y resolución del actor en el otorgamiento interno

El endpoint `POST /internal/v1/postulaciones/{postulacionId:guid}/otorgar` SHALL exigir autenticación JWT (`401`) y autorizar únicamente tokens con scope `postulaciones.internal.write` (`scope`/`scp`) o permiso `postulaciones:escribir` (`permissions`), devolviendo `403 Forbidden` (`PERMISO_DENEGADO`) en otro caso. Para auditoría SHALL usar el `UsuarioId` del token (si es un `Guid` válido no vacío) o `UsuarioSistema.Id`.

#### Scenario: Autorización M2M válida con scope postulaciones.internal.write o permiso postulaciones:escribir

- **GIVEN** una petición con token de servicio autenticado que incluye `scope`/`scp` `"postulaciones.internal.write"` (incluso sin claim `sub` GUID) o claim `permissions` `"postulaciones:escribir"`
- **WHEN** invoca `POST /internal/v1/postulaciones/{postulacionId}/otorgar` con una `Idempotency-Key` válida sobre una postulación adjudicable
- **THEN** la autorización se concede, la operación responde `204 No Content` y el actor registrado en `HistorialEstadoPostulacion` es el `UsuarioId` del token cuando existe un GUID válido no vacío o `UsuarioSistema.Id` en caso contrario.

#### Scenario: Rechazo 401 sin credenciales y 403 con scope o rol insuficiente

- **GIVEN** una petición sin token de autenticación, o una petición autenticada que solo posee `postulaciones.internal.read` o roles de usuario final (`POSTULANTE`, `COORDINADOR_PROGRAMA`) sin `postulaciones.internal.write` ni `postulaciones:escribir`
- **WHEN** invoca `POST /internal/v1/postulaciones/{postulacionId}/otorgar`
- **THEN** la petición anónima recibe `401 Unauthorized` y la petición sin permisos de escritura interna recibe `403 Forbidden` con `ProblemDetails` y `codigo = PERMISO_DENEGADO`.

### Requirement: Aprovisionamiento de clientScopes internos de MS-POS en Keycloak

El realm compartido de Keycloak `ascenso` SHALL declarar los `clientScopes` `postulaciones.internal.read` y `postulaciones.internal.write` con inclusión en el scope del token (`include.in.token.scope = "true"`) y asignarlos en `defaultClientScopes` del cliente de servicio `ms-bec-internal`, manteniendo sincronizado el fixture local derivado mediante el script de generación del repositorio.

#### Scenario: Scopes internos de MS-POS disponibles para ms-bec-internal en Keycloak

- **GIVEN** la definición compartida del realm `ascenso` y el fixture local derivado para desarrollo/E2E
- **WHEN** `ms-bec-internal` solicita un token `client_credentials` en Keycloak
- **THEN** ambos `clientScopes` (`postulaciones.internal.read` y `postulaciones.internal.write`) están declarados con `include.in.token.scope = "true"`, figuran en `defaultClientScopes` de `ms-bec-internal` y el fixture local derivado supera la verificación automatizada de sincronización.
