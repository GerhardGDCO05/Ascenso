# frontend/becas Specification

## Purpose

Definir el comportamiento del portal web Ascenso en `/becas` y sus nueve secciones operativas, conectadas al servicio de becas mediante la capa de API del frontend y el proxy BFF, con degradación explícita cuando faltan contratos o el servicio no está disponible, sin datos ficticios y con terminología de dominio en español.

## Requirements

### Requirement: Panel de Becas con Resumen Conectado y Accesos Operativos
El sistema SHALL mostrar en `/becas` un panel conectado al resumen operativo de becas que presenta seis KPIs (`Becas activas`, `Por renovar`, `Desembolsos pendientes`, `Becas pausadas`, `Próximas a vencer`, `Alertas de integración`), actividad reciente y nueve accesos navegables hacia `/becas/ofertas`, `/becas/otorgamiento`, `/becas/otorgadas`, `/becas/desembolsos`, `/becas/renovaciones`, `/becas/pausas`, `/becas/historial`, `/becas/reportes` y `/becas/configuracion`.

#### Scenario: Carga exitosa del resumen operativo
- **GIVEN** un usuario autenticado que navega a `/becas`
- **WHEN** el servicio de becas responde el resumen operativo
- **THEN** el sistema muestra los valores de los seis KPIs y los eventos de actividad reciente devueltos por el servicio
- **AND** las nueve tarjetas de acceso se muestran con el badge **Disponible** y el enlace **Ver módulo**.

#### Scenario: Panel pendiente o servicio no disponible
- **GIVEN** un usuario autenticado que navega a `/becas`
- **WHEN** la consulta del resumen responde `404`, `405` o `501`, o el servicio no responde (`502`, `503` o fallo de red)
- **THEN** los seis KPIs permanecen en `—` y no se muestran cifras estimadas
- **AND** se presenta un aviso explícito de resumen pendiente o no disponible con opción de reintentar
- **AND** las nueve tarjetas de acceso continúan operativas para navegar a las secciones.

#### Scenario: Navegación desde el panel hacia una sección operativa
- **GIVEN** el panel `/becas` visible con las nueve tarjetas de acceso
- **WHEN** el usuario selecciona una tarjeta, por ejemplo **Ofertas de beca**
- **THEN** el navegador abre la ruta correspondiente (`/becas/ofertas`) y renderiza su vista seccional
- **AND** el enlace **Volver al panel de becas** permite regresar a `/becas`.

### Requirement: Rutas y Estructura Visual Común de las Secciones de Becas
El sistema SHALL exponer las nueve rutas de secciones bajo `/becas` y renderizar en cada una una vista seccional común con enlace de regreso a `/becas`, encabezado con badge de sección y referencia **Gestión de becas**, título, descripción, estado de la consulta, cuatro KPIs, filtros conectados con botón **Aplicar filtros**, cabecera de tabla, estado vacío, paginación cuando corresponda y acciones según el rol.

#### Scenario: Renderizado de una sección con su estructura común
- **GIVEN** un usuario autenticado que accede a cualquiera de las nueve rutas de sección de becas
- **WHEN** la página carga la vista seccional con la configuración de la sección
- **THEN** la vista muestra el enlace **Volver al panel de becas**, el badge de la sección y la referencia **Gestión de becas**, el título, la descripción, el estado de la consulta y cuatro KPIs
- **AND** presenta los controles de filtro definidos, la cabecera de columnas de la sección, el botón **Aplicar filtros** habilitado y un estado vacío explícito cuando no existen registros.

#### Scenario: Sección sin acción primaria definida
- **GIVEN** una sección cuya configuración no define una acción primaria, como **Becas otorgadas**, **Historial de beca** o **Administración de becas**
- **WHEN** se renderiza la vista seccional
- **THEN** el encabezado no muestra botón de acción primaria
- **AND** el resto de la estructura común (regreso, encabezado, KPIs, filtros, tabla y estado vacío) permanece visible.

