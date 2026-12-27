## MODIFIED Requirements

### Requirement: Panel de Becas con Resumen Conectado y Accesos Operativos
El sistema SHALL restringir `/becas` exclusivamente a roles internos de gestión (`COORDINADOR_PROGRAMA`, `DIRECCION`, `ADMIN_FINANCIERO` y roles de auditoría), mostrando seis KPIs, actividad reciente y accesos operativos hacia las secciones autorizadas, mientras `middleware.ts` redirige a usuarios externos (`POSTULANTE`, `BECARIO`) hacia `/mis-becas`.

#### Scenario: Carga exitosa del resumen operativo
- **GIVEN** un usuario autenticado con rol administrativo de becas (`COORDINADOR_PROGRAMA`, `DIRECCION` o `ADMIN_FINANCIERO`) que navega a `/becas`
- **WHEN** el servicio de becas responde el resumen operativo
- **THEN** el sistema muestra los valores de los seis KPIs y los eventos de actividad reciente devueltos por el servicio
- **AND** las tarjetas de acceso autorizadas se muestran con el badge **Disponible** y el enlace **Ver módulo**.

#### Scenario: Panel pendiente o servicio no disponible
- **GIVEN** un usuario autenticado con rol administrativo de becas que navega a `/becas`
- **WHEN** la consulta del resumen responde `404`, `405` o `501`, o el servicio no responde (`502`, `503` o fallo de red)
- **THEN** los seis KPIs permanecen en `—` y no se muestran cifras estimadas
- **AND** se presenta un aviso explícito de resumen pendiente o no disponible con opción de reintentar
- **AND** las tarjetas de acceso continúan operativas para navegar a las secciones.

#### Scenario: Navegación desde el panel hacia una sección operativa
- **GIVEN** el panel `/becas` visible para un usuario administrativo con sus tarjetas de acceso
- **WHEN** el usuario selecciona una tarjeta, por ejemplo **Ofertas de beca**
- **THEN** el navegador abre la ruta correspondiente (`/becas/ofertas`) y renderiza su vista seccional
- **AND** el enlace **Volver al panel de becas** permite regresar a `/becas`.

#### Scenario: Postulante o Becario accede manualmente a `/becas`
- **WHEN** un usuario con sesión exclusivamente externa (`POSTULANTE` o `BECARIO`) intenta abrir `/becas` por URL
- **THEN** `middleware.ts` lo redirige automáticamente a `/mis-becas` sin invocar `GET /api/v1/becas/panel` ni renderizar el panel administrativo.

#### Scenario: Evaluador sin permiso de gestión de becas accede a `/becas`
- **WHEN** un usuario con rol `MIEMBRO_COMITE` (`EVALUADOR`) sin roles de gestión de becas intenta abrir `/becas`
- **THEN** el sistema muestra un aviso de acceso restringido o lo redirige a su bandeja autorizada sin disparar consultas administrativas que devuelvan `403`.

### Requirement: Permisos por Rol y Alcance en la Interfaz
El sistema SHALL ocultar los botones y formularios de escritura bajo `/becas/*` cuando el usuario interno autenticado no posea el rol requerido por el backend, evitando mostrar controles administrativos activos o deshabilitados a roles de solo lectura o ajenos, manteniendo la autorización definitiva en el servicio de becas.

#### Scenario: Acciones de escritura restringidas por rol
- **GIVEN** un usuario interno sin rol de escritura requerido para la operación
- **WHEN** navega a `/becas/desembolsos`, `/becas/renovaciones`, `/becas/pausas` o `/becas/reportes`
- **THEN** los botones de escritura cuyo rol requerido esté ausente se ocultan por completo en lugar de mostrarse activos o deshabilitados
- **AND** la vista muestra un aviso de permisos cuando el usuario no tiene ninguno de los roles de consulta de la sección.

#### Scenario: Gestión de desembolsos y evaluación de pausas
- **GIVEN** un usuario con rol de coordinación de programa o administración financiera
- **WHEN** navega a `/becas/desembolsos` o `/becas/pausas`
- **THEN** las acciones de programación, ejecución, incidencias y confirmación quedan visibles únicamente para roles con `puedeGestionarDesembolsos`, y las de dictamen y reactivación de pausas únicamente para `COORDINADOR_PROGRAMA`
- **AND** las acciones reservadas a otro rol (incluyendo acciones de becario) no se renderizan en la interfaz administrativa.

#### Scenario: Botón Generar reporte en `/becas/reportes` restringido a roles administrativos
- **WHEN** un usuario con rol `ENLACE_UNIVERSIDAD` o `MIEMBRO_COMITE` (`EVALUADOR`) accede a `/becas/reportes`
- **THEN** el botón **Generar reporte** no se renderiza
- **AND** el botón **Registrar reporte académico** únicamente se muestra a usuarios con rol `ENLACE_UNIVERSIDAD` (en `/becas/reportes`) o `BECARIO` (en `/mis-becas`).

### Requirement: Navegación Protegida y Coherencia con el Shell Autenticado
El sistema SHALL mantener `/becas` y todas sus subrutas selladas exclusivamente para equipo interno en `middleware.ts` y `AuthGuard`, mostrar la entrada **Panel de Becas** en el `Topbar` únicamente a roles internos con acceso al módulo de becas y redirigir a `/login` cuando no exista una sesión válida.

#### Scenario: Acceso sin sesión a una subruta de becas
- **GIVEN** un usuario sin sesión autenticada que intenta abrir `/becas` o `/becas/ofertas`
- **WHEN** `middleware.ts` intercepta la petición
- **THEN** el sistema redirige a `/login` conservando la ruta solicitada como `callbackUrl`
- **AND** no renderiza el contenido de la sección de becas.

#### Scenario: Resaltado de la entrada Panel de Becas en el Topbar
- **GIVEN** un usuario autenticado con rol `COORDINADOR_PROGRAMA`, `DIRECCION` o `ADMIN_FINANCIERO` que navega a `/becas/desembolsos`
- **WHEN** se muestra el `Topbar`
- **THEN** la entrada **Panel de Becas** aparece como ruta activa con el acento visual institucional
- **AND** para usuarios con sesión exclusivamente externa (`POSTULANTE` o `BECARIO`) o con rol `MIEMBRO_COMITE` (`EVALUADOR`), la entrada **Panel de Becas** no se muestra en el `Topbar`.
