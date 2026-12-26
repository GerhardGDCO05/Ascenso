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

### Requirement: Buscador con Autocompletado en Vivo del Sistema de Diseño
El sistema SHALL proveer un buscador reutilizable de campo único con lista desplegable flotante que se abre al enfocar o escribir, filtra en vivo las opciones disponibles, soporta navegación por teclado, ofrece un botón para limpiar y se cierra al hacer clic fuera, sin incorporar paquetes de interfaz externos.

#### Scenario: Apertura, filtrado y selección con ratón
- **GIVEN** un buscador con opciones disponibles y el campo vacío
- **WHEN** el usuario enfoca el campo y luego escribe parte del nombre o del código de una opción
- **THEN** la lista flotante se abre mostrando las opciones y se reduce en vivo a las coincidencias sin distinguir mayúsculas ni tildes
- **AND** al elegir una opción con el ratón, el campo muestra su nombre legible, la lista se cierra y el valor elegido queda disponible para el formulario.

#### Scenario: Navegación y cierre por teclado
- **GIVEN** la lista desplegable abierta con varias coincidencias
- **WHEN** el usuario pulsa `ArrowDown` o `ArrowUp`, luego `Enter`, o pulsa `Escape`
- **THEN** la opción resaltada cambia con cada flecha, `Enter` elige la opción resaltada sin enviar el formulario contenedor, y `Escape` cierra la lista conservando el texto escrito
- **AND** el campo expone roles y atributos de accesibilidad de lista desplegable con opción activa anunciada.

#### Scenario: Limpieza, clic fuera y estados vacíos o de carga
- **GIVEN** un buscador con una opción elegida o texto escrito
- **WHEN** el usuario pulsa el botón de limpiar, hace clic fuera del componente, o no existen coincidencias, o las opciones aún se están cargando
- **THEN** limpiar borra la selección y el texto y devuelve el foco al campo, hacer clic fuera cierra la lista, y la lista muestra un mensaje breve de "Sin coincidencias" o "Buscando…" según el caso.

### Requirement: Topbar de Escritorio sin Recorte con Menú Más
El sistema SHALL mostrar en la barra superior de escritorio todos los ítems de navegación a los que el usuario tiene acceso, agrupando los que no caben en un menú desplegable **Más** accesible por teclado y ratón, en lugar de ocultarlos por desbordamiento.

#### Scenario: Usuario con muchos permisos ve todos los módulos
- **GIVEN** un usuario interno con permisos suficientes para ver todos los módulos del portal (por ejemplo un Coordinador con 12 permisos) en un viewport de escritorio
- **WHEN** la suma de los ítems excede el ancho disponible
- **THEN** los ítems que no caben se agrupan bajo el menú **Más**, ningún ítem queda recortado en silencio y el ítem activo permanece visible o resaltado dentro del menú.

#### Scenario: Interacción accesible con el menú Más
- **GIVEN** el menú **Más** cerrado en el Topbar de escritorio
- **WHEN** el usuario lo abre con clic, `Enter` o `Espacio`, navega entre sus ítems con el teclado, elige uno, pulsa `Escape` o hace clic fuera
- **THEN** el menú expone su estado expandido a tecnologías de apoyo, se cierra al navegar, al pulsar `Escape` o al hacer clic fuera, y devuelve el foco al botón **Más** cuando se cierra con `Escape`.

#### Scenario: Sin regresiones en móvil ni en el portal del Postulante
- **GIVEN** un viewport móvil o un usuario con sesión exclusiva de Postulante
- **WHEN** se renderiza el Topbar
- **THEN** se conservan el menú móvil colapsable existente, las rutas y etiquetas actuales y la navegación propia del portal del Postulante sin mostrar el menú **Más**.

### Requirement: Visibilidad de Evaluación y Comité según Permisos del Usuario
El sistema SHALL mostrar el ítem **Evaluación y Comité** en el Topbar únicamente a usuarios cuyos permisos incluyan alguno de los permisos del módulo (`rubricas:gestionar`, `comites:gestionar`, `asignaciones:autorizar_excepcion`, `evaluaciones:calificar`, `conflictos_interes:gestionar`, `evaluaciones:leer_resultados`, `evaluaciones:consolidar`) cuando la sesión declara permisos.

#### Scenario: Usuario interno sin permisos de evaluación
- **GIVEN** un usuario interno autenticado con permisos distintos a los del módulo de evaluación
- **WHEN** se renderiza el Topbar
- **THEN** el ítem **Evaluación y Comité** no se muestra ni en el menú de escritorio ni en el móvil, sin afectar los demás ítems.

#### Scenario: Usuario con al menos un permiso del módulo
- **GIVEN** un usuario con alguno de los siete permisos del módulo
- **WHEN** selecciona **Evaluación y Comité**
- **THEN** el enlace resuelve a la primera pantalla permitida por prioridad (`/rubricas`, `/comites`, `/evaluaciones`, `/conflictos-interes` o `/ranking`) y el ítem se marca como activo en cualquiera de las cinco rutas.

#### Scenario: Perfil con solo permiso de lectura de resultados o consolidación accede desde el Topbar
- **GIVEN** un usuario interno autenticado (por ejemplo con perfil de auditoría interna) cuyos permisos incluyen `evaluaciones:leer_resultados` o `evaluaciones:consolidar` y no incluyen `rubricas:gestionar`, `comites:gestionar`, `asignaciones:autorizar_excepcion`, `evaluaciones:calificar` ni `conflictos_interes:gestionar`
- **WHEN** visualiza el Topbar y selecciona **Evaluación y Comité**
- **THEN** el ítem **Evaluación y Comité** se muestra visible, resuelve directamente a `/ranking` y permanece resaltado como activo en dicha ruta.