### Requirement: Catálogo Declarativo de Secciones, Estados y Columnas
El sistema SHALL diferenciar cada una de las nueve secciones mediante configuración declarativa que define su etiqueta, título, descripción, icono, estado de integración, variante de badge, filtros, columnas, KPIs y acción primaria opcional, manteniendo la terminología de dominio de becas en las opciones y columnas.

#### Scenario: Diferenciación de secciones de otorgamiento, desembolsos y pausas
- **GIVEN** las rutas `/becas/otorgamiento`, `/becas/desembolsos` y `/becas/pausas`
- **WHEN** el usuario navega a cada una de ellas
- **THEN** cada vista muestra su propio título, descripción, estado, filtros, columnas y KPIs
- **AND** las acciones primarias corresponden a **Emitir oferta**, **Programar desembolso** y **Solicitar pausa**, respectivamente.

#### Scenario: Secciones con catálogo operativo o administración
- **GIVEN** las rutas `/becas/reportes` y `/becas/configuracion`
- **WHEN** el usuario accede a cada vista
- **THEN** **Reportes** presenta su catálogo operativo y la acción **Generar reporte**, además del flujo de seguimiento académico
- **AND** **Administración de becas** presenta su consulta de parámetros con filtros por tipo y origen y sin acción primaria de escritura.

### Requirement: Consultas Conectadas y Contratos Planificados con Estado Pendiente Explícito
El sistema SHALL invocar la capa de API de becas a través del proxy BFF para las consultas y operaciones disponibles, y SHALL mantener preparadas las consultas cuyo contrato aún no publica el servicio de becas (panel consolidado, listados transversales de ofertas, otorgamiento, becas, desembolsos, renovaciones, pausas, historial unificado, catálogo de reportes y configuración).

#### Scenario: Consulta real por identificador
- **GIVEN** un usuario autorizado que ingresa un identificador válido en una sección con consulta directa, como una oferta, una beca, un reporte académico, las renovaciones de una beca o los desembolsos de una beca
- **WHEN** la vista invoca el endpoint correspondiente del servicio de becas
- **THEN** la vista muestra los datos devueltos por el servicio y las acciones permitidas para el registro
- **AND** una respuesta de recurso no encontrado se presenta como error de dominio sin inventar datos.

#### Scenario: Contrato planificado ausente
- **GIVEN** una vista que consulta un listado transversal o catálogo cuyo endpoint aún no está publicado
- **WHEN** el servicio responde `404`, `405` o `501`
- **THEN** la vista muestra un aviso explícito de contrato pendiente con opción de reintentar
- **AND** no presenta filas, cifras ni registros simulados.

#### Scenario: Servicio de becas no disponible
- **GIVEN** una vista que intenta consultar el servicio de becas
- **WHEN** la solicitud falla por red o el proxy responde `502` o `503`
- **THEN** la vista muestra un aviso explícito de servicio no disponible con opción de reintentar
- **AND** conserva las consultas directas y las acciones por identificador cuando el servicio vuelva a responder.

### Requirement: Operaciones de Escritura con Idempotencia, OTP y Validaciones de Dominio
El sistema SHALL enviar `Idempotency-Key` en cada comando `POST`, SHALL enviar `X-Autorizacion-OTP-Id` cuando la operación requiera autorización de segundo factor, y SHALL validar en la interfaz los mismos requisitos de dominio que exige el servicio antes de enviar la solicitud.

#### Scenario: Validación de soporte PDF
- **GIVEN** un formulario de pausa o de reporte académico que exige un comprobante PDF
- **WHEN** el usuario selecciona un archivo con extensión incorrecta, tamaño mayor a 5 MB, tipo distinto de PDF o sin firma `%PDF-`
- **THEN** la vista rechaza el archivo antes de enviar la solicitud
- **AND** para archivos válidos calcula la huella SHA-256 y la envía junto con el comprobante.

