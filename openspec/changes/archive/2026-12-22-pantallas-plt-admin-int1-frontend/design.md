# Design

## Context

`frontend/` ya dispone de la arquitectura base Next.js 15 (App Router) + React 19 + TypeScript estricto + Tailwind CSS v4 con los tokens oficiales de `docs/design_system.md` en `src/app/globals.css`, autenticación OIDC PKCE con Auth.js v5 (`src/auth.ts`), proxy BFF server-side `/api/proxy/[service]/[...path]` (que ya reconoce la clave `"plt"` hacia `MS_PLT_API_URL`) y primitivos visuales compartidos en `src/components/ui/` (`Badge`, `Drawer`, `EmptyState`, `KpiCard`, `Modal`, `Pagination`, `ProblemAlert`, `Skeleton`) más `PermissionGate` y `RoleGate`.

Por su parte, `Apps/services/ms-plt/Ascenso.Plataforma.Api` ya expone y tiene verificados E2E los controladores reales de **RF-37** (`PermisosController`, `RolesController`, `UsuariosInternosController`) y **RF-38** (`PeriodosAcademicosController`), todos protegidos por PBAC granular y `FiltroSegundoFactorRequerido` (`amr` con `totp` en mutaciones y endpoints administrativos).

Este cambio corresponde a la **Fase 1** del roadmap maestro `openspec/roadmaps/frontend_integrante_1.md` e incluye los ajustes transversales mínimos de navegación (Fase 0) para mantener la barra `Topbar` limpia y consistente con los módulos ya entregados por los demás integrantes.

## Goals / Non-Goals

**Goals:**
- Incorporar un módulo unificado **`Plataforma`** en `/administracion/*` con sub-navegación horizontal (`AdministracionSubnav`, idéntica en estética a `EvaluacionSubnav`) que agrupe **Calendario Académico** (`/administracion/calendario`), **Roles y Permisos** (`/administracion/roles`) y **Usuarios Internos** (`/administracion/usuarios`) sin saturar `Topbar`.
- Filtrar de forma no disruptiva `NAV_ITEMS` en `Topbar` según rol/permisos de la sesión para que cuentas externas (`POSTULANTE` / `BECARIO` sin permisos administrativos) no vean enlaces internos de gestión, preparando el terreno para la Fase 3 (Portal del Postulante).
- Construir clientes HTTP 100% tipados en `frontend/src/lib/api/ms-plt/` alineados campo por campo con los DTOs y serializadores reales de `MS-PLT` (incluyendo particularidades de `System.Text.Json` sin `JsonStringEnumConverter`).
- Garantizar cumplimiento visual estricto con `docs/design_system.md` (`#F97316`, `#EA580C`, `#FFF7ED`, `#FED7AA`, `#F8FAFC`, `#0F172A`, `Plus Jakarta Sans` + `Inter`) reutilizando los componentes de `src/components/ui/`.

**Non-Goals:**
- Modificar cualquier archivo de backend en `Apps/services/`, `deploy/keycloak/` o `.github/workflows/`.
- Introducir librerías npm nuevas (no se requieren dependencias adicionales en Fase 1).
- Implementar en este cambio las pantallas de Fases 2–5 (`Convocatorias`, `Portal Postulante`, `Revisión Documental` y `Mensajería SignalR`).

## Decisions

### 1. Agrupación bajo `/administracion/*` con `AdministracionSubnav` y visibilidad en `Topbar`
- **Decisión:** Agregar una única entrada **`Plataforma`** (`href: "/administracion/calendario"`, `matchPrefixes: ["/administracion"]`, ícono `Settings2` o `Shield` de `lucide-react`) al final de `NAV_ITEMS` en `topbar.tsx`. Aterriza por defecto en `/administracion/calendario` porque `GET /api/v1/periodos-academicos` está habilitado para **todo usuario interno autenticado**, mientras que las pestañas `Roles y Permisos` y `Usuarios Internos` dentro de `AdministracionSubnav` muestran su contenido protegido con `PermissionGate` (`roles:gestionar` y `usuarios:asignar_roles`).
- **Filtro para roles externos:** Si el usuario autenticado posee únicamente roles `POSTULANTE` y/o `BECARIO` (y ningún permiso administrativo interno), `Topbar` oculta los ítems exclusivos del staff interno sin afectar a ningún rol interno (`DIRECCION`, `COORDINADOR_PROGRAMA`, `MIEMBRO_COMITE`, `ADMIN_FINANCIERO`, `AUDITOR_INTERNO`, `AUDITOR_EXTERNO`, `ENLACE_UNIVERSIDAD`) ni sesiones de desarrollo con permisos explícitos.
- **Alternativa descartada:** Añadir 3 enlaces separados (`Roles`, `Usuarios`, `Calendario`) directamente en `Topbar`; descartado porque `Topbar` ya tiene 6 módulos y desbordaría en resoluciones de 1440px.

