# Design

## Context

El portal web en `frontend/` utiliza Next.js 15 (App Router), React 19, TypeScript estricto (`strict: true`, `noUncheckedIndexedAccess: true`), Tailwind CSS v4 con tokens `Ascenso Higher Ed Portal`, autenticación OIDC BFF con Keycloak (`next-auth` v5 + `ascenso-web`), `AuthGuard`, `Topbar` horizontal, kit UI compartido en `frontend/src/components/ui/` y cliente HTTP proxy BFF (`@/lib/api/client` -> `/api/proxy/{service}/...`) con soporte ya configurado para las claves `"postulaciones"` (`MS_POSTULACIONES_API_URL`) y `"prg"` (`MS_PRG_API_URL`) y parseo uniforme de RFC 7807 (`ApiProblemError`).

Los contratos reales verificados en el código fuente del backend son:
- `Apps/services/ms-postulaciones/Ascenso.Postulaciones.Api/Controllers/v1/RubricasController.cs`
- `Apps/services/ms-postulaciones/Ascenso.Postulaciones.Api/Controllers/v1/ComitesEvaluadoresController.cs`
- `Apps/services/ms-postulaciones/Ascenso.Postulaciones.Api/Controllers/v1/AsignacionesEvaluacionController.cs`
- `Apps/services/ms-postulaciones/Ascenso.Postulaciones.Api/Controllers/v1/ConvocatoriasController.cs` (auxiliar `GET /api/v1/convocatorias/abiertas`)
- `Apps/services/ms-postulaciones/Ascenso.Postulaciones.Api/Program.cs` (políticas RBAC reales) y `Middlewares/ManejadorExcepcionesDominio.cs` + `Seguridad/ManejadorResultadoAutorizacionRubricas.cs`
- DTOs, validadores FluentValidation y enums en `Ascenso.Postulaciones.Application/{Rubricas,Comites,Asignaciones}/` y `Ascenso.Postulaciones.Domain/{Rubricas,Comites,Asignaciones,Enums,Excepciones}/`
- Auxiliares de catálogo de programas/convocatorias en `Apps/services/ms-prg/Ascenso.Programas.Api/Controllers/v1/{ProgramasController.cs,ConvocatoriasController.cs}`

A diferencia de `MS-PRG` (PBAC con `PermissionGate`), `MS-POS` aplica autorización **RBAC por roles JWT** (`COORDINADOR_PROGRAMA`, `MIEMBRO_COMITE`, `DIRECCION`). El objetivo de este diseño es integrar `/rubricas` (`RF-07`) y `/comites` (`RF-06`) de forma estrictamente aditiva y aislada respecto a los módulos ya existentes, sin modificar ningún microservicio ni inventar endpoints.

## Goals / Non-Goals

**Goals:**
- Integrar las pantallas funcionales de **Rúbricas de Evaluación** (`/rubricas`, RF-07: HU 7.1, 7.2, 7.3) y **Comités Evaluadores, Asignaciones y Excepción de Evaluador Único** (`/comites`, RF-06: HU 6.1, 6.2, 6.3) conectadas 1:1 al backend real de `ms-postulaciones` vía proxy BFF `"postulaciones"`.
- Introducir infraestructura compartida reutilizable para el bloque de Evaluación y Comité: `RoleGate` (RBAC sobre `tieneRol`), `EvaluacionSubnav` (sub-navegación horizontal extensible para futuros PRs de RF-08, RF-39, RF-09, RF-10 y RF-31) y capa tipada `frontend/src/lib/api/ms-pos/`.
- Mantener cambios mínimos y estrictamente aditivos en archivos compartidos (`topbar.tsx`, `middleware.ts`, `token.ts`) para evitar conflictos con los módulos existentes.
- Reutilizar al 100 % el sistema de diseño `Ascenso Higher Ed Portal` y los primitivos de `frontend/src/components/ui/` (`Badge`, `Drawer`, `EmptyState`, `KpiCard`, `Modal`, `ProblemAlert`, `Skeleton`), preservando formularios abiertos ante errores `400`/`403`/`409`/`422`.
- Documentar y resolver de forma transparente cada brecha de listado auxiliar (rúbricas por convocatoria, convocatorias, postulaciones en `EN_EVALUACION` y usuarios evaluadores) mediante selectores conectados a endpoints reales cuando existan y entrada manual de UUID validado + historial reciente en memoria de sesión como respaldo explícito.

