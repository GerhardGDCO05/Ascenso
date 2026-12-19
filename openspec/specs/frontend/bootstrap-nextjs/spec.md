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

### Requirement: Shell Base de Navegación y Rutas Placeholder de MS-PRG
El sistema SHALL proveer un layout base autenticado con barra lateral (`Sidebar`), encabezado superior (`Header`) con identidad del usuario y control de cierre de sesión, y rutas placeholder bajo el App Router para Programas (`FR-11`), Presupuesto (`FR-12`), Donantes (`FR-13`) y Universidades (`FR-14`), preparado para montar las pantallas definitivas de Google Stitch en un cambio posterior.

#### Scenario: Navegación entre las cuatro rutas placeholder autenticadas
- **GIVEN** un usuario autenticado con sesión vigente en el portal web
- **WHEN** accede a la raíz `/` o navega desde el `Sidebar` hacia `/programas`, `/presupuesto`, `/donantes` o `/universidades`
- **THEN** el shell renderiza el `Sidebar`, el `Header` con los datos básicos de sesión y el contenido placeholder de la ruta seleccionada con estado de carga e identificación del módulo (`FR-11` a `FR-14`)
- **AND** cada ruta mantiene una estructura modular en `src/app/(dashboard)/...` que permite reemplazar el contenido visual sin alterar el layout, la autenticación ni la capa de servicios.

#### Scenario: Visualización responsiva del shell en escritorio y dispositivos móviles
- **GIVEN** un usuario autenticado visualizando cualquiera de las rutas del shell base
- **WHEN** el ancho de pantalla es reducido (viewport móvil)
- **THEN** el menú lateral se adapta mediante colapso o drawer accesible sin ocultar la cabecera ni provocar desbordamiento horizontal.
