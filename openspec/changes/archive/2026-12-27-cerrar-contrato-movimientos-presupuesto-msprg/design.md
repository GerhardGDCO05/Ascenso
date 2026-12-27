# Design

## Context

`MS-PRG` ya cuenta con el endpoint `POST /internal/v1/programas/{programaBecaId:guid}/movimientos-presupuesto` implementado con `IdempotenciaOperacionStore` sobre la tabla `programas.idempotencia_operaciones` y la tabla inmutable `programas.movimientos_presupuestarios`. En la rama actual `feature/rf19-movimientos-presupuesto-ms-beca`, `MS-BEC` (`MovimientosPresupuestoProgramaClient`) consume exactamente esa ruta y además define el puerto de reconciliación `ConsultarAsync` apuntando a `GET /internal/v1/programas/{programaBecaId}/movimientos-presupuesto/por-clave/{clave}` esperando el mismo acuse `200 OK` más `huellaPayload` (o `404` cuando no existe).

El objetivo técnico es cerrar la brecha del lado `MS-PRG` con **cero migraciones EF Core** y **cero cambios en `Apps/services/ms-becas/`**, manteniendo compatibilidad total con las pruebas y convenciones hexagonales existentes.

## Goals / Non-Goals

**Goals:**
- Incluir `huellaPayload` (SHA-256 hex) de manera aditiva en `MovimientoPresupuestoInternoAcuseDto` tanto en `POST /movimientos-presupuesto` (ejecución inicial y replay) como en `GET /movimientos-presupuesto/por-clave/{clave}`.
- Exponer `GET /internal/v1/programas/{programaBecaId:guid}/movimientos-presupuesto/por-clave/{clave}` protegido con `programas:leer` y aislado por `programaBecaId` sin agregar columnas ni migraciones EF Core.
- Probar el contrato completo en capa API (`ContratosInternosApiIntegrationTests`) y en PostgreSQL 16 real (`IdempotenciaMovimientosPostgreSqlTests` con Testcontainers).
- Publicar la documentación oficial en `docs/contratos/ms-prg/movimientos-presupuesto.md`, actualizar `docs/contratos/ms-prg/evidencia-integracion.md` y actualizar únicamente las notas de estado `MS-PRG` en `docs/contratos/ms-bec/acuerdos-pendientes.md` e `identidad-integraciones.md`.

**Non-Goals:**
- No agregar migraciones EF Core ni modificar el esquema de `programas.idempotencia_operaciones` o `programas.movimientos_presupuestarios`.
- No modificar `Apps/services/ms-becas/`, `ms-pos`, `ms-plt`, `frontend/` ni `compose.yaml`.
- No cambiar el código de error `409 IDEMPOTENCY_KEY_CONFLICTO` ni los `409 Conflict` de reglas financieras de `ProgramaBeca` (compatibles con `MovimientosPresupuestoProgramaClient`, que falla cerrado ante cualquier status `!= 200`).

## Decisions

### 1. Campo aditivo `HuellaPayload` en `MovimientoPresupuestoInternoAcuseDto`
- Se extiende `MovimientoPresupuestoInternoAcuseDto` en `Ascenso.Programas.Application/Programas/DTOs/ProgramaInternoDtos.cs`:
  ```csharp
  public sealed record MovimientoPresupuestoInternoAcuseDto(
      Guid MovimientoId,
      Guid ReferenciaId,
      string ClaveIdempotencia,
      string Estado,
      string? HuellaPayload = null);
  ```
- El parámetro opcional con valor por defecto `null` mantiene compatibilidad binaria/fuente con cualquier constructor existente y permite deserializar sin fallo registros JSON históricos en `programas.idempotencia_operaciones.respuesta_json`.
- `RegistrarMovimientoPresupuestoInternoCommandHandler` pasa `huella` (ya calculada con `HuellaIdempotencia.Calcular(...)`) al construir `MovimientoPresupuestoInternoAcuseDto`, quedando persistida en `respuesta_json` y devuelta tanto en la respuesta inicial como en cada replay `200 OK`.

### 2. Lectura no mutante de idempotencia y verificación de pertenencia sin migraciones
- Se agrega un DTO de lectura inmutable en `IIdempotenciaOperacionStore.cs`:
  ```csharp
  public sealed record RegistroIdempotenciaLectura<TResponse>(
      TResponse Respuesta,
      string HuellaPayload,
      int EstadoHttp,
      DateTimeOffset FechaCreacion);
  ```
  y el método en `IIdempotenciaOperacionStore`:
  ```csharp
  Task<RegistroIdempotenciaLectura<TResponse>?> ObtenerAsync<TResponse>(
      string claveIdempotencia,
      string operacion,
      CancellationToken cancellationToken = default)
      where TResponse : class;
  ```
