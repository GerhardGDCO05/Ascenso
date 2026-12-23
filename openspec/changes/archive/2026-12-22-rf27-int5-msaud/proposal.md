# Proposal

## Why

`RF-27` (pausa o aplazamiento de la beca) está asignado al integrante 5 en `openspec/roadmaps/por_integrante.md`, pero el DDD (`docs/Explicacion_del_DDD_V7.md`, sección 1.1 y matriz de trazabilidad) ubica su lógica en `MS-BEC`, que ya implementa la solicitud, la evaluación y la reactivación. Lo que corresponde a `MS-AUD` lo fija el contrato `docs/contratos/ms-bec/eventos.md` ("Aporte de MS-BEC a RF-18 y RF-28"): indexar por `becaId` y asociar al historial del becario los hitos de pausa que publica `MS-BEC`. Hoy `MS-AUD` solo consume `HechoHistorialBecario`, así que la solicitud, la aprobación y la reactivación de una pausa no aparecen en la línea de tiempo (`RF-28` exige ver las suspensiones).

## What Changes

- **Dominio:** códigos `HitosPausaBeca` (tipo de entidad `PAUSA_APLAZAMIENTO`, estados de `EstadoPausa` y motivos controlados) y `ContextoBecaNoDisponibleException` (transitoria).
- **Aplicación:** puerto `IContextoBecaHistorial` y `RegistrarHitoPausaCommand`, que toma las claves del becario del último hecho de la beca y reutiliza el registro idempotente por `eventId`.
- **Infraestructura:** `ContextoBecaHistorialLectura`; contratos locales `PausaBecaSolicitada`, `PausaBecaAprobada` y `BecaReactivadaTrasPausa` reconocidos por URN; `PausaBecaConsumidor` en la cola `ms-aud.pausas-beca`, enlazada a los tres intercambios de `MS-BEC`, con reintentos para eventos fuera de orden.
- **Documentación:** contratos consumidos en `docs/contratos/ms-aud/eventos.md`.

## Capabilities

### New Capabilities

- Ninguna.

### Modified Capabilities

- `ms-aud/historial-becario`: la línea de tiempo incluye los hitos de pausa o aplazamiento.

## Impact

- **Código:** solo `Apps/services/ms-aud/` y `docs/contratos/ms-aud/`. Sin migración: los hitos usan la tabla `audit.evento_historial_becario`.
- **Integración:** depende de los intercambios que ya declara `MS-BEC`; no lee su base de datos ni cambia sus contratos.
- **Fuera de alcance:** la lógica de la pausa (`MS-BEC`) y las notificaciones de `RF-29`/`RF-30` (`MS-PLT`).
