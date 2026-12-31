# frontend/becas Specification

## Purpose

Definir el comportamiento del portal web Ascenso en `/becas` y sus nueve secciones operativas, conectadas al servicio de becas mediante la capa de API del frontend y el proxy BFF, con degradación explícita cuando faltan contratos o el servicio no está disponible, sin datos ficticios y con terminología de dominio en español.

## Requirements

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

### Requirement: Separación de rutas entre Portal del Estudiante y Gestión Interna de Becas

El frontend SHALL exponer `/mis-ofertas` y `/mis-becas` dentro del Portal del Postulante/Becario, mientras `/becas/*` queda reservado exclusivamente para el equipo interno. El `Topbar` SHALL mostrar **Gestión de Becas** en rutas internas y **Portal del Postulante** únicamente en rutas estudiantiles o sesiones exclusivamente externas.

#### Scenario: Navegación del postulante y becario hacia sus rutas propias

- **GIVEN** un usuario autenticado con rol `POSTULANTE` o `BECARIO` sin permisos internos
- **WHEN** selecciona **Mis Ofertas** o **Mis Becas** en el menú principal
- **THEN** el navegador navega a `/mis-ofertas` o `/mis-becas` con el subtítulo **Portal del Postulante**
- **AND** no se muestran enlaces ni paneles de gestión interna.

#### Scenario: Navegación del equipo interno dentro de /becas/*

- **GIVEN** un usuario interno autorizado que accede a `/becas/ofertas`, `/becas/otorgamiento` o `/becas/otorgadas`
- **WHEN** se renderiza el `Topbar`
- **THEN** el encabezado muestra **Gestión de Becas** y nunca **Portal del Postulante**.

### Requirement: Portal de ofertas propias en /mis-ofertas

La pantalla `/mis-ofertas` SHALL listar directamente las ofertas del usuario autenticado desde `GET /api/v1/becas/ofertas`, sin buscadores por UUID ni KPIs administrativos. Permitirá descargar la carta oficial PDF y aceptar o rechazar ofertas pendientes con confirmación explícita y validación en vivo.

#### Scenario: Visualización de oferta pendiente sin UUIDs

- **GIVEN** un postulante con una oferta en estado `PENDIENTE_RESPUESTA`
- **WHEN** abre `/mis-ofertas`
- **THEN** la vista muestra tarjetas con código legible de beca, nombre del programa, montos, duración, fecha límite y condiciones de permanencia
- **AND** no expone campos para pegar UUIDs ni identificadores técnicos crudos.

#### Scenario: Confirmación al aceptar o rechazar una oferta

- **GIVEN** un postulante visualizando una oferta pendiente en `/mis-ofertas`
- **WHEN** pulsa **Aceptar oferta** o **Rechazar oferta**
- **THEN** el sistema solicita confirmación previa en un modal antes de enviar el comando con `Idempotency-Key`
- **AND** si rechaza, valida en vivo la longitud del motivo opcional y refresca la lista tras completar la acción.

### Requirement: Portal de becas y compromiso en /mis-becas

La pantalla `/mis-becas` SHALL mostrar las becas del usuario desde `GET /api/v1/becas`, progreso de periodos, condiciones congeladas e historial reciente, sin pedir UUIDs. Cuando la beca requiera compromiso firmado, SHALL permitir subir un archivo PDF validado localmente (máx. 5 MB y firma `%PDF-`).

#### Scenario: Consulta de beca vigente y carga de compromiso

- **GIVEN** un becario autenticado con una beca `ACTIVA` que requiere compromiso firmado
- **WHEN** abre `/mis-becas` y selecciona un PDF válido para enviarlo
- **THEN** la vista valida formato, tamaño y firma `%PDF-` antes de enviar `POST /api/v1/becas/{becaId}/compromisos` con `Idempotency-Key`
- **AND** actualiza el estado del compromiso al finalizar sin recargar toda la página.

### Requirement: Bandeja de otorgamiento sin UUIDs en /becas/otorgamiento

La pantalla `/becas/otorgamiento` SHALL listar postulaciones seleccionadas/otorgadas desde `MS-POS` cruzadas con ofertas de `MS-BEC`, con buscador por nombre, cédula o código legible y filtros de Programa y Periodo por nombre. La emisión de oferta SHALL ejecutarse desde la fila seleccionada mediante modal contextual sin exigir pegar UUIDs.

#### Scenario: Emisión contextual desde la fila de postulación

- **GIVEN** un coordinador o miembro de dirección en `/becas/otorgamiento`
- **WHEN** filtra por estudiante o código legible y pulsa **Emitir oferta** en una fila sin oferta emitida
- **THEN** se abre un modal de confirmación con el resumen legible de la postulación y programa
- **AND** el identificador interno se envía por debajo al ejecutar `POST /api/v1/becas/ofertas`.

### Requirement: Bandejas internas paginadas en /becas/ofertas y /becas/otorgadas

Las pantallas `/becas/ofertas` y `/becas/otorgadas` SHALL consumir los listados paginados reales `GET /api/v1/becas/ofertas` y `GET /api/v1/becas`, usando selectores de Programa y Periodo por nombre, búsqueda por código o documento, drawer lateral de detalle, validación en vivo reutilizando `lib/validation/*` y errores humanizados sin UUIDs.

#### Scenario: Filtro por periodo y apertura de detalle lateral

