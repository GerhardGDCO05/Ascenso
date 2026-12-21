# frontend/becas Specification (Delta)

## Purpose

Definir la estructura visual navegable del portal web Ascenso para `MS-BECA` en `/becas` y sus nueve secciones operativas, con accesos desde el panel principal, vistas seccionales reutilizables y estados explícitos de contrato pendiente sin datos ficticios.

## ADDED Requirements

### Requirement: Panel de Becas con Accesos a las Nueve Secciones Operativas
El sistema SHALL mostrar en `/becas` un panel de resumen visual con seis KPIs en estado pendiente (`—`), un estado vacío de actividad reciente, un aviso de panel visual inicial sin datos ficticios y nueve accesos navegables hacia `/becas/ofertas`, `/becas/otorgamiento`, `/becas/otorgadas`, `/becas/desembolsos`, `/becas/renovaciones`, `/becas/pausas`, `/becas/historial`, `/becas/reportes` y `/becas/configuracion`.

#### Scenario: Visualización de accesos y resumen pendiente en el panel
- **GIVEN** un usuario autenticado que navega a `/becas`
- **WHEN** se renderiza el panel de becas
- **THEN** el sistema muestra los seis KPIs con valor `—`, el estado vacío de actividad reciente y las nueve tarjetas de acceso con sus rutas destino
- **AND** cada tarjeta muestra el badge **Próximamente** y el enlace visual **Ver módulo** sin presentar cifras ni registros ficticios.

#### Scenario: Navegación desde el panel hacia una sección operativa
- **GIVEN** el panel `/becas` visible con las nueve tarjetas de acceso
- **WHEN** el usuario selecciona una tarjeta, por ejemplo **Ofertas de beca**
- **THEN** el navegador abre la ruta correspondiente (`/becas/ofertas`) y renderiza su vista seccional
- **AND** el enlace **Volver al panel de becas** permite regresar a `/becas`.

### Requirement: Rutas y Estructura Visual Común de las Secciones de MS-BECA
El sistema SHALL exponer las nueve rutas de secciones de `MS-BECA` bajo `/becas` y renderizar en cada una una vista seccional común con enlace de regreso a `/becas`, encabezado con badge, título, descripción y estado, acción primaria opcional deshabilitada, cuatro KPIs en `—`, filtros con botón **Aplicar filtros** deshabilitado, cabecera de tabla y estado vacío.

#### Scenario: Renderizado de una sección con su estructura común
- **GIVEN** un usuario autenticado que accede a cualquiera de las nueve rutas de sección de becas
- **WHEN** la página carga la vista seccional con la configuración de la sección
- **THEN** la vista muestra el enlace **Volver al panel de becas**, el badge de la sección y de `MS-BECA`, el título, la descripción, el badge de estado y cuatro KPIs con valor `—`
- **AND** presenta los controles de filtro definidos, la cabecera de columnas de la sección, el botón **Aplicar filtros** deshabilitado y un estado vacío con título y descripción explicativos.

#### Scenario: Sección sin acción primaria definida
- **GIVEN** una sección cuya configuración no define una acción primaria, como **Becas otorgadas**, **Historial de beca** o **Administración de MS-BECA**
- **WHEN** se renderiza la vista seccional
- **THEN** el encabezado no muestra botón de acción primaria
- **AND** el resto de la estructura común (regreso, encabezado, KPIs, filtros, tabla y estado vacío) permanece visible.

### Requirement: Catálogo Declarativo de Secciones, Estados y Columnas de MS-BECA
El sistema SHALL diferenciar cada una de las nueve secciones mediante configuración declarativa que define su etiqueta, título, descripción, icono, estado de integración, variante de badge, filtros, columnas, KPIs y acción primaria opcional, manteniendo la terminología de dominio de `MS-BECA` en las opciones y columnas conocidas.

#### Scenario: Diferenciación de secciones de otorgamiento, desembolsos y pausas
- **GIVEN** las rutas `/becas/otorgamiento`, `/becas/desembolsos` y `/becas/pausas`
- **WHEN** el usuario navega a cada una de ellas
- **THEN** cada vista muestra su propio título, descripción, estado de integración, filtros, columnas y KPIs
- **AND** las acciones primarias deshabilitadas corresponden a **Emitir oferta**, **Programar desembolso** y **Solicitar pausa**, respectivamente.

#### Scenario: Secciones con estado informativo de diseño o consulta
- **GIVEN** las rutas `/becas/reportes` y `/becas/configuracion`
- **WHEN** el usuario accede a cada vista
- **THEN** **Reportes** muestra el estado **Diseño inicial** con acción deshabilitada **Generar reporte**
- **AND** **Administración de MS-BECA** muestra el estado **Consulta disponible al integrar contratos** sin acción primaria y con filtros por tipo y origen.

### Requirement: Estado de Contrato Pendiente sin Datos Ficticios
El sistema SHALL presentar las vistas de `MS-BECA` como estructuras visuales preparatorias sin invocar APIs, sin mostrar filas de datos ni cifras inventadas, y con los controles de escritura, filtrado y acciones deshabilitados hasta que se conecten los contratos reales.

#### Scenario: Verificación de ausencia de datos y acciones activas
- **GIVEN** cualquier vista de sección de `/becas/*`
- **WHEN** el usuario interactúa con los KPIs, filtros, botón **Aplicar filtros** o acción primaria
- **THEN** los KPIs permanecen en `—`, la tabla solo muestra su cabecera y el estado vacío, y los controles de filtrado y acción están deshabilitados
- **AND** la vista no realiza llamadas HTTP a microservicios ni presenta registros simulados.

### Requirement: Navegación Protegida y Coherencia con el Shell Autenticado
El sistema SHALL ubicar las rutas de `/becas` dentro del layout autenticado `(dashboard)` para heredar `AuthGuard` y `Topbar`, resaltar la entrada **Panel de Becas** al navegar por `/becas` y sus subrutas, y redirigir a `/login` cuando no exista una sesión válida.

#### Scenario: Acceso sin sesión a una subruta de becas
- **GIVEN** un usuario sin sesión autenticada que intenta abrir `/becas/ofertas`
- **WHEN** se monta el layout `(dashboard)` con `AuthGuard`
- **THEN** el sistema redirige a `/login` conservando la ruta solicitada como `callbackUrl`
- **AND** no renderiza el contenido de la sección de becas.

#### Scenario: Resaltado de la entrada Panel de Becas en el Topbar
- **GIVEN** un usuario autenticado que navega a `/becas/desembolsos`
- **WHEN** se muestra el `Topbar`
- **THEN** la entrada **Panel de Becas** aparece como ruta activa con el acento visual institucional
- **AND** las demás entradas de navegación permanecen inalteradas.