- `IdempotenciaOperacionStore.ObtenerAsync` consulta `programas.idempotencia_operaciones` con `AsNoTracking()` por `(clave_idempotencia, operacion)` aprovechando el índice único `ux_idempotencia_operaciones_clave_operacion` (O(log n), sin mutaciones ni bloqueos).
- **Aislamiento por `programaBecaId` sin nueva columna:** `programas.idempotencia_operaciones` no almacena `programa_beca_id`, pero `respuesta_json` contiene `movimientoId` y `programas.movimientos_presupuestarios` tiene `id` (PK) y `programa_beca_id`.
  - Se añade `Task<bool> ExisteMovimientoEnProgramaAsync(Guid programaBecaId, Guid movimientoId, CancellationToken cancellationToken = default)` a `IProgramaInternoReader` (implementado en `ProgramaInternoReader` con `AsNoTracking().AnyAsync(...)`).
  - `ObtenerMovimientoPresupuestoPorClaveQueryHandler`:
    1. Valida `programaBecaId != Guid.Empty` (`ArgumentException` → `400 SOLICITUD_INVALIDA`) y normaliza `clave` con `HuellaIdempotencia.NormalizarClave(query.ClaveIdempotencia)` (`IdempotencyKeyRequeridaException` → `400 IDEMPOTENCY_KEY_REQUERIDA`).
    2. Llama a `_idempotenciaStore.ObtenerAsync<MovimientoPresupuestoInternoAcuseDto>(claveNormalizada, RegistrarMovimientoPresupuestoInternoCommandHandler.OperacionIdempotencia, cancellationToken)`.
    3. Si es `null`, lanza `MovimientoPresupuestoNoEncontradoException` (`404 MOVIMIENTO_PRESUPUESTO_NO_ENCONTRADO`).
    4. Verifica `_programaInternoReader.ExisteMovimientoEnProgramaAsync(query.ProgramaBecaId, lectura.Respuesta.MovimientoId, cancellationToken)`. Si es `false`, lanza `MovimientoPresupuestoNoEncontradoException` (`404 MOVIMIENTO_PRESUPUESTO_NO_ENCONTRADO`), evitando fugas entre programas.
    5. Devuelve `lectura.Respuesta with { HuellaPayload = string.IsNullOrWhiteSpace(lectura.Respuesta.HuellaPayload) ? lectura.HuellaPayload : lectura.Respuesta.HuellaPayload }`, garantizando que `huellaPayload` siempre esté poblado incluso para registros previos al cambio.

### 3. Ruta HTTP, codificación URL y autorización PBAC
- En `ProgramasInternosController`:
  ```csharp
  [HttpGet("{programaBecaId:guid}/movimientos-presupuesto/por-clave/{clave}")]
  [Authorize(Policy = PermisosPrograma.Leer)]
  ```
- ASP.NET Core decodifica automáticamente el segmento de ruta `{clave}` (compatible con `Uri.EscapeDataString(claveIdempotencia)` en `MovimientosPresupuestoProgramaClient.ConsultarAsync`).
- Se registra `ObtenerMovimientoPresupuestoPorClaveQueryHandler` en `Ascenso.Programas.Application/DependencyInjection.cs` e inyecta en `ProgramasInternosController`.
- Se agrega `MovimientoPresupuestoNoEncontradoException` en `Ascenso.Programas.Domain/Excepciones/` heredando de `DomainException` con `CodigoError = "MOVIMIENTO_PRESUPUESTO_NO_ENCONTRADO"` y `EstadoHttp = 404` (traducido automáticamente por `ManejadorExcepcionesDominio`).

### 4. Estrategia de pruebas y documentación
- En `ContratosInternosApiIntegrationTests`:
  - Actualizar el doble en memoria `IdempotenciaStoreEnMemoria` para implementar `ObtenerAsync` conservando `HuellaPayload`.
  - Agregar `GET /internal/v1/programas/{programaId}/movimientos-presupuesto/por-clave/{clave}` al recorrido de seguridad (`401`/`403 PERMISO_DENEGADO`).
  - Cubrir `200 OK` (incluyendo clave con caracteres codificados en URL como `:` / espacios / `%20`), `400`, `404` (inexistente y programa distinto), y en `POST` cubrir `400 VALIDACION_INVALIDA`, `404 PROGRAMA_BECA_NO_ENCONTRADO` y aserción explícita de `huellaPayload`.
- En `IdempotenciaMovimientosPostgreSqlTests` (Testcontainers `postgres:16-alpine`):
  - Seguir el patrón determinista (`RelojFijo`) de `IdempotenciaReservasPostgreSqlTests` ejecutando migraciones reales sobre PostgreSQL 16.
  - Verificar los 5 escenarios: ACK durable + replay `200`, `409 IDEMPOTENCY_KEY_CONFLICTO`, fallo financiero sin contaminar `idempotencia_operaciones`, reconciliación `GET /por-clave/{clave}` (`200` + `404` en ausente/otro programa) y colisión concurrente sobre `ux_idempotencia_operaciones_clave_operacion`.

## Risks / Trade-offs

- **Claves con `/` codificado (`%2F`) en URL:** En Kestrel/ASP.NET Core, un `%2F` en un segmento de ruta estándar `{clave}` puede ser rechazado o interpretado como separador según el proxy. Las claves de `MS-BEC` usan prefijos con guiones y UUIDs (`desembolso-confirmado-...`, `suspension-...`), sin `/`. Se documentará en `docs/contratos/ms-prg/movimientos-presupuesto.md` la recomendación de no usar `/` en `Idempotency-Key`.
- **Diferencia histórica de código `409` vs `422` para reglas financieras:** `MS-PRG` devuelve `409 Conflict` para `SALDO_COMPROMETIDO_INSUFICIENTE`, `CUPO_COMPROMETIDO_INSUFICIENTE`, `SALDO_SUSPENDIDO_INSUFICIENTE`, `CUPO_SUSPENDIDO_INSUFICIENTE` y `BECA_YA_LIQUIDADA`. Como `MS-BEC` trata cualquier status `!= 200` como fallo cerrado y las pruebas existentes de `MS-PRG` fijan `409`, se conserva `409` y se documenta explícitamente para evitar ambigüedad.
