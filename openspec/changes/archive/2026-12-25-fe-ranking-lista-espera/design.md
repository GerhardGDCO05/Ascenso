# Design

## Context

Ver `proposal.md` para el problema y el alcance general. El portal web de **Plataforma ASCENSO** (`frontend/`) corre sobre Next.js 15 App Router, React 19, TypeScript estricto (`strict: true`, `noUncheckedIndexedAccess: true`, `allowJs: false`), Tailwind CSS v4 y Auth.js v5 BFF + Keycloak. Todas las peticiones hacia microservicios transitan obligatoriamente por `@/lib/api/client` (`/api/proxy/<clave>/...`), y los cuatro módulos actuales de **Evaluación y Comité** (`/rubricas`, `/comites`, `/evaluaciones`, `/conflictos-interes`) comparten `EvaluacionSubnav`, `Topbar`, `SelectorPrograma`, `SelectorConvocatoria`, `SelectorPostulacion`, `useDirectorioUsuarios`, `etiquetas-dominio.ts` y el kit UI en `frontend/src/components/ui/`.

En `Apps/services/ms-postulaciones/`, los tres controladores públicos de `RF-09` y `RF-10` ya están implementados y probados en producción:
- `ResultadosConsolidadosController` (`/api/v1/resultados-consolidados`): 4 endpoints (`ConsultaConsolidacion` → `evaluaciones:leer_resultados`; `GestionConsolidacion` → `evaluaciones:consolidar`).
- `RankingsController` (`/api/v1/rankings`): 3 endpoints (`ConsultaConsolidacion` → `evaluaciones:leer_resultados`; `GestionConsolidacion` → `evaluaciones:consolidar`; `ResolucionCasosLimiteRanking` → `evaluaciones:consolidar` o `evaluaciones:calificar` + verificación de Jefatura activa en handler).
- `ListaEsperaController` (`/api/v1/lista-espera`): 5 endpoints (`ConsultaListaEspera` → `evaluaciones:leer_resultados`; `GestionListaEspera` → `evaluaciones:consolidar`).

**Restricción de arquitectura:** este cambio es **100 % frontend**. No se modifican microservicios backend, esquemas de base de datos, dependencias (`package.json`), `compose.yaml` ni `deploy/keycloak/`.

## Goals / Non-Goals

**Goals:**
- Garantizar mapeo 1:1 sin alucinaciones entre TypeScript (`types.ts`, `consolidacion-ranking.service.ts`, `lista-espera.service.ts`) y los 12 endpoints, 4 enums, DTOs y códigos RFC 7807 reales de `ms-postulaciones`.
- Unificar `RF-09` y `RF-10` en una sola ruta `/ranking` con 3 sub-pestañas sincronizadas en URL (`?programaId&convocatoriaId&tab`), reutilizando los selectores compartidos y el sistema visual *Ascenso Higher Ed Portal*.
- Aplicar autorización PBAC estricta en interfaz, asegurando un modo **solo lectura** limpio (sin botones de mutación ni columnas vacías de *"Acciones"*) para perfiles que solo poseen `evaluaciones:leer_resultados` (como `AUDITOR_INTERNO`).
- Preservar la evaluación ciega (`RN-PLT-02`): cero exposición de PII del postulante en memoria de vista, tablas, drawers o modales, combinando hidratación *best-effort* de códigos de postulación, directorio de usuarios internos y respaldo acotado con `truncarGuid`.
- Manejar de forma determinista y en español ubicuo los estados especiales (`CONFIRMADO` con `disponibilidad: null`, `404 LISTA_ESPERA_SIN_CANDIDATOS` como `EmptyState` neutro, advertencias de discrepancias en corte, y preservación de modales abiertos ante cualquier error `400`/`403`/`404`/`409`/`422`/`503`).

**Non-Goals:**
- Modificar `Apps/services/ms-postulaciones/`, `Apps/services/ms-plt/`, `deploy/keycloak/` ni cualquier otro microservicio o configuración de infraestructura.
- Alterar el catálogo RBAC vigente de Keycloak / `ms-plt` para otorgar `evaluaciones:leer_resultados` a `MIEMBRO_COMITE`.
- Instalar nuevas dependencias UI, de estado o HTTP en `frontend/package.json`.
- Modificar pantallas de otros módulos (`programas/`, `presupuesto/`, `donantes/`, `universidades/`, `becas/`, `convocatorias/`, `postulaciones/`, `administracion/`, `consultas/`) ni reescribir `/rubricas`, `/comites`, `/evaluaciones` o `/conflictos-interes`.

## Decisions

### 1. Contratos TypeScript 1:1 y Servicios API (`frontend/src/lib/api/ms-pos/`)

**Decisión:** Extender de forma aditiva `frontend/src/lib/api/ms-pos/types.ts` y separar los 12 endpoints en dos servicios cohesivos por contexto (`consolidacion-ranking.service.ts` para los 7 endpoints de consolidación/ranking y `lista-espera.service.ts` para los 5 endpoints de lista de espera), en lugar de crear un único archivo monolítico.

- **Alternativa descartada:** Un solo archivo `ranking-lista-espera.service.ts` mezclando 12 operaciones y múltiples tipos de parámetros de consulta; se descartó para mantener coherencia con el patrón de separación por controlador ya existente (`rubricas.service.ts`, `comites.service.ts`, `asignaciones.service.ts`, `evaluaciones.service.ts`, `conflictos-interes.service.ts`).

