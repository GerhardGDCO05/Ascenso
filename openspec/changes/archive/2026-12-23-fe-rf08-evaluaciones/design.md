# Design

## Context

El portal web de **Plataforma ASCENSO** (`frontend/`) opera con Next.js 15 App Router, React 19, TypeScript estricto, Tailwind CSS v4 y Auth.js v5 BFF + Keycloak, comunicándose con `ms-postulaciones` exclusivamente mediante `@/lib/api/client` hacia `/api/proxy/postulaciones/...`. Los módulos previos de Evaluación y Comité (`/rubricas` y `/comites`) ya migraron a PBAC estricto (`PermissionGate`, `tienePermiso`, `tieneAlgunPermiso`) y comparten `EvaluacionSubnav` y el ítem **Evaluación y Comité** en `Topbar`.

En el backend, `Apps/services/ms-postulaciones/` ya implementa íntegramente `RF-08` (`EvaluacionesController`, 6 endpoints PBAC con políticas `GestionMisEvaluaciones` y `SupervisionEvaluaciones`) y `RF-06` (`AsignacionesEvaluacionController`, incluido `GET /api/v1/asignaciones-evaluacion/mis-asignaciones` con política `ConsultaMisAsignaciones`). Sin embargo, `MiAsignacionDto` actualmente expone únicamente `AsignacionEvaluacionId`, `PostulacionId`, `ConvocatoriaId`, `Estado`, `FechaAsignacion` y `FechaLimiteEvaluacion`, omitiendo `RubricaEvaluacionId`. Como una asignación en estado `PENDIENTE` todavía no tiene una `Evaluacion` creada (`GET /api/v1/evaluaciones/asignaciones/{id}` devuelve `404 EVALUACION_NO_ENCONTRADA`), el frontend necesita conocer `rubricaEvaluacionId` directamente desde `mis-asignaciones` para invocar `GET /api/v1/rubricas/{id}` (que ya autoriza `evaluaciones:calificar`) sin pedir UUIDs manuales al evaluador.

## Goals / Non-Goals

**Goals:**
- Exponer `Guid? RubricaEvaluacionId = null` de manera 100 % aditiva en `MiAsignacionDto` (`GET /api/v1/asignaciones-evaluacion/mis-asignaciones`) reutilizando únicamente puertos ya existentes en DI (`IComiteEvaluadorRepository` e `IConsultaRubricaParaEvaluacionRepository`), sin migraciones EF Core ni nuevos endpoints.
- Implementar la pantalla operativa `/evaluaciones` (`RF-08`: HU 8.1 y HU 8.2) nativa en PBAC (`evaluaciones:calificar` y `comites:gestionar`), en español ubicuo, siguiendo el sistema visual *Ascenso Higher Ed Portal* y reutilizando los componentes de `frontend/src/components/ui/`.
- Integrar `/evaluaciones` de manera mínima y aditiva en `middleware.ts`, `evaluacion-subnav.tsx` y `topbar.tsx` con resolución dinámica del destino inicial según permisos (`/rubricas` → `/comites` → `/evaluaciones`).
- Asegurar validación cliente 1:1 con el dominio de `ms-postulaciones`, cálculo visual en vivo del puntaje ponderado estimado `[0.00, 100.00]`, manejo neutro de estados esperados (`404 EVALUACION_NO_ENCONTRADA`, `409 PERIODO_REVISION_ABIERTO`, `403 EVALUACION_CONFIDENCIAL`) y preservación de datos en formularios ante errores RFC 7807.

**Non-Goals:**
- Implementar `RF-39` (`/conflictos-interes` o modal de declaración de conflicto de interés), reservado para el siguiente PR.
- Crear migraciones EF Core, nuevos puertos de repositorio o nuevos endpoints en `RubricasController` o en otros microservicios (`ms-becas`, `ms-prg`, `ms-plt`, `ms-aud`).
- Modificar `package.json`, `package-lock.json`, `packages.lock.json`, `compose.yaml`, `deploy/keycloak/`, `.env.local` o pantallas de otros integrantes.

## Decisions

### 1. Resolución de `RubricaEvaluacionId` en `ObtenerMisAsignacionesQueryHandler` (sin migraciones ni nuevos puertos)

