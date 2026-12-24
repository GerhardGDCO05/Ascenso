# Diseño Técnico: Mensajería Contextual en Tiempo Real (`/consultas`)

## 1. Contratos reales verificados en `MS-PLT` (`RF-32.1` y `RF-32.2`)

### 1.1 API REST — Modo Postulante / Becario (`ConsultasController`)
Requiere sesión autenticada (`[Authorize]`), sin exigencia de 2FA (`POSTULANTE` y `BECARIO` tienen `Exige2FA = false`):

| Verbo y ruta | Query / Body | Respuesta |
| :--- | :--- | :--- |
| `POST /api/v1/consultas` | `{ tipoReferencia: "POSTULACION" \| "BECA", referenciaId, programaId, asunto, mensajeInicial }` | `201 ConsultaDetalleDto` |
| `GET /api/v1/consultas/mias` | `estado?`, `tipoReferencia?`, `pagina`, `tamanoPagina` | `200 ListaPaginadaDto<ConsultaResumenDto>` (`elementos`) |
| `GET /api/v1/consultas/{consultaId}` | — | `200 ConsultaDetalleDto` |
| `GET /api/v1/consultas/{consultaId}/mensajes` | `despuesDeFechaUtc?`, `despuesDeMensajeId?`, `limite?` | `200 ResultadoSincronizacionMensajesDto` |
| `POST /api/v1/consultas/{consultaId}/mensajes` | `{ contenido }` | `201 MensajeConsultaDto` (si estaba `RESPONDIDA`, pasa a `ABIERTA`) |

### 1.2 API REST — Modo Equipo de la Fundación (`ConsultasEquipoController`)
Requiere permiso `mensajeria:atender_postulaciones` o `mensajeria:atender_becas` + segundo factor (2FA) activo:

| Verbo y ruta | Query / Body | Respuesta |
| :--- | :--- | :--- |
| `GET /api/v1/equipo/consultas` | `estado?`, `tipoReferencia?`, `programaId?`, `pagina`, `tamanoPagina` | `200 ListaPaginadaDto<ConsultaBandejaEquipoDto>` (`elementos`) |
| `GET /api/v1/equipo/consultas/{consultaId}` | — | `200 ConsultaDetalleEquipoDto` |
| `POST /api/v1/equipo/consultas/{consultaId}/respuestas` | `{ contenido, versionEsperada? }` | `201 MensajeConsultaDto` (pasa a `RESPONDIDA`, `409` si difiere `versionEsperada`) |
| `POST /api/v1/equipo/consultas/{consultaId}/cerrar` | `{ versionEsperada?, notaInterna? }` (≤ 500) | `200 ConsultaDetalleEquipoDto` (pasa a `CERRADA`, `409` si difiere `versionEsperada`) |

### 1.3 Límites de dominio (`Consulta.cs`)
- `asunto`: obligatorio, máximo 200 caracteres.
- `contenido` / `mensajeInicial`: obligatorio, máximo 2.000 caracteres.
- `notaInterna`: opcional, máximo 500 caracteres (visible exclusivamente para el equipo).
- Estados: `ABIERTA`, `RESPONDIDA`, `CERRADA` (mostrados en UI como *Abierta*, *Respondida*, *Cerrada*).
- Tipos de referencia: `POSTULACION`, `BECA` (mostrados en UI como *Postulación*, *Beca*).
- Paginación de `MS-PLT`: propiedad `elementos` (no `items`).

### 1.4 Canal en tiempo real (`ConsultasHub` en `/hubs/consultas`)
- **Autenticación:** `Program.cs` lee el query parameter `access_token` únicamente en `/hubs/consultas`.
- **Métodos invocables por cliente:**
  - `UnirseAConsulta(consultaId)`
  - `SalirDeConsulta(consultaId)`
  - `EnviarMensaje(consultaId, contenido)` → `MensajeConsultaDto`
  - `ResponderComoEquipo(consultaId, contenido, versionEsperada?)` → `MensajeConsultaDto`
  - `CerrarConsultaComoEquipo(consultaId, versionEsperada?, notaInterna?)` → `ConsultaDetalleEquipoDto`
