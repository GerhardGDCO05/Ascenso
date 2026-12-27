# Contrato Interno de Períodos Académicos — `MS-PLT` (`RF-38` / `RN-PLT-04`)

Este documento establece el contrato S2S de solo lectura provisto por `MS-PLT` para consultar el período académico vigente y cualquier período académico por identificador, consumido por **`MS-PRG`**, **`MS-POS`** y **`MS-BEC`**.

---

## 1. Política de autenticación interna S2S y audiencia

Los endpoints bajo `/internal/v1/periodos-academicos/...` están protegidos mediante `[Authorize(Policy = PoliticasPermisosPlataforma.ServicioInterno)]` sobre el esquema JWT Bearer de `MS-PLT`:

- **Audiencia (`aud`):** `ascenso-api` (audiencia compartida de los microservicios de la plataforma).
- **Clientes S2S autorizados en el realm compartido:** `ms-prg-internal`, `ms-pos-internal` y `ms-bec-internal` (todos emiten `aud: ascenso-api` y el claim `client_id`).
- **Exigencia de token:** cuando `Seguridad:ExigirAutenticacionContratosInternos` es `true` (valor por defecto en producción), se exige `Authorization: Bearer <service-token>` válido; si falta o es inválido, ASP.NET Core responde `401 Unauthorized` (cuerpo vacío por defecto).
- **Lista opcional de clientes permitidos:** cuando `Seguridad:ClientesInternosPermitidos` contiene entradas (por ejemplo `["ms-prg-internal", "ms-pos-internal", "ms-bec-internal"]`), `ServicioInternoAuthorizationHandler` valida `client_id` o `azp`; si no coincide, responde `403 Forbidden` (cuerpo vacío por defecto). Si el arreglo está vacío, acepta cualquier token Bearer S2S válido emitido por el realm.
- **Modo de lectura:** ambas consultas ejecutan lectura sin tracking (`.AsNoTracking()`) sobre PostgreSQL.

---

## 2. Esquema JSON canónico (`PeriodoAcademicoInternoDto`)

Ambos endpoints devuelven exactamente la misma estructura JSON (`application/json`):

```json
{
  "id": "01950000-0000-7000-8000-000000003801",
  "periodoAcademicoId": "01950000-0000-7000-8000-000000003801",
  "codigo": "2026-2",
  "nombre": "Segundo Semestre 2026",
  "ordenSecuencia": 2,
  "fechaInicio": "2026-07-01",
  "fechaFin": "2026-12-20",
  "estado": "VIGENTE",
  "esActual": true
}
```

### Definición de campos e invariantes del contrato

| Campo | Tipo JSON | Descripción e invariante |
| :--- | :--- | :--- |
| `id` | `string` (UUID) | Identificador único del período académico. **Siempre cumple `id == periodoAcademicoId`.** |
| `periodoAcademicoId` | `string` (UUID) | Alias explícito del identificador (`periodoAcademicoId == id`) para compatibilidad directa entre `MS-PRG`, `MS-POS` y `MS-BEC`. |
| `codigo` | `string` | Código único normalizado del período (ej. `"2026-2"`). |
| `nombre` | `string` | Nombre descriptivo del período académico. |
| `ordenSecuencia` | `integer` | Posición cronológica estricta y única dentro del calendario institucional. |
| `fechaInicio` | `string` (`YYYY-MM-DD`) | Fecha de inicio del período (`DateOnly` ISO-8601). |
| `fechaFin` | `string` (`YYYY-MM-DD`) | Fecha de fin del período (`DateOnly` ISO-8601, estrictamente posterior a `fechaInicio`). |
| `estado` | `string` | Estado del ciclo de vida: `PROGRAMADO`, `VIGENTE` o `FINALIZADO`. |
| `esActual` | `boolean` | `true` únicamente para el período vigente actual (máximo uno en el sistema); `false` para períodos `PROGRAMADO` y `FINALIZADO`. |

