# Proposal: Gestión de Periodos Académicos, Secuencia, Mutabilidad y Contratos Internos (RF-38 / HU 38.1)

## Why

La plataforma **Ascenso** requiere una fuente única temporal institucional (`PeriodoAcademico` en `MS-PLT`) a la que se vinculan programas, convocatorias (`RF-02`), costos de matrícula (`RF-14`), becas, reportes académicos (`RF-24`) y renovaciones (`RF-26`). Actualmente `MS-PLT` no implementa el módulo de calendario académico ni los endpoints internos `GET /internal/v1/periodos-academicos/{id}` y `GET /internal/v1/periodos-academicos/actual` que ya consumen los clientes HTTP de `MS-PRG`, `MS-POS` y `MS-BEC`.

Implementar **HU 38.1** en `MS-PLT` resuelve la creación, consulta histórica, edición controlada por estado y protección contra borrado de periodos académicos, respetando el solapamiento de fechas de las 6 universidades aliadas (gobernado por `OrdenSecuencia`) y desbloqueando la integración síncrona real del ecosistema. La activación manual atómica del periodo vigente (`C7`) y la alerta preventiva quedarán aisladas en la siguiente entrega (**HU 38.2**).

## What Changes

- **Dominio (`Ascenso.Plataforma.Domain/Calendario`):**
  - Enum `EstadoPeriodo` con los valores oficiales del repositorio: `Programado` (`PROGRAMADO`), `Vigente` (`VIGENTE`) y `Finalizado` (`FINALIZADO`), alineados con `docs/est_ndar_de_permisos_y_realm.md` §6, `MS-PRG` y `MS-POS`.
  - Agregado raíz `PeriodoAcademico` (hereda de `EntidadAuditable`) con `Codigo` normalizado único, `Nombre`, `OrdenSecuencia` (entero positivo único), `FechaInicio` y `FechaFin` (`FechaInicio < FechaFin`, permitiendo solapamiento entre periodos consecutivos), `Estado`, `EsActual` y `MotivoUltimaExtension`.
  - Reglas de mutabilidad estrictas por estado:
    - `PROGRAMADO`: editable libremente en `Codigo`, `Nombre`, `OrdenSecuencia`, `FechaInicio` y `FechaFin`; habilita asociar anticipadamente futuras convocatorias, aranceles y ventanas de renovación.
    - `VIGENTE`: `Codigo`, `OrdenSecuencia` y `FechaInicio` son inmutables (`409 PERIODO_INMUTABLE`); permite actualizar `FechaFin` (y `Nombre`) manteniendo `FechaInicio < FechaFin` exigiendo un motivo obligatorio (`400 MOTIVO_EXTENSION_REQUERIDO`).
    - `FINALIZADO`: completamente inmutable (`409 PERIODO_INMUTABLE`).
  - Protección contra borrado físico: ningún periodo `VIGENTE`, `FINALIZADO` ni `PROGRAMADO` referenciado en el ecosistema puede eliminarse (`409 PERIODO_EN_USO`).
  - Eventos de dominio `PeriodoAcademicoCreadoEvento` y `PeriodoAcademicoActualizadoEvento` (con snapshot antes/después, actor, fecha UTC y motivo) y excepciones de dominio tipadas.
- **Aplicación (`Ascenso.Plataforma.Application/Calendario`):**
  - Comandos CQRS-Lite: `CrearPeriodoAcademicoCommand`, `ActualizarPeriodoAcademicoCommand` (con control de concurrencia optimista `Version` → `409 CONCURRENCY_CONFLICT`) y `EliminarPeriodoAcademicoCommand` (validando uso vía puerto `IVerificadorUsoPeriodoAcademico`).
  - Consultas CQRS-Lite: `ListarPeriodosAcademicosQuery` (ordenados por `OrdenSecuencia` ascendente, filtro opcional por `estado`), `ObtenerPeriodoAcademicoPorIdQuery` y `ObtenerPeriodoAcademicoActualQuery`.
  - Difusión asíncrona tolerante a fallos post-commit hacia `MS-AUD` (`IPublicadorAuditoria`) y RabbitMQ (`IPublicadorEventosPlataforma`).
