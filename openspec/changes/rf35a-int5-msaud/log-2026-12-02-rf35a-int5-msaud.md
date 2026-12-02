# Registro de Auditoría — Cambio: rf35a-int5-msaud

- **Fecha de ejecución:** 2 de diciembre de 2026 (UTC-4)
- **Cambio:** `rf35a-int5-msaud`
- **Historia de usuario:** `HU-35A` — Registro automático e inmutable de bitácora de decisiones (`RF-35`, _Debe tener_)
- **Integrante:** 5 (`int5`)
- **Microservicio:** `ms-aud` (`MS-AUD` · `Ascenso.Auditoria`)
- **SDK .NET:** `10.0.404`

## Resumen de Actividades

1. **Propuesta OpenSpec:** `proposal.md`, `design.md`, `tasks.md` y el delta `specs/ms-aud/trazabilidad-auditoria/spec.md`, acotados a `HU-35A` tras dividir `RF-35` por historia de usuario (`HU-35B` queda para `rf35b-int5-msaud`).
2. **Dominio (Bloque 1):** `TipoAccionAuditoria`, `DatosDecisionAuditada` (valida usuario resolutor, rol, justificación, entidad y evento de origen; trunca la fecha a microsegundos), `DecisionAuditadaInvalidaException`, `CalculadoraHashAuditoria` (SHA-256, génesis de 64 ceros) y el agregado inmutable `RegistroAuditoria : EntidadInmutable` con `Registrar(...)` y `TieneHashIntegro()`.
3. **Aplicación (Bloque 1):** `RegistrarDecisionAuditadaCommand` y su handler idempotente (bloquea la cadena, descarta `EventoOrigenId` repetidos y encadena con el último eslabón), puertos `IRegistroAuditoriaRepository` e `IUnitOfWork`, reloj con `TimeProvider`.
4. **Persistencia (Bloque 2):** `AuditoriaDbContext` (esquema `audit`), configuración de `registro_auditoria` con índices únicos en `secuencia` y `evento_origen_id`, migración `InicialRegistroAuditoria` con la función `audit.bloquear_modificacion_registro()` y los triggers `BEFORE UPDATE OR DELETE` y `BEFORE TRUNCATE`, repositorio con `pg_advisory_xact_lock` y `UnitOfWork` transaccional.
5. **Mensajería (Bloque 3):** contrato `DecisionAuditable` en `EventoIntegracion<T>` (`Ascenso.Contratos.Auditoria`), `DecisionAuditableConsumidor`, intercambio `Ascenso.Auditoria:DecisionAuditable`, cola `ms-aud.registro-auditoria` con reintentos exponenciales y cola de error para decisiones inválidas. Contrato documentado en `docs/contratos/ms-aud/eventos.md`.

## Decisiones Aplicadas

- Se definió el contrato propio `DecisionAuditable` porque los eventos actuales de `MS-BEC` no incluyen usuario resolutor ni justificación; su publicación se coordina con el Integrante 4.
- La idempotencia se resuelve por `eventId` en el handler más el índice único de `evento_origen_id`, sin tablas de _Inbox_ de MassTransit.
- La fecha de la decisión se trunca a microsegundos (precisión de PostgreSQL) para que el hash recalculado al leer coincida con el calculado al registrar; lo detectaron las pruebas contra PostgreSQL real.
- El reloj se inyecta con `TimeProvider` de .NET en lugar de un puerto `IClock` propio.

## Validación Ejecutada (Salidas Reales)

### 1. Restauración bloqueada (`dotnet restore --locked-mode`)

```text
Restore complete. Exit code 0.
```

### 2. Compilación en Release (`dotnet build -c Release --warnaserror`)

```text
Build succeeded.
```

### 3. Formato (`dotnet format --verify-no-changes`)

```text
Sin cambios pendientes (exit code 0).
```

### 4. Pruebas en Release (`dotnet test -c Release`)

```text
Ascenso.Auditoria.Domain.Tests        43 correctas
Ascenso.Auditoria.Application.Tests    5 correctas
Ascenso.Auditoria.ArchitectureTests    9 correctas
Ascenso.Auditoria.IntegrationTests    12 correctas (8 contra PostgreSQL real con Testcontainers y 4 del consumidor con el arnés de MassTransit)

Test summary: total: 69, failed: 0, succeeded: 69
```

### 5. Validación OpenSpec

```text
openspec validate rf35a-int5-msaud --strict
Change 'rf35a-int5-msaud' is valid
```