#### Scenario: Sesión sin permisos declarados
- **GIVEN** una sesión cuyo arreglo de permisos está vacío
- **WHEN** se renderiza el Topbar
- **THEN** se conserva el comportamiento actual para no ocultar módulos por una sesión incompleta, y la protección de rutas sigue a cargo del middleware y de cada pantalla.

### Requirement: Campana de Notificaciones del Equipo Interno y Sincronización Resiliente en `Topbar`
El sistema SHALL incorporar en el bloque de utilidades derecho del `Topbar` (fuera del `<nav>` principal para que nunca se colapse en el menú **Más**) un botón de campana con enlace directo a `/notificaciones` y badge de conteo de no leídas, visible exclusivamente para sesiones de equipo interno, sincronizado por eventos de ventana y recuperación de foco/navegación sin polling agresivo, y con degradación silenciosa ante `401 SEGUNDO_FACTOR_REQUERIDO` o errores transitorios.

#### Scenario: Visibilidad de la campana y formato del contador para equipo interno
- **GIVEN** un usuario interno autenticado visualizando cualquier pantalla del shell con `Topbar`
- **WHEN** se renderiza la barra superior en escritorio o móvil y `contarMisNotificacionesNoLeidas()` retorna un conteo mayor a `0`
- **THEN** el botón de campana permanece fijo en el bloque de utilidades derecho fuera del menú **Más**, enlaza directamente a `/notificaciones`, se resalta con estilo activo al encontrarse en `/notificaciones`, y muestra un badge circular en `#F97316` con el número exacto o `99+` cuando supera `99`
- **AND** para sesiones exclusivas de Postulante la campana no se renderiza ni dispara consultas a `ms-plt`.

#### Scenario: Sincronización por evento de lectura y degradación silenciosa ante 401 2FA o fallo transitorio
- **GIVEN** un usuario interno con la campana visible en el `Topbar`
- **WHEN** se emite el evento de ventana `ascenso:notificaciones-actualizadas`, cambia de ruta o la pestaña recupera foco, o bien `contarMisNotificacionesNoLeidas()` responde `401 SEGUNDO_FACTOR_REQUERIDO` o error de red
- **THEN** ante actualizaciones válidas el contador se refresca inmediatamente sin depender de intervalos cortos de polling
- **AND** ante `401 SEGUNDO_FACTOR_REQUERIDO` o fallo transitorio el `Topbar` absorbe silenciosamente el error ocultando el badge sin reintentos en bucle ni alertas disruptivas.

### Requirement: Protección de Ruta `/indicadores` en Middleware con Control PBAC
El sistema SHALL registrar `/indicadores` dentro de `RUTAS_SOLO_EQUIPO_INTERNO` y `/indicadores/:path*` en `config.matcher` de `frontend/src/middleware.ts`, exigiendo sesión autenticada, bloqueando perfiles exclusivos de Postulante y redirigiendo a `/` cuando la sesión declare permisos sin `reportes:leer_institucional`.

#### Scenario: Redirección de visitantes anónimos y perfiles exclusivos de Postulante
- **GIVEN** un visitante sin sesión válida o una sesión exclusiva de Postulante
- **WHEN** navega a `/indicadores` o a cualquier subruta `/indicadores/...`
- **THEN** el middleware redirige al visitante no autenticado hacia `/login` preservando `callbackUrl`
- **AND** redirige al perfil exclusivo de Postulante hacia `/convocatorias-abiertas`.

#### Scenario: Validación de permiso `reportes:leer_institucional` en `/indicadores`
- **GIVEN** un usuario interno autenticado cuya sesión declara un listado no vacío de permisos
- **WHEN** intenta acceder a `/indicadores` sin incluir `reportes:leer_institucional`
- **THEN** el middleware redirige la solicitud hacia `/`
- **WHEN** el listado de permisos incluye `reportes:leer_institucional`
- **THEN** el middleware permite continuar hacia la ruta `/indicadores`.

### Requirement: Entrada de Navegación Indicadores en `Topbar` Exclusiva por Permiso
El `Topbar` SHALL incluir el ítem **Indicadores** apuntando a `/indicadores`, resaltado como activo en dicha ruta y visible únicamente cuando la sesión posea el permiso `reportes:leer_institucional`, integrándose con el menú **Más** en escritorio y el menú desplegable móvil sin alterar los demás módulos.

#### Scenario: Visibilidad exclusiva de Indicadores para sesiones con `reportes:leer_institucional`
- **GIVEN** un usuario interno autenticado cuyos permisos incluyen `reportes:leer_institucional`
- **WHEN** se renderiza el `Topbar` en escritorio o móvil
- **THEN** muestra el enlace **Indicadores** hacia `/indicadores` (en la barra principal o dentro del menú **Más** según el ancho disponible) y lo marca como activo cuando la ruta es `/indicadores`.

#### Scenario: Ocultamiento de Indicadores sin el permiso requerido
- **GIVEN** un usuario interno autenticado sin el permiso `reportes:leer_institucional`, una sesión sin permisos declarados o una sesión externa del portal del Postulante
- **WHEN** se renderiza el `Topbar`
- **THEN** el ítem **Indicadores** no se renderiza ni en la barra de escritorio, ni en el menú **Más**, ni en el menú móvil.
