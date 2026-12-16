## ADDED Requirements

### Requirement: Contrato Interno de Catálogo de Universidades Activas y Validación
El sistema `MS-PRG` SHALL exponer `GET /internal/v1/universidades/activas` y `GET /internal/v1/universidades/{universidadAliadaId:guid}/validar` protegidos por `universidades:leer` (resolviendo `universidades:*` en `ProveedorPoliticasPermiso` con `401` o `403 PERMISO_DENEGADO`), devolviendo un DTO 1:1 con `CatalogoAcademicoClient.cs`: `{ id, nombre, estado, tieneConvenioVigente, carreras: [{ id, nombre, activa }] }`.

#### Scenario: Consulta de universidades aliadas activas con convenio vigente
- **GIVEN** universidades aliadas registradas en `MS-PRG` donde algunas están en estado `ACTIVA` con al menos un `Convenio` vigente en la fecha de referencia (`Estado == VIGENTE && FechaFin >= fechaReferencia`) y otras están en estado `INACTIVA` o sin convenio vigente
- **WHEN** un cliente autorizado con permiso `universidades:leer` consulta `GET /internal/v1/universidades/activas`
- **THEN** el sistema responde `200 OK` devolviendo únicamente las universidades `ACTIVA` con `tieneConvenioVigente = true`, ordenadas por `nombre` y `id`, incluyendo sus carreras elegibles activas proyectadas como `{ id, nombre, activa }`.

#### Scenario: Validación de universidad aliada existente por identificador
- **GIVEN** una `UniversidadAliada` existente en `MS-PRG` (en estado `ACTIVA` o `INACTIVA`, con o sin convenio vigente) y sus `CarreraElegible` asociadas
- **WHEN** un cliente autorizado con permiso `universidades:leer` consulta `GET /internal/v1/universidades/{universidadAliadaId}/validar`
- **THEN** el sistema responde `200 OK` con `{ id, nombre, estado ("ACTIVA" o "INACTIVA"), tieneConvenioVigente (true o false según convenios vigentes a la fecha de referencia), carreras: [{ id, nombre, activa }] }`.

#### Scenario: Respuesta 404 cuando la universidad aliada no existe al validar
- **GIVEN** un `universidadAliadaId` que no corresponde a ninguna `UniversidadAliada` registrada
- **WHEN** se consulta `GET /internal/v1/universidades/{universidadAliadaId}/validar`
- **THEN** el sistema responde `404 Not Found`.

#### Scenario: Rechazo 400 cuando el identificador de universidad es vacío y 403 cuando falta permiso
- **GIVEN** una solicitud a `GET /internal/v1/universidades/{universidadAliadaId}/validar` con `Guid.Empty`, o una solicitud a cualquiera de los endpoints internos de universidades sin el permiso `universidades:leer` en el claim `permissions`
- **WHEN** el sistema procesa la autorización o validación de parámetros
- **THEN** responde `403 Forbidden` con `codigo = "PERMISO_DENEGADO"` cuando falta el permiso (`401 Unauthorized` si no está autenticado), o `400 Bad Request` si `universidadAliadaId` es `Guid.Empty`.
