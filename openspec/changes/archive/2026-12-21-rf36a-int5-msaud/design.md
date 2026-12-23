# Design

## Context

El DDD define `PlantillaExportacionAuditoria` en MS-AUD. `RN-PLT-01` exige segundo factor a los roles internos, y el realm emite el claim `amr` con `totp`. MS-PLT y MS-BEC ya validan ese claim y responden `401 SEGUNDO_FACTOR_REQUERIDO`.

## Goals / Non-Goals

**Goals:** plantillas versionadas y validadas, acceso con permiso y segundo factor, y conservación para la trazabilidad.

**Non-Goals:** generar el paquete descargable (`HU-36B`).

## Decisions

1. **Segundo factor en la política.** Un `Requiere2FARequirement` se suma a la política del permiso. Así se exige en cada petición y no depende de que la sesión de Keycloak lo haya forzado. Los valores aceptados son los mismos que usa MS-PLT.
2. **`401` solo cuando falta el segundo factor.** Un `IAuthorizationMiddlewareResultHandler` responde `SEGUNDO_FACTOR_REQUERIDO` únicamente si ese es el único requisito fallido; los demás casos siguen el comportamiento estándar, así que las respuestas de los endpoints existentes no cambian.
3. **Filtros como `uuid[]`.** Son listas cortas que se leen siempre junto con la plantilla, sin consultas por elemento. Se ordenan y se quitan duplicados para que dos plantillas equivalentes se guarden igual.
4. **Desactivar en lugar de borrar.** Es un índice único parcial por nombre entre activas, con triggers contra `DELETE` y `TRUNCATE`. La edición sí se permite, con versión optimista.

## Risks / Trade-offs

- **[Riesgo] El realm de un entorno no emite `amr`** → el acceso queda denegado con un mensaje claro (`401`). También se acepta el claim `acr` de nivel 2FA.