#### Enums reales 1:1 (verificados contra `CodigoEnum.ACodigo()` en `Ascenso.Postulaciones.Domain/Enums/`)
```ts
export type EstadoRanking = "PROVISIONAL" | "CONFIRMADO";
export type ClasificacionRanking = "DENTRO_DE_CUPO" | "LISTA_DE_ESPERA";
export type TipoCasoLimite =
  | "EMPATE_POR_CUPO"
  | "EMPATE_POR_PRESUPUESTO"
  | "CASO_LIMITE_PRESUPUESTARIO";
export type EstadoListaEspera = "EN_ESPERA" | "ELEGIBLE_POR_VACANTE" | "PROMOVIDA";
```

#### DTOs y Requests 1:1 (verificados contra `Ascenso.Postulaciones.Application/{Consolidacion,ListaEspera}/DTOs/` y Controllers)
- **`ResultadoConsolidadoDto`:** `id`, `convocatoriaId`, `postulacionId`, `excepcionEvaluadorUnico`, `justificacionEvaluadorUnico: string | null`, `autorizadorExcepcionId: string | null`, `cantidadEvaluacionesValidas`, `puntajeConsolidado`, `diferenciaEntreEvaluadores`, `umbralDiscrepanciaAplicado`, `alertaDiscrepancia`, `discrepanciaRevisada`, `comentarioRevisionDiscrepancia: string | null`, `revisadoPorUsuarioId: string | null`, `fechaRevisionDiscrepancia: string | null`, `estadoConfirmacionRanking: EstadoRanking | string`, `fechaConsolidacion`, `version`, `posicionRanking: number | null`, `montoEstimadoBeca: number | null`, `clasificacion: ClasificacionRanking | string | null`, `fechaConfirmacionRanking: string | null`, `confirmadoPorUsuarioId: string | null`, `tipoCasoLimite: TipoCasoLimite | string | null`, `seleccionadoEnCasoLimite: boolean | null`, `justificacionDesempateCasoLimite: string | null`, `decididoPorUsuarioId: string | null`, `fechaDecisionCasoLimite: string | null`.
- **`NotaEvaluacionIndividualDto`:** `evaluacionId`, `asignacionEvaluacionId`, `evaluadorId`, `puntajeTotalPonderado`, `fechaEnvio`, `comentariosGenerales: string | null`.
- **`DetalleResultadoConsolidadoDto`:** extiende `ResultadoConsolidadoDto` agregando `evaluaciones: NotaEvaluacionIndividualDto[]`.
- **`DisponibilidadRankingDto`:** `programaBecaId`, `cuposAsignadosConvocatoria`, `cuposDisponiblesPrograma`, `cuposDisponiblesEfectivos`, `presupuestoDisponibleBruto`, `presupuestoComprometidoRenovaciones`, `presupuestoDisponibleEfectivo`, `moneda`.
- **`ElementoRankingDto`:** `resultadoConsolidadoId`, `postulacionId`, `posicionRanking`, `puntajeConsolidado`, `montoEstimadoBeca`, `clasificacion: ClasificacionRanking | string`, `empatadoEnLineaDeCorte`, `alertaDiscrepancia`, `discrepanciaRevisada`, `afectaAdvertenciaDiscrepanciaEnCorte`, `excepcionEvaluadorUnico`, `fechaConsolidacion`, `tipoCasoLimite: TipoCasoLimite | string | null`, `seleccionadoEnCasoLimite: boolean | null`, `justificacionDesempateCasoLimite: string | null`, `decididoPorUsuarioId: string | null`, `fechaDecisionCasoLimite: string | null`, `casoLimiteResuelto`.
- **`RankingConvocatoriaDto`:** `convocatoriaId`, `estadoRanking: EstadoRanking | string`, `fechaConfirmacionRanking: string | null`, `confirmadoPorUsuarioId: string | null`, `disponibilidad: DisponibilidadRankingDto | null`, `totalPostulantes`, `totalDentroDeCupo`, `totalListaDeEspera`, `montoTotalDentroDeCupo`, `tieneEmpateEnLineaDeCorte`, `puntajeEmpateEnLineaDeCorte: number | null`, `postulacionesEmpatadasEnCorte: string[]`, `tieneAdvertenciaDiscrepanciasEnCorte`, `cantidadDiscrepanciasSinRevisarEnCorte`, `postulacionesConDiscrepanciaSinRevisarEnCorte: string[]`, `elementos: PaginaPosDto<ElementoRankingDto>`, `tieneCasoLimiteActivo`, `tipoCasoLimiteActivo: TipoCasoLimite | string | null`, `postulacionesEnCasoLimiteActivo: string[] | null`, `cuposDisponiblesEnCasoLimite: number | null`, `presupuestoDisponibleEnCasoLimite: number | null`, `tieneCasoLimiteResuelto`, `tieneDecisionCasoLimiteInvalidaPorDisponibilidad`.
- **`EntradaListaEsperaDto`:** `id`, `convocatoriaId`, `programaBecaId`, `postulacionId`, `posicionOrden`, `montoEstimadoBecaSnapshot`, `estado: EstadoListaEspera | string`, `fechaIngreso`, `fechaElegibilidad: string | null`, `fechaPromocion: string | null`, `promovidoPorUsuarioId: string | null`, `motivoPromocion: string | null`, `version`.
- **`ListaEsperaConvocatoriaDto`:** `convocatoriaId`, `totalEnListaEspera`, `totalEnEspera`, `totalElegiblesPorVacante`, `totalPromovidas`, `entradas: PaginaPosDto<EntradaListaEsperaDto>`.
- **`PromocionListaEsperaDto`:** `entrada: EntradaListaEsperaDto`, `disponibilidadVerificada: DisponibilidadRankingDto`, `habilitadaParaAdjudicacion: boolean`.
- **Requests:**
  - `RevisarDiscrepanciaConsolidacionRequest`: `{ comentario: string }`.
  - `ResolverCasoLimiteRankingRequest`: `{ postulacionesSeleccionadasIds: string[]; justificacion: string }`.
  - `ConfirmarRankingConvocatoriaRequest`: `{ confirmarConAdvertenciaDiscrepancias: boolean }`.
  - `RegistrarVacanteLiberadaRequest`: `{ motivoVacante?: string | null }`.
  - `PromoverCandidatoListaEsperaRequest`: `{ motivoPromocion?: string | null }`.

