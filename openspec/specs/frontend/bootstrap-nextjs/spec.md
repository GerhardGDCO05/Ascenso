# frontend/bootstrap-nextjs Specification

## Purpose

Definir la estructura base del portal web Ascenso en `frontend/` con Next.js (App Router), React 19, TypeScript estricto y Tailwind CSS, incluyendo scripts estándar compatibles con CI, shell de navegación protegido y rutas placeholder para `FR-11` a `FR-14`.

## Requirements

### Requirement: Migración del Scaffold Frontend a Next.js con App Router y TypeScript
El sistema SHALL reemplazar el scaffold vacío de React + Vite en `frontend/` por una aplicación **Next.js (App Router) + React 19 + TypeScript estricto + Tailwind CSS**, exponiendo los scripts estándar `dev`, `build`, `lint` y `typecheck` en `frontend/package.json` sin alterar los pipelines de solución `.NET` en `.github/workflows/ci-cd.yml`.

#### Scenario: Eliminación del scaffold Vite y compilación en TypeScript estricto
- **GIVEN** el directorio `frontend/` actualizado con la estructura base de Next.js App Router
- **WHEN** se inspecciona el repositorio y se ejecutan `npm run typecheck`, `npm run lint` y `npm run build` dentro de `frontend/`
- **THEN** no existen archivos residuales de Vite (`vite.config.js`, `index.html`, `src/App.jsx`, `src/main.jsx`)
- **AND** los tres comandos finalizan con código de salida `0` y sin errores de tipos, lint ni compilación.

#### Scenario: Aislamiento frente al pipeline CI de microservicios .NET
- **GIVEN** la configuración actual de `.github/workflows/ci-cd.yml` que descubre soluciones `.sln`/`.slnx` bajo `Apps/services/`
- **WHEN** se incorporan archivos bajo `frontend/`
- **THEN** el descubrimiento automático de soluciones .NET en CI permanece inalterado y no introduce fallos ni ejecuciones innecesarias en los jobs de microservicios.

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