- **Decisión:** Inyectar en `ObtenerMisAsignacionesQueryHandler` los dos puertos de lectura **ya existentes y registrados en DI** que usa `GuardarBorradorEvaluacionCommandHandler`:
  1. `IComiteEvaluadorRepository` (`ObtenerPorIdAsync(Guid id, CancellationToken cancellationToken)`)
  2. `IConsultaRubricaParaEvaluacionRepository` (`ObtenerPorProgramaYConvocatoriaAsync(Guid programaBecaId, Guid convocatoriaId, CancellationToken cancellationToken)`)
- **Algoritmo determinista (una consulta por cada `convocatoriaId` distinto de la página actual):**
  1. Si `pagina.Items.Count == 0`, retornar inmediatamente la página vacía sin invocar `_comiteRepository` ni `_rubricaRepository`.
  2. Construir un diccionario local `Dictionary<Guid, Guid?> rubricasPorConvocatoria = []`.
  3. Recorrer los elementos de `pagina.Items`: cuando `asignacion.ConvocatoriaId` todavía no exista en `rubricasPorConvocatoria`:
     - Consultar `var comite = await _comiteRepository.ObtenerPorIdAsync(asignacion.ComiteEvaluadorId, cancellationToken);`.
     - Si `comite is null`, almacenar `null` para esa convocatoria (sin lanzar excepción).
     - En caso contrario, consultar `var rubrica = await _rubricaRepository.ObtenerPorProgramaYConvocatoriaAsync(comite.ProgramaBecaId, comite.ConvocatoriaId, cancellationToken);` y almacenar `rubrica?.Id` (será `null` si aún no existe rúbrica, sin lanzar excepción).
  4. Mapear cada asignación mediante `asignacion.AMiAsignacionDto(rubricasPorConvocatoria[asignacion.ConvocatoriaId])`.
- **Retrocompatibilidad OCP:**
  - `MiAsignacionDto` añade `Guid? RubricaEvaluacionId = null` como último parámetro opcional del `record`.
  - `AsignacionMapeador.AMiAsignacionDto(this AsignacionEvaluacion asignacion, Guid? rubricaEvaluacionId = null)` mantiene el parámetro opcional con valor por defecto `null`.
- **Impacto verificado en DI y fábricas de pruebas (`IntegrationTests`):**
  - `Infrastructure/DependencyInjection.cs` ya registra `IComiteEvaluadorRepository` y `IConsultaRubricaParaEvaluacionRepository` (`AddScoped`).
  - `Application/DependencyInjection.cs` ya registra `ObtenerMisAsignacionesQueryHandler` (`AddScoped`).
  - Auditoría previa de **todas** las fábricas de `Ascenso.Postulaciones.IntegrationTests`:
    - `Compartido/PostulacionesWebApplicationFactory.cs`: ya registra ambos dobles (`IComiteEvaluadorRepository` e `IConsultaRubricaParaEvaluacionRepository`).
    - `Controllers/SwaggerApiTests.cs`: ya registra ambos dobles en todos sus escenarios.
    - `Controllers/PostulacionesInternasControllerTests.cs`: ya registra ambos dobles.
    - `EnsambladoApiTests.cs`: ya registra ambos dobles.
  - Solo requieren actualización los constructores directos en `ConsultasAsignacionesQueryHandlerTests.cs` (`CrearSutMisAsignaciones`) y las aserciones de propiedades JSON de `AsignacionesApiIntegrationTests.cs` (`ObtenerMisAsignacionesHttp_ComoMiembroComite_Retorna200ConEvaluacionCiegaSinCamposSensibles`, más nuevos escenarios de resolución y caso `null`).
- **Alternativa descartada:** Crear un nuevo endpoint en `RubricasController` por `convocatoriaId` o un nuevo puerto en `Domain/Interfaces/`. Descartado porque violaría la disciplina minimalista (YAGNI) y el alcance acordado, además de obligar a nuevas pruebas de seguridad y fábricas DI innecesarias.

### 2. Contratos TypeScript y Capa de Servicios (`frontend/src/lib/api/ms-pos/`)

