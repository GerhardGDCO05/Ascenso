# Proposal

## Why

El microservicio `ms-postulaciones` ya expone los 12 endpoints públicos productivos de **Consolidación, Ranking, Resolución de Empates y Lista de Espera (`RF-09`: HU 9.1 y HU 9.2; `RF-10`: HU 10.1 y HU 10.2)** en `ResultadosConsolidadosController`, `RankingsController` y `ListaEsperaController` bajo autorización PBAC (`evaluaciones:leer_resultados` y `evaluaciones:consolidar`), pero el portal web (`frontend/`) aún no ofrece la interfaz para consolidar puntuaciones definitivas, revisar discrepancias, evaluar el ranking con su línea de corte por cupo y presupuesto, resolver empates o casos límite ni gestionar la lista de espera FIFO y sus promociones por vacante. Incorporar esta vista unificada en `/ranking` —100 % en `frontend/`— cierra el ciclo completo del bloque **Evaluación y Comité** junto con `/rubricas`, `/comites`, `/evaluaciones` y `/conflictos-interes` sin modificar ningún microservicio backend ni el catálogo RBAC existente.

## What Changes

- **Contratos reales 1:1 y dos servicios dedicados en `frontend/src/lib/api/ms-pos/`:**
  - Extender de forma estrictamente aditiva `frontend/src/lib/api/ms-pos/types.ts` con los 4 enums reales (`EstadoRanking`, `ClasificacionRanking`, `TipoCasoLimite`, `EstadoListaEspera`), los 9 DTOs de respuesta y los 4 contratos de solicitud 1:1 con `ms-postulaciones`, sin `any` ni `@ts-ignore`.
  - Crear `frontend/src/lib/api/ms-pos/consolidacion-ranking.service.ts` consumiendo exclusivamente vía `@/lib/api/client` (proxy BFF `"postulaciones"`) los 7 endpoints reales de consolidación y ranking:
    - `POST /api/v1/resultados-consolidados/postulaciones/{postulacionId}` (`201`/`200`, consolidar o recalcular resultado consolidado).
    - `POST /api/v1/resultados-consolidados/postulaciones/{postulacionId}/discrepancia/revisar` (`{ comentario }`, `10..1000` caracteres).
    - `GET /api/v1/resultados-consolidados/postulaciones/{postulacionId}` (`DetalleResultadoConsolidadoDto` con `NotaEvaluacionIndividualDto[]`).
    - `GET /api/v1/resultados-consolidados/convocatorias/{convocatoriaId}?alertaDiscrepancia&discrepanciaRevisada&pagina&tamano`.
    - `GET /api/v1/rankings/convocatorias/{convocatoriaId}?clasificacion&pagina&tamano` (`RankingConvocatoriaDto`).
    - `POST /api/v1/rankings/convocatorias/{convocatoriaId}/casos-limite/resolver` (`{ postulacionesSeleccionadasIds, justificacion }`).
    - `POST /api/v1/rankings/convocatorias/{convocatoriaId}/confirmar` (`{ confirmarConAdvertenciaDiscrepancias }`).
  - Crear `frontend/src/lib/api/ms-pos/lista-espera.service.ts` consumiendo exclusivamente vía `@/lib/api/client` (proxy BFF `"postulaciones"`) los 5 endpoints reales de lista de espera:
    - `GET /api/v1/lista-espera/convocatorias/{convocatoriaId}?estado&pagina&tamano` (`ListaEsperaConvocatoriaDto`).
    - `GET /api/v1/lista-espera/convocatorias/{convocatoriaId}/siguiente` (`EntradaListaEsperaDto` o `404 LISTA_ESPERA_SIN_CANDIDATOS`).
    - `POST /api/v1/lista-espera/convocatorias/{convocatoriaId}/vacantes-liberadas` (`{ motivoVacante? }`, hasta `500` caracteres).
    - `POST /api/v1/lista-espera/convocatorias/{convocatoriaId}/entradas/{entradaListaEsperaId}/promover` (`{ motivoPromocion? }`, hasta `500` caracteres).
    - `POST /api/v1/lista-espera/convocatorias/{convocatoriaId}/promover-siguiente` (`{ motivoPromocion? }`, hasta `500` caracteres).
