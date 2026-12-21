# Proposal

## Why

`HU-33A` (`RF-33`, _Debe tener_) pide que la Fundación pueda dar a cada donante un reporte sobre el uso de su aporte: número de becarios, perfil general, ejecución presupuestaria y resultados académicos agregados. No debe exponerse información sensible individual, salvo que el becario haya aceptado explícitamente aparecer de forma individual ante ese donante (`RN-AUD-02`). Según `DEC-06`, el reporte lo genera el personal de la Fundación.

## What Changes

- **Contrato `HechoReportable` ampliado** (campos opcionales, compatible con `HU-34A`): tipos `FONDO_DONANTE_ASIGNADO` y `RESULTADO_ACADEMICO_REGISTRADO`, y campos `donanteId`, `rangoIngresoFamiliar` y `promedioAcademico`.
- **Dominio:** agregado `ConsentimientoDatosBecario` (otorgar y revocar), servicio `GeneradorReporteImpacto` con supresión de categorías pequeñas, y validación de que el rango de ingreso sea un código y no un monto.
- **Aplicación:** `OtorgarConsentimientoCommand`, `RevocarConsentimientoCommand`, `ObtenerMisConsentimientosQuery` y `ObtenerReporteImpactoDonanteQuery`.
- **Infraestructura:** tabla `audit.consentimiento_datos_becario` con un trigger que impide borrar o reactivar consentimientos; columnas nuevas en `audit.hecho_reporte_institucional`; lectura `ImpactoDonanteLectura`.
- **API:** `GET /api/v1/reportes/donantes/{donanteId}/impacto` (`reportes:leer_impacto_donante`), y `POST /api/v1/consentimientos`, `GET /api/v1/consentimientos/mios` y `POST /api/v1/consentimientos/{id}/revocacion` (`consentimiento:gestionar_propio`).

## Capabilities

### New Capabilities

- `ms-aud/impacto-donante`: reporte de impacto anonimizado y consentimientos de datos individuales.

### Modified Capabilities

- Ninguna.

## Impact

- **Código:** solo `Apps/services/ms-aud/`.
- **Integración:** `MS-PRG` publica `FONDO_DONANTE_ASIGNADO`; `MS-BEC` publica `RESULTADO_ACADEMICO_REGISTRADO` y el rango en `BECA_ACTIVADA` (documentado en `docs/contratos/ms-aud/eventos.md`).
- **Seguridad:** permisos nuevos `reportes:leer_impacto_donante` y `consentimiento:gestionar_propio`, declarados en el estándar de permisos.
