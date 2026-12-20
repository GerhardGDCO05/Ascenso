# Bitácora de Cierre — `rf38-2-int1-msplt` (RF-38 / HU 38.2)

- **Fecha:** 2026-12-20
- **Rama:** `feature/hu-38-2-ms-plt-activacion-periodo-actual` (base `origin/develop` `34fc51a`)
- **Microservicio:** `MS-PLT` (`Apps/services/ms-plt/`)
- **Objetivo:** Activación manual atómica e irreversible del siguiente periodo académico vigente (`RN-PLT-04`, estrategia `C7`), alerta preventiva en hora local institucional (`America/Caracas`, `UTC-4`) y continuidad de trámites asociados al `periodoAcademicoId` saliente.

## Resumen de implementación

### 1. Dominio
- Permiso atómico sensible `calendario:activar_periodo` (`01950000-0000-7000-8000-000000000126`) agregado a `CatalogoRbacSistema` y asignado por defecto únicamente a `DIRECCION`.
- Método `Rol.AsegurarPermisoSemilla(...)` para incorporar idempotentemente permisos nuevos en roles de sistema existentes.
- Excepciones `TransicionPeriodoInvalidaException` (`409 TRANSICION_INVALIDA`) y `ConfirmacionActivacionPeriodoRequeridaException` (`400 CONFIRMACION_ACTIVACION_REQUERIDA`).
- `PeriodoAcademico.MarcarComoVigente(...)` y `MarcarComoFinalizado(...)` actualizados con validación previa de auditoría y registro de `PeriodoAcademicoActivadoEvento` directamente en la raíz del agregado.
- Servicios puros `RelojCalendarioInstitucional` (`America/Caracas`, `UTC-4`) y `PoliticaActivacionCalendario` (secuencia estricta sin saltos, soporte de arranque inicial sin vigente y cálculo determinista de alerta preventiva).
- Puerto `IPublicadorEventosPlataforma` extendido con `PublicarPeriodoAcademicoActivadoAsync`.

### 2. Aplicación
- DTOs `EstadoActivacionCalendarioDto` y `ResultadoActivacionPeriodoDto`.
- Payload `PeriodoAcademicoActivadoPayload` y publicación post-commit tolerante a fallos en `CalendarioAplicacionHelper`.
- `ObtenerEstadoActivacionCalendarioQueryHandler` (lectura sin mutaciones) y `ActivarPeriodoAcademicoCommandHandler` (prioridad: autenticación → `ConfirmacionExplicita` → validator → existencia → transición secuencial → versiones optimistas → doble flush secuencial dentro de `IUnitOfWork.EjecutarEnTransaccionAsync` para evitar colisiones de batching EF Core con `ux_periodos_academicos_unico_actual`).

### 3. Infraestructura
- `InicializadorSemillaRbac.SembrarAsync` actualizado para propagar únicamente permisos recién agregados al catálogo (`permisosNuevos`) sobre roles `EsSistema` previos, preservando revocaciones configurables de HU 37.1.
- `PublicadorEventosPlataformaMassTransit` y `PublicadorEventosPlataformaSinOperacion` implementados para `PeriodoAcademicoActivado`.

### 4. API REST, Documentación y Pruebas
- Política PBAC `ActivacionPeriodoCalendario` (`calendario:activar_periodo`) registrada en `PoliticasPermisosPlataforma` y `Program.cs`.
- Endpoints protegidos con PBAC + `FiltroSegundoFactorRequerido` (sin OTP) en `PeriodosAcademicosController`:
  - `GET /api/v1/periodos-academicos/estado-activacion`
  - `POST /api/v1/periodos-academicos/{periodoAcademicoId:guid}/activar`
- Permiso `calendario:activar_periodo` documentado en `docs/est_ndar_de_permisos_y_realm.md` §4.

## Auditoría y Correcciones (`A.1–A.4`)
- **A.1:** Registro de `PeriodoAcademicoActivadoEvento` movido a la raíz del agregado `PeriodoAcademico.MarcarComoVigente(...)` con validación de consistencia entre `periodoSalienteId` y `codigoSaliente`.
- **A.2:** Validación temprana de `usuarioActorId != Guid.Empty` y `fechaUtc != default` antes de mutar `Estado`/`EsActual`.
- **A.3:** Siembra evolutiva acotada a `permisosNuevos` para no revertir personalizaciones RBAC de HU 37.1 en reinicios posteriores.
- **A.4:** Pruebas alineadas estrictamente a `docs/est_ndar_de_testing_net_ddd_hexagonal .md` (1 regla por prueba, cero `if`/`try-catch` mediante `Record.ExceptionAsync`, literales fijos en `Assert`, fronteras `23:59:59 UTC-4` vs `00:00:00 UTC-4` y prioridad entre reglas).

## Verificación final (CI `Release --warnaserror`)
- `dotnet restore --locked-mode`: OK
- `dotnet build --no-restore --configuration Release --warnaserror`: 0 advertencias, 0 errores
- `dotnet format --verify-no-changes --no-restore` (archivos tocados): OK
- `Domain.Tests`: **181/181**
- `Application.Tests`: **176/176**
- `ArchitectureTests`: **11/11**
- `IntegrationTests`: **123/123**
- **Total:** **491/491 pruebas superadas** (`0` fallidas, `0` omitidas)
- `openspec validate rf38-2-int1-msplt --strict`: válido
