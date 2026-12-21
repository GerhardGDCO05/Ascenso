# Proposal

## Why

`HU-28A` (`RF-28`) pide que el becario vea, desde su panel, la línea de tiempo de su beca: otorgamiento, desembolsos, reportes académicos, renovaciones y pausas, ordenada de la más reciente a la más antigua y de solo lectura. `MS-BEC` ya publica `HechoHistorialBecario` por cada hecho persistido para alimentar el read model `EventoHistorialBecario` de `MS-AUD` (`docs/contratos/ms-bec/eventos.md`); falta que `MS-AUD` lo consuma y lo exponga.

## What Changes

- **Dominio:** `EventoHistorialBecario` (append-only) y `HechoHistorialInvalidoException`; puerto `IEventoHistorialBecarioRepository`.
- **Aplicación:** `RegistrarHechoHistorialCommand` idempotente por `eventId` y `ObtenerMiHistorialQuery` sobre el puerto de lectura `IHistorialBecarioLectura`.
- **Infraestructura:** tabla `audit.evento_historial_becario` con triggers que bloquean `UPDATE`, `DELETE` y `TRUNCATE`; consumidor `HechoHistorialBecarioConsumidor` enlazado al intercambio `Ascenso.Becas:HechoHistorialBecario` de `MS-BEC`, reconociendo su tipo de mensaje por URN sin compartir ensamblados.
- **API:** `GET /api/v1/historial/mi-historial`, restringido al permiso `historial:leer_propio` (asignado por defecto a `BECARIO`) con claim `postulante_id`; el postulante se toma siempre del token.
- **Documentación:** contrato consumido en `docs/contratos/ms-aud/eventos.md`.

## Capabilities

### New Capabilities

- `ms-aud/historial-becario`: historial longitudinal del becario proyectado desde `MS-BEC`.

### Modified Capabilities

- Ninguna.

## Impact

- **Código:** solo `Apps/services/ms-aud/` y `docs/contratos/ms-aud/`.
- **Integración:** depende del intercambio que declara `MS-BEC`; no lee su base de datos.
- **Seguridad:** usa los claims `permissions` y `postulante_id` del realm común; el permiso nuevo se declara en `docs/est_ndar_de_permisos_y_realm.md` y debe sincronizarse en el catálogo de `MS-PLT` y en el realm.