- **Eventos push del servidor:**
  - `MensajeRecibido` (`MensajeConsultaDto`)
  - `EstadoConsultaActualizado` (`EstadoConsultaActualizadoDto`: `{ consultaId, estadoAnterior, estadoActual, fechaActualizacionUtc, version }`)
- **Deduplicación:** al recibir un mensaje tanto por retorno de invocación/POST como por broadcast `MensajeRecibido`, deduplicar por `mensaje.id` y ordenar por `(fechaEnvioUtc, id)`.

## 2. Arquitectura BFF + Tiempo Real y Resiliencia

1. **Endpoint `GET /api/realtime/token`:**
   - Lee el token server-side con `getToken({ req: request, secret: process.env.AUTH_SECRET })`.
   - Si no hay sesión válida o `token.error === "RefreshAccessTokenError"`, devuelve `401 Unauthorized` sin cuerpo sensible.
   - Si la sesión es válida, responde `{ accessToken }` con `Cache-Control: no-store`.
2. **CORS en Development (`MS-PLT`):**
   - Configurar `"Cors": { "AllowedOrigins": ["http://localhost:3000"] }` en `appsettings.Development.json` (manteniendo `appsettings.json` base con `AllowedOrigins: []` para no relajar producción).
3. **Resolución de URL del Hub:**
   - Variable `NEXT_PUBLIC_MS_PLT_HUB_URL` (ejemplo local: `http://localhost:5000/hubs/consultas`).
   - Documentada en `frontend/.env.example`.
4. **Reconexión y sincronización REST de respaldo:**
   - `HubConnectionBuilder` con `.withUrl(hubUrl, { accessTokenFactory })` y `.withAutomaticReconnect()`.
   - Al reconectar (`onreconnected`): volver a invocar `UnirseAConsulta(consultaIdActivo)` y ejecutar catch-up incremental REST `GET /api/v1/consultas/{id}/mensajes?despuesDeFechaUtc=<ultimo>&despuesDeMensajeId=<ultimoId>` para no perder mensajes enviados durante la desconexión.
   - Si la conexión en tiempo real no está disponible o falla el envío a través del canal en vivo, usar fallback transparente REST (`POST /api/v1/consultas/{id}/mensajes` o `POST /api/v1/equipo/consultas/{id}/respuestas`), mostrando un indicador claro y amigable (*"En vivo"* / *"Reconectando..."* / *"Modo respaldo"* sin términos técnicos como *SignalR*, *Hub* o *WebSocket*).

## 3. Selección de entidades sin UUIDs

### 3.1 Modal "Nueva consulta" (Modo Postulante / Becario)
- Selector de tipo de expediente: **Postulación** o **Beca**.
- Para **Postulación**: carga las postulaciones reales del usuario vía `GET /api/v1/postulaciones/mias` (a través del proxy `postulaciones`) y muestra opciones legibles (`<código> — <nombre de convocatoria>`), derivando automáticamente `referenciaId` y `programaId`.
- Para **Beca**: carga las becas del usuario desde `ms-becas` (si dispone del servicio/permiso) y muestra etiqueta legible; si el usuario no posee becas activas, muestra estado vacío claro explicando por qué no puede crear una consulta sobre una beca.
- Soporta query params opcionales en `/consultas`: `?nueva=1&tipo=POSTULACION&referenciaId=<id>`, de modo que el botón *"Consultar sobre esta postulación"* en `/mis-postulaciones/[id]` abra el modal con el expediente ya preseleccionado.