**Non-Goals:**
- Modificar `Apps/services/`, `compose.yaml`, `deploy/keycloak/` o `.github/workflows/`.
- Inventar endpoints inexistentes en `ms-postulaciones` o modificar módulos ajenos (`donantes/`, `universidades/`, `programas/`, `presupuesto/`, `becas/`).
- Implementar las vistas de `RF-08` (Evaluaciones ciegas), `RF-39` (Conflictos de Interés), `RF-09`/`RF-10` (Consolidación, Rankings y Lista de Espera) ni `RF-31` (Notificaciones del Comité).
- Persistir tokens o datos sensibles en `localStorage`/`sessionStorage`.

## Decisions

### 1. Arquitectura de módulos en `frontend/src/`

```text
frontend/src/
├── middleware.ts                                      # [Aditivo] Agregar "/rubricas" y "/comites" a RUTAS_PROTEGIDAS y config.matcher
├── lib/
│   ├── auth/
│   │   └── token.ts                                   # [Aditivo] Agregar DIRECCION y MIEMBRO_COMITE a ETIQUETAS_ROLES
│   └── api/
│       └── ms-pos/
│           ├── types.ts                               # Tipos, DTOs, Requests y Enums 1:1 con ms-postulaciones
│           ├── rubricas.service.ts                    # Proxy /api/proxy/postulaciones/api/v1/rubricas*
│           ├── comites.service.ts                     # Proxy /api/proxy/postulaciones/api/v1/comites-evaluadores*
│           ├── asignaciones.service.ts                # Proxy /api/proxy/postulaciones/api/v1/asignaciones-evaluacion*
│           └── catalogos-auxiliares.service.ts        # Lectura auxiliar de programas (ms-prg) y convocatorias (ms-prg / ms-pos abiertas)
├── components/
│   ├── auth/
│   │   └── role-gate.tsx                              # [Nuevo] Gate RBAC basado en tieneRol(session.user.roles, ...)
│   ├── layout/
│   │   └── topbar.tsx                                 # [Aditivo] 1 entrada al final de NAV_ITEMS: "Evaluación y Comité" (/rubricas)
│   ├── evaluacion/
│   │   └── evaluacion-subnav.tsx                      # [Nuevo] Sub-navegación horizontal compartida (/rubricas, /comites)
│   ├── rubricas/
│   │   ├── rubricas-view.tsx                          # Vista principal RF-07: búsqueda/historial, KPIs, barra 100%, tabla criterios, banner BLOQUEADA
│   │   ├── crear-rubrica-modal.tsx                    # Modal POST /api/v1/rubricas (selector programa/convocatoria + fallback UUID)
│   │   ├── criterio-modal.tsx                         # Modal reutilizable POST/PUT criterios con validaciones de peso y escala
│   │   ├── publicar-rubrica-modal.tsx                 # Diálogo de confirmación explícita POST .../publicar
│   │   └── clonar-rubrica-modal.tsx                   # Modal POST .../{id}/clonar (HU 7.3)
│   └── comites/
│       ├── comites-view.tsx                           # Vista principal RF-06: consulta/alta comité, miembros, carga, asignaciones, excepción
│       ├── crear-comite-modal.tsx                     # Modal POST /api/v1/comites-evaluadores (con jefaturaUsuarioId)
│       ├── agregar-miembro-modal.tsx                  # Modal POST .../{id}/miembros (INTERNO / EXTERNO)
│       ├── asignar-evaluadores-panel.tsx              # Formulario modo manual vs automático + tabla de asignaciones vigentes de postulación
│       └── excepcion-evaluador-unico-panel.tsx        # Panel/modal independiente HU 6.3 protegido con RoleGate DIRECCION
└── app/(dashboard)/
    ├── rubricas/page.tsx                              # Wrapper mínimo (<= 10 líneas) -> <RubricasView />
    └── comites/page.tsx                               # Wrapper mínimo (<= 10 líneas) -> <ComitesView />
```

