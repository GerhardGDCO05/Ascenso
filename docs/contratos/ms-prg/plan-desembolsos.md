# Contrato Oficial Interno — Plan de Desembolsos del Programa (`MS-PRG` ↔ `MS-BEC`)

> **Estado:** **Cerrado y verificado en `MS-PRG` (Tarea 2.4).** Contrato oficial 1:1 con `PlanDesembolsoProgramaClient` de `MS-BEC`, respaldado por pruebas API y pruebas reales en PostgreSQL 16 (`Testcontainers`).
>
> **Reglas aplicables:** `DEC-08` (sin tablas espejo en `MS-BEC`), `RF-19` (programación de calendario oficial de desembolsos) y límite de autoridad de fechas institucionales (`MS-PLT` es propietario de `PeriodoAcademico`).

---

## 1. Ruta, seguridad y encabezados

```http
GET /internal/v1/programas/{programaBecaId}/periodos/{periodoAcademicoId}/plan-desembolsos
Authorization: Bearer <service-token>
X-Correlation-Id: <uuid-opcional>
```

| Concepto | Valor oficial en `MS-PRG` |
| :--- | :--- |
| **Autenticación** | Bearer JWT S2S emitido por Keycloak (`client_credentials`, p. ej. `ms-bec-internal`) |
| **Audiencia JWT (`aud`)** | `ascenso-api` (configurado por defecto en `Keycloak:Audience`; sin esta audiencia responde `401 Unauthorized`) |
| **Permiso PBAC** | `programas:leer` (`403 PERMISO_DENEGADO` si falta) |
| **Parámetros de ruta** | `programaBecaId` (`guid`, distinto de `Guid.Empty`) y `periodoAcademicoId` (`guid`, distinto de `Guid.Empty`) |

---

## 2. Respuesta `200 OK` (`PlanDesembolsoInternoDto`)

```json
{
  "programaBecaId": "01966000-0000-7000-8000-000000000101",
  "periodoAcademicoId": "01966000-0000-7000-8000-000000000202",
  "frecuencia": "MENSUAL",
  "destinatario": "BECARIO",
  "fechaInicio": "2027-01-01",
  "fechaFin": "2027-06-30",
  "cuotas": [
    {
      "numeroCuota": 1,
      "fechaProgramada": "2027-02-01",
      "monto": 100.00
    },
    {
      "numeroCuota": 2,
      "fechaProgramada": "2027-03-01",
      "monto": 100.00
    }
  ]
}
```

### Catálogos cerrados (sin valores adicionales en `MS-PRG`)

| Campo | Valores exactos permitidos | Validación en BD (`PostgreSQL`) |
| :--- | :--- | :--- |
| `frecuencia` | `MENSUAL`, `SEMESTRAL` | `ck_planes_desembolso_frecuencia_valida` |
| `destinatario` | `BECARIO`, `INSTITUCION` | `ck_planes_desembolso_destinatario_valido` |

---

## 3. Invariantes de consistencia (escritura y lectura)

Para garantizar que `MS-BEC` siempre reciba un plan consistente y estable:
- **En configuración (`PUT /api/v1/programas/{programaId}/periodos/{periodoAcademicoId}/plan-desembolsos`, PBAC `programas:editar`):**
  - `fechaFin >= fechaInicio` (reforzado en BD con `ck_planes_desembolso_fechas_validas`).
  - Al menos `1` cuota; `numeroCuota` consecutivo desde `1` (`1, 2, ..., N`).
  - Cada `fechaProgramada` dentro de `[fechaInicio, fechaFin]` y en orden cronológico no decreciente.
  - Cada `monto > 0.00` con un máximo de `2` decimales.
  - Unicidad por `(programa_beca_id, periodo_academico_id)` y reconciliación in-place de cuotas por `numeroCuota` sin colisiones en el índice único `(plan_desembolso_programa_id, numero_cuota)`.
  - Cualquier incumplimiento en escritura se rechaza con `400 PLAN_DESEMBOLSOS_INVALIDO` o `400 VALIDACION_INVALIDA`.
- **En consulta (`GET /internal/v1/programas/{programaBecaId}/periodos/{periodoAcademicoId}/plan-desembolsos`):**
  - El programa debe estar en estado operativo (`CONFIGURADO` o `ACTIVO`).
  - El plan debe existir, tener `activo = true` y al menos una cuota; las cuotas se devuelven siempre ordenadas ascendentemente por `numeroCuota`.

---

## 4. Tabla oficial de respuestas y errores (`application/problem+json`)

| HTTP | `ProblemDetails.Extensions["codigo"]` | Causa |
| :--- | :--- | :--- |
| `200` | — | Plan de desembolsos activo encontrado y consistente. |
| `400` | `SOLICITUD_INVALIDA` | `programaBecaId` o `periodoAcademicoId` igual a `Guid.Empty`. |
| `401` | — | Token ausente, expirado, firma inválida o sin audiencia `ascenso-api`. |
| `403` | `PERMISO_DENEGADO` | Token sin permiso `programas:leer`. |
| `404` | `PROGRAMA_BECA_NO_ENCONTRADO` | El `programaBecaId` no existe. |
| `404` | `PROGRAMA_BECA_INACTIVO` | El programa está en estado `BORRADOR`, `CERRADO` o `ARCHIVADO`. |
| `404` | `PLAN_DESEMBOLSOS_NO_ENCONTRADO` | No existe plan para `(programaBecaId, periodoAcademicoId)`, está `activo = false` o no tiene cuotas. |

---

## 5. Handoff para `MS-BEC`

- Del lado de **`MS-PRG`**, la **Tarea 2.4** queda cerrada y verificada 1:1 contra `PlanDesembolsoProgramaClient`.
- En `MS-BEC` (`RegistroClientes.cs`), la activación efectiva de `PlanDesembolsoProgramaClient` requiere **dos** banderas:
  1. `Clientes:Programas:PlanDesembolsosContratoConfirmado = true` (**listo por parte de `MS-PRG`**).
  2. `Clientes:Plataforma:PeriodoPorIdContratoConfirmado = true` (**dependencia externa de `MS-PLT`** para contrastar `fechaInicio`/`fechaFin` contra `GET /internal/v1/periodos-academicos/{id}`).