#### Matriz de los 12 Endpoints y Servicios (exclusivamente vía `apiGet` / `apiPost` hacia `"postulaciones"`)

| # | Servicio | Función | Método y Ruta `ms-postulaciones` | Respuesta |
| :-: | :--- | :--- | :--- | :--- |
| 1 | `consolidacion-ranking.service.ts` | `consolidarPostulacion(postulacionId)` | `POST api/v1/resultados-consolidados/postulaciones/{postulacionId}` | `ResultadoConsolidadoDto` (`201`/`200`) |
| 2 | `consolidacion-ranking.service.ts` | `revisarDiscrepanciaConsolidacion(postulacionId, payload)` | `POST api/v1/resultados-consolidados/postulaciones/{postulacionId}/discrepancia/revisar` | `ResultadoConsolidadoDto` (`200`) |
| 3 | `consolidacion-ranking.service.ts` | `obtenerDetalleResultadoConsolidado(postulacionId)` | `GET api/v1/resultados-consolidados/postulaciones/{postulacionId}` | `DetalleResultadoConsolidadoDto` (`200`) |
| 4 | `consolidacion-ranking.service.ts` | `listarResultadosConsolidadosConvocatoria(convocatoriaId, params?)` | `GET api/v1/resultados-consolidados/convocatorias/{convocatoriaId}` (`alertaDiscrepancia`, `discrepanciaRevisada`, `pagina`, `tamano`) | `PaginaPosDto<ResultadoConsolidadoDto>` (`200`) |
| 5 | `consolidacion-ranking.service.ts` | `obtenerRankingConvocatoria(convocatoriaId, params?)` | `GET api/v1/rankings/convocatorias/{convocatoriaId}` (`clasificacion`, `pagina`, `tamano`) | `RankingConvocatoriaDto` (`200`) |
| 6 | `consolidacion-ranking.service.ts` | `resolverCasoLimiteRanking(convocatoriaId, payload)` | `POST api/v1/rankings/convocatorias/{convocatoriaId}/casos-limite/resolver` | `RankingConvocatoriaDto` (`200`) |
| 7 | `consolidacion-ranking.service.ts` | `confirmarRankingConvocatoria(convocatoriaId, payload)` | `POST api/v1/rankings/convocatorias/{convocatoriaId}/confirmar` | `RankingConvocatoriaDto` (`200`) |
| 8 | `lista-espera.service.ts` | `obtenerListaEsperaConvocatoria(convocatoriaId, params?)` | `GET api/v1/lista-espera/convocatorias/{convocatoriaId}` (`estado`, `pagina`, `tamano`) | `ListaEsperaConvocatoriaDto` (`200`) |
| 9 | `lista-espera.service.ts` | `obtenerSiguienteCandidatoListaEspera(convocatoriaId)` | `GET api/v1/lista-espera/convocatorias/{convocatoriaId}/siguiente` | `EntradaListaEsperaDto` (`200`) / `404` |
| 10 | `lista-espera.service.ts` | `registrarVacanteLiberada(convocatoriaId, payload?)` | `POST api/v1/lista-espera/convocatorias/{convocatoriaId}/vacantes-liberadas` | `EntradaListaEsperaDto` (`200`) |
| 11 | `lista-espera.service.ts` | `promoverEntradaListaEspera(convocatoriaId, entradaListaEsperaId, payload?)` | `POST api/v1/lista-espera/convocatorias/{convocatoriaId}/entradas/{entradaListaEsperaId}/promover` | `PromocionListaEsperaDto` (`200`) |
| 12 | `lista-espera.service.ts` | `promoverSiguienteCandidatoListaEspera(convocatoriaId, payload?)` | `POST api/v1/lista-espera/convocatorias/{convocatoriaId}/promover-siguiente` | `PromocionListaEsperaDto` (`200`) |

Todos los segmentos de ruta (`postulacionId`, `convocatoriaId`, `entradaListaEsperaId`) se codifican con `encodeURIComponent(...)`, y los tamaños de página respetan el rango `[1, 100]` de los validadores de `ms-postulaciones` (`tamanoPorDefecto = 20`, usando `10` o `20` en UI según densidad de tabla).

### 2. Ruta `/ranking`, Sincronización de URL y Navegación Unificada

- **`frontend/src/app/(dashboard)/ranking/page.tsx` (`<= 15` líneas):**
  - Server Component `async` que resuelve `await searchParams` (`programaId`, `convocatoriaId`, `tab`) siguiendo la regla obligatoria de Next.js 15 y pasa props iniciales (`initialProgramaId`, `initialConvocatoriaId`, `initialTab`) a `<RankingView />`.
  - **Alternativa descartada:** Leer `useSearchParams()` dentro del componente cliente sin `<Suspense>`, lo cual rompe `next build` en Next.js 15.