- **Extensión aditiva de `types.ts`:**
  - Añadir `rubricaEvaluacionId: string | null` a un nuevo `MiAsignacionDto` y un `PaginaPosDto<T>` (`items`, `pagina`, `tamano`, `total`) —verificado 1:1 contra `PaginaDto<T>` de `ms-postulaciones`.
  - Añadir tipos 1:1 con `EvaluacionesController` y `Application/Evaluaciones/DTOs/`:
    - `EstadoEvaluacion = "BORRADOR" | "ENVIADA_DEFINITIVA" | "INVALIDADA_POR_CONFLICTO"`
    - `CalificacionCriterioDto`, `EvaluacionDto`, `ResumenMiEvaluacionDto`
    - `EvaluacionSupervisionDto`, `EvaluacionesPostulacionDto`
    - `EvaluacionCoevaluadorDto`, `EvaluacionesCoevaluadoresPostulacionDto`
    - `CalificacionCriterioRequest`, `GuardarBorradorEvaluacionRequest`
- **Extensión aditiva de `asignaciones.service.ts`:**
  - Añadir `obtenerMisAsignaciones({ estado?, pagina?, tamano? })` invocando `apiGet<PaginaPosDto<MiAsignacionDto>>("postulaciones", "api/v1/asignaciones-evaluacion/mis-asignaciones", { query })`.
- **Nuevo `evaluaciones.service.ts`:**
  - `obtenerMisEvaluaciones({ estado?, pagina?, tamano? })` → `GET api/v1/evaluaciones/mis-evaluaciones`
  - `obtenerEvaluacionPorAsignacion(asignacionEvaluacionId)` → `GET api/v1/evaluaciones/asignaciones/{asignacionEvaluacionId}`
  - `guardarBorradorEvaluacion(asignacionEvaluacionId, payload)` → `PUT api/v1/evaluaciones/asignaciones/{asignacionEvaluacionId}/borrador`
  - `enviarEvaluacionDefinitiva(asignacionEvaluacionId)` → `POST api/v1/evaluaciones/asignaciones/{asignacionEvaluacionId}/enviar`
  - `obtenerCoevaluadoresPostulacion(postulacionId)` → `GET api/v1/evaluaciones/postulaciones/{postulacionId}/coevaluadores`
  - `obtenerEvaluacionesPostulacion(postulacionId)` → `GET api/v1/evaluaciones/postulaciones/{postulacionId}`
- **Reutilización existente:** `obtenerRubricaPorId(rubricaId)` de `rubricas.service.ts` y `cargarConvocatoriasAuxiliares()` de `catalogos-auxiliares.service.ts` (degradando silenciosamente si falla por falta de `convocatorias:leer`).

### 3. Arquitectura de UI, Validaciones y Fórmula de Puntaje en `/evaluaciones`