### 2. Navegación aditiva, rutas protegidas y `RoleGate` (RBAC)

- **`frontend/src/components/layout/topbar.tsx`:**
  - Añadir al final de `NAV_ITEMS` una sola entrada: `{ href: "/rubricas", label: "Evaluación y Comité", icon: Scale, matchPrefixes: ["/rubricas", "/comites"] }` (extensión opcional retrocompatible de `NavItem`), de modo que tanto `/rubricas` como `/comites` resalten el enlace padre con el acento naranja institucional sin alterar ninguna de las 5 entradas existentes.
- **`frontend/src/components/evaluacion/evaluacion-subnav.tsx`:**
  - Barra horizontal de pestañas de navegación (`Link` de Next.js con `usePathname()`) montada en el encabezado de `/rubricas` y `/comites`:
    - **Rúbricas de Evaluación** (`/rubricas`)
    - **Comités y Asignaciones** (`/comites`)
  - Diseñada como arreglo declarativo (`EVALUACION_TABS`) para incorporar en siguientes PRs Evaluaciones (`/evaluaciones`), Conflictos de Interés (`/conflictos`), Consolidación y Rankings (`/rankings`) y Notificaciones (`/notificaciones-comite`) sin duplicar estilos.
- **`frontend/src/middleware.ts`:**
  - Añadir `"/rubricas"` y `"/comites"` a `RUTAS_PROTEGIDAS`, y `"/rubricas/:path*"` y `"/comites/:path*"` a `config.matcher`.
- **`frontend/src/lib/auth/token.ts`:**
  - Añadir a `ETIQUETAS_ROLES`:
    - `DIRECCION: "Dirección"`
    - `MIEMBRO_COMITE: "Miembro del Comité"`
- **`frontend/src/components/auth/role-gate.tsx`:**
  - Interfaz espejo de `PermissionGate` (`role?: RolEvaluacion`, `anyOf?: readonly RolEvaluacion[]`, `fallback?: ReactNode`, `children: ReactNode`), evaluando con `tieneRol(session?.user?.roles, rol)` contra los roles reales `COORDINADOR_PROGRAMA`, `DIRECCION` y `MIEMBRO_COMITE`.

### 3. Tabla 1:1 de contratos reales (`ms-postulaciones` y auxiliares)

Todas las llamadas principales pasan por `@/lib/api/client` con `service = "postulaciones"` (`/api/proxy/postulaciones/...`):