- **Infraestructura (`Ascenso.Plataforma.Infrastructure`):**
  - Tabla `plataforma.periodos_academicos` con índices únicos `ux_periodos_academicos_codigo`, `ux_periodos_academicos_orden_secuencia`, índice único parcial `ux_periodos_academicos_unico_actual` (`WHERE es_actual = true`, `RN-PLT-04`), restricción `CHECK (fecha_inicio < fecha_fin)` y migración EF Core.
  - Repositorio `PeriodoAcademicoRepository`, traducción de violaciones únicas de PostgreSQL en `TraductorExcepcionesPersistencia`, adaptador por defecto `VerificadorUsoPeriodoAcademicoSinOperacion` y contratos MassTransit (`PeriodoAcademicoCreadoPayload`, `PeriodoAcademicoActualizadoPayload`).
- **API REST y Contratos Internos (`Ascenso.Plataforma.Api`):**
  - `PeriodosAcademicosController` (`/api/v1/periodos-academicos`):
    - Lectura (`GET`, `GET /{id:guid}`, `GET /actual`) para usuarios internos autenticados.
    - Escritura (`POST`, `PUT /{id:guid}`, `DELETE /{id:guid}`) protegida con política PBAC `PoliticaGestionCalendario` (`calendario:gestionar`, ya sembrado en `CatalogoRbacSistema`) y `FiltroSegundoFactorRequerido` (2FA obligatorio, sin OTP).
  - `PeriodosAcademicosInternosController` (`/internal/v1/periodos-academicos`):
    - `GET /internal/v1/periodos-academicos/{id:guid}` (contrato exacto §6 de `est_ndar_de_permisos_y_realm.md` para `MS-PRG`).
    - `GET /internal/v1/periodos-academicos/actual` (compatible con `MS-POS`, `MS-PRG` y `MS-BEC`, respondiendo `404` si aún no existe periodo vigente).

## Capabilities

### New Capabilities
- `ms-plt/calendario-academico`: Gestión del calendario académico institucional en `MS-PLT` (creación, consulta histórica ordenada, edición controlada por estado con extensión auditada de `fechaFin`, protección contra borrado de periodos en uso, control de concurrencia optimista, publicación de eventos y contratos internos de lectura para el ecosistema).

### Modified Capabilities
- Ninguna especificación existente de otros módulos de `MS-PLT` se altera; se reutiliza el permiso `calendario:gestionar` ya sembrado en `CatalogoRbacSistema` (`ms-plt/rbac`).

## Impact

- **Alcance estricto:** únicamente archivos dentro de `Apps/services/ms-plt/` y `openspec/`. No modifica `MS-PRG`, `MS-POS`, `MS-BEC` ni `deploy/keycloak/ascenso-realm.json`.
- **Migración de base de datos:** agrega la tabla `plataforma.periodos_academicos` mediante una nueva migración EF Core aditiva y sin impacto sobre tablas existentes.
- **Integración habilitada:** al desplegar `MS-PLT`, los clientes existentes `PeriodoAcademicoClient` de `MS-PRG` y `MS-POS` pueden resolver `GET /internal/v1/periodos-academicos/{id}` y `GET /internal/v1/periodos-academicos/actual` con el esquema JSON y estados oficiales (`PROGRAMADO`, `VIGENTE`, `FINALIZADO`).
- **Alineación con roadmaps:** corresponde a la primera parte (HU 38.1) del único requerimiento pendiente del Integrante 1 (`RF-38` en `openspec/roadmaps/por_integrante.md` y `openspec/roadmaps/por_microservicio.md`); el check `[x] RF-38` definitivo se marcará al completar HU 38.2.