- **Ruta App Router:** `frontend/src/app/(dashboard)/evaluaciones/page.tsx` (wrapper servidor mínimo <= 15 líneas que recibe `searchParams: Promise<{ asignacionId?: string | string[]; postulacionId?: string | string[] }>`, aplica `await searchParams` y monta `<EvaluacionesView />`).
- **Componentes cohesivos en `frontend/src/components/evaluaciones/`:**
  - `evaluaciones-utils.ts`: utilidades puras (traducción de estados a `BadgeVariant` y etiquetas en español, validación de puntaje por criterio `[puntajeMinimo, puntajeMaximo]` y máximo 2 decimales, validación de longitudes `<= 1000` / `<= 2000`, cálculo del puntaje total ponderado estimado replicando `ServicioCalculoPuntajeEvaluacion.cs`, lectura/escritura segura de historial en `localStorage` bajo clave `ascenso.evaluaciones.supervision.historial.v1`, y helper de clasificación de errores neutros).
  - `evaluaciones-view.tsx`: contenedor principal con `EvaluacionSubnav`, cabecera *Ascenso Higher Ed Portal*, aviso global de estado sin permisos cuando falten ambos (`evaluaciones:calificar` y `comites:gestionar`), y bloques PBAC independientes con `PermissionGate`:
    - **Bloque Evaluador (`evaluaciones:calificar`):**
      - Aviso prominente de **Evaluación Ciega (`RN-PLT-02`)**.
      - 4 `KpiCard`: asignaciones totales en bandeja, pendientes/en progreso en página actual, evaluaciones en borrador y evaluaciones enviadas definitivas.
      - Sub-pestañas o secciones claras para **Mis Asignaciones** (con botón *Calificar* / *Ver evaluación* y acceso rápido a *Ver coevaluadores*) y **Mis Evaluaciones** (con puntaje ponderado, criterios calificados, estado y acción *Abrir evaluación* / *Ver coevaluadores*), cada una con filtro de estado y `Pagination`.
    - **Bloque Supervisión (`comites:gestionar`):** montado mediante `<SupervisionEvaluacionesPanel />`.
  - `calificacion-drawer.tsx`: reutiliza `Drawer` de `@/components/ui/drawer` (ampliando legibilidad del contenido interno o aprovechando el panel lateral existente sin romper su API). Flujo de apertura:
    1. En paralelo o secuencia controlada: invoca `obtenerEvaluacionPorAsignacion(asignacion.asignacionEvaluacionId)`. Si recibe `ApiProblemError` con `status === 404` (`EVALUACION_NO_ENCONTRADA`), establece `evaluacion = null` y muestra estado neutro *"Sin borrador guardado aún"*.
    2. Resuelve `rubricaId = evaluacion?.rubricaEvaluacionId ?? asignacion.rubricaEvaluacionId`. Si es `null`, muestra `EmptyState` / banner informativo indicando que la convocatoria aún no tiene rúbrica disponible y deshabilita guardado/envío. Si es UUID válido, invoca `obtenerRubricaPorId(rubricaId)` y ordena los criterios por `orden`.
    3. Determina `soloLectura = evaluacion?.estado === "ENVIADA_DEFINITIVA" || evaluacion?.estado === "INVALIDADA_POR_CONFLICTO" || asignacion.estado === "REASIGNADA_POR_CONFLICTO"`.
    4. Muestra banner de aviso `RN-POS-05` cuando `rubrica.estado === "PUBLICADA"` (*"Al guardar la primera calificación, la rúbrica quedará bloqueada automáticamente para garantizar igualdad de criterios"*), o aviso de rúbrica en `BORRADOR` si todavía no fue publicada.
    5. Renderiza cada criterio con su peso porcentual, rango permitido `[puntajeMinimo, puntajeMaximo]`, input numérico validado (`<= 2` decimales) y textarea de comentario (`<= 1000` chars con contador), más textarea de comentarios generales (`<= 2000` chars con contador).
    6. Calcula en vivo el **puntaje total ponderado estimado** con la fórmula idéntica al backend:
       $$\text{estimado} = \text{round}_2\!\left(\sum_{c \in \text{calificados}} \frac{\text{puntaje}_c - \min_c}{\max_c - \min_c} \cdot \text{pesoPorcentual}_c\right)$$
       mostrando cuántos criterios están calificados (`X / N`) y aclarando si es parcial o completo.
    7. **Guardar borrador:** valida que exista al menos 1 criterio con puntaje válido (y que ningún criterio ingresado sea inválido), envía `PUT .../borrador`, actualiza estado local y refresca bandejas.
    8. **Enviar evaluación definitiva:** habilitado solo si el 100 % de los criterios tiene puntaje válido y no hay errores de validación cliente; abre `<ConfirmarEnvioModal />` que ejecuta secuencialmente `PUT .../borrador` y luego `POST .../enviar`, manteniendo abierto el modal y el drawer con `<ProblemAlert />` si falla cualquiera de los dos pasos.
  - `confirmar-envio-modal.tsx`: reutiliza `Modal` de `@/components/ui/modal`, muestra resumen de criterios calificados, puntaje estimado, advertencia explícita de irreversibilidad (inmutabilidad tras envío definitivo) y `<ProblemAlert error={error} />`.
  - `coevaluadores-panel.tsx`: reutiliza `Modal` o `Drawer` (se usará `Modal` para poder abrirlo tanto desde la tabla como desde el detalle de evaluación sin colisionar con el `Drawer`), consulta `GET .../postulaciones/{postulacionId}/coevaluadores`, resuelve nombres de criterios vía `obtenerRubricaPorId` (*best-effort* con caché en memoria del componente), trata `409 PERIODO_REVISION_ABIERTO` y `403 EVALUACION_CONFIDENCIAL` como tarjetas informativas neutras (nunca `<ProblemAlert />` rojo), y muestra cada par como *Coevaluador 1*, *Coevaluador 2* (cero `evaluadorId`).
  - `supervision-evaluaciones-panel.tsx`: buscador por UUID de postulación (`esGuidValido`), chips de historial reciente persistidos de forma segura en `localStorage` (máximo 8 postulaciones recientes, tolerante a SSR/`try-catch`), consumo de `GET .../evaluaciones/postulaciones/{postulacionId}`, visualización de estado (`ENVIADA_DEFINITIVA`, `INVALIDADA_POR_CONFLICTO`), `puntajeTotalPonderado`, `fechaInicio`, `fechaEnvio`, `comentariosGenerales`, bloque destacado de `motivoInvalidacion` cuando exista y tabla de calificaciones por criterio (enriquecida *best-effort* con `obtenerRubricaPorId`).

