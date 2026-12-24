# Proposal

## Why

`MS-BEC` publica tres hitos de seguimiento académico (`ReporteAcademicoEntregado`, `EvaluacionPermanenciaRegistrada` y `ConsecuenciaPermanenciaAplicada`), pero ningún servicio los consume. La revisión de integración del equipo (24-12-2026) señaló que publicar no equivale a consumir y que `MS-AUD` debía definir si los necesita. Para `RF-28` (historial completo y consolidado del becario) sí los necesita: hoy la línea de tiempo muestra los cambios de estado de la beca, pero no la entrega del reporte ni el resultado de la evaluación de permanencia. Además, la estructura de `MS-AUD` no seguía la convención acordada de agrupar los adaptadores en `Infrastructure/Adapters`, que ya aplican los demás microservicios.

## What Changes

- **Estructura:** `Mensajeria`, `Persistence` y `Reporteria` pasan a `Ascenso.Auditoria.Infrastructure/Adapters`, con sus namespaces. Sin cambios de comportamiento; los contratos conservan su `MessageUrn`.
- **Dominio:** códigos `HitosSeguimientoAcademico` (tipos de entidad `REPORTE_ACADEMICO` y `EVALUACION_PERMANENCIA`, estados y motivos controlados).
- **Aplicación:** `RegistrarHitoAcademicoCommand`, que toma las claves del becario del último hecho de la beca (el periodo del reporte cuando el evento lo trae) y reutiliza el registro idempotente por `eventId`.
- **Infraestructura:** contratos locales de los tres hitos reconocidos por URN y `SeguimientoAcademicoConsumidor` en la cola `ms-aud.seguimiento-academico`, con reintentos para eventos fuera de orden.
- **Documentación:** contratos consumidos en `docs/contratos/ms-aud/eventos.md`.

## Capabilities

### New Capabilities

- Ninguna.

### Modified Capabilities

- `ms-aud/historial-becario`: la línea de tiempo incluye los hitos de seguimiento académico.

## Impact

- **Código:** solo `Apps/services/ms-aud/` y `docs/contratos/ms-aud/`. Sin migración: los hitos usan `audit.evento_historial_becario`.
- **Integración:** depende de los intercambios que ya declara `MS-BEC`; no cambia sus contratos ni lee su base de datos.
- **Fuera de alcance:** la alerta de entrega tardía y los plazos (`MS-PLT`), y cualquier cambio de estado de la beca, que sigue llegando como hecho `BECA`.