#### Scenario: Operación con autorización OTP
- **GIVEN** un usuario autorizado que registra datos de pago, confirma un desembolso, revoca una beca o aplica una consecuencia de revocación académica
- **WHEN** la vista envía la operación con el código OTP y la autorización correspondiente
- **THEN** la solicitud incluye `Idempotency-Key` y el encabezado `X-Autorizacion-OTP-Id`
- **AND** la revocación académica exige código OTP y autorización OTP antes de enviar la solicitud.

#### Scenario: Error de dominio en una operación
- **GIVEN** un comando de becas rechazado por el servicio
- **WHEN** el servicio responde un problema con `codigo` o `code` y detalle
- **THEN** la vista muestra el mensaje de dominio sanitizado sin nombres técnicos de servicios
- **AND** no modifica los datos mostrados como si la operación hubiera sido exitosa.

### Requirement: Seguimiento Académico y Permanencia
El sistema SHALL permitir consultar, registrar, evaluar y confirmar reportes académicos de una beca, así como aplicar la consecuencia de permanencia cuando la evaluación esté confirmada, respetando los roles de becario, enlace de universidad y coordinación de programa.

#### Scenario: Registro de reporte académico
- **GIVEN** un usuario con rol de becario o enlace de universidad
- **WHEN** completa el formulario con beca, periodo, universidad aliada, promedio entre 0 y 20 con máximo dos decimales, materias, créditos, estado de matrícula, comprobante PDF y datos opcionales de servicio
- **THEN** la vista envía el reporte académico en formulario multipart con el estado de matrícula aceptado por el servicio
- **AND** rechaza combinaciones incoherentes como créditos aprobados sin materias aprobadas o materias en curso con matrícula no vigente.

#### Scenario: Evaluación y confirmación de permanencia
- **GIVEN** un usuario con rol de coordinación de programa que consulta un reporte académico
- **WHEN** registra la evaluación de permanencia y posteriormente confirma la decisión con motivo y siguiente paso del becario
- **THEN** la vista muestra la consecuencia recomendada, el estado de confirmación y el detalle de condiciones evaluadas
- **AND** la acción de aplicar consecuencia solo está disponible cuando la evaluación fue confirmada y aún no tiene consecuencia aplicada.

#### Scenario: Consecuencia pendiente de contrato financiero
- **GIVEN** una evaluación de permanencia confirmada que requiere aplicar una consecuencia
- **WHEN** el servicio informa que el contrato con los servicios financieros no está disponible (`503`)
- **THEN** la vista presenta un aviso explícito de operación pendiente o servicio no disponible
- **AND** no marca la consecuencia como aplicada.

### Requirement: Permisos por Rol y Alcance en la Interfaz
El sistema SHALL habilitar las acciones de becas según los roles de la sesión autenticada y SHALL mostrar avisos o controles deshabilitados con explicación cuando falte el rol requerido, manteniendo la autorización definitiva en el servicio de becas.

#### Scenario: Acciones de escritura restringidas por rol
- **GIVEN** un usuario sin rol de becario propietario o sin rol de coordinación de programa
- **WHEN** navega a una sección con acciones de solicitud, evaluación o gestión
- **THEN** las acciones que requieren el rol ausente aparecen deshabilitadas con una explicación de rol
- **AND** la vista muestra un aviso de permisos cuando el usuario no tiene ninguno de los roles de consulta de la sección.

#### Scenario: Gestión de desembolsos y evaluación de pausas
- **GIVEN** un usuario con rol de coordinación de programa o administración financiera
- **WHEN** navega a desembolsos o pausas
- **THEN** las acciones de programación, ejecución, incidencias, confirmación, dictamen y reactivación quedan habilitadas según el rol
- **AND** las acciones reservadas a coordinación permanecen deshabilitadas para administración financiera cuando no cumplan el rol requerido.