- **Sincronización bidireccional en cliente (`RankingView`):**
  - Valida `tab` contra `"consolidacion" | "ranking" | "lista-espera"` (respaldo `"consolidacion"`).
  - Cuando el usuario selecciona/limpia `programaId`, `convocatoriaId` o cambia de pestaña `tab`, actualiza la URL mediante `window.history.replaceState(null, "", nuevaUrl)` (manteniendo la ruta `/ranking` limpia con solo los parámetros presentes y sin disparar re-renderizados de servidor innecesarios ni requerir `useSearchParams`). Al recargar la página (`F5`), el Server Component vuelve a leer `await searchParams` y restaura exactamente programa, convocatoria y pestaña activa.
- **Integración mínima y aditiva en archivos compartidos:**
  - `frontend/src/middleware.ts`: añadir `"/ranking"` a `RUTAS_SOLO_EQUIPO_INTERNO` (automáticamente incluido en `RUTAS_PROTEGIDAS`) y `"/ranking/:path*"` a `config.matcher`.
  - `frontend/src/components/layout/topbar.tsx`:
    - Añadir `"evaluaciones:leer_resultados"` y `"evaluaciones:consolidar"` a `PERMISOS_EVALUACION_COMITE`.
    - Añadir `"/ranking"` a `matchPrefixes` del ítem **Evaluación y Comité**.
    - Extender `resolverHrefEvaluacionComite(permissions)` con prioridad:
      1. `rubricas:gestionar` → `"/rubricas"`
      2. `comites:gestionar` o `asignaciones:autorizar_excepcion` → `"/comites"`
      3. `evaluaciones:calificar` → `"/evaluaciones"`
      4. `conflictos_interes:gestionar` → `"/conflictos-interes"`
      5. `evaluaciones:leer_resultados` o `evaluaciones:consolidar` → `"/ranking"`
      6. Respaldo por defecto (sesión en carga) → `"/rubricas"`.
  - `frontend/src/components/evaluacion/evaluacion-subnav.tsx`:
    - Añadir la 5.ª pestaña en `EVALUACION_TABS`: `href: "/ranking"`, `label: "Ranking y Selección"`, `description: "Consolidación de puntuaciones, corte por cupo y lista de espera"`, `icon: Trophy` (de `lucide-react`), `permisos: ["evaluaciones:leer_resultados", "evaluaciones:consolidar"]`.

### 3. Autorización PBAC Estricta, Modo Solo Lectura y Brecha RBAC Documentada

- **Guardas PBAC en `/ranking`:**
  - Acceso principal protegido con `<PermissionGate anyOf={["evaluaciones:leer_resultados", "evaluaciones:consolidar"]} fallback={<AvisoAccesoRestringido />} />` (esperando a `status !== "loading"` para evitar parpadeos y **omitiendo toda llamada a `ms-postulaciones`** si el usuario carece de ambos permisos).
  - Permiso de lectura (`puedeLeerResultados = tienePermiso(permissions, "evaluaciones:leer_resultados")`) y permiso de mutación (`puedeConsolidar = tienePermiso(permissions, "evaluaciones:consolidar")`).
  - Todas las acciones mutadoras se envuelven en `<PermissionGate permission="evaluaciones:consolidar">`:
    - Consolidar / Recalcular postulación
    - Revisar discrepancia
    - Resolver caso límite / empate
    - Confirmar ranking definitivo
    - Registrar vacante liberada
    - Promover siguiente en orden y Promover entrada
- **Comportamiento exacto del modo solo lectura (`AUDITOR_INTERNO` — solo `evaluaciones:leer_resultados`):**
  - Se muestra un badge/aviso discreto neutro (*"Modo de solo consulta"*, sin mencionar nombres de roles fijos).
  - Ningún botón de mutación se renderiza en encabezados, barras de herramientas, filas ni drawers.
  - **Regla estricta anti-columnas vacías:**
    - En **Pestaña 1 (Consolidación y Discrepancias)**, la columna *"Acciones"* conserva únicamente el botón de lectura **"Ver detalle"** (el botón **"Revisar discrepancia"** se oculta con `PermissionGate permission="evaluaciones:consolidar"`).
    - En **Pestaña 2 (Ranking, Corte y Empates)**, la tabla de posiciones es exclusivamente informativa (las acciones de resolver caso límite y confirmar ranking viven en paneles/botones superiores bajo `PermissionGate permission="evaluaciones:consolidar"`), por lo que nunca existe una columna vacía de acciones.
    - En **Pestaña 3 (Lista de Espera)**, la única acción por fila es **Promover** (mutación); por tanto, cuando `!puedeConsolidar`, **la columna *"Acciones"* no se renderiza ni en `<thead>` ni en `<tbody>`**.