| # | Módulo / HU | Método y ruta real (`ms-postulaciones`) | Payload / Query | Respuesta real | Roles backend (`Program.cs`) | Gate UI (`RoleGate`) | Errores RFC 7807 (`status` + `codigo`) |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 1 | RF-07 / HU 7.1 | `POST /api/v1/rubricas` | `{ programaBecaId, convocatoriaId, nombre }` | `201` `RubricaDto` | `COORDINADOR_PROGRAMA` | `COORDINADOR_PROGRAMA` | `400 VALIDACION_FALLIDA`/`RUBRICA_INVALIDA`, `403 PERMISO_DENEGADO`, `409 RUBRICA_DUPLICADA` |
| 2 | RF-07 / HU 7.1-7.2 | `GET /api/v1/rubricas/{id}` | Path `id: Guid` | `200` `RubricaDto` | `COORDINADOR_PROGRAMA`, `MIEMBRO_COMITE` | `COORDINADOR_PROGRAMA`, `MIEMBRO_COMITE` | `403 PERMISO_DENEGADO`, `404 RUBRICA_NO_ENCONTRADA` |
| 3 | RF-07 / HU 7.1 | `POST /api/v1/rubricas/{id}/criterios` | `{ nombre, descripcion, pesoPorcentual, puntajeMinimo, puntajeMaximo }` | `201` `RubricaDto` | `COORDINADOR_PROGRAMA` | `COORDINADOR_PROGRAMA` | `400 VALIDACION_FALLIDA`/`CRITERIO_INVALIDO`, `403 PERMISO_DENEGADO`, `404 RUBRICA_NO_ENCONTRADA`, `409 RUBRICA_BLOQUEADA` |
| 4 | RF-07 / HU 7.1 | `PUT /api/v1/rubricas/{id}/criterios/{criterioId}` | `{ nombre, descripcion, pesoPorcentual, puntajeMinimo, puntajeMaximo }` | `200` `RubricaDto` | `COORDINADOR_PROGRAMA` | `COORDINADOR_PROGRAMA` | `400 VALIDACION_FALLIDA`/`CRITERIO_INVALIDO`, `403 PERMISO_DENEGADO`, `404 RUBRICA_NO_ENCONTRADA`/`CRITERIO_NO_ENCONTRADO`, `409 RUBRICA_BLOQUEADA` |
| 5 | RF-07 / HU 7.1 | `DELETE /api/v1/rubricas/{id}/criterios/{criterioId}` | Path `id`, `criterioId` | `200` `RubricaDto` | `COORDINADOR_PROGRAMA` | `COORDINADOR_PROGRAMA` | `403 PERMISO_DENEGADO`, `404 RUBRICA_NO_ENCONTRADA`/`CRITERIO_NO_ENCONTRADO`, `409 RUBRICA_BLOQUEADA` |
| 6 | RF-07 / HU 7.1 | `POST /api/v1/rubricas/{id}/publicar` | Sin cuerpo | `200` `RubricaDto` | `COORDINADOR_PROGRAMA` | `COORDINADOR_PROGRAMA` | `403 PERMISO_DENEGADO`, `404 RUBRICA_NO_ENCONTRADA`, `409 RUBRICA_BLOQUEADA`, `422 PESOS_INVALIDOS` |
| 7 | RF-07 / HU 7.3 | `POST /api/v1/rubricas/{rubricaOrigenId}/clonar` | `{ convocatoriaDestinoId, programaBecaDestinoId?, nombre? }` | `201` `RubricaDto` | `COORDINADOR_PROGRAMA` | `COORDINADOR_PROGRAMA` | `400 VALIDACION_FALLIDA`/`RUBRICA_INVALIDA`, `403 PERMISO_DENEGADO`, `404 RUBRICA_NO_ENCONTRADA`, `409 RUBRICA_DUPLICADA`, `422 RUBRICA_ORIGEN_NO_CLONABLE` |
| 8 | RF-06 / HU 6.1 | `POST /api/v1/comites-evaluadores` | `{ programaBecaId, convocatoriaId, nombre, jefaturaUsuarioId }` | `201` `ComiteEvaluadorDto` | `COORDINADOR_PROGRAMA` | `COORDINADOR_PROGRAMA` | `400 VALIDACION_FALLIDA`, `403 PERMISO_DENEGADO`, `409 COMITE_DUPLICADO`, `422 COMITE_INVALIDO` |
| 9 | RF-06 / HU 6.1 | `GET /api/v1/comites-evaluadores/{id}` | Path `id: Guid` | `200` `ComiteEvaluadorDto` | `COORDINADOR_PROGRAMA` | `COORDINADOR_PROGRAMA` | `400`, `403 PERMISO_DENEGADO`, `404 COMITE_NO_ENCONTRADO` |
| 10 | RF-06 / HU 6.1 | `GET /api/v1/comites-evaluadores/programas/{programaBecaId}/convocatorias/{convocatoriaId}` | Path `programaBecaId`, `convocatoriaId` | `200` `ComiteEvaluadorDto` | `COORDINADOR_PROGRAMA` | `COORDINADOR_PROGRAMA` | `400`, `403 PERMISO_DENEGADO`, `404 COMITE_NO_ENCONTRADO` |
| 11 | RF-06 / HU 6.1 | `POST /api/v1/comites-evaluadores/{id}/miembros` | `{ usuarioEvaluadorId, tipo: "INTERNO" \| "EXTERNO" }` | `201` `ComiteEvaluadorDto` | `COORDINADOR_PROGRAMA` | `COORDINADOR_PROGRAMA` | `400 VALIDACION_FALLIDA`, `403 PERMISO_DENEGADO`, `404 COMITE_NO_ENCONTRADO`, `409 MIEMBRO_COMITE_DUPLICADO`, `422 COMITE_INACTIVO`/`COMITE_INVALIDO` |
| 12 | RF-06 / HU 6.1 | `DELETE /api/v1/comites-evaluadores/{id}/miembros/{miembroId}` | Path `id`, `miembroId` | `200` `ComiteEvaluadorDto` | `COORDINADOR_PROGRAMA` | `COORDINADOR_PROGRAMA` | `403 PERMISO_DENEGADO`, `404 COMITE_NO_ENCONTRADO`/`MIEMBRO_COMITE_NO_ENCONTRADO`, `422 JEFATURA_NO_DESVINCULABLE`/`COMITE_INACTIVO` |
| 13 | RF-06 / HU 6.2 | `GET /api/v1/asignaciones-evaluacion/comites/{comiteId}/carga` | Path `comiteId: Guid` | `200` `CargaEvaluadorDto[]` | `COORDINADOR_PROGRAMA` | `COORDINADOR_PROGRAMA` | `403 PERMISO_DENEGADO`, `404 COMITE_NO_ENCONTRADO` |
| 14 | RF-06 / HU 6.2 | `GET /api/v1/asignaciones-evaluacion/postulaciones/{postulacionId}` | Path `postulacionId: Guid` | `200` `AsignacionesPostulacionDto` | `COORDINADOR_PROGRAMA` | `COORDINADOR_PROGRAMA` | `403 PERMISO_DENEGADO` |
| 15 | RF-06 / HU 6.2 | `POST /api/v1/asignaciones-evaluacion` | `{ comiteId, postulacionId, fechaLimiteEvaluacion, usuariosEvaluadoresIds? \| cantidadEvaluadores? }` | `201` `AsignacionesPostulacionDto` | `COORDINADOR_PROGRAMA` | `COORDINADOR_PROGRAMA` | `400 VALIDACION_FALLIDA`, `403 PERMISO_DENEGADO`, `404 COMITE_NO_ENCONTRADO`/`POSTULACION_NO_ENCONTRADA`, `409 POSTULACION_NO_EN_EVALUACION`/`ASIGNACION_DUPLICADA`, `422 ASIGNACION_INVALIDA`/`COMITE_INACTIVO`/`EVALUACIONES_INSUFICIENTES`/`EVALUADOR_NO_MIEMBRO_ACTIVO`/`EVALUADOR_CON_CONFLICTO_INTERES` |
| 16 | RF-06 / HU 6.3 | `POST /api/v1/asignaciones-evaluacion/postulaciones/{postulacionId}/excepcion-evaluador-unico` | `{ justificacion }` (10..1000 chars) | `201` `ExcepcionEvaluadorUnicoDto` | `COORDINADOR_PROGRAMA`, `DIRECCION` | **`DIRECCION`** (restricción operativa UI) | `400 JUSTIFICACION_REQUERIDA`/`VALIDACION_FALLIDA`, `403 PERMISO_DENEGADO`/`CONFLICTO_INTERES_DECISOR`, `404 POSTULACION_NO_ENCONTRADA`, `409 POSTULACION_NO_EN_EVALUACION`/`EXCEPCION_YA_AUTORIZADA`, `422 EXCEPCION_NO_APLICABLE`/`ASIGNACION_INVALIDA` |
| 17 | RF-06 / HU 6.3 | `GET /api/v1/asignaciones-evaluacion/postulaciones/{postulacionId}/excepcion-evaluador-unico` | Path `postulacionId: Guid` | `200` `ExcepcionEvaluadorUnicoDto` | `COORDINADOR_PROGRAMA` | `COORDINADOR_PROGRAMA` | `400`, `403 PERMISO_DENEGADO`, `404 EXCEPCION_NO_ENCONTRADA` |

