# Bitácora de Cierre — `rf38-1-int1-msplt` (RF-38 / HU 38.1)

- **Fecha de cierre:** 2026-12-20
- **Rama:** `feature/hu-38-1-ms-plt-calendario-academico` (creada desde `origin/develop` `721ee39`)
- **Microservicio:** `MS-PLT` (`Ascenso.Plataforma`)
- **Cambio OpenSpec:** `rf38-1-int1-msplt` → `openspec/specs/ms-plt/calendario-academico/spec.md`

## Resumen de implementación
- **Dominio:** Enum oficial `EstadoPeriodo` (`PROGRAMADO`, `VIGENTE`, `FINALIZADO`), agregado raíz `PeriodoAcademico` (hereda de `EntidadAuditable`) con normalización de código, secuencia positiva única, solapamiento de fechas permitido (`FechaInicio < FechaFin`), mutabilidad estricta por estado (`PROGRAMADO` editable, `VIGENTE` con `Codigo`/`OrdenSecuencia`/`FechaInicio` inmutables y extensión de `FechaFin` con motivo obligatorio, `FINALIZADO` inmutable), bloqueo de eliminación de periodos no programados (`PERIODO_EN_USO`), eventos `PeriodoAcademicoCreadoEvento` / `PeriodoAcademicoActualizadoEvento` y 8 excepciones tipadas.
- **Aplicación:** Casos de uso CQRS-Lite (`CrearPeriodoAcademico`, `ActualizarPeriodoAcademico` con control optimista `Version` → `409 CONCURRENCY_CONFLICT`, `EliminarPeriodoAcademico` con `IVerificadorUsoPeriodoAcademico`, `ListarPeriodosAcademicos`, `ObtenerPeriodoAcademicoPorId`, `ObtenerPeriodoAcademicoActual`), DTOs públicos e internos (`PeriodoAcademicoInternoDto`) y difusión post-commit tolerante a fallos hacia `MS-AUD` y RabbitMQ.
- **Infraestructura:** Tabla `plataforma.periodos_academicos` con migración `20261220044357_AgregarCalendarioAcademico`, índices únicos `ux_periodos_academicos_codigo`, `ux_periodos_academicos_orden_secuencia` y `ux_periodos_academicos_unico_actual` (`WHERE es_actual = true`, `RN-PLT-04`), check constraints, `PeriodoAcademicoRepository`, `VerificadorUsoPeriodoAcademicoSinOperacion` y payloads MassTransit.
- **API REST y Contratos Internos:** `PeriodosAcademicosController` (`/api/v1/periodos-academicos`, lectura autenticada y escritura PBAC `calendario:gestionar` + 2FA sin OTP) y `PeriodosAcademicosInternosController` (`/internal/v1/periodos-academicos/{id}` y `/actual` compatibles con `MS-PRG`, `MS-POS` y `MS-BEC`).

## Auditoría y verificación final (`431/431` en verde)
- Hallazgos de auditoría `A.1` a `A.5` resueltos y verificados en `Release --warnaserror`:
  - `Domain.Tests`: `152/152`
  - `Application.Tests`: `153/153`
  - `ArchitectureTests`: `11/11`
  - `IntegrationTests` (PostgreSQL 17 real, MassTransit, Swagger, PBAC+2FA): `115/115`
  - `dotnet restore --locked-mode`, `dotnet build -c Release --warnaserror`, `dotnet format --verify-no-changes` (archivos tocados), `git diff --check` y `openspec validate --strict`: todos en verde.
