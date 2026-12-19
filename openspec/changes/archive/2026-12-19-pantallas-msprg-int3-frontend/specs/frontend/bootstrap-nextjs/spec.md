# frontend/bootstrap-nextjs Specification (Delta)

## ADDED Requirements

### Requirement: Sistema de Diseño Institucional Ascenso Higher Ed Portal
El sistema SHALL aplicar los tokens de diseño de `Ascenso Higher Ed Portal` (color primario `#F97316`, fondo `#F8FAFC`, tarjetas `#FFFFFF`, bordes `#E2E8F0`, badges semánticos de éxito/alerta/error y tipografías `Plus Jakarta Sans` e `Inter`) en `frontend/src/app/globals.css` y `layout.tsx`, sin referenciar `.local/stitch/` ni depender de CDNs externos de Tailwind.

#### Scenario: Aplicación consistente de tokens y tipografía local
- **GIVEN** la aplicación web compilada en producción
- **WHEN** un usuario abre cualquier vista del portal bajo `(dashboard)` o `/login`
- **THEN** la interfaz aplica los tokens CSS institucionales y carga `Plus Jakarta Sans` e `Inter` vía `next/font/google`
- **AND** no existen referencias a `.local/stitch/` ni scripts de Tailwind CDN en el código fuente.

### Requirement: Shell de Navegación Horizontal Topbar ASCENSO MS-PRG
El sistema SHALL proveer un layout autenticado con barra de navegación superior horizontal (**Topbar** `ASCENSO MS-PRG`) que enlace directamente a `/donantes`, `/universidades`, `/programas` y `/presupuesto`, muestre el perfil real de sesión OIDC y el control de cierre de sesión federado, y preserve `AuthGuard` y `PermissionGate` (PBAC) en las cuatro vistas funcionales.

#### Scenario: Navegación horizontal entre los módulos de MS-PRG
- **GIVEN** un usuario autenticado con sesión vigente en el portal web
- **WHEN** accede a la raíz `/` o navega desde el `Topbar` hacia `/donantes`, `/universidades`, `/programas` o `/presupuesto`
- **THEN** el shell resalta la ruta activa con acento naranja institucional y muestra identidad, roles/permisos reales y botón de cierre de sesión federado
- **AND** cada módulo se renderiza dentro de `AuthGuard` respetando controles `PermissionGate` cuando correspondan.

#### Scenario: Adaptación responsiva del Topbar en escritorio y móvil
- **GIVEN** un usuario autenticado visualizando cualquiera de las rutas del shell
- **WHEN** el ancho de pantalla es reducido (viewport móvil)
- **THEN** los enlaces de navegación del `Topbar` se colapsan en un menú accesible (drawer/panel desplegable) sin ocultar el logo ni el control de sesión ni provocar desbordamiento horizontal.

## REMOVED Requirements

### Requirement: Shell Base de Navegación y Rutas Placeholder de MS-PRG
**Reason**: El `Sidebar` lateral y las rutas placeholder iniciales se reemplazan por el **Topbar** horizontal `ASCENSO MS-PRG` y las cuatro vistas funcionales de `MS-PRG` (`FR-11` a `FR-14`).
**Migration**: La navegación y protección de sesión quedan cubiertas por `Shell de Navegación Horizontal Topbar ASCENSO MS-PRG` junto con las capacidades `frontend/gestion-donantes`, `frontend/gestion-universidades`, `frontend/gestion-programas` y `frontend/control-presupuestario`.
