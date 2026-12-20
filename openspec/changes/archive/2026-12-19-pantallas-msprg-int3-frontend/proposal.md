# Proposal

## Why

El bootstrap base del portal web en Next.js (App Router) + React 19 + TypeScript + Tailwind CSS ya se encuentra integrado en `develop` (`48f06df`), con autenticación OIDC BFF contra Keycloak, proxy BFF (`/api/proxy/prg/...`) y adaptador de Firebase Storage, pero las cuatro rutas de `MS-PRG` (`/donantes`, `/universidades`, `/programas` y `/presupuesto`) siguen siendo placeholders sin consumo real de APIs ni alineación visual. Ahora que los prototipos de **Ascenso Higher Ed Portal** y los contratos reales de `MS-PRG` están disponibles, es necesario especificar e implementar las pantallas operativas conectadas 1:1 a los endpoints reales del microservicio sin alterar el backend.

## What Changes

- **Sistema de diseño y navegación (`Ascenso Higher Ed Portal`):**
  - Aplicar los tokens de diseño institucionales (naranja `#F97316`, fondo `#F8FAFC`, tarjetas `#FFFFFF`, bordes `#E2E8F0`, badges semánticos y tipografía `Plus Jakarta Sans` + `Inter`) en `frontend/src/app/globals.css` y `layout.tsx`, sin copiar ni referenciar `.local/stitch/` en código de producción.
  - Evolucionar el shell del dashboard del `Sidebar` lateral a una barra superior horizontal (**Topbar** `ASCENSO MS-PRG`) con navegación directa a Donantes y Aportes, Universidades y Convenios, Programas de Becas y Control Presupuestario, perfil real OIDC y cierre de sesión federado, conservando `AuthGuard` y `PermissionGate` (PBAC).
- **Módulo FR-13 — Gestión de Donantes y Aportes (`/donantes`):**
  - KPIs financieros (derivados de saldos reales), tabla paginada y filtrable, modal de registro (`POST /api/v1/donantes`), edición de contacto (`PUT /api/v1/donantes/{id}/contacto`), desactivación/reactivación (`POST .../desactivar`, `.../reactivar`), historial de aportes (`GET .../aportes`) y drawer de registro de aporte (`POST .../aportes`) con subida real de comprobante vía `StorageAdapter` y manejo uniforme de errores `400`/`409` (`ProblemDetails`).
- **Módulo FR-14 — Universidades Aliadas y Convenios (`/universidades`):**
  - Vista maestro-detalle, registro de universidad con convenio inicial PDF vía `StorageAdapter` (`POST /api/v1/universidades`), alta/vencimiento de convenios (`POST .../convenios`, `POST .../convenios/{convenioId}/vencer`), alertas de vigencia, alta de carreras elegibles (`POST .../carreras`) y versionado histórico inmutable de aranceles por período (`GET`/`POST .../costos-matricula`).
- **Módulo FR-11 — Catálogo y Configuración de Programas de Becas (`/programas`):**
  - Catálogo paginado y filtrable por estado, modalidad de cobertura, período inicial y búsqueda (`GET /api/v1/programas`, `GET /api/v1/programas/{id}`).
  - Panel/Stepper de 3 pasos: (1) creación de programa (`POST /api/v1/programas`) y consulta base, (2) asignación y reajuste de fondos desde donantes activos (`POST .../asignaciones-presupuesto`, `POST .../reajustar`), y (3) criterios de elegibilidad y condiciones de permanencia (`PUT .../configuracion-elegibilidad`) con transición automática a `CONFIGURADO`.
- **Módulo FR-12 — Control Presupuestario en Tiempo Real y Auditoría (`/presupuesto`):**
  - Selector de programa, 4 tarjetas KPI financieras reales (`presupuestoTotalAsignado`, `presupuestoReservado`, `presupuestoEjecutado`, `presupuestoDisponible`), barra segmentada de disponibilidad de cupos (`ocupados`, `reservados`, `disponibles`) desde `GET /api/v1/programas/{id}/balance`, bitácora inmutable filtrable (`GET /api/v1/programas/{id}/movimientos`) y exportación CSV en cliente.
  - Modal separado de **Ejecutar Cierre Contable de Período** (`POST /api/v1/programas/{id}/cerrar-periodo`) con pre-validación de reservas pendientes, observaciones y opción irreversible de cierre definitivo del programa.
- **Capa tipada de servicios `MS-PRG`:**
  - Clientes y DTOs TypeScript mapeados 1:1 a los contratos reales en `frontend/src/lib/api/ms-prg/` pasando exclusivamente por `/api/proxy/prg/api/v1/...`. Sin inventar endpoints ni modificar el backend `.NET`.

### Fuera de alcance

- Modificaciones a controladores, DTOs, dominio o base de datos de `Apps/services/ms-prg/` o cualquier otro microservicio.
- Implementación de endpoints inexistentes (ej. edición directa de ficha base de universidad o programa, notificaciones de `ms-plt`, centro de ayuda, reportes contables server-side).
- Inclusión o referencia de `.local/stitch/` en código fuente o assets de producción.

## Capabilities

### New Capabilities

- `frontend/gestion-donantes`: Gestión de donantes y aportes financieros (`FR-13`) en `/donantes`, incluyendo KPIs, CRUD parcial alineado al backend, historial y carga de comprobantes en Firebase Storage.
- `frontend/gestion-universidades`: Directorio maestro-detalle de universidades aliadas, convenios PDF con alertas de vigencia, carreras elegibles y aranceles versionados (`FR-14`) en `/universidades`.
- `frontend/gestion-programas`: Catálogo filtrable y configuración guiada en 3 pasos de programas de becas (`FR-11`) en `/programas`.
- `frontend/control-presupuestario`: Control presupuestario en tiempo real, barra segmentada de cupos, bitácora inmutable filtrable y modal de cierre contable de período (`FR-12`) en `/presupuesto`.

### Modified Capabilities

- `frontend/bootstrap-nextjs`: Incorporación de tokens del sistema de diseño `Ascenso Higher Ed Portal` y evolución del shell autenticado hacia la barra superior horizontal (**Topbar**) `ASCENSO MS-PRG`, conservando `AuthGuard` y `PermissionGate` (PBAC).

## Impact

- **`frontend/src/app/globals.css` y `layout.tsx`**: Tokens de color/espaciado y fuentes `Plus Jakarta Sans` + `Inter` vía `next/font/google`.
- **`frontend/src/components/layout/` y `app/(dashboard)/layout.tsx`**: Reemplazo del `Sidebar` lateral por `Topbar` horizontal responsivo con perfil OIDC y logout federado.
- **`frontend/src/components/ui/`**: Primitivos reutilizables (`Badge`, `Modal`, `Drawer`, `KpiCard`, `ProblemAlert`, `Pagination`, `EmptyState`, `Skeleton`, `FileUploadDropzone`).
- **`frontend/src/lib/api/ms-prg/`**: Tipos 1:1 y servicios tipados para `donantes`, `universidades`, `programas` y `presupuesto`, más utilidades de formato y exportación CSV.
- **`frontend/src/app/(dashboard)/{donantes,universidades,programas,presupuesto}/page.tsx` y componentes por módulo**: Reemplazo de los placeholders por vistas funcionales reales.
- **Backend / CI / Infraestructura**: Sin cambios en `Apps/`, `deploy/`, `compose.yaml` ni `.github/workflows/`.
