# Proposal

## Why

`HU-35B` (`RF-35`, *Debe tener*) pide que Dirección y Auditoría Interna consulten y filtren la bitácora de decisiones por becario, programa o usuario resolutor para verificar el cumplimiento de políticas e investigar casos disputados. `HU-35A` ya registra la bitácora inmutable; este cambio la hace consultable y verificable, y con él `RF-35` queda completo.

## What Changes

- **Dominio:** `VerificadorCadenaAuditoria` recorre la cadena por tramos y detecta el primer eslabón alterado o faltante; `CodigoTipoAccionAuditoria` centraliza los códigos en MAYÚSCULAS.
- **Aplicación (CQRS-Lite, lado de lectura):** `ObtenerRegistrosAuditoriaQuery` (rango de fechas, postulante/becario, beca, programa y usuario resolutor; paginación de 1 a 100) y `VerificarIntegridadCadenaQuery`, sobre el puerto `IRegistroAuditoriaLectura`.
- **Infraestructura:** `RegistroAuditoriaLectura` con consultas sin seguimiento ordenadas por `secuencia`.
- **API:** `GET /api/v1/auditoria/registros` y `GET /api/v1/auditoria/integridad`, protegidos con JWT de Keycloak y el permiso PBAC `auditoria:leer` (catálogo de `docs/est_ndar_de_permisos_y_realm.md`); errores con `ProblemDetails`. No existe ninguna ruta de modificación.
- **Pruebas:** dominio, aplicación, API en memoria (`401`, `403`, `400`, `405`) e integración contra PostgreSQL, incluida la detección de una manipulación directa que desactiva el trigger.

**Fuera de alcance:** el nombre del responsable se toma de `NombreAutor` registrado en `HU-35A`; la búsqueda por documento de identidad requiere datos de `MS-POS` y se aborda en `RF-28`.

## Capabilities

### New Capabilities

- Ninguna.

### Modified Capabilities

- `ms-aud/trazabilidad-auditoria`: se agregan la búsqueda de la bitácora y la verificación de integridad.

## Impact

- **Código:** `Apps/services/ms-aud/` (las 4 capas y las pruebas). No modifica otros microservicios.
- **Seguridad:** requiere que `MS-PLT`/Keycloak asigne `auditoria:leer` a `DIRECCION` y `AUDITOR_INTERNO` (ya declarado en el catálogo).
- **Configuración:** `Keycloak:Authority` y `Keycloak:Audience`; sin `Authority` la API responde `401` en las rutas protegidas.