- **GIVEN** un coordinador o usuario de dirección en `/becas/ofertas` o `/becas/otorgadas`
- **WHEN** selecciona un programa o periodo académico por nombre y abre el detalle de una fila
- **THEN** la tabla se actualiza desde el backend con paginación real
- **AND** el panel lateral muestra condiciones congeladas, estado de compromiso/oferta y acciones permitidas para ese estado sin pedir pegar ningún UUID.

#### Scenario: Validación en vivo y confirmación en acciones de impacto

- **GIVEN** un usuario autorizado en `/becas/ofertas` o `/becas/otorgadas`
- **WHEN** ejecuta anular oferta, revisar compromiso, suspender, reanudar o revocar una beca
- **THEN** el modal valida en vivo (`onBlur`/`onChange`) todos los campos obligatorios, fechas con `min`/`max` y caracteres permitidos
- **AND** muestra cualquier error del servidor humanizado mediante `humanizarErrorServidor` y `<ProblemAlert ocultarMetadatosTecnicos />`.

### Requirement: Gestión de desembolsos sin UUIDs en /becas/desembolsos

La pantalla `/becas/desembolsos` SHALL consumir `GET /api/v1/becas/desembolsos` y `GET /api/v1/becas/{becaId}/datos-pago` para operar programación de calendarios, datos de pago con OTP, ejecución de cuotas, registro/resolución de incidencias, reintentos y confirmación OTP sin exigir pegar identificadores UUID.

#### Scenario: Resolución de incidencia y ejecución usando selectores reales

- **GIVEN** un usuario con rol `ADMIN_FINANCIERO` o `COORDINADOR_PROGRAMA` en `/becas/desembolsos`
- **WHEN** abre una cuota con incidencia abierta o registra una ejecución al becario
- **THEN** la vista envía `incidenciaAbiertaId` o el `datosPagoBecarioId` seleccionado por banco y últimos dígitos
- **AND** para confirmar pagos o actualizar datos de pago solicita el código de verificación en dos pasos (OTP) vía `MS-PLT`.

### Requirement: Gestión de renovaciones y pausas sin UUIDs

Las pantallas `/becas/renovaciones` y `/becas/pausas` SHALL consumir los listados paginados `GET /api/v1/becas/renovaciones` y `GET /api/v1/pausas`, mostrando filtros legibles por programa, periodo y estado, validación en vivo y confirmaciones explícitas en cada dictamen.

#### Scenario: Reactivación de pausa seleccionando reporte académico

- **GIVEN** un coordinador en `/becas/pausas` con una pausa aprobada
- **WHEN** abre **Reactivar**
- **THEN** selecciona un reporte académico real de la beca desde `GET /api/v1/becas/reportes-academicos` sin pegar UUIDs.

### Requirement: Directorio y ficha de historial sin UUIDs en /becas/historial

`/becas/historial` SHALL mostrar el directorio paginado de becarios desde `MS-AUD` (`GET /api/v1/historial/becarios`) enriquecido con códigos y nombres legibles de `MS-BEC`, `MS-PRG` y `MS-PLT`, y SHALL enlazar al detalle en `/becas/historial/[id]` consumiendo `GET /api/v1/historial/becarios/{postulanteId}` con línea de tiempo paginada y alertas de doble beneficio.

#### Scenario: Navegación del directorio a la ficha integral

- **GIVEN** un usuario interno autorizado en `/becas/historial`
- **WHEN** filtra por programa o periodo por nombre y selecciona **Ver historial** en una fila
- **THEN** navega a `/becas/historial/[id]` mostrando todas sus becas, hechos cronológicos y alertas de doble beneficio sin exponer UUIDs en texto visible.

### Requirement: Reportes de seguimiento académico e institucionales en /becas/reportes

`/becas/reportes` SHALL ofrecer dos pestañas alineadas al DDD: **Seguimiento Académico** (`MS-BEC` `GET /api/v1/becas/reportes-academicos` con evaluar/confirmar/aplicar consecuencia y OTP en revocación) y **Reportes Institucionales** (`MS-AUD` `GET /api/v1/reportes/institucional` con filtros reales por Programa, Periodo, Universidad y Carrera), sin consumir stubs inexistentes.

#### Scenario: Consulta de indicadores institucionales reales

- **GIVEN** un usuario interno autorizado en la pestaña **Reportes Institucionales** de `/becas/reportes`
- **WHEN** selecciona programa, periodo, universidad o carrera por nombre
- **THEN** la vista muestra los indicadores y balance presupuestario devueltos por `MS-AUD`.

### Requirement: Trámites del becario integrados en /mis-becas sin UUIDs

La vista `frontend/src/components/becas/mis-becas-view.tsx` SHALL integrar las acciones del becario **Solicitar renovación**, **Solicitar pausa** y **Registrar reporte académico** (más lectura de sus propios registros por `becaId`), usando selectores de Periodo (`MS-PLT`) y Universidad Aliada (`MS-PRG`), validación en vivo y preservando las guardas RBAC de `roles-portal.ts` y `beca-session.ts`.

#### Scenario: Becario solicita renovación o registra reporte sin pegar UUIDs

- **GIVEN** un becario autenticado con una beca en estado `ACTIVA` en `/mis-becas`
- **WHEN** abre **Solicitar renovación**, **Solicitar pausa** o **Reporte académico**
- **THEN** elige periodo académico y universidad aliada por nombre desde catálogos reales, valida montos/promedios/PDF en vivo (`onBlur`/`onChange`) y envía el comando sin ningún campo UUID.