### 4. Integración Aditiva en Navegación y Middleware

- **`frontend/src/middleware.ts`:**
  - Añadir `"/evaluaciones"` a `RUTAS_PROTEGIDAS`.
  - Añadir `"/evaluaciones/:path*"` a `config.matcher`.
- **`frontend/src/components/evaluacion/evaluacion-subnav.tsx`:**
  - Convertir a conciencia PBAC mediante `useSession()` + `tieneAlgunPermiso`:
    - `/rubricas` (*Rúbricas de Evaluación*): visible con `rubricas:gestionar` o `evaluaciones:calificar`.
    - `/comites` (*Comités y Asignaciones*): visible con `comites:gestionar` o `asignaciones:autorizar_excepcion`.
    - `/evaluaciones` (*Evaluaciones*): nueva pestaña visible con `evaluaciones:calificar` o `comites:gestionar`.
  - Mientras `status === "loading"` (sesión hidratando), no ocultar bruscamente las pestañas activas para evitar parpadeo visual.
- **`frontend/src/components/layout/topbar.tsx`:**
  - En el ítem `"Evaluación y Comité"`:
    - `matchPrefixes: ["/rubricas", "/comites", "/evaluaciones"]`.
    - Visibilidad garantizada siempre que el usuario posea al menos uno de `["rubricas:gestionar", "comites:gestionar", "asignaciones:autorizar_excepcion", "evaluaciones:calificar"]` (incluso si el usuario combina algún rol externo como evaluador externo).
    - Resolución dinámica de `href` según prioridad de permisos:
      1. `tienePermiso(permissions, "rubricas:gestionar")` → `"/rubricas"`
      2. `tieneAlgunPermiso(permissions, ["comites:gestionar", "asignaciones:autorizar_excepcion"])` → `"/comites"`
      3. `tienePermiso(permissions, "evaluaciones:calificar")` → `"/evaluaciones"`
      4. Por defecto (sesión aún cargando o sin coincidencia) → `"/rubricas"`.

## Risks / Trade-offs

- **Consultas adicionales por convocatoria en `ObtenerMisAsignacionesQueryHandler`:** Al resolver comité + rúbrica una vez por cada `convocatoriaId` distinto de la página actual, si una página tiene `K` convocatorias distintas (típicamente `K <= 3`, acotado por `tamano <= 100`), se ejecutan `<= 2 * K` lecturas `.AsNoTracking()` por PK/índice único (`ux_rubricas_programa_convocatoria`). Es un trade-off deliberadamente minimalista que evita crear nuevos puertos o vistas SQL en este cambio; si en el futuro se escalan páginas con decenas de convocatorias distintas, se puede optimizar con una consulta batch por `IReadOnlyCollection<Guid>` detrás del mismo handler sin alterar el contrato HTTP.
- **Doble llamada `PUT .../borrador` + `POST .../enviar` al enviar evaluación definitiva:** Si `PUT .../borrador` tiene éxito y `POST .../enviar` falla (por ejemplo por `409 PERIODO_REVISION_CERRADO` o `422 EVALUACION_INCOMPLETA`), el borrador ya queda persistido en el servidor y el modal/drawer permanece abierto con `<ProblemAlert />` y el borrador actualizado en pantalla para que el usuario sepa el estado real y no pierda su trabajo.
- **Degradación de nombres de criterios y convocatorias:** Un evaluador sin `convocatorias:leer` verá identificadores acotados de convocatoria en lugar de nombres completos; en supervisión, si el supervisor tiene `comites:gestionar` pero no `rubricas:gestionar` ni `evaluaciones:calificar`, `GET /api/v1/rubricas/{id}` devolvería `403`, por lo que la resolución de nombres de criterios en supervisión se ejecutará en modo estrictamente *best-effort* (`try/catch` silencioso) degradando limpiamente a `Criterio #1`, `Criterio #2` + identificador acotado sin mostrar errores espurios.
- **Persistencia local en `localStorage` para historial de supervisión:** Solo almacena UUIDs de postulación y etiquetas de fecha de última consulta (cero tokens, cero PII, cero puntajes sensibles) dentro de bloques `try/catch` con validación de esquema al leer.
