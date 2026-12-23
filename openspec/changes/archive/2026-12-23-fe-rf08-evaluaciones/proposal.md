# Proposal

## Why

El microservicio `ms-postulaciones` ya expone todos los endpoints de **Registro de Puntuaciones y Comentarios (`RF-08`: HU 8.1 y HU 8.2)** bajo autorización PBAC estricta (`evaluaciones:calificar` y `comites:gestionar`), pero el portal web (`frontend/`) todavía no cuenta con la pantalla `/evaluaciones` dentro de **Evaluación y Comité**. Además, `GET /api/v1/asignaciones-evaluacion/mis-asignaciones` no incluye el identificador de la rúbrica asociada a la convocatoria de la asignación, lo que impediría a un evaluador cargar automáticamente los criterios de evaluación de una asignación `PENDIENTE` (sin borrador previo) sin copiar UUIDs manualmente.

## What Changes

- **Micro-ajuste 100 % aditivo en `Apps/services/ms-postulaciones/` (cero migraciones, cero nuevos puertos, cero endpoints nuevos):**
  - Agregar la propiedad opcional `Guid? RubricaEvaluacionId = null` a `MiAsignacionDto` devuelto por `GET /api/v1/asignaciones-evaluacion/mis-asignaciones`.
  - Resolver `RubricaEvaluacionId` en `ObtenerMisAsignacionesQueryHandler` reutilizando exactamente la misma regla de `GuardarBorradorEvaluacionCommandHandler` (`IComiteEvaluadorRepository.ObtenerPorIdAsync` → `IConsultaRubricaParaEvaluacionRepository.ObtenerPorProgramaYConvocatoriaAsync`), usando exclusivamente puertos ya registrados en DI y consultando una sola vez por cada `convocatoriaId` distinto de la página actual; si la convocatoria no tiene comité o rúbrica vinculada, retornar `null` sin fallar la consulta.
  - Actualizar `AsignacionMapeador.AMiAsignacionDto`, las pruebas unitarias (`ConsultasAsignacionesQueryHandlerTests.cs`) y las pruebas de integración HTTP (`AsignacionesApiIntegrationTests.cs`) para cubrir `rubricaEvaluacionId` resuelto, caché por `convocatoriaId` distinto, caso `null` y preservación de evaluación ciega.
- **Nueva pantalla `/evaluaciones` en `frontend/` (`RF-08`, 100 % PBAC y en español):**
  - **Bloque Evaluador** (protegido con `PermissionGate` / `tienePermiso("evaluaciones:calificar")`):
    - Tablero de **Mis Asignaciones** (`GET /api/v1/asignaciones-evaluacion/mis-asignaciones`) y **Mis Evaluaciones** (`GET /api/v1/evaluaciones/mis-evaluaciones`) con indicadores `KpiCard`, filtros por estado (`EstadoAsignacionEvaluacion` / `EstadoEvaluacion`), paginación (`Pagination`), resolución *best-effort* de nombre/código de convocatoria vía `catalogos-auxiliares.service.ts` y banner explícito de **Evaluación Ciega (`RN-PLT-02`)** sin PII socioeconómica del postulante.
    - **Drawer de Calificación por Asignación:** carga evaluación/borrador existente (`GET /api/v1/evaluaciones/asignaciones/{asignacionEvaluacionId}`) tratando `404 EVALUACION_NO_ENCONTRADA` como estado neutro (*"Sin borrador guardado aún"*); carga automáticamente los criterios de la rúbrica (`evaluacion?.rubricaEvaluacionId ?? asignacion.rubricaEvaluacionId`) mediante `obtenerRubricaPorId(...)` con aviso informativo si es `null`; formulario por criterio con validación cliente alineada 1:1 al backend (`[puntajeMinimo, puntajeMaximo]`, máximo 2 decimales, comentario por criterio `<= 1000` caracteres, comentarios generales `<= 2000` caracteres), cálculo visual en vivo del puntaje total ponderado estimado en escala `[0.00, 100.00]` y aviso de bloqueo automático de rúbrica (`RN-POS-05`).
    - **Acciones de calificación:** guardar borrador (`PUT /api/v1/evaluaciones/asignaciones/{asignacionEvaluacionId}/borrador`) y enviar evaluación definitiva (`Modal` de confirmación irreversible que ejecuta `PUT .../borrador` seguido de `POST .../enviar`, manteniendo modal/drawer abierto con `<ProblemAlert />` ante cualquier error `400`/`403`/`409`/`422`/`503`). Modo solo lectura automático cuando la evaluación está en `ENVIADA_DEFINITIVA` o `INVALIDADA_POR_CONFLICTO`, o la asignación está en `REASIGNADA_POR_CONFLICTO`.
    - **Coevaluadores post-cierre (`RN-PLT-05`):** consulta `GET /api/v1/evaluaciones/postulaciones/{postulacionId}/coevaluadores` (anonimizado, sin `evaluadorId`), tratando `409 PERIODO_REVISION_ABIERTO` y `403 EVALUACION_CONFIDENCIAL` como estados informativos neutros.
  - **Bloque Supervisión** (protegido con `PermissionGate` / `tienePermiso("comites:gestionar")`):
    - Consulta de evaluaciones definitivas e invalidadas por postulación (`GET /api/v1/evaluaciones/postulaciones/{postulacionId}`) por identificador UUID con historial reciente persistido en `localStorage`, mostrando puntaje ponderado, fechas, `motivoInvalidacion` y desglose por criterio (resolviendo nombres de criterios vía `obtenerRubricaPorId` de forma *best-effort*).