**Endpoints auxiliares de solo lectura consumidos para selectores (sin inventar endpoints):**
- `GET /api/v1/programas?tamanoPagina=100` vía proxy `"prg"` (reutilizando `listarProgramas` de `ms-prg/programas.service.ts`) para selector de **Programa de Beca**.
- `GET /api/v1/convocatorias?tamanoPagina=100&programaBecaId={id}` vía proxy `"prg"` (sujeto a PBAC `convocatorias:leer`; si devuelve `403`/`503`, degradación silenciosa sin error bloqueante).
- `GET /api/v1/convocatorias/abiertas` vía proxy `"postulaciones"` (solo `[Authorize]`, devuelve `ConvocatoriaAbiertaDto[]` como complemento de selectores).

### 4. Tipos TypeScript y reglas de validación 1:1 (`frontend/src/lib/api/ms-pos/types.ts`)

- **Enums literales exactos en MAYÚSCULAS (`CodigoEnum.ACodigo()`):**
  - `EstadoRubrica = "BORRADOR" | "PUBLICADA" | "BLOQUEADA"`
  - `MotivoBloqueoRubrica = "INICIO_EVALUACION" | "PRIMERA_CALIFICACION"`
  - `TipoEvaluador = "INTERNO" | "EXTERNO"`
  - `RolMiembroComite = "JEFATURA" | "EVALUADOR"`
  - `EstadoAsignacionEvaluacion = "PENDIENTE" | "EN_PROGRESO" | "COMPLETADA" | "REASIGNADA_POR_CONFLICTO"`
