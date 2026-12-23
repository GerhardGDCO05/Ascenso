# Proposal

## Why

`HU-36A` (`RF-36`) pide que el personal autorizado defina los parámetros de los paquetes de información que se entregan a entes reguladores o auditorías externas: qué periodos, programas, donantes y universidades incluir, y qué contenidos llevar. Como es información sensible sobre el uso de los fondos, solo debe hacerlo un rol autorizado que haya completado el segundo factor.

## What Changes

- **Dominio:** agregado `PlantillaExportacionAuditoria` con periodos (al menos uno), filtros opcionales de programas, donantes y universidades, contenidos (resumen de fondos, nóminas de becarios, respaldos contables) y formato preferido. Se desactiva, nunca se borra.
- **Aplicación:** comandos para crear, actualizar y desactivar, y consultas para listar y obtener. El nombre de una plantilla activa es único.
- **Infraestructura:** tabla `audit.plantilla_exportacion_auditoria` con filtros `uuid[]`, índice único parcial por nombre y triggers que bloquean `DELETE` y `TRUNCATE`.
- **API:** `api/v1/auditoria-externa/plantillas` con el permiso `auditoria:exportar_externa` y el requisito de segundo factor, que responde `401 SEGUNDO_FACTOR_REQUERIDO` igual que MS-PLT y MS-BEC.

## Capabilities

### New Capabilities

- `ms-aud/auditoria-externa`: parámetros de exportación para auditorías externas.

### Modified Capabilities

- Ninguna.

## Impact

- **Código:** solo `Apps/services/ms-aud/`.
- **Seguridad:** permiso nuevo `auditoria:exportar_externa`, declarado en el estándar de permisos. El segundo factor se lee del claim `amr` que el realm ya emite.
- **Base para HU-36B:** el paquete descargable se generará a partir de estas plantillas.