- **Integración mínima y aditiva en navegación y middleware de `frontend/`:**
  - `frontend/src/middleware.ts`: añadir `"/evaluaciones"` a `RUTAS_PROTEGIDAS` y `"/evaluaciones/:path*"` a `config.matcher`.
  - `frontend/src/components/evaluacion/evaluacion-subnav.tsx`: añadir la pestaña `/evaluaciones` (`Evaluaciones`), visible con `evaluaciones:calificar` o `comites:gestionar`.
  - `frontend/src/components/layout/topbar.tsx`: añadir `"/evaluaciones"` a `matchPrefixes` del ítem **Evaluación y Comité**, garantizar su visibilidad si el usuario posee cualquiera de `rubricas:gestionar`, `comites:gestionar`, `asignaciones:autorizar_excepcion` o `evaluaciones:calificar`, y resolver dinámicamente su `href` inicial según permisos (`/rubricas` → `/comites` → `/evaluaciones`) para que un evaluador puro aterrice directamente en `/evaluaciones`.
- **Fuera de alcance explícito:** `RF-39` (`/conflictos-interes` y modal de declaración de conflicto de interés), reservado para el siguiente PR; no se crean migraciones EF Core, nuevos puertos ni nuevos endpoints en `ms-postulaciones`, ni se alteran otros microservicios ni `package.json`/`packages.lock.json`.

## Capabilities

### New Capabilities
- `frontend/gestion-evaluaciones`: Pantalla `/evaluaciones` del portal web Ascenso (`RF-08`: HU 8.1 y HU 8.2), nativa en PBAC (`evaluaciones:calificar` y `comites:gestionar`), con bandeja paginada de asignaciones y evaluaciones propias, evaluación ciega (`RN-PLT-02`), drawer de calificación por criterios con carga automática de rúbrica y cálculo ponderado estimado, guardado de borrador, envío definitivo irreversible, consulta anonimizada de coevaluadores post-cierre (`RN-PLT-05`), bloque de supervisión de evaluaciones por postulación con historial reciente en `localStorage`, e integración aditiva en `middleware.ts`, `evaluacion-subnav.tsx` y `topbar.tsx`.

### Modified Capabilities
- `ms-pos/comites`: Extender de forma estrictamente aditiva el requisito *Asignaciones propias del evaluador con evaluación ciega* (`GET /api/v1/asignaciones-evaluacion/mis-asignaciones`) para incluir `rubricaEvaluacionId` (`Guid?`, nulo cuando la convocatoria no tiene comité o rúbrica vinculada) preservando la evaluación ciega sin exponer identidad del postulante ni de coevaluadores.

## Impact

- **Backend afectado (`Apps/services/ms-postulaciones/` — micro-ajuste estrictamente aditivo):**
  - `Ascenso.Postulaciones.Application/Asignaciones/DTOs/MiAsignacionDto.cs`
  - `Ascenso.Postulaciones.Application/Asignaciones/DTOs/AsignacionMapeador.cs`
  - `Ascenso.Postulaciones.Application/Asignaciones/Consultas/ObtenerMisAsignaciones/ObtenerMisAsignacionesQueryHandler.cs`
  - `tests/Ascenso.Postulaciones.Application.Tests/RF06_Comites/ConsultasAsignacionesQueryHandlerTests.cs`
  - `tests/Ascenso.Postulaciones.IntegrationTests/RF06_Comites/AsignacionesApiIntegrationTests.cs`
  - Verificación de fábricas DI ya compatibles (`PostulacionesWebApplicationFactory.cs`, `SwaggerApiTests.cs`, `EnsambladoApiTests.cs`, `PostulacionesInternasControllerTests.cs`): todas registran ya `IComiteEvaluadorRepository` e `IConsultaRubricaParaEvaluacionRepository`.
- **Frontend afectado (`frontend/src/`):**
  - Contratos y servicios: `lib/api/ms-pos/types.ts`, `lib/api/ms-pos/asignaciones.service.ts`, `lib/api/ms-pos/evaluaciones.service.ts` (nuevo).
  - Navegación y seguridad: `middleware.ts`, `components/evaluacion/evaluacion-subnav.tsx`, `components/layout/topbar.tsx`.
  - Módulo `/evaluaciones`: `app/(dashboard)/evaluaciones/page.tsx`, `components/evaluaciones/evaluaciones-view.tsx`, `components/evaluaciones/calificacion-drawer.tsx`, `components/evaluaciones/confirmar-envio-modal.tsx`, `components/evaluaciones/coevaluadores-panel.tsx`, `components/evaluaciones/supervision-evaluaciones-panel.tsx`, `components/evaluaciones/evaluaciones-utils.ts`.
- **Sin cambios / Prohibiciones garantizadas:** cero migraciones EF Core, cero nuevos puertos de repositorio, cero cambios en `RubricasController`, `packages.lock.json`, `package.json`, `package-lock.json`, `compose.yaml`, `deploy/keycloak/`, `.env.local`, ni en `ms-becas`, `ms-prg`, `ms-plt`, `ms-aud` o módulos de otros compañeros en `frontend/`.