### 2. Fidelidad estricta 1:1 con los contratos JSON y serialización de enums de `MS-PLT`
Tras inspeccionar `Ascenso.Plataforma.Api/Program.cs` (`builder.Services.AddControllers()` sin `JsonStringEnumConverter`) y los DTOs de `Ascenso.Plataforma.Application`:
- **RBAC (`PermisosController` / `RolesController`):**
  - `PermisoDto`: `{ id, codigo, nombre, descripcion, modulo, esSensible }`.
  - `RolResumenDto`: `{ id, codigo, nombre, descripcion, esSistema, exige2FA, activo, version, cantidadPermisos }`.
  - `RolDto`: `{ id, codigo, nombre, descripcion, esSistema, exige2FA, activo, version, fechaCreacion, fechaUltimaModificacion, permisosCodigos }`.
  - `CrearRolRequest`: `{ codigo, nombre, descripcion, exige2FA, permisosCodigos }`.
  - `ActualizarRolRequest`: `{ nombre, descripcion, exige2FA, permisosCodigos, versionEsperada }`.
- **Usuarios Internos (`UsuariosInternosController`):**
  - **Detalle crítico de serialización:** En `POST /api/v1/usuarios-internos`, `RegistrarUsuarioInternoRequest.TipoUsuario` es el enum C# `TipoUsuario` (`Interno = 1`, `EnlaceInstitucional = 2`). Sin `JsonStringEnumConverter`, el body JSON MUST enviar `tipoUsuario: 1` o `tipoUsuario: 2` (mapeado en el servicio TS desde `"INTERNO" | "ENLACE_INSTITUCIONAL"` hacia `1 | 2`).
  - En cambio, en `GET /api/v1/usuarios-internos?estado=...`, el model binder de query string de ASP.NET Core acepta `"PendienteActivacion" | "Activo" | "Inactivo"`, y en las respuestas `UsuarioInternoResumenDto` / `UsuarioInternoDto` el mapeador devuelve cadenas en MAYÚSCULAS (`tipoUsuario: "INTERNO" | "ENLACE_INSTITUCIONAL"`, `estado: "PENDIENTE_ACTIVACION" | "ACTIVO" | "INACTIVO"`, `alcance: "GLOBAL" | "PROGRAMA"`).
  - La paginación de `MS-PLT` usa `ListaPaginadaDto<T>`: `{ elementos, pagina, tamanoPagina, totalRegistros, totalPaginas }` (a diferencia de `items` en `MS-PRG`), por lo que `types.ts` de `ms-plt` tipará `elementos` explícitamente.
  - Para seleccionar `programaIds` cuando se asigna `COORDINADOR_PROGRAMA` o `MIEMBRO_COMITE`, se reutiliza `cargarProgramasAuxiliares()` de `@/lib/api/ms-pos/catalogos-auxiliares.service` con respaldo de entrada manual de UUID validado si `ms-prg` no está disponible (`degradación elegante`).
- **Calendario Académico (`PeriodosAcademicosController`):**
  - Códigos reales de `EstadoPeriodo`: `"PROGRAMADO" | "VIGENTE" | "FINALIZADO"` (en la UI se acompañan con etiquetas claras ej. *Programado*, *Vigente (Actual)*, *Finalizado / Histórico*).
  - `PeriodoAcademicoDto`: `{ id, codigo, nombre, ordenSecuencia, fechaInicio, fechaFin, estado, esActual, motivoUltimaExtension, version, fechaCreacionUtc, fechaUltimaModificacionUtc }` (`DateOnly` serializa como `"YYYY-MM-DD"`).
  - `EstadoActivacionCalendarioDto` (`GET /api/v1/periodos-academicos/estado-activacion`, solo se invoca si el usuario tiene `calendario:activar_periodo` para evitar `403` innecesarios en otros roles): `{ periodoVigenteActual, siguientePeriodoProgramado, requiereAlertaPreventiva, diasTranscurridosDesdeFechaInicio, fechaReferenciaServidor }`.
  - `ActivarPeriodoAcademicoRequest` (`POST /api/v1/periodos-academicos/{id}/activar`): `{ confirmacionExplicita: true, versionEntrante, versionSaliente }` implementado con un modal de **doble confirmación en 2 pasos** (resumen comparativo periodo saliente vs entrante + checkbox obligatorio + botón final de confirmación).

### 3. Flujo de diseño con Stitch + componentes existentes
- Las pantallas se diseñan visualmente en Stitch usando un prompt maestro con los tokens exactos de `docs/design_system.md` y la estructura de `DashboardLayout` (`Topbar h-16`, contenedor `max-w-[1440px]`, tarjetas blancas `rounded-xl border-[#E2E8F0]`, sub-navegación tipo pill).
- En la implementación no se pega HTML crudo externo: cada vista se ensambla con `KpiCard`, `Badge`, `Modal`, `Drawer`, `Pagination`, `EmptyState`, `ProblemAlert`, `Skeleton` y `PermissionGate` para preservar accesibilidad, manejo RFC 7807 (`ApiProblemError`) y consistencia con el resto del repositorio.

## Risks / Trade-offs

- **Sesiones sin segundo factor (`amr` sin `totp`) en entorno local:** `MS-PLT` exige `FiltroSegundoFactorRequerido` en `/api/v1/roles`, `/api/v1/permisos`, `/api/v1/usuarios-internos` y mutaciones/estado-activación de `/api/v1/periodos-academicos`. *Mitigación:* si `MS-PLT` devuelve `403` con detalle de 2FA requerido, `ProblemAlert` mostrará el mensaje exacto de `ProblemDetails` indicando que la operación requiere sesión autenticada con 2FA.
- **Concurrencia entre múltiples administradores (`409`):** Todas las ediciones/activaciones envían la `version` / `versionEsperada` leída del DTO más reciente y, ante `409`, mantienen el modal abierto mostrando `ProblemAlert` y botón para refrescar datos.