- **Ruta protegida `/ranking`, estado persistente en URL y navegación unificada:**
  - Crear `frontend/src/app/(dashboard)/ranking/page.tsx` como Server Component (`<= 15` líneas) que resuelve `await searchParams` de Next.js 15 (`programaId`, `convocatoriaId`, `tab`), sin `useSearchParams` sin `<Suspense>`, y sincroniza en cliente la selección de programa, convocatoria y pestaña (`?programaId=...&convocatoriaId=...&tab=consolidacion|ranking|lista-espera`) para preservar el estado al recargar.
  - Registrar `"/ranking"` en `RUTAS_SOLO_EQUIPO_INTERNO` y `"/ranking/:path*"` en `config.matcher` de `frontend/src/middleware.ts`.
  - Actualizar `frontend/src/components/layout/topbar.tsx` de forma mínima y aditiva: añadir `"/ranking"` a `matchPrefixes` de **Evaluación y Comité**, agregar `"evaluaciones:leer_resultados"` y `"evaluaciones:consolidar"` a `PERMISOS_EVALUACION_COMITE`, y extender `resolverHrefEvaluacionComite` con prioridad `/rubricas` → `/comites` → `/evaluaciones` → `/conflictos-interes` → `/ranking` (habilitando el acceso a perfiles de solo lectura como `AUDITOR_INTERNO` o perfiles con permisos de consolidación).
  - Actualizar `frontend/src/components/evaluacion/evaluacion-subnav.tsx` agregando la 5.ª pestaña **"Ranking y Selección"** (`/ranking`) con `permisos: ["evaluaciones:leer_resultados", "evaluaciones:consolidar"]`.
- **Autorización PBAC estricta (100 % frontend) y privacidad sin PII (`RN-PLT-02`):**
  - Proteger `/ranking` con `PermissionGate` para `evaluaciones:leer_resultados` o `evaluaciones:consolidar`, mostrando un aviso neutro en español sin disparar consultas a `ms-postulaciones` si faltan ambos permisos.
  - Operar en modo **solo lectura** para usuarios que solo poseen `evaluaciones:leer_resultados` (como `AUDITOR_INTERNO`): ocultar todo control de mutación y **no renderizar columnas vacías de "Acciones"** en las tablas.
  - Proteger todas las acciones de mutación (`consolidar`, `revisar discrepancia`, `resolver caso límite`, `confirmar ranking`, `registrar vacante liberada`, `promover`) con `PermissionGate` para `evaluaciones:consolidar`.
  - Hidratar *best-effort* el diccionario `postulacionId → codigoPostulacion` vía `listarPostulacionesEquipo({ convocatoriaId, tamanioPagina: 100 })` descartando estrictamente toda PII, resolver nombres de actores internos con `useDirectorioUsuarios` y recurrir a `truncarGuid` únicamente como último respaldo.
- **Vista `/ranking` en 3 sub-pestañas compartiendo selector superior (`frontend/src/components/ranking/`):**
  - Encabezado compartido con `EvaluacionSubnav`, `SelectorPrograma` y `SelectorConvocatoria` (reutilizando `ComboboxBuscable`).
  - **Pestaña 1 — Consolidación y Discrepancias:** filtros `alertaDiscrepancia` y `discrepanciaRevisada`, tabla paginada (`Pagination`) con indicador de excepción de evaluador único y estado de revisión de discrepancia, acción **Consolidar / Recalcular postulación** con `SelectorPostulacion` (`estado="EN_EVALUACION"`), drawer de detalle con evaluaciones definitivas individuales (`NotaEvaluacionIndividualDto[]`) sin PII, y modal de revisión de discrepancia (`10..1000` caracteres).
  - **Pestaña 2 — Ranking, Corte y Empates:** `KpiCard` diferenciadas para estado `PROVISIONAL` (`disponibilidad !== null`, mostrando cupos y presupuesto efectivos vs. comprometido por renovaciones) y estado `CONFIRMADO` (`disponibilidad === null`, fotografía inmutable con totales, monto dentro de cupo, fecha y confirmador sin asumir `disponibilidad`), tabla paginada filtrable por `clasificacion` con badges de línea de corte, empate, discrepancia y caso límite, panel/modal de resolución de caso límite/empate (`postulacionesEnCasoLimiteActivo`, cupos y presupuesto disponibles, justificación `10..1000`, manejo de `403 CONFLICTO_INTERES_DECISOR`, `409 CASO_LIMITE_YA_RESUELTO` y `422 SELECCION_CASO_LIMITE_EXCEDE_DISPONIBILIDAD`), y modal de confirmación de ranking con checkbox obligatorio ante discrepancias sin revisar en corte.
  - **Pestaña 3 — Lista de Espera:** 4 `KpiCard` globales (`totalEnListaEspera`, `totalEnEspera`, `totalElegiblesPorVacante`, `totalPromovidas`), tarjeta destacada del siguiente candidato en orden (`GET .../siguiente`, tratando `404 LISTA_ESPERA_SIN_CANDIDATOS` como `EmptyState` neutro), tabla FIFO paginada filtrable por `estado`, modal de vacante liberada (`motivoVacante` opcional `<= 500` con ayuda operativa aclarando que no se muestra en tabla), modales de promoción (siguiente en orden y por entrada con `motivoPromocion` opcional `<= 500`), visualización del resultado `PromocionListaEsperaDto` (`habilitadaParaAdjudicacion` + disponibilidad verificada) y manejo explícito de `409` (`ORDEN_LISTA_ESPERA_VIOLADO`, `SIN_CUPO_DISPONIBLE_PROMOCION`), `422` (`PRESUPUESTO_INSUFICIENTE_PROMOCION`) y `503` (`DEPENDENCIA_NO_DISPONIBLE`).