- **Brecha documentada del catálogo RBAC (`MIEMBRO_COMITE` / Jefatura de Comité):**
  - En `Apps/services/ms-postulaciones/Ascenso.Postulaciones.Api/Program.cs`, la política `ResolucionCasosLimiteRanking` (`POST /api/v1/rankings/convocatorias/{convocatoriaId}/casos-limite/resolver`) admite `evaluaciones:consolidar` **o** `evaluaciones:calificar` (verificando en `ResolverCasoLimiteRankingCommandHandler` que quien solo tiene `evaluaciones:calificar` sea Jefatura activa del comité en esa convocatoria).
  - Sin embargo, en el catálogo RBAC vigente de `ms-plt` (`CatalogoRbacSistema.cs`) y Keycloak (`deploy/keycloak/ascenso-realm.json`), el rol `MIEMBRO_COMITE` **no posee `evaluaciones:leer_resultados` ni `evaluaciones:consolidar`** (únicamente `evaluaciones:calificar`, `convocatorias:leer` y `programas:leer`), mientras que `GET /api/v1/rankings/convocatorias/{convocatoriaId}` exige la política `ConsultaConsolidacion` (`evaluaciones:leer_resultados`).
  - Por ello, en la configuración actual del backend, `MIEMBRO_COMITE` (aunque sea Jefatura de un comité) no puede consultar el ranking ni ver el caso límite activo en `/ranking`. **Este cambio NO modifica el backend, ni `ms-plt`, ni Keycloak**; el frontend respeta estrictamente el modelo PBAC vigente (`evaluaciones:leer_resultados` y `evaluaciones:consolidar`), y la habilitación de lectura de ranking para Jefatura queda documentada como brecha externa al alcance.

### 4. Estrategia de Privacidad Sin PII (`RN-PLT-02`) y Resolución de Identidades

- **Diccionario `postulacionId → codigoPostulacion` (*best-effort*, cero PII):**
  - Al seleccionar una `convocatoriaId` válida, `RankingView` dispara en paralelo y de forma no bloqueante `listarPostulacionesEquipo({ convocatoriaId, pagina: 1, tamanioPagina: 100 })`.
  - Siguiendo exactamente el patrón de `SelectorPostulacion` (`mapearPostulacionConfidencial`), la respuesta se reduce inmediatamente a `Map<string, string>` (`id.toLowerCase() → codigoPostulacion`), descartando nombre, documento, correo y cualquier dato socioeconómico del postulante antes de almacenarlo en estado React.
  - Si el perfil (p. ej. `AUDITOR_INTERNO`) no cuenta con `postulaciones:leer_todas` / `postulaciones:revisar_documentos` y el endpoint responde `403`, el error se absorbe silenciosamente y la tabla muestra el código desde el respaldo `truncarGuid(postulacionId)` sin alertas disruptivas.
- **Actores internos (`useDirectorioUsuarios`):**
  - Se reutiliza `useDirectorioUsuarios({ habilitado: puedeAcceder })` para resolver nombres legibles de actores internos (`revisadoPorUsuarioId`, `autorizadorExcepcionId`, `confirmadoPorUsuarioId`, `decididoPorUsuarioId`, `promovidoPorUsuarioId`, `evaluadorId`), combinando `nombrePorSubjectId` y los `usuarios` cargados, y cayendo a `truncarGuid` si `ms-plt` no está disponible o devuelve `403`.
- **Restricción en `DetalleConsolidacionDrawer`:**
  - Las notas individuales (`NotaEvaluacionIndividualDto[]`) muestran el nombre resuelto del evaluador interno (o referencia acotada), su puntaje ponderado, fecha de envío y comentarios generales, nunca datos personales del postulante.

### 5. Arquitectura Modular de Componentes (`frontend/src/components/ranking/`)

Se descompone la vista en componentes cohesivos por pestaña y modal/drawer para mantener archivos manejables y facilitar las 2 olas de implementación:

1. **`ranking-utils.ts` (utilidades puras, formateadores y humanizador de errores):**
   - Constantes de validación 1:1 con `ms-postulaciones`:
     - `LONGITUD_MIN_COMENTARIO_DISCREPANCIA = 10`, `LONGITUD_MAX_COMENTARIO_DISCREPANCIA = 1000`.
     - `LONGITUD_MIN_JUSTIFICACION_CASO_LIMITE = 10`, `LONGITUD_MAX_JUSTIFICACION_CASO_LIMITE = 1000`.
     - `LONGITUD_MAX_MOTIVO_VACANTE = 500`, `LONGITUD_MAX_MOTIVO_PROMOCION = 500`.
   - Formateadores consistentes:
     - `formatearMonedaUsd` (reexportado o reutilizado desde `@/lib/api/ms-prg/formatters` para USD `numeric(18,2)`).
     - `formatearPuntaje(valor: number): string` → exactamente 2 decimales (`"85.50"`).
     - `formatearFechaHoraCaracas(iso?: string | null): string` → `Intl.DateTimeFormat("es-VE", { timeZone: "America/Caracas", day: "2-digit", month: "2-digit", year: "numeric", hour: "2-digit", minute: "2-digit" })`.
   - Helpers de tab URL (`TAB_RANKING_VALIDOS`, `normalizarTabRanking`).
   - `humanizarErrorRanking(error: unknown, mapaCodigosPostulacion?: ReadonlyMap<string, string>): unknown`: mapeo explícito de los códigos RFC 7807 de RF-09 y RF-10 a mensajes en español natural sin jerga técnica, sustituyendo además GUIDs incrustados por el código de postulación si existe en el diccionario.
