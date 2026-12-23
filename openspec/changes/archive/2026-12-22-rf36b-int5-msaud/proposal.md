# Proposal

## Why

`HU-36B` (`RF-36`) pide que, con los parámetros definidos en `HU-36A`, el personal autorizado descargue un paquete completo para el ente regulador o auditor externo, con los datos en formatos estándar y con la garantía de que las sumas de los desembolsos cuadran.

## What Changes

- **Dominio:** objetos de valor del paquete (`MovimientoFondo`, `BecaNomina`, `ResumenPaqueteAuditoria`), servicio `ConsolidadorPaqueteAuditoria` que calcula totales por moneda y comprueba las sumas de los archivos, y constancia append-only `ExportacionAuditoriaExterna`.
- **Aplicación:** `GenerarPaqueteAuditoriaCommand` y `ObtenerPaqueteAuditoriaQuery`.
- **Infraestructura:** `PaqueteAuditoriaLectura`, que aplica los filtros de la plantilla sobre la proyección de reportería; `GeneradorPaqueteAuditoria`, que arma el ZIP con CSV, resumen en PDF o Excel y manifiesto; tabla `audit.exportacion_auditoria_externa` con triggers de inmutabilidad. El lienzo PDF se extrae a `LienzoPdf` y registra la fuente embebida por sí mismo.
- **API:** `POST /api/v1/auditoria-externa/plantillas/{id}/paquetes` y `GET /api/v1/auditoria-externa/paquetes/{codigo}`, con `auditoria:exportar_externa` y segundo factor.

## Capabilities

### New Capabilities

- Ninguna.

### Modified Capabilities

- `ms-aud/auditoria-externa`: se agrega el paquete descargable y su verificación.

## Impact

- **Código:** solo `Apps/services/ms-aud/`.
- **Dependencias:** ninguna nueva (`System.IO.Compression`, PDFsharp y ClosedXML ya incorporados en `HU-33B`).
- **Corrección incluida:** el PDF de cualquier generador ya no depende de que se haya usado antes el de `HU-33B` para registrar la fuente.