- **Etiquetas de dominio, formateo consistente y lenguaje ubicuo:**
  - Extender `frontend/src/components/evaluacion/etiquetas-dominio.ts` con etiquetas en español natural y variantes de `Badge` para `EstadoRanking`, `ClasificacionRanking`, `TipoCasoLimite` y `EstadoListaEspera`, y ampliar `frontend/src/lib/api/problem-details.ts` con títulos legibles de los códigos RFC 7807 de RF-09 y RF-10.
  - Formatear consistentemente montos en USD (`numeric(18,2)`), puntajes a 2 decimales y fechas en español (`es-VE` / `America/Caracas`), reutilizando los componentes de `frontend/src/components/ui/` y el sistema visual de `docs/design_system.md`, sin mostrar valores `UPPER_SNAKE_CASE`, códigos internos ni jerga técnica en la UI.
- **Fuera de alcance explícito:** cero cambios en `Apps/services/`, `package.json`, `package-lock.json`, `compose.yaml`, `deploy/keycloak/`, `.env.local` ni en módulos de otros integrantes dentro de `frontend/`.

## Capabilities

### New Capabilities
- `frontend/gestion-ranking-lista-espera`: Pantalla unificada `/ranking` en 3 sub-pestañas (**Consolidación y Discrepancias**, **Ranking, Corte y Empates**, **Lista de Espera**) para `RF-09` y `RF-10`, conectada 1:1 con los 12 endpoints públicos de `ms-postulaciones` vía proxy BFF `"postulaciones"`, con autorización PBAC estricta (incluido modo solo lectura sin columna vacía de acciones), sincronización de estado en URL (`?programaId&convocatoriaId&tab`), privacidad ciega sin PII, manejo explícito de errores RFC 7807 y lenguaje ubicuo 100 % en español.

### Modified Capabilities
- `frontend/bootstrap-nextjs`: Actualizar el requisito de visibilidad y resolución de entrada de **Evaluación y Comité** en `Topbar` para incorporar los permisos `evaluaciones:leer_resultados` y `evaluaciones:consolidar`, incluir la 5.ª ruta `/ranking` en `matchPrefixes` y extender la prioridad de entrada inicial a `/rubricas` → `/comites` → `/evaluaciones` → `/conflictos-interes` → `/ranking`.

## Impact

- **Nuevos archivos previstos en `frontend/src/`:**
  - `lib/api/ms-pos/consolidacion-ranking.service.ts`
  - `lib/api/ms-pos/lista-espera.service.ts`
  - `app/(dashboard)/ranking/page.tsx`
  - `components/ranking/ranking-utils.ts`
  - `components/ranking/ranking-view.tsx`
  - `components/ranking/consolidacion-tab.tsx`
  - `components/ranking/detalle-consolidacion-drawer.tsx`
  - `components/ranking/revisar-discrepancia-modal.tsx`
  - `components/ranking/ranking-corte-tab.tsx`
  - `components/ranking/resolver-caso-limite-modal.tsx`
  - `components/ranking/confirmar-ranking-modal.tsx`
  - `components/ranking/lista-espera-tab.tsx`
  - `components/ranking/vacante-liberada-modal.tsx`
  - `components/ranking/promover-candidato-modal.tsx`
- **Archivos existentes modificados de forma mínima y aditiva en `frontend/src/`:**
  - `lib/api/ms-pos/types.ts`
  - `lib/api/problem-details.ts`
  - `components/evaluacion/etiquetas-dominio.ts`
  - `components/evaluacion/evaluacion-subnav.tsx`
  - `components/layout/topbar.tsx`
  - `middleware.ts`
- **Aislamiento estricto garantizado:** cero modificaciones en `Apps/services/`, `package.json`, `package-lock.json`, `compose.yaml`, `deploy/keycloak/`, `.env.local`, ni en módulos de otros integrantes (`donantes/`, `universidades/`, `programas/`, `presupuesto/`, `becas/`, `convocatorias/`, `postulaciones/`, `administracion/`, `consultas/`).