- **DTOs 1:1 (`camelCase`):**
  - `RubricaDto`: `id`, `programaBecaId`, `convocatoriaId`, `nombre`, `estado`, `fechaPublicacion`, `criterios: CriterioEvaluacionDto[]`, `sumaPesos`, `diferenciaPara100`, `motivoBloqueo`, `fechaBloqueo`, `soloLectura`, `rubricaOrigenClonadaId?`.
  - `CriterioEvaluacionDto`: `id`, `nombre`, `descripcion`, `pesoPorcentual`, `puntajeMinimo`, `puntajeMaximo`, `orden`.
  - `ComiteEvaluadorDto`: `id`, `programaBecaId`, `convocatoriaId`, `nombre`, `jefaturaUsuarioId`, `fechaConformacion` (`YYYY-MM-DD`), `conformadoPorUsuarioId`, `activo`, `version`, `miembros: MiembroComiteDto[]`.
  - `MiembroComiteDto`: `id`, `usuarioEvaluadorId`, `tipo`, `rol`, `fechaAsignacion` (`YYYY-MM-DD`), `fechaDesvinculacion` (`YYYY-MM-DD | null`), `activo`.
  - `CargaEvaluadorDto`: `miembroComiteId`, `usuarioEvaluadorId`, `tipo`, `rol`, `asignacionesAbiertas`.
  - `AsignacionesPostulacionDto`: `postulacionId`, `asignaciones: AsignacionEvaluacionDto[]`.
  - `AsignacionEvaluacionDto`: `id`, `comiteEvaluadorId`, `convocatoriaId`, `postulacionId`, `miembroComiteId`, `usuarioEvaluadorId`, `estado`, `fechaAsignacion`, `fechaLimiteEvaluacion`, `version`.
  - `ExcepcionEvaluadorUnicoDto`: `id`, `postulacionId`, `justificacion`, `usuarioAutorizadorId`, `fechaAutorizacion`.
- **Reglas de pre-validación cliente alineadas con FluentValidation y dominio:**
  - `nombre` de rúbrica / comité / criterio: obligatorio, `<= 200` caracteres.
  - `descripcion` de criterio: obligatoria, `<= 1000` caracteres.
  - `pesoPorcentual`: `> 0` y `<= 100.00`, máximo 2 decimales.
  - `puntajeMinimo` y `puntajeMaximo`: `0.00..1000.00`, máximo 2 decimales, `puntajeMinimo < puntajeMaximo`.
  - `AsignarEvaluadoresPostulacionRequest`: exactamente UNO de `usuariosEvaluadoresIds` (no vacío) O `cantidadEvaluadores` (`>= 1`), nunca ambos simultáneamente; `fechaLimiteEvaluacion` ISO-8601 válida.
  - `AutorizarExcepcionEvaluadorUnicoRequest.justificacion`: obligatoria, `trim().length` entre `10` y `1000` caracteres.
  - Todos los campos UUID validados con `esGuidValido` antes de invocar el proxy.