### 3.2 Bandeja y contexto (Modo Equipo)
- Filtro por programa poblado desde el catálogo `MS-PRG` (mostrando el nombre del programa, nunca su UUID).
- Mapa de nombres de programas para renderizar etiquetas legibles en cada fila y cabecera de conversación.
- Enlace contextual directo **Ver expediente** hacia `/postulaciones/{referenciaId}` (si es `POSTULACION`) o `/becas/{referenciaId}` (si es `BECA`).
- En ningún lugar de la UI se renderizan UUIDs (`usuarioSolicitanteId`, `coordinadorAsignadoId`, `programaId`, `referenciaId` o `consultaId`).

## 4. Navegación, Detección de Modo y Seguridad PBAC

- **`middleware.ts`:** agregar `/consultas` y `/consultas/:path*` al `matcher` y protegerla exigiendo sesión válida. Permitir el acceso tanto a sesiones externas (`POSTULANTE`, `BECARIO`) como a equipo interno con permisos `mensajeria:atender_postulaciones` o `mensajeria:atender_becas`. Si una sesión interna carece de permisos de mensajería, la vista muestra un estado de acceso restringido en lenguaje claro sin códigos técnicos.
- **`Topbar.tsx`:**
  - En `NAV_ITEMS_POSTULANTE`: agregar `{ href: "/consultas", label: "Consultas", icon: MessageSquare, matchPrefixes: ["/consultas"] }`.
  - En `NAV_ITEMS` (equipo interno): agregar `{ href: "/consultas", label: "Consultas", icon: MessageSquare, matchPrefixes: ["/consultas"], soloEquipoInterno: true, permisosVisibilidad: ["mensajeria:atender_postulaciones", "mensajeria:atender_becas"] }`.
  - Ajustar la detección de sesión exclusivamente externa en `Topbar.tsx` y `middleware.ts` para considerar `BECARIO` además de `POSTULANTE` en la vista del portal externo cuando no tenga permisos de equipo interno.
- **Detección de modo en `/consultas`:**
  - Si el usuario posee `mensajeria:atender_postulaciones` o `mensajeria:atender_becas` → **Modo Equipo**.
  - En caso contrario (postulante/becario) → **Modo Postulante / Becario**.

## 5. UX, Lenguaje Ubicuo y Manejo de Errores

- **Cero tecnicismos:** no mostrar `SignalR`, `WebSocket`, `Hub`, `JWT`, `Keycloak`, `TOTP`, `MS-PLT`, `UUID`, `409`, `ABIERTA`/`RESPONDIDA`/`CERRADA` crudos ni códigos de permiso en texto visible.
- **Humanización de errores:** agregar en `frontend/src/lib/api/problem-details.ts` los títulos y traducciones legibles para códigos de mensajería (`CONSULTA_CERRADA`, `CONSULTA_NO_ENCONTRADA`, `ACCESO_CONSULTA_DENEGADO`, `MENSAJE_CONSULTA_INVALIDO`, `REFERENCIA_CONSULTA_NO_ENCONTRADA`, `CONCURRENCY_CONFLICT`, `SEGUNDO_FACTOR_REQUERIDO`). Mostrar todos los errores mediante `humanizarErrorServidor` y `<ProblemAlert ocultarMetadatosTecnicos />`.
- **Confirmación y concurrencia:**
  - Al cerrar una consulta, mostrar `<Modal>` con resumen claro de que el hilo quedará en solo lectura definitiva y campo opcional de **Nota interna para el equipo** (≤ 500 caracteres) explicando que el postulante/becario no podrá verla.
  - Ante conflicto de versión (`409` / `CONCURRENCY_CONFLICT`), mostrar aviso claro e incluir botón **Actualizar conversación** para sincronizar la última versión.
- **Modo solo lectura en la parte superior:** si la consulta está **Cerrada**, mostrar un banner informativo en la parte superior del panel de conversación (y en Modo Equipo incluir la nota interna si existe) y ocultar/deshabilitar el formulario de envío.
- **Formularios controlados:** usar `noValidate`, contadores de caracteres (`asunto`, `mensaje`, `notaInterna`) y validación contextual en español.
