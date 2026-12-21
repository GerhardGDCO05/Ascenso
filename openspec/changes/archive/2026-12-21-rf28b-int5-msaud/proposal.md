# Proposal

## Why

`HU-28B` (`RF-28`) pide que coordinación, finanzas y dirección consulten el historial completo de cualquier becario o postulante, vean todas sus becas en cualquier programa y periodo, reciban una alerta visual si la persona tiene otra beca activa en el mismo periodo (regla transversal de no doble beneficio) y que cada consulta administrativa quede registrada. Con `HU-28A` ya proyectado el historial, este cambio completa `RF-28`.

## What Changes

- **Dominio:** `DetectorDobleBeneficio` (dos o más becas `ACTIVA` en el mismo periodo), objetos de valor `EstadoBecaVigente` y `AlertaDobleBeneficio`, y la entidad append-only `RegistroAccesoConsulta`.
- **Aplicación:** `ObtenerHistorialIntegralQuery` (ficha con becas, hechos filtrables por periodo y alertas) y `BuscarBecariosQuery` (por programa y/o periodo); ambas registran la constancia de acceso antes de responder.
- **Infraestructura:** último estado por beca con subconsulta correlacionada, tabla `audit.registro_acceso_consulta` con triggers de inmutabilidad.
- **API:** `GET /api/v1/historial/becarios/{postulanteId}` y `GET /api/v1/historial/becarios`, con el permiso PBAC `historial:leer`.

**Fuera de alcance:** la búsqueda por documento o nombre requiere los datos personales de `MS-POS`; se resolverá con un contrato autorizado con ese servicio, sin leer su base de datos (`docs/contratos/ms-bec/eventos.md`).

## Capabilities

### New Capabilities

- Ninguna.

### Modified Capabilities

- `ms-aud/historial-becario`: se agregan la vista de la Fundación, la alerta de doble beneficio y la constancia de consulta.

## Impact

- **Código:** solo `Apps/services/ms-aud/`.
- **Seguridad:** permiso nuevo `historial:leer`, declarado en `docs/est_ndar_de_permisos_y_realm.md`; debe sincronizarse en el catálogo de `MS-PLT` y en el realm.
