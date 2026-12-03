# ms-pos/convocatorias Specification

## Purpose

Definir el consumo del contrato interno de convocatorias de `MS-PRG` mediante Service Account Token (*fail-closed*) y las consultas públicas de solo lectura de convocatorias abiertas y detalle de convocatorias publicadas para usuarios autenticados en `MS-POS`.

## Requirements

### Requirement: Consulta pública de convocatorias abiertas

El sistema `MS-POS` SHALL exponer `GET /api/v1/convocatorias/abiertas` para usuarios autenticados, devolviendo únicamente las convocatorias obtenidas en tiempo real desde `MS-PRG` cuya ventana esté vigente según el reloj del servidor (`fechaApertura <= ahora <= fechaCierre`), incluyendo fechas, cupos, indicador de revisión previa, criterios de elegibilidad y documentos requeridos.

#### Scenario: Consulta exitosa de convocatorias abiertas

- **GIVEN** un usuario autenticado y convocatorias abiertas vigentes devueltas por `MS-PRG`
- **WHEN** envía `GET /api/v1/convocatorias/abiertas`
- **THEN** el sistema responde `200 OK` con el listado completo de convocatorias abiertas, sus criterios de elegibilidad y documentos requeridos.

#### Scenario: Exclusión síncrona de convocatorias fuera de ventana

- **GIVEN** un usuario autenticado y una convocatoria devuelta por `MS-PRG` cuya `fechaCierre` ya fue superada por el reloj del servidor
- **WHEN** envía `GET /api/v1/convocatorias/abiertas`
- **THEN** el sistema responde `200 OK` excluyendo las convocatorias fuera de su ventana vigente.

#### Scenario: Listado vacío cuando no hay convocatorias abiertas

- **GIVEN** un usuario autenticado y ninguna convocatoria abierta vigente
- **WHEN** envía `GET /api/v1/convocatorias/abiertas`
- **THEN** el sistema responde `200 OK` con un arreglo vacío `[]`.

#### Scenario: Rechazo sin autenticación válida

- **GIVEN** una solicitud sin token de acceso válido
- **WHEN** intenta consultar `GET /api/v1/convocatorias/abiertas`
- **THEN** el sistema responde `401 Unauthorized` y no consulta el servicio de programas.

### Requirement: Consulta pública del detalle de una convocatoria

El sistema `MS-POS` SHALL exponer `GET /api/v1/convocatorias/{convocatoriaId}` para usuarios autenticados, devolviendo el detalle de una convocatoria solo si se encuentra en estado `PUBLICADA` o `CERRADA`, e indicando si actualmente está abierta para recibir postulaciones.

#### Scenario: Consulta exitosa de una convocatoria publicada

- **GIVEN** un usuario autenticado y una convocatoria en estado `PUBLICADA` en `MS-PRG`
- **WHEN** envía `GET /api/v1/convocatorias/{convocatoriaId}`
- **THEN** el sistema responde `200 OK` con el detalle, los criterios de elegibilidad, los documentos requeridos y el indicador de apertura vigente.

#### Scenario: Consulta de una convocatoria cerrada

- **GIVEN** un usuario autenticado y una convocatoria en estado `CERRADA` en `MS-PRG`
- **WHEN** envía `GET /api/v1/convocatorias/{convocatoriaId}`
- **THEN** el sistema responde `200 OK` con estado `CERRADA` e indicador de apertura en `false`.

#### Scenario: Ocultamiento de convocatorias en borrador o canceladas

- **GIVEN** un usuario autenticado y una convocatoria en estado `BORRADOR` o `CANCELADA` en `MS-PRG`
- **WHEN** envía `GET /api/v1/convocatorias/{convocatoriaId}`
- **THEN** el sistema responde `404 Not Found` con `codigo = CONVOCATORIA_NO_ENCONTRADA`
- **AND** no expone datos internos del borrador ni de convocatorias canceladas.

#### Scenario: Convocatoria inexistente

- **GIVEN** un usuario autenticado y un identificador de convocatoria inexistente en `MS-PRG`
- **WHEN** envía `GET /api/v1/convocatorias/{convocatoriaId}`
- **THEN** el sistema responde `404 Not Found` con `codigo = CONVOCATORIA_NO_ENCONTRADA`.

### Requirement: Consumo fail-closed del contrato interno de convocatorias

El sistema `MS-POS` SHALL consumir `GET /internal/v1/convocatorias/abiertas` y `GET /internal/v1/convocatorias/{convocatoriaId}` de `MS-PRG` con política *fail-closed*, sin replicar tablas en PostgreSQL, respondiendo `503 Service Unavailable` con `codigo = DEPENDENCIA_NO_DISPONIBLE` ante timeouts, errores HTTP distintos de `404`, respuestas inválidas o falta de configuración.

#### Scenario: Falla cerrada ante indisponibilidad o error de MS-PRG

- **GIVEN** que `MS-PRG` responde `500`, `502`, `503`, `401`, `403`, JSON inválido o excede el tiempo de espera
- **WHEN** `MS-POS` consulta las convocatorias abiertas o el detalle de una convocatoria
- **THEN** el sistema responde `503 Service Unavailable` con `codigo = DEPENDENCIA_NO_DISPONIBLE`.

#### Scenario: Lectura interna completa de cualquier estado para casos de uso de MS-POS

- **GIVEN** un caso de uso interno de `MS-POS` que consulta una convocatoria por identificador
- **WHEN** `MS-PRG` responde `200 OK` con una convocatoria en cualquiera de los estados válidos (`BORRADOR`, `PUBLICADA`, `CERRADA`, `CANCELADA`)
- **THEN** el adaptador interno devuelve los datos completos con su estado normalizado para que cada caso de uso aplique su propia regla de negocio.

### Requirement: Autenticación con Service Account Token hacia MS-PRG

El sistema `MS-POS` SHALL soportar la adquisición y caché de un *Service Account Token* de Keycloak mediante *Client Credentials Grant* para autenticar las llamadas HTTP internas hacia `MS-PRG` cuando la configuración lo habilite, renovándolo antes de expirar e invalidándolo si `MS-PRG` responde `401 Unauthorized`.

#### Scenario: Adjunto y reutilización del Service Account Token en llamadas internas

- **GIVEN** la autenticación con Service Account Token habilitada en la configuración de `MS-POS`
- **WHEN** `MS-POS` realiza múltiples consultas consecutivas hacia `/internal/v1/convocatorias/*` dentro de la vigencia del token
- **THEN** obtiene el token una sola vez en Keycloak, adjunta `Authorization: Bearer <token>` en cada solicitud y reutiliza el token cacheado.

#### Scenario: Invalidación del token ante respuesta 401 de MS-PRG

- **GIVEN** un Service Account Token previamente cacheado que es rechazado con `401 Unauthorized` por `MS-PRG`
- **WHEN** falla la llamada interna
- **THEN** `MS-POS` invalida la caché del token y responde `503 Service Unavailable` (`DEPENDENCIA_NO_DISPONIBLE`), solicitando un nuevo token en la siguiente operación.

#### Scenario: Falla cerrada cuando Keycloak no emite el Service Account Token

- **GIVEN** la autenticación con Service Account Token habilitada y Keycloak inaccesible o con credenciales inválidas
- **WHEN** `MS-POS` intenta consultar convocatorias en `MS-PRG`
- **THEN** falla cerrado con `503 Service Unavailable` (`DEPENDENCIA_NO_DISPONIBLE`) sin exponer secretos en logs ni respuestas.