### 5. Brechas detectadas en el backend real y resolución explícita en `frontend/`

| # | Brecha detectada al leer el código real | Contrato real verificado | Resolución en `frontend/` (sin tocar backend) |
| --- | --- | --- | --- |
| 1 | **No existe listado ni consulta por convocatoria de Rúbricas** | `RubricasController.cs` solo expone `GET /api/v1/rubricas/{id:guid}`; no existe `GET /api/v1/rubricas` ni `GET .../programas/{p}/convocatorias/{c}`. | Proveer buscador por `rubricaId` (UUID, compatible con query param `?rubricaId=...`), **más** un directorio reciente en memoria de sesión React que indexa `(programaBecaId, convocatoriaId) -> RubricaDto` cada vez que se crea, consulta o clona una rúbrica. Ante `409 RUBRICA_DUPLICADA`, orientar al usuario a cargar la rúbrica existente por su UUID. |
| 2 | **Catálogo parcial de Convocatorias según rol/estado** | `ms-prg` `GET /api/v1/convocatorias` exige PBAC `convocatorias:leer`; `ms-postulaciones` `GET /api/v1/convocatorias/abiertas` solo devuelve convocatorias abiertas (excluye borradores/en evaluación). | Combinar selector de Programas (`ms-prg` `GET /api/v1/programas?tamanoPagina=100`) con carga best-effort de Convocatorias (`ms-prg` `GET /api/v1/convocatorias` -> fallback `ms-postulaciones` `GET /api/v1/convocatorias/abiertas`), manteniendo **siempre** un modo de entrada manual de UUID validado + chips de convocatorias recientes en memoria. |
| 3 | **No existe listado administrativo de Postulaciones `EN_EVALUACION`** | `PostulacionesController.cs` solo expone `GET /api/v1/postulaciones/mias` y `GET /{id}` para el postulante titular; no existe listado por convocatoria para coordinadores/dirección. | Ofrecer entrada de `postulacionId` (UUID validado) con botón "Consultar estado", acompañada de un historial reciente en memoria de postulaciones trabajadas en la sesión (mostrando conteo de asignaciones vigentes y estado de excepción). Si no está en `EN_EVALUACION`, mostrar el error real `409 POSTULACION_NO_EN_EVALUACION` vía `ProblemAlert`. |
| 4 | **No existe directorio de usuarios evaluadores accesible por `COORDINADOR_PROGRAMA`** | `ms-plt` `GET /api/v1/usuarios-internos` exige PBAC `AsignacionRoles` + 2FA (`FiltroSegundoFactorRequerido`), reservado a administración de identidad. | Para `jefaturaUsuarioId` y `usuarioEvaluadorId` (HU 6.1), usar entrada de UUID validado con atajo "Usar mi usuario (`sub`)" cuando la sesión contiene un UUID válido y lista reciente en memoria. En HU 6.2 (asignación manual), poblar los checkboxes automáticamente desde los miembros activos reales del `ComiteEvaluadorDto` cruzados con `CargaEvaluadorDto`, mostrando GUID truncado con botón copiar, tipo y carga abierta. |
| 5 | **Diferencia RBAC en HU 6.3 (`DIRECCION` vs `COORDINADOR_PROGRAMA`)** | En `Program.cs` L97-101, `POST .../excepcion-evaluador-unico` permite `COORDINADOR_PROGRAMA` o `DIRECCION`, mientras que `GET .../comites-evaluadores/*` y `GET .../excepcion-evaluador-unico` solo permiten `COORDINADOR_PROGRAMA`. | Restringir el panel/acción de autorizar excepción en UI **solo a `DIRECCION`** vía `<RoleGate anyOf={["DIRECCION"]}>` (cumpliendo la regla de negocio de HU 6.3). Hacer el panel independiente del comité para que un usuario exclusivamente `DIRECCION` pueda autorizar por `postulacionId` sin fallar por `403` en endpoints de comité/lectura. Si el usuario posee ambos roles, ve ambos paneles coordinados. |
| 6 | **Bloqueo de rúbrica (`BLOQUEADA`) es disparado por dominio, no manualmente** | `RubricasController.cs` no expone endpoint manual de bloqueo (`MotivoBloqueoRubrica`: `INICIO_EVALUACION` o `PRIMERA_CALIFICACION`). | Al recibir `estado === "BLOQUEADA"` o `soloLectura === true`, bloquear/ocultar todas las mutaciones de criterios y publicación, mostrar banner con motivo traducido y `fechaBloqueo`, mantener habilitada la clonación (HU 7.3) y manejar `409 RUBRICA_BLOQUEADA` con opción de recarga inmediata. |
| 7 | **Solo `PUBLICADA` o `BLOQUEADA` pueden clonarse** | `RubricaEvaluacion.Clonar` lanza `422 RUBRICA_ORIGEN_NO_CLONABLE` si `estado === "BORRADOR"`. | Deshabilitar el botón **Clonar Rúbrica** (con tooltip explicativo) cuando la rúbrica está en `BORRADOR`, y propagar `422 RUBRICA_ORIGEN_NO_CLONABLE` / `409 RUBRICA_DUPLICADA` vía `ProblemAlert` dentro del modal sin cerrarlo. |

