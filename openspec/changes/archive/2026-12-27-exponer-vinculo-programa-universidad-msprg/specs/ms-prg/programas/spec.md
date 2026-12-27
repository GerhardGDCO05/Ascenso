# Spec Delta

## ADDED Requirements

### Requirement: Contrato Interno de Consulta de Vínculo Programa–Universidad
El sistema `MS-PRG` SHALL exponer `GET /internal/v1/programas/{programaBecaId:guid}/universidades/{universidadAliadaId:guid}/vinculo` bajo S2S y PBAC `programas:leer`, respondiendo `200 OK` con `{ programaBecaId, universidadAliadaId, programaEstado, universidadActiva, tieneConvenioVigente, vinculadaAlPrograma, usuarioEnlaceId }`. MUST responder `400 SOLICITUD_INVALIDA` ante `Guid.Empty`, `404` diferenciado si falta programa o universidad, y `401`/`403 PERMISO_DENEGADO` sin autorización.

#### Scenario: Consulta exitosa de universidad activa con convenio vigente vinculada al programa
- **GIVEN** un `ProgramaBeca` en estado `ACTIVO` cuyos `CriteriosElegibilidad.UniversidadesElegiblesIds` incluyen a una `UniversidadAliada` en estado `ACTIVA` con al menos un `Convenio` en estado `VIGENTE` y `FechaFin >= fechaUtcServidor` y `UsuarioEnlaceId` asignado
- **WHEN** un cliente de servicio autenticado con permiso `programas:leer` consulta `GET /internal/v1/programas/{programaBecaId}/universidades/{universidadAliadaId}/vinculo`
- **THEN** el sistema responde `200 OK` con `programaEstado = "ACTIVO"`, `universidadActiva = true`, `tieneConvenioVigente = true`, `vinculadaAlPrograma = true` y el `usuarioEnlaceId` correspondiente.

#### Scenario: Respuesta 200 OK con el estado real del programa y banderas en falso ante universidad no vinculada, convenio vencido, universidad inactiva o programa no activo
- **GIVEN** un `ProgramaBeca` existente (en estado `BORRADOR`, `CONFIGURADO`, `ACTIVO`, `CERRADO` o `ARCHIVADO`) y una `UniversidadAliada` existente que puede no figurar en `UniversidadesElegiblesIds` (o el programa carecer de criterios configurados), estar en estado `INACTIVA` o tener todos sus convenios vencidos/suspendidos o con `FechaFin < fechaUtcServidor`
- **WHEN** un cliente con permiso `programas:leer` consulta `GET /internal/v1/programas/{programaBecaId}/universidades/{universidadAliadaId}/vinculo`
- **THEN** el sistema responde `200 OK` (sin devolver `404` por estado no activo del programa) exponiendo el código canónico real en `programaEstado` (`BORRADOR`, `CONFIGURADO`, `ACTIVO`, `CERRADO` o `ARCHIVADO`) y evaluando cada bandera en `false` según corresponda (`vinculadaAlPrograma`, `universidadActiva`, `tieneConvenioVigente`).

#### Scenario: Respuesta 404 diferenciada cuando no existe el programa o no existe la universidad aliada
- **GIVEN** una solicitud con identificadores `Guid` no vacíos donde `programaBecaId` no corresponde a ningún `ProgramaBeca` o donde el programa existe pero `universidadAliadaId` no corresponde a ninguna `UniversidadAliada`
- **WHEN** un cliente con permiso `programas:leer` consulta `GET /internal/v1/programas/{programaBecaId}/universidades/{universidadAliadaId}/vinculo`
- **THEN** el sistema responde `404 Not Found` con `ProblemDetails` y `codigo = "PROGRAMA_BECA_NO_ENCONTRADO"` si falta el programa, o `codigo = "UNIVERSIDAD_ALIADA_NO_ENCONTRADA"` si falta la universidad aliada.

#### Scenario: Rechazo 400, 401 y 403 por parámetros vacíos o autorización insuficiente
- **GIVEN** una solicitud hacia `GET /internal/v1/programas/{programaBecaId}/universidades/{universidadAliadaId}/vinculo`
- **WHEN** `programaBecaId` o `universidadAliadaId` es `Guid.Empty`, falta token autenticado o el token carece del permiso `programas:leer`
- **THEN** el sistema responde respectivamente `400 Bad Request` (`codigo = "SOLICITUD_INVALIDA"`), `401 Unauthorized` o `403 Forbidden` (`codigo = "PERMISO_DENEGADO"`).

### Requirement: Semántica UTC y Privacidad del Vínculo Programa–Universidad
El sistema `MS-PRG` SHALL calcular `tieneConvenioVigente` contra la fecha UTC del servidor (`DateOnly` de `DateTimeOffset.UtcNow`), evaluar `vinculadaAlPrograma` en fallo cerrado (`false` si `CriteriosElegibilidad` es nulo o `UniversidadesElegiblesIds` está vacía o no contiene la universidad), y MUST restringir la entrega de `usuarioEnlaceId` exclusivamente a la respuesta HTTP S2S sin registrarlo en logs ni exponerlo en eventos o APIs públicas.

#### Scenario: Evaluación determinista con fecha UTC del servidor en el límite de vigencia del convenio
- **GIVEN** una `UniversidadAliada` en estado `ACTIVA` cuyo único `Convenio` vigente tiene `FechaFin = 2026-12-31`
- **WHEN** se consulta el vínculo con fecha UTC del servidor `2026-12-31` y luego con fecha UTC del servidor `2027-01-01`
- **THEN** el sistema devuelve `tieneConvenioVigente = true` en `2026-12-31` y `tieneConvenioVigente = false` en `2027-01-01`, manteniendo `universidadActiva = true`.

#### Scenario: Evaluación en fallo cerrado cuando el programa no tiene criterios o no incluye la universidad
- **GIVEN** un `ProgramaBeca` en estado `BORRADOR` sin `CriteriosElegibilidad` configurados (o con `UniversidadesElegiblesIds` vacía o sin contener `universidadAliadaId`)
- **WHEN** se consulta el vínculo para esa `universidadAliadaId`
- **THEN** el sistema devuelve `200 OK` con `vinculadaAlPrograma = false`, sin interpretar listas vacías como acceso abierto ni habilitar vínculos indirectos por carreras fuera de `UniversidadesElegiblesIds`.

#### Scenario: Restricción de privacidad sobre usuarioEnlaceId en la consulta interna
- **GIVEN** una `UniversidadAliada` con `UsuarioEnlaceId` asignado (o `null`)
- **WHEN** `MS-PRG` procesa la consulta de vínculo programa–universidad
- **THEN** `usuarioEnlaceId` se retorna únicamente en el payload JSON de `GET /internal/v1/programas/{programaBecaId}/universidades/{universidadAliadaId}/vinculo`, sin emitirse en eventos de integración, sin escribirse en registros de `ILogger` y sin exponerse en endpoints públicos `/api/v1/...`.