2. **`etiquetas-dominio.ts` (extensión aditiva en `frontend/src/components/evaluacion/`):**
   - Extender con mapas, etiquetas en español natural y metadatos `{ label, variant: BadgeVariant }` para los 4 enums reales (jamás exhibir valores `UPPER_SNAKE_CASE`):
     - `EstadoRanking`: `PROVISIONAL` → `{ label: "Provisional", variant: "warning" }`; `CONFIRMADO` → `{ label: "Confirmado", variant: "success" }`.
     - `ClasificacionRanking`: `DENTRO_DE_CUPO` → `{ label: "Dentro de cupo", variant: "success" }`; `LISTA_DE_ESPERA` → `{ label: "Lista de espera", variant: "info" }`.
     - `TipoCasoLimite`: `EMPATE_POR_CUPO` → `{ label: "Empate por cupo", variant: "warning" }`; `EMPATE_POR_PRESUPUESTO` → `{ label: "Empate por presupuesto", variant: "warning" }`; `CASO_LIMITE_PRESUPUESTARIO` → `{ label: "Caso límite presupuestario", variant: "primary" }`.
     - `EstadoListaEspera`: `EN_ESPERA` → `{ label: "En espera", variant: "neutral" }`; `ELEGIBLE_POR_VACANTE` → `{ label: "Elegible por vacante", variant: "warning" }`; `PROMOVIDA` → `{ label: "Promovida", variant: "success" }`.
3. **`ranking-view.tsx` (contenedor principal compartido):**
   - Encabezado con eyebrow `"Evaluación y Comité"`, título **"Ranking y Selección"**, `EvaluacionSubnav`, aviso neutro en modo solo lectura, bloque selector compartido (`SelectorPrograma` + `SelectorConvocatoria` cargados *best-effort* vía `cargarProgramasAuxiliares` y `cargarConvocatoriasAuxiliares`) y barra de 3 sub-pestañas (**Consolidación y Discrepancias**, **Ranking, Corte y Empates**, **Lista de Espera**).
   - Mantiene la sincronización de `?programaId&convocatoriaId&tab`, el diccionario *best-effort* `codigosPostulacion` y el contador de refresco cruzado (cuando se confirma el ranking en Pestaña 2, invalida/refresca también Consolidación y Lista de Espera si se cambia de pestaña).
   - Cuando no hay convocatoria seleccionada, muestra un `<EmptyState />` orientando a seleccionar un Programa de Beca y una Convocatoria (sin disparar consultas vacías).
4. **Pestaña 1 — Consolidación y Discrepancias:**
   - `consolidacion-tab.tsx`: filtros `alertaDiscrepancia` (`todos | si | no`) y `discrepanciaRevisada` (`todos | si | no`), tabla paginada (`Pagination`), bloque/modal de **Consolidar / Recalcular postulación** (`PermissionGate permission="evaluaciones:consolidar"`) usando `SelectorPostulacion` (`convocatoriaId`, `estado="EN_EVALUACION"`).
   - `detalle-consolidacion-drawer.tsx`: `Drawer` con carga bajo demanda de `GET .../postulaciones/{postulacionId}`, métricas de consolidación, excepción de evaluador único, estado de discrepancia y listado de `NotaEvaluacionIndividualDto[]` sin PII.
   - `revisar-discrepancia-modal.tsx`: `Modal` protegido con `evaluaciones:consolidar`, comentario obligatorio `10..1000` tras `trim()`, preservación del modal abierto ante error `400`/`404`/`409`/`422`.
5. **Pestaña 2 — Ranking, Corte y Empates:**
   - `ranking-corte-tab.tsx`:
     - **Bifurcación estricta de KPIs según estado:**
       - Si `ranking.estadoRanking === "PROVISIONAL" && ranking.disponibilidad !== null`: 4 `KpiCard` mostrando **Cupos disponibles efectivos** (con detalle de asignados a convocatoria y disponibles del programa), **Presupuesto disponible efectivo** en USD (desglosando bruto vs. comprometido por renovaciones), **Dentro de cupo** (`totalDentroDeCupo / totalPostulantes` + `montoTotalDentroDeCupo`), y **En lista de espera** (`totalListaDeEspera`).
       - Si `ranking.estadoRanking === "CONFIRMADO"` (donde `GET` retorna `disponibilidad: null` por ser fotografía inmutable): 4 `KpiCard` con **Dentro de cupo** (`totalDentroDeCupo`), **Lista de espera** (`totalListaDeEspera`), **Monto comprometido en corte** (`montoTotalDentroDeCupo` en USD) y **Confirmación definitiva** (`fechaConfirmacionRanking` en `es-VE` / `America/Caracas` + confirmador resuelto), sin leer ninguna propiedad de `disponibilidad`.
     - Banners contextuales: caso límite activo (con botón **"Resolver caso límite"** solo bajo `PermissionGate permission="evaluaciones:consolidar"` cuando `tieneCasoLimiteActivo && !tieneCasoLimiteResuelto`), decisión de caso límite invalidada por cambio de disponibilidad (`tieneDecisionCasoLimiteInvalidaPorDisponibilidad`), y advertencia de discrepancias sin revisar en corte (`tieneAdvertenciaDiscrepanciasEnCorte`).
     - Filtro por `clasificacion` (`Todas` | `Dentro de cupo` | `Lista de espera`) + tabla paginada (`Pagination`) con badges de clasificación, línea de corte/empate, discrepancia, excepción de evaluador único y resolución de caso límite (mostrando justificación, decisor y fecha cuando exista).
   - `resolver-caso-limite-modal.tsx`: muestra tipo de caso límite, puntaje empatado (si aplica), cupos y presupuesto disponibles del caso límite, checkboxes de `postulacionesEnCasoLimiteActivo` con puntaje y monto USD, resumen vivo de cupos/presupuesto seleccionados vs. disponibles, justificación obligatoria (`10..1000` tras `trim()`), preservando el modal y la selección ante `400`/`403` (`CONFLICTO_INTERES_DECISOR`)/`409` (`CASO_LIMITE_YA_RESUELTO`)/`422` (`SELECCION_CASO_LIMITE_EXCEDE_DISPONIBILIDAD`)/`503`.
   - `confirmar-ranking-modal.tsx`: confirmación irreversible; si `tieneAdvertenciaDiscrepanciasEnCorte === true`, exige marcar checkbox explícito (`confirmarConAdvertenciaDiscrepancias: true`) indicando `cantidadDiscrepanciasSinRevisarEnCorte`; preserva el modal ante `409`/`422`/`503`.
