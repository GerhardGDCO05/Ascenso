# frontend/cliente-api-http Specification

## Purpose

Especificar la capa HTTP tipada del portal web con proxy BFF multi-microservicio (`ms-prg`, extensible a `ms-becas`, `ms-postulaciones`, `ms-plt` y `ms-aud`), alineación CORS local y parseo uniforme de respuestas `ProblemDetails` RFC 7807.

## Requirements

### Requirement: Cliente HTTP Tipado Multi-Microservicio Configurable por Entorno
El sistema SHALL proveer un cliente HTTP tipado en `frontend/src/lib/api/` que resuelva las URLs base de backend desde variables de entorno documentadas en `frontend/.env.example` (incluyendo `MS_AUD_API_URL=http://127.0.0.1:8084` alineado con `compose.yaml`), soportando `prg`, `becas`, `postulaciones`, `plt` y `aud`, adjuntando automáticamente el token Bearer de la sesión activa sin exponerlo al código cliente.

#### Scenario: Envío de solicitud autenticada hacia `ms-prg` mediante proxy BFF
- **GIVEN** un usuario autenticado y la variable `MS_PRG_API_URL` configurada en el entorno
- **WHEN** un componente cliente o Server Component ejecuta una petición tipada hacia el servicio `prg` (por ejemplo `GET /api/v1/programas`)
- **THEN** la solicitud se enruta a través del proxy BFF (`/api/proxy/prg/api/v1/programas`) o el cliente servidor agregando el header `Authorization: Bearer <access_token>`
- **AND** retorna los datos tipados cuando el backend responde con código `2xx`.

#### Scenario: Configuración local documentada de `MS_AUD_API_URL`
- **GIVEN** el archivo `frontend/.env.example` y la tabla de servicios de `frontend/src/lib/api/config.ts`
- **WHEN** se consulta la configuración del servicio `aud`
- **THEN** la clave `"aud"` resuelve la variable `MS_AUD_API_URL`
- **AND** `frontend/.env.example` documenta `MS_AUD_API_URL=http://127.0.0.1:8084` en correspondencia con el puerto publicado por `compose.yaml`.

#### Scenario: Extensibilidad hacia otros microservicios y rechazo de servicios desconocidos
- **GIVEN** el mapa de servicios permitidos (`prg`, `becas`, `postulaciones`, `plt`, `aud`) configurado por variables de entorno
- **WHEN** se realiza una solicitud a un identificador de servicio no permitido o cuya URL base no está configurada
- **THEN** el sistema rechaza la petición de forma controlada (`404` para servicio desconocido o `503` si la variable no está configurada) sin actuar como proxy abierto hacia URLs arbitrarias.

#### Scenario: Compatibilidad de CORS en `ms-prg` para desarrollo local
- **GIVEN** la configuración de `Cors:AllowedOrigins` en `Apps/services/ms-prg/Ascenso.Programas.Api/appsettings.json`
- **WHEN** una herramienta de desarrollo o petición directa proviene del origen `http://localhost:3000`
- **THEN** `ms-prg` autoriza dicho origen sin eliminar `http://localhost:5173` durante la transición.

### Requirement: Parseo Uniforme de Respuestas `ProblemDetails`
El sistema SHALL interceptar toda respuesta HTTP de error y convertirla en una estructura tipada uniforme compatible con RFC 7807 (`status`, `title`, `detail`, `instance`, `codigo`, `errors`), diferenciando explícitamente los códigos `400`, `401`, `403` (`PERMISO_DENEGADO`), `404`, `409`, `412` y `422` emitidos por `ManejadorExcepcionesDominio` y `ManejadorResultadoAutorizacionConvocatorias` de `ms-prg`.

#### Scenario: Parseo de error de validación `400 Bad Request` con mapa de campos
- **GIVEN** una respuesta `400` del backend con `ValidationProblemDetails` incluyendo `codigo` y `errors` por campo
- **WHEN** el cliente HTTP procesa la respuesta
- **THEN** lanza un error tipado que preserva `status: 400`, `codigo`, `detail` y el diccionario `errors` para mostrar mensajes por campo en formularios.

#### Scenario: Parseo de `403 Forbidden` con `codigo = PERMISO_DENEGADO`
- **GIVEN** una respuesta `403` del backend cuyo cuerpo JSON contiene `{"status": 403, "title": "Permiso denegado", "codigo": "PERMISO_DENEGADO", ...}`
- **WHEN** el cliente HTTP procesa la respuesta
- **THEN** lanza un error tipado identificado como permiso denegado (`esPermisoDenegado === true` y `codigo === "PERMISO_DENEGADO"`), distinguible de un `401 Unauthorized`.

#### Scenario: Parseo de conflictos, precondiciones y reglas de negocio (`404`, `409`, `412`, `422`) y respuestas no JSON
- **GIVEN** una respuesta de error `401`, `404`, `409`, `412` o `422` en formato `ProblemDetails`, o un fallo de red / cuerpo no JSON (por ejemplo `502`/`503` sin body JSON)
- **WHEN** el cliente HTTP procesa la respuesta
- **THEN** siempre produce una instancia del error tipado uniforme con `status` y mensaje legible en español sin arrojar excepciones de `JSON.parse` no controladas.

### Requirement: Reenvío de Encabezados de Descarga y Verificación en el Proxy BFF
El proxy BFF (`/api/proxy/[service]/[...path]`) SHALL reenviar hacia el cliente, además de `content-type` y `etag`, los encabezados de respuesta `content-disposition`, `x-codigo-verificacion`, `x-hash-sha256` y `x-neto-desembolsado` cuando estén presentes en la respuesta del microservicio upstream.

#### Scenario: Descarga o consulta de `ms-aud` con encabezados de verificación
- **GIVEN** un microservicio upstream (por ejemplo `ms-aud`) responde con `content-type`, `etag`, `content-disposition`, `x-codigo-verificacion`, `x-hash-sha256` y `x-neto-desembolsado`
- **WHEN** la solicitud pasa por `/api/proxy/aud/...`
- **THEN** la respuesta del proxy BFF preserva los seis encabezados exactamente con los valores recibidos del upstream
- **AND** no reenvía encabezados no incluidos en la lista permitida.

#### Scenario: Respuesta upstream sin encabezados opcionales de verificación
- **GIVEN** un microservicio upstream responde únicamente con `content-type`
- **WHEN** la solicitud pasa por `/api/proxy/[service]/...`
- **THEN** la respuesta del proxy BFF incluye `content-type` y omite los encabezados opcionales ausentes sin agregar valores vacíos.
