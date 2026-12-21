# Proposal

## Why

`HU-33B` (`RF-33`) pide entregar al donante su reporte de impacto como documento formal: en PDF o Excel, con el sello institucional de la Fundación y la fecha de corte de los datos. El donante y los auditores deben poder comprobar que el archivo es auténtico.

## What Changes

- **Dominio:** `FormatoExportacion` (`PDF`, `XLSX`) y la constancia append-only `ExportacionReporteImpacto` con huella SHA-256, fecha de corte y usuario que exporta.
- **Aplicación:** `ExportarReporteImpactoCommand`, que reutiliza el reporte anonimizado de `HU-33A`, y `ObtenerExportacionQuery` para verificar un archivo por su código.
- **Infraestructura:** `GeneradorDocumentoImpacto` con PDFsharp 6 (fuente Liberation Sans embebida) y ClosedXML; tabla `audit.exportacion_reporte_impacto` con triggers de inmutabilidad.
- **API:** `GET /api/v1/reportes/donantes/{donanteId}/impacto/exportacion?formato=pdf|xlsx` (`reportes:exportar_impacto_donante`) y `GET /api/v1/reportes/exportaciones/{codigoVerificacion}` (`reportes:leer_impacto_donante`).

## Capabilities

### New Capabilities

- Ninguna.

### Modified Capabilities

- `ms-aud/impacto-donante`: se agrega la exportación con sello institucional y la verificación del archivo.

## Impact

- **Código:** solo `Apps/services/ms-aud/`.
- **Dependencias:** `PDFsharp` 6.2.1 y `ClosedXML` 0.105.0 (licencia MIT). Se descartó `PdfSharpCore` porque arrastra `SixLabors.ImageSharp` 1.0.4, con vulnerabilidades conocidas.
- **Seguridad:** permiso nuevo `reportes:exportar_impacto_donante`, declarado en el estándar de permisos.
