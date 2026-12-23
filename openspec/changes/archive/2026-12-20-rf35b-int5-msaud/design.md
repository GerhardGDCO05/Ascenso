# Design

## Context

`HU-35A` dejó la bitácora `audit.registro_auditoria` inmutable y encadenada. `HU-35B` agrega el lado de consulta: búsqueda filtrada para Dirección y Auditoría Interna y verificación de la cadena. El equipo adoptó PBAC con el claim `permissions` (`docs/est_ndar_de_permisos_y_realm.md`), y el catálogo ya reserva `auditoria:leer` para `MS-AUD`.

## Goals / Non-Goals

**Goals:**

- Búsqueda paginada y filtrada de la bitácora, en orden cronológico.
- Verificación completa de la cadena sin cargarla entera en memoria.
- Autorización PBAC con `auditoria:leer` y ausencia de rutas de modificación.

**Non-Goals:**

- Búsqueda por documento o nombre del estudiante (requiere datos de `MS-POS`; ver `RF-28`).
- Exportación de la bitácora (`RF-36`).

## Decisions

### 1. Dominio

- `VerificadorCadenaAuditoria` mantiene el hash y la secuencia esperados y procesa tramos ordenados; un eslabón es válido si su `Secuencia` es la esperada, su `HashAnterior` coincide con el hash previo y `TieneHashIntegro()` es verdadero. Así detecta contenido alterado y eslabones faltantes.
- `CodigoTipoAccionAuditoria` reemplaza los diccionarios duplicados de la configuración de EF Core y del consumidor.

### 2. Aplicación (CQRS-Lite)

- Puerto de lectura `IRegistroAuditoriaLectura` separado del repositorio de escritura (`BuscarAsync`, `ObtenerTramoAsync`).
- `ObtenerRegistrosAuditoriaQueryHandler` valida página ≥ 1, tamaño entre 1 y 100 y rango de fechas; normaliza las fechas a UTC. Errores con `ConsultaInvalidaException` → `400 CONSULTA_INVALIDA`.
- `VerificarIntegridadCadenaQueryHandler` lee tramos de 500 registros hasta agotar la cadena o encontrar una discrepancia.

### 3. Infraestructura

- `RegistroAuditoriaLectura` usa `AsNoTracking`, los índices creados en `HU-35A` y `OrderBy(secuencia)` con `Skip/Take`.

### 4. API y seguridad

- `AuditoriaController` (`api/v1/auditoria`): `GET registros` y `GET integridad`, con `[Authorize(Policy = "auditoria:leer")]`.
- `ConfiguracionSeguridad` replica el esquema de `MS-PRG`: JWT Bearer de Keycloak con `MapInboundClaims = false`, `roles` como claim de rol; sin `Keycloak:Authority` se usa un esquema que nunca autentica (rutas protegidas → `401`).
- `ManejadorExcepciones` (`IExceptionHandler`) traduce `ConsultaInvalidaException` y `DomainException` a `ProblemDetails`.

### 5. Pruebas

- **Dominio:** verificador (íntegra, alterada, faltante, por tramos) y códigos de tipo de acción.
- **Aplicación:** validación de paginación y fechas, delegación de filtros en UTC y verificación por tramos.
- **API (`WebApplicationFactory`):** autenticación por cabeceras de prueba; `401`, `403`, `200`, `400` y `405` para `POST`/`PUT`/`PATCH`/`DELETE`.
- **Integración (PostgreSQL 17):** filtros por becario, resolutor y rango, paginación, y detección de una manipulación que desactiva el trigger.

## Risks / Trade-offs

- **[Riesgo] El permiso `auditoria:leer` aún no está asignado en el realm compartido** → declarado en el catálogo; la asignación a `DIRECCION` y `AUDITOR_INTERNO` se coordina con identidad/`MS-PLT`.
- **[Trade-off] Verificación completa bajo demanda** → recorre toda la cadena; aceptable por el volumen esperado y porque se lee por tramos sin bloquear escrituras.