- **Soporte de períodos no actuales (`PROGRAMADO` / `FINALIZADO`):** `GET /internal/v1/periodos-academicos/{periodoAcademicoId}` **sí devuelve períodos en estado `PROGRAMADO` y `FINALIZADO`** (`esActual: false`) además de `VIGENTE` (`esActual: true`), permitiendo planificar convocatorias futuras en `MS-PRG` y mantener continuidad de expedientes históricos en `MS-POS` y `MS-BEC`.

---

## 3. Endpoints HTTP

### 3.1 Período vigente actual — `GET /internal/v1/periodos-academicos/actual`

Devuelve el único período académico marcado como vigente actual (`esActual == true`, `estado == "VIGENTE"`).

- **Consumidores principales:** `MS-POS` (`PeriodoAcademicoClient`), `MS-BEC`.
- **Autenticación:** Política S2S `ServicioInterno` (`Authorization: Bearer <service-token>`, audiencia `ascenso-api`).
- **Respuesta `200 OK`:** `PeriodoAcademicoInternoDto` con `estado = "VIGENTE"` y `esActual = true`.

### 3.2 Consulta por identificador — `GET /internal/v1/periodos-academicos/{periodoAcademicoId}`

Devuelve cualquier período académico existente (`PROGRAMADO`, `VIGENTE` o `FINALIZADO`) identificado por `{periodoAcademicoId:guid}`.

- **Consumidores principales:** `MS-PRG` (validación al crear/publicar convocatorias), `MS-BEC` y consultas de continuidad histórica.
- **Autenticación:** Política S2S `ServicioInterno` (`Authorization: Bearer <service-token>`, audiencia `ascenso-api`).
- **Validación temprana:** si `periodoAcademicoId` es `00000000-0000-0000-0000-000000000000` (`Guid.Empty`), `MS-PLT` responde inmediatamente `400 Bad Request` (`application/problem+json`) sin consultar PostgreSQL.
- **Respuesta `200 OK`:** `PeriodoAcademicoInternoDto` (con `id == periodoAcademicoId` y `esActual == false` cuando el período es `PROGRAMADO` o `FINALIZADO`).

---

## 4. Tabla de códigos de respuesta HTTP

| HTTP | `Content-Type` | `codigo` (ProblemDetails) | Endpoints | Condición |
| :--- | :--- | :--- | :--- | :--- |
| `200` | `application/json` | *(no aplica)* | `/actual`, `/{periodoAcademicoId}` | Período encontrado y serializado como `PeriodoAcademicoInternoDto`. |
| `400` | `application/problem+json` | `SOLICITUD_INVALIDA` | `/{periodoAcademicoId}` | `periodoAcademicoId` es `00000000-0000-0000-0000-000000000000` (`Guid.Empty`). *(Un segmento no-GUID no coincide con la restricción `:guid` y devuelve `404` por routing.)* |
| `401` | *(cuerpo vacío por defecto)* | *(middleware ASP.NET Core)* | `/actual`, `/{periodoAcademicoId}` | Falta `Authorization: Bearer <service-token>`, firma/emisor/audiencia inválidos o token expirado cuando `ExigirAutenticacionContratosInternos = true`. |
| `403` | *(cuerpo vacío por defecto)* | *(middleware ASP.NET Core)* | `/actual`, `/{periodoAcademicoId}` | Token S2S válido pero `client_id`/`azp` no figura en `Seguridad:ClientesInternosPermitidos`. |
| `404` | `application/problem+json` | `PERIODO_ACADEMICO_NO_ENCONTRADO` | `/actual`, `/{periodoAcademicoId}` | No existe ningún período vigente actual (en `/actual`) o no existe un período con el `periodoAcademicoId` indicado (en `/{periodoAcademicoId}`). |
| `500` | `application/problem+json` | *(error interno no controlado)* | `/actual`, `/{periodoAcademicoId}` | Falla inesperada del servidor o indisponibilidad de PostgreSQL. Los consumidores aplican política ***fail-closed*** (`503 Service Unavailable`). |
