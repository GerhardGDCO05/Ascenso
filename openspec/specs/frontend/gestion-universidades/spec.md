# gestion-universidades Specification

## Purpose

Definir el comportamiento del directorio maestro-detalle de universidades aliadas, convenios con respaldo PDF en Firebase Storage, carreras elegibles y versionado histórico inmutable de costos de matrícula en `/universidades` del portal web Ascenso.

## Requirements

### Requirement: Directorio Maestro-Detalle y Alta de Universidades Aliadas (FR-14)
El sistema SHALL implementar en `/universidades` una vista maestro-detalle que liste universidades paginadas y filtrables (`GET /api/v1/universidades`), cargue la ficha detallada (`GET /api/v1/universidades/{id}`), y permita registrar nuevas instituciones junto con su convenio inicial respaldado por un PDF subido vía `StorageAdapter` (`POST /api/v1/universidades`).

#### Scenario: Selección de universidad en el directorio y visualización de ficha completa
- **GIVEN** universidades registradas en `ms-prg`
- **WHEN** el usuario busca o filtra por estado (`ACTIVA`, `INACTIVA`) y selecciona una universidad en la columna izquierda
- **THEN** la columna derecha muestra los datos institucionales, `contactoEnlace`, `cuentaBancariaInstitucional` (si existe), lista de `convenios` y catálogo de `carreras` obtenidos desde `GET /api/proxy/prg/api/v1/universidades/{id}`.

#### Scenario: Alta de universidad con carga previa de PDF de convenio
- **GIVEN** el modal de nueva universidad con datos válidos y un archivo PDF de convenio seleccionado
- **WHEN** el usuario confirma el registro
- **THEN** el sistema sube el PDF mediante `StorageAdapter` (perfil `convenio-universidad`) y envía su URI inmutable en `urlDocumentoPdfFirebase` a `POST /api/proxy/prg/api/v1/universidades`
- **AND** ante `409 Conflict` (`CODIGO_INSTITUCIONAL_DUPLICADO`) o `400`, conserva el formulario y muestra el detalle de `ProblemDetails`.

### Requirement: Gestión de Convenios y Alertas de Vigencia
El sistema SHALL mostrar el estado de cada convenio (`VIGENTE`, `VENCIDO`, `SUSPENDIDO`), alertar visualmente cuando una universidad no posee convenio vigente (`tieneConvenioVigente === false`), permitir registrar un nuevo convenio con PDF (`POST .../convenios`) y marcar un convenio vigente como vencido (`POST .../convenios/{convenioId}/vencer`).

#### Scenario: Alerta por ausencia de convenio vigente y transición a vencido
- **GIVEN** una universidad cuyo convenio vigente es marcado como vencido mediante confirmación del usuario
- **WHEN** `POST /api/proxy/prg/api/v1/universidades/{id}/convenios/{convenioId}/vencer` responde `200 OK`
- **THEN** el sistema refresca el detalle de la universidad, actualiza el badge a `VENCIDO` y muestra la alerta visual de ausencia de convenio vigente si ya no queda ningún otro convenio activo.

### Requirement: Carreras Elegibles y Versionado Histórico Inmutable de Aranceles
El sistema SHALL permitir agregar carreras elegibles (`POST .../carreras`), consultar el historial cronológico de costos de matrícula por carrera y período (`GET .../carreras/{carreraId}/costos-matricula`) y publicar una nueva versión inmutable (`POST .../costos-matricula`), mostrando un aviso explícito de que la versión vigente previa pasará a `HISTORICO`.

#### Scenario: Publicación de nueva versión de costo de matrícula
- **GIVEN** una carrera seleccionada con una versión `VIGENTE` actual (`numeroVersion = N`)
- **WHEN** el usuario envía el formulario con `periodoAcademicoId`, `montoReferenciaMatricula > 0` y `moneda = "USD"`
- **THEN** el sistema invoca `POST .../carreras/{carreraId}/costos-matricula`, refresca el historial mostrando la nueva versión `N+1` como `VIGENTE` y la anterior como `HISTORICO`
- **AND** muestra errores `400` o `409` (`CODIGO_CARRERA_DUPLICADO` al agregar carrera) mediante `ProblemAlert`.

### Requirement: Visibilidad de Acciones de Escritura y Navegación por Rol en Universidades (`/universidades`)
El sistema SHALL mostrar los controles de escritura en `/universidades` (**Registrar universidad**, **Nuevo convenio**, **Marcar como VENCIDO**, **Agregar carrera** y el formulario de publicación de costos de matrícula) únicamente a roles administrativos autorizados (`COORDINADOR_PROGRAMA` o `DIRECCION`), ocultándolos para roles de solo lectura (`ADMIN_FINANCIERO`, `MIEMBRO_COMITE`, auditores) y bloqueando el acceso a roles externos (`POSTULANTE`, `BECARIO`).

#### Scenario: Rol sin permisos de gestión de convenios consulta `/universidades`
- **WHEN** un usuario con rol `ADMIN_FINANCIERO`, `AUDITOR_INTERNO`, `AUDITOR_EXTERNO` o `MIEMBRO_COMITE` consulta `/universidades`
- **THEN** puede inspeccionar universidades, convenios, carreras y costos históricos en modo lectura
- **AND** no se renderizan los botones **Registrar universidad**, **Nuevo convenio**, **Marcar como VENCIDO**, **Agregar carrera** ni el formulario para publicar nuevos aranceles.

#### Scenario: Rol externo intenta abrir `/universidades` por URL
- **WHEN** un usuario con sesión exclusivamente externa (`POSTULANTE` o `BECARIO`) intenta navegar directamente a `/universidades`
- **THEN** `middleware.ts` lo redirige al portal externo sin cargar la vista de universidades.