### Requirement: Normalización de Respuestas y Lenguaje de Dominio
El sistema SHALL normalizar los valores de enumeración conocidos de becas, ofertas, renovaciones, pausas, desembolsos y seguimiento académico devueltos por el servicio a códigos de dominio en mayúsculas, SHALL presentar etiquetas en español y SHALL evitar exponer nombres técnicos de servicios en textos visibles.

#### Scenario: Enumeración numérica en respuesta del servicio
- **GIVEN** una respuesta del servicio que representa un estado mediante un valor numérico o una cadena con formato de código
- **WHEN** la vista muestra el estado, la etiqueta o el filtro correspondiente
- **THEN** el estado se normaliza a su código de dominio y se presenta con su etiqueta en español y variante visual coherente
- **AND** los formularios multipart envían los nombres de enumeración aceptados por el servicio.

#### Scenario: Mensaje visible sin referencias técnicas
- **GIVEN** un texto de error o de estado devuelto por el servicio que menciona un nombre técnico de microservicio
- **WHEN** la vista lo presenta al usuario
- **THEN** el mensaje reemplaza la referencia técnica por terminología de dominio, como **Gestión de becas**, **Postulaciones** o **Programación académica**
- **AND** no se muestran etiquetas como `MS-BECA` en la interfaz visible.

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

### Requirement: Historial Longitudinal de Becas Conectado a Auditoría (`RF-18` / `RF-28`)
La sección `/becas/historial` SHALL consumir los contratos reales del servicio de auditoría a través del proxy `"aud"` (`/api/proxy/aud/api/v1/historial/becarios`, `/api/proxy/aud/api/v1/historial/becarios/{postulanteId}` y `/api/proxy/aud/api/v1/historial/mi-historial`), reemplazando el endpoint inexistente `api/v1/becas/historial`, para presentar becas con su último estado, línea de tiempo de hechos cronológicos y alertas de doble beneficio cuando existan.

#### Scenario: Consulta administrativa de becarios por programa y/o periodo
- **GIVEN** un usuario autenticado con rol de coordinación, dirección o administración financiera en `/becas/historial`
- **WHEN** la vista carga el listado o aplica filtros de `programaId` y/o `periodoId`
- **THEN** consulta `GET /api/proxy/aud/api/v1/historial/becarios` con paginación y filtros válidos
- **AND** muestra las becas devueltas (`EstadoBecaDto`) con postulante, beca, cadena, programa, periodo, estado actual y fecha de último cambio
- **AND** permite abrir la ficha integral de la persona seleccionada.

#### Scenario: Consulta de ficha integral de una persona con alertas de doble beneficio
- **GIVEN** un usuario autenticado con rol administrativo que consulta un `postulanteId` válido desde la tabla o desde el buscador de ficha
- **WHEN** la vista invoca `GET /api/proxy/aud/api/v1/historial/becarios/{postulanteId}` (con `periodoId` y paginación opcionales)
- **THEN** renderiza todas las becas de la persona con su último estado, la línea de tiempo paginada de hechos (`HechoHistorialDto`) y un aviso explícito con las alertas de doble beneficio (`AlertasDobleBeneficio`) cuando `tieneConflictoDobleBeneficio` sea verdadero.

#### Scenario: Consulta del historial propio por un becario
- **GIVEN** un usuario autenticado con rol `BECARIO` (sin rol administrativo de auditoría) en `/becas/historial`
- **WHEN** la vista carga el historial
- **THEN** consulta `GET /api/proxy/aud/api/v1/historial/mi-historial` con paginación
- **AND** renderiza únicamente su línea de tiempo cronológica de hechos (`HechoHistorialDto`) sin intentar consultar endpoints administrativos restringidos.

#### Scenario: Degradación controlada ante error de servicio o permisos
- **GIVEN** una consulta de historial en `/becas/historial` donde el servicio de auditoría responde `403`, `502` o `503`
- **WHEN** la vista recibe el error
- **THEN** muestra un aviso explícito en español sin inventar registros ni exponer nombres técnicos de microservicios.