### 6. Diseño visual, estados obligatorios y UX

- **Kit UI reutilizado:** `Badge`, `EmptyState`, `KpiCard`, `Modal`, `ProblemAlert`, `Skeleton` desde `@/components/ui/` (y `Drawer` si se usa para detalle de asignaciones).
- **Indicador de suma de pesos en `/rubricas`:** barra de progreso visual con valores exactos `tabular-nums`:
  - `sumaPesos === 100`: verde (`#10B981`), habilita **Publicar Rúbrica** (si está en `BORRADOR` y tiene criterios).
  - `sumaPesos < 100`: ámbar (`#F59E0B`), muestra "Falta `diferenciaPara100.toFixed(2)`% para alcanzar 100.00%".
  - `sumaPesos > 100`: rojo (`#EF4444`), muestra "Excede `100.00%` por `Math.abs(diferenciaPara100).toFixed(2)`%".
- **Confirmaciones irreversibles:** publicación de rúbrica (`POST .../publicar`), desvinculación de miembro (`DELETE .../miembros/{miembroId}`) y autorización de Excepción de Evaluador Único (`POST .../excepcion-evaluador-unico`) requieren confirmación explícita.
- **Preservación de formularios ante error:** ningún modal/panel se cierra ni limpia sus campos cuando `apiPost`/`apiPut`/`apiDelete` lanza `ApiProblemError`.

## Risks / Trade-offs

- **Historial en memoria volátil al recargar la página:** Al no usar `localStorage` para estado operativo y no existir listados de rúbricas/postulaciones en `ms-postulaciones`, un F5 limpia el historial reciente en memoria. **Mitigación:** soportar query params (`?rubricaId=...`, `?comiteId=...`) en las URLs para recargas/enlaces directos y mantener siempre visible la barra de consulta rápida por UUID/programa-convocatoria.
- **Nombres humanos de evaluadores no expuestos en `ms-postulaciones`:** Los DTOs devuelven `usuarioEvaluadorId` y `jefaturaUsuarioId` como `Guid`. **Mitigación:** mostrar `truncarGuid` con botón copiar al portapapeles (y etiqueta `"Tú"` si coincide con `session.user.id`), sin inventar nombres ficticios.
- **Degradación de `GET /api/v1/convocatorias` en `ms-prg` para usuarios sin permiso PBAC:** Un `COORDINADOR_PROGRAMA` enfocado en `MS-POS` podría carecer de `convocatorias:leer` en `ms-prg`. **Mitigación:** capturar `403`/`503` en `catalogos-auxiliares.service.ts` de forma silenciosa, complementar con `GET /api/v1/convocatorias/abiertas` de `ms-postulaciones` y nunca bloquear la entrada manual de UUID.