6. **Pestaña 3 — Lista de Espera:**
   - `lista-espera-tab.tsx`:
     - Carga en paralelo `obtenerListaEsperaConvocatoria` y `obtenerSiguienteCandidatoListaEspera`. Si `GET .../siguiente` responde `ApiProblemError` con `status === 404` y `codigo === "LISTA_ESPERA_SIN_CANDIDATOS"` (o `status === 404`), establece un estado neutro `sinSiguienteCandidato = true` y renderiza `<EmptyState />` en la tarjeta destacada (sin `<ProblemAlert />`).
     - 4 `KpiCard` globales (`totalEnListaEspera`, `totalEnEspera`, `totalElegiblesPorVacante`, `totalPromovidas`).
     - Tarjeta destacada del **Siguiente candidato en orden** con posición `#posicionOrden`, código de postulación sin PII, monto USD, estado legible y botones protegidos (`evaluaciones:consolidar`) **Registrar vacante liberada** y **Promover siguiente en orden**.
     - Banner persistente tras promoción exitosa mostrando `PromocionListaEsperaDto`: estado **"Habilitada para adjudicación"** (`habilitadaParaAdjudicacion`) y `disponibilidadVerificada` (cupos efectivos y presupuesto efectivo verificados).
     - Filtro por `estado` (`Todos` | `En espera` | `Elegible por vacante` | `Promovida`) y tabla FIFO paginada (`Pagination`). La columna *"Acciones"* (botón **Promover** para entradas `EN_ESPERA` o `ELEGIBLE_POR_VACANTE`) se omite completamente en `<thead>` y `<tbody>` cuando `!puedeConsolidar`.
   - `vacante-liberada-modal.tsx`: `motivoVacante` opcional (`<= 500` caracteres tras `trim()`), texto de ayuda claro indicando que el motivo se registra únicamente con fines operativos de la acción y no se visualiza como columna en la tabla.
   - `promover-candidato-modal.tsx`: soporta modo `"siguiente"` (`POST .../promover-siguiente`) y modo `"entrada"` (`POST .../entradas/{id}/promover`), con `motivoPromocion` opcional (`<= 500` caracteres tras `trim()`), preservando el modal ante `409` (`ORDEN_LISTA_ESPERA_VIOLADO`, `SIN_CUPO_DISPONIBLE_PROMOCION`), `422` (`PRESUPUESTO_INSUFICIENTE_PROMOCION`) y `503` (`DEPENDENCIA_NO_DISPONIBLE`).

### 6. Catálogo Completo de Errores RFC 7807 Mapeados

Se extienden `TITULOS_LEGIBLES_POR_CODIGO` e `IDENTIFICADORES_TECNICOS_LEGIBLES` en `frontend/src/lib/api/problem-details.ts` y se implementa `humanizarErrorRanking` en `ranking-utils.ts` cubriendo todos los códigos reales de `ms-postulaciones`:

| Código RFC 7807 | HTTP | Operación | Comportamiento en UI |
| :--- | :---: | :--- | :--- |
| `EVALUACIONES_PENDIENTES` | 409 | Consolidar / Caso límite / Confirmar | Alerta clara; mantiene formulario/modal abierto |
| `EVALUACIONES_INSUFICIENTES` | 422 | Consolidar | Alerta clara (indica falta de evaluaciones mínimas o excepción) |
| `RANKING_YA_CONFIRMADO` | 409 | Consolidar / Discrepancia / Caso límite / Confirmar | Alerta clara; ofrece actualizar vista |
| `RESULTADO_CONSOLIDADO_NO_ENCONTRADO` | 404 | Detalle / Revisar discrepancia | Alerta o estado vacío según contexto |
| `DISCREPANCIA_NO_DETECTADA` | 422 | Revisar discrepancia | Alerta clara; mantiene modal abierto |
| `DISCREPANCIA_YA_REVISADA` | 409 | Revisar discrepancia | Alerta clara; mantiene modal abierto |
| `COMENTARIO_REVISION_REQUERIDO` | 422 | Revisar discrepancia | Alerta clara (`10..1000` caracteres) |
| `CONFLICTO_INTERES_DECISOR` | 403 | Resolver caso límite | Alerta destacada de impedimento por conflicto de interés; modal abierto |
| `CASO_LIMITE_YA_RESUELTO` | 409 | Resolver caso límite | Alerta clara de decisión ya registrada e inmutable; modal abierto |
| `CASO_LIMITE_NO_DETECTADO` | 422 | Resolver caso límite | Alerta clara; sugiere actualizar ranking |
| `SELECCION_CASO_LIMITE_EXCEDE_DISPONIBILIDAD` | 422 | Resolver caso límite | Alerta clara (selección supera cupos o presupuesto); modal abierto |
| `SELECCION_CASO_LIMITE_INVALIDA` | 422 | Resolver caso límite | Alerta clara; modal abierto |
| `JUSTIFICACION_CASO_LIMITE_REQUERIDA` | 422 | Resolver caso límite | Alerta clara (`10..1000` caracteres); modal abierto |
| `DECISION_CASO_LIMITE_EXCEDE_DISPONIBILIDAD` | 422 | Confirmar ranking | Alerta clara; modal abierto |
| `EMPATES_SIN_RESOLVER` | 422 | Confirmar ranking | Alerta clara indicando empates pendientes; modal abierto |
| `DISCREPANCIAS_SIN_REVISAR_EN_CORTE` | 422 | Confirmar ranking | Alerta clara solicitando confirmación explícita o revisión previa |
| `PERIODO_REVISION_ABIERTO` | 409 | Resolver caso límite / Confirmar | Alerta clara indicando que el periodo de revisión sigue abierto |
| `PERIODO_REVISION_NO_INICIADO` | 409 | Resolver caso límite / Confirmar | Alerta clara |
| `CONVOCATORIA_CANCELADA` | 409 | Resolver caso límite / Confirmar | Alerta clara |
| `CONVOCATORIA_NO_ENCONTRADA` | 404 | Ranking / Confirmar / Promover | Alerta clara |
| `RANKING_SIN_RESULTADOS` | 422 | Resolver caso límite / Confirmar | Alerta clara |
| `LISTA_ESPERA_SIN_CANDIDATOS` | 404 | `GET .../siguiente` / Vacante / Promover | En `GET .../siguiente`: **`EmptyState` neutro (no error)**. En mutaciones: alerta clara |
| `ENTRADA_LISTA_ESPERA_NO_ENCONTRADA` | 404 | Promover entrada | Alerta clara; modal abierto |
| `ENTRADA_LISTA_ESPERA_YA_ELEGIBLE` | 409 | Vacante liberada | Alerta clara; modal abierto |
| `ENTRADA_LISTA_ESPERA_YA_PROMOVIDA` | 409 | Promover entrada | Alerta clara; modal abierto |
| `ORDEN_LISTA_ESPERA_VIOLADO` | 409 | Promover entrada | Alerta clara explicando respeto estricto al orden FIFO; modal abierto |
| `SIN_CUPO_DISPONIBLE_PROMOCION` | 409 | Promover | Alerta clara de cupos insuficientes; modal abierto |
| `PRESUPUESTO_INSUFICIENTE_PROMOCION` | 422 | Promover | Alerta clara de presupuesto insuficiente; modal abierto |
| `MOTIVO_PROMOCION_INVALIDO` | 422 | Promover | Alerta clara (máximo `500` caracteres); modal abierto |
| `DEPENDENCIA_NO_DISPONIBLE` | 503 | Ranking / Confirmar / Caso límite / Promover | Alerta de disponibilidad temporal con opción de reintentar |
| `PERMISO_DENEGADO` | 403 | Todas | Alerta clara sin metadatos técnicos |
| `CONFLICTO_CONCURRENCIA` | 409 | Todas las mutaciones | Alerta clara invitando a actualizar datos |

## Risks / Trade-offs

- **[Acceso de `MIEMBRO_COMITE` (Jefatura) a resolución de casos límite]** → Como `MIEMBRO_COMITE` carece de `evaluaciones:leer_resultados` en el catálogo RBAC vigente de `ms-plt`/Keycloak, no podrá leer `GET /api/v1/rankings/convocatorias/{convocatoriaId}` ni acceder a `/ranking`. Mitigación: se documenta esta brecha explícitamente y el frontend respeta estrictamente PBAC (`evaluaciones:leer_resultados` y `evaluaciones:consolidar`) sin introducir atajos inseguros ni tocar el backend.
- **[Perfil personalizado con `evaluaciones:consolidar` pero sin `evaluaciones:leer_resultados`]** → Aunque todos los roles institucionales con `evaluaciones:consolidar` también incluyen `evaluaciones:leer_resultados`, un rol personalizado podría portar solo el primero. Mitigación: `/ranking` habilita el acceso con cualquiera de ambos permisos y traduce limpiamente cualquier `403 PERMISO_DENEGADO` en las consultas `GET` mediante `<ProblemAlert />` sin colapsar la vista.
- **[Límite de 100 elementos en la hidratación *best-effort* de códigos de postulación]** → `listarPostulacionesEquipo({ convocatoriaId, tamanioPagina: 100 })` cubre hasta 100 postulaciones en una sola llamada sin generar N+1 ni recargar el backend. Si una convocatoria supera 100 postulaciones o el perfil no tiene `postulaciones:leer_todas`, los códigos ausentes del diccionario degradan automáticamente a `truncarGuid(postulacionId)` sin exponer PII ni bloquear la tabla.
- **[Elementos del caso límite distribuidos en otra página del ranking]** → En `RankingConvocatoriaDto`, `postulacionesEnCasoLimiteActivo` siempre trae todos los IDs afectados independientemente de la página actual de `elementos`. Mitigación: el modal de resolución de caso límite cruza los IDs contra los elementos cargados para mostrar puntaje/monto cuando están en la página actual, y si alguna postulación afectada está en otra página solicita `obtenerRankingConvocatoria(convocatoriaId, { pagina: 1, tamano: 100 })` una sola vez al abrir el modal para garantizar que todas las postulaciones empatadas muestren puntaje y monto exactos en los checkboxes.
- **[Motivo operativo en `RegistrarVacanteLiberada` no persistido en `EntradaListaEsperaDto`]** → El backend recibe `motivoVacante` (opcional, `<= 500` caracteres) para trazabilidad operativa, pero `EntradaListaEsperaDto` solo expone `motivoPromocion`. Mitigación: el modal incluye texto de ayuda explícito informando que el motivo de vacante es operativo de registro y no se muestra como columna en la tabla, evitando falsas expectativas en el usuario.
