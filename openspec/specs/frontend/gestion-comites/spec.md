# gestion-comites Specification

## Purpose

Definir el comportamiento de la pantalla de gestión de Comités Evaluadores, carga de evaluadores, asignaciones de evaluación y Excepción de Evaluador Único en `/comites` del portal web Ascenso (`RF-06`: HU 6.1, HU 6.2 y HU 6.3), conectada a `ms-postulaciones` a través del proxy BFF `"postulaciones"` y protegida mediante autenticación OIDC y autorización RBAC por rol.

## Requirements

### Requirement: Ruta Protegida, Sub-navegación y Control de Acceso PBAC en Comités y Asignaciones (RF-06)
El sistema SHALL proteger la ruta `/comites` exigiendo sesión autenticada sin bloqueo por rol fijo, habilitar la gestión de comités, carga y asignaciones con `comites:gestionar`, habilitar la autorización de Excepción de Evaluador Único con `asignaciones:autorizar_excepcion`, habilitar la consulta de dicha excepción con `comites:gestionar` o `asignaciones:autorizar_excepcion`, y omitir menciones a roles exclusivos en la interfaz.

#### Scenario: Acceso independiente con permiso de autorización de excepción sin gestión de comités
- **GIVEN** un usuario autenticado (con rol base o personalizado) cuyo arreglo `permissions` incluye `asignaciones:autorizar_excepcion` y no incluye `comites:gestionar`
- **WHEN** accede a `/comites`
- **THEN** la interfaz oculta las acciones y consultas de gestión de comités y asignaciones (`comites:gestionar`), habilita directamente el panel independiente de **Excepción de Evaluador Único** para consultar y autorizar excepciones por identificador de postulación, y no muestra menciones a un rol exclusivo
- **AND** evita disparar llamadas no autorizadas a endpoints de gestión de comités o carga.

#### Scenario: Acceso de gestión de comités con consulta de excepción y sin permiso de autorización
- **GIVEN** un usuario autenticado cuyo arreglo `permissions` incluye `comites:gestionar` y no incluye `asignaciones:autorizar_excepcion`
- **WHEN** accede a `/comites`
- **THEN** la interfaz habilita la gestión de comités, miembros, carga, asignaciones y la consulta del estado de **Excepción de Evaluador Único** (`GET .../excepcion-evaluador-unico`)
- **AND** oculta el formulario y la acción de autorizar excepciones (`POST .../excepcion-evaluador-unico`).

#### Scenario: Acceso completo mediante rol personalizado con ambos permisos
- **GIVEN** un usuario autenticado con un rol personalizado sin roles legados cuyo arreglo `permissions` incluye `comites:gestionar` y `asignaciones:autorizar_excepcion`
- **WHEN** navega desde **Evaluación y Comité** hacia `/comites`
- **THEN** el middleware, la barra superior y la sub-navegación permiten el acceso sin bloqueos
- **AND** la interfaz habilita tanto la gestión operativa de comités y asignaciones como la consulta y autorización sincronizada de **Excepción de Evaluador Único**.

#### Scenario: Usuario sin permisos habilitados para comités ni excepciones
- **GIVEN** un usuario autenticado cuyo arreglo `permissions` no incluye `comites:gestionar` ni `asignaciones:autorizar_excepcion`
- **WHEN** visita `/comites`
- **THEN** el sistema presenta un aviso informativo claro en español sin mencionar nombres de rol fijos ni jerga técnica y no dispara mutaciones ni consultas no autorizadas.

### Requirement: Conformación y Consulta de Comité Evaluador por Nombre
El sistema SHALL permitir al usuario con `comites:gestionar` crear un Comité Evaluador con su Jefatura (`POST /api/v1/comites-evaluadores`) y consultarlo por Programa de Beca y Convocatoria (`GET .../programas/{programaBecaId}/convocatorias/{convocatoriaId}`), eligiendo programa, convocatoria y Jefatura por nombre.

#### Scenario: Creación y consulta de un Comité Evaluador por nombre de Programa de Beca y Convocatoria
- **GIVEN** un usuario autenticado con permiso `comites:gestionar` en `/comites` que elige un Programa de Beca y una Convocatoria escribiendo su nombre o código en buscadores desplegables
- **WHEN** consulta el comité o, al recibir `404 COMITE_NO_ENCONTRADO`, completa el modal de conformación con el nombre del comité y la persona de Jefatura elegida por nombre, apellido o correo
- **THEN** el sistema invoca `GET /api/proxy/postulaciones/api/v1/comites-evaluadores/programas/{programaBecaId}/convocatorias/{convocatoriaId}` o `POST /api/proxy/postulaciones/api/v1/comites-evaluadores`
- **AND** muestra la ficha del comité con su versión, fecha de conformación, Jefatura (con nombre cuando esté resuelto) y tabla de miembros activos e inactivos.

#### Scenario: Degradación limpia a ingreso manual en lenguaje natural cuando faltan catálogos auxiliares
- **GIVEN** un usuario con permiso `comites:gestionar` cuyo token no incluye `programas:leer` ni `convocatorias:leer`, o cuyo catálogo responde `403`, error o lista vacía
- **WHEN** utiliza el buscador por Programa de Beca y Convocatoria o abre el modal de conformación
- **THEN** el sistema degrada sin bloquear la pantalla, muestra un aviso breve no bloqueante y habilita de forma discreta un campo de **referencia** en español natural, sin los términos `UUID` ni `GUID`
- **AND** mientras el catálogo devuelva opciones no se muestra ningún botón de ingreso manual.

### Requirement: Gestión de Miembros del Comité Evaluador por Nombre
El sistema SHALL permitir al usuario con `comites:gestionar` agregar miembros Evaluador Interno o Evaluador Externo (`POST .../{id}/miembros`) eligiendo a la persona por nombre, apellido o correo, y desvincular miembros (`DELETE .../{id}/miembros/{miembroId}`).

#### Scenario: Incorporación y desvinculación de miembros del comité
- **GIVEN** un Comité Evaluador activo cargado en `/comites` por un usuario con permiso `comites:gestionar`
- **WHEN** agrega un nuevo evaluador seleccionando tipo **Evaluador Interno** o **Evaluador Externo** y eligiendo a la persona por nombre, apellido o correo, o confirma la desvinculación de un miembro
- **THEN** la tabla de miembros y los contadores se refrescan con el comité actualizado, mostrando la fecha de desvinculación y estado inactivo del miembro desvinculado
- **AND** si el backend responde `409 MIEMBRO_COMITE_DUPLICADO` o `422 JEFATURA_NO_DESVINCULABLE`, la interfaz exhibe la alerta RFC 7807 sin cerrar el diálogo ni perder datos.

### Requirement: Consulta de Carga y Asignación de Evaluadores por Código de Postulación
El sistema SHALL permitir al usuario con `comites:gestionar` visualizar la carga abierta de evaluadores (`GET .../comites/{comiteId}/carga`), consultar asignaciones por postulación y asignar evaluadores (`POST /api/v1/asignaciones-evaluacion`) en modo manual o automático con `fechaLimiteEvaluacion` obligatoria, eligiendo la Postulación por su código.

#### Scenario: Visualización de carga y asignación exitosa de evaluadores
- **GIVEN** un Comité Evaluador cargado con su tabla de carga abierta y una Postulación **En evaluación** elegida por su código para un usuario con permiso `comites:gestionar`
- **WHEN** elige el modo de asignación (manual eligiendo evaluadores del comité por nombre, o automático balanceado con `cantidadEvaluadores`), define `fechaLimiteEvaluacion` y envía el formulario
- **THEN** el sistema envía `POST /api/proxy/postulaciones/api/v1/asignaciones-evaluacion` sin combinar ambos modos en la misma solicitud
- **AND** al recibir `201 Created`, muestra las asignaciones creadas con el nombre del evaluador cuando esté resuelto, agrega la postulación al historial reciente por su código y refresca automáticamente la carga de evaluadores del comité.

#### Scenario: Manejo de postulación fuera de estado En evaluación y conflictos de dominio
- **GIVEN** un usuario con permiso `comites:gestionar` intentando asignar evaluadores a una postulación en `/comites`
- **WHEN** `ms-postulaciones` responde `409` (`POSTULACION_NO_EN_EVALUACION`, `ASIGNACION_DUPLICADA`), `404` (`POSTULACION_NO_ENCONTRADA`) o `422` (`EVALUACIONES_INSUFICIENTES`, `EVALUADOR_CON_CONFLICTO_INTERES`, `EVALUADOR_NO_MIEMBRO_ACTIVO`, `ASIGNACION_INVALIDA`)
- **THEN** el sistema mantiene los datos ingresados en el formulario y muestra el mensaje en español natural mediante una alerta RFC 7807 clara, mencionando los estados con su etiqueta legible.

### Requirement: Autorización de Excepción de Evaluador Único por Código de Postulación
El sistema SHALL habilitar la autorización de una Excepción de Evaluador Único (`POST .../postulaciones/{postulacionId}/excepcion-evaluador-unico`, justificación entre 10 y 1000 caracteres) para usuarios con `asignaciones:autorizar_excepcion`, eligiendo la Postulación por su código.

#### Scenario: Autorización exitosa de Excepción de Evaluador Único
- **GIVEN** un usuario autenticado cuyo arreglo `permissions` incluye `asignaciones:autorizar_excepcion` (incluyendo perfiles de Dirección, Coordinación o roles personalizados sin roles legados) en el panel de **Excepción de Evaluador Único** de `/comites`
- **WHEN** elige una Postulación escribiendo su código, redacta una justificación de al menos 10 caracteres y confirma la autorización en el diálogo de confirmación
- **THEN** el sistema envía `POST /api/proxy/postulaciones/api/v1/asignaciones-evaluacion/postulaciones/{postulacionId}/excepcion-evaluador-unico` sin mostrar menciones a roles exclusivos
- **AND** al recibir `201 Created`, muestra el comprobante de la excepción autorizada (autorizador con nombre cuando esté resuelto, fecha de autorización y justificación) y sincroniza la vista de asignaciones si el usuario también posee `comites:gestionar`.

#### Scenario: Validación de justificación y errores de dominio al autorizar excepción
- **GIVEN** un usuario con permiso `asignaciones:autorizar_excepcion` intentando autorizar una Excepción de Evaluador Único
- **WHEN** intenta enviar una justificación vacía o menor a 10 caracteres, o `ms-postulaciones` responde `400` (`JUSTIFICACION_REQUERIDA`), `403` (`CONFLICTO_INTERES_DECISOR` o `PERMISO_DENEGADO`), `404` (`POSTULACION_NO_ENCONTRADA`), `409` (`POSTULACION_NO_EN_EVALUACION`, `EXCEPCION_YA_AUTORIZADA`) o `422` (`EXCEPCION_NO_APLICABLE`)
- **THEN** la interfaz previene el envío inválido en cliente o muestra la alerta RFC 7807 correspondiente manteniendo abierto el diálogo y preservando la justificación redactada.

### Requirement: Verificación de Excepción de Evaluador Único
El sistema SHALL habilitar la consulta del estado de la Excepción de Evaluador Único (`GET .../excepcion-evaluador-unico`) para usuarios con `comites:gestionar` o `asignaciones:autorizar_excepcion`, sobre una postulación elegida por su código.

#### Scenario: Consulta independiente del estado con manejo neutro de 404
- **GIVEN** un usuario autenticado con permiso `asignaciones:autorizar_excepcion` o `comites:gestionar` en el panel de **Excepción de Evaluador Único**
- **WHEN** consulta una postulación elegida por su código mediante `GET /api/proxy/postulaciones/api/v1/asignaciones-evaluacion/postulaciones/{postulacionId}/excepcion-evaluador-unico`
- **THEN** si el backend responde `200 OK`, la interfaz muestra el detalle vigente de la excepción autorizada
- **AND** si el backend responde `404` (`EXCEPCION_NO_ENCONTRADA`), la interfaz informa de manera neutra que la postulación no registra excepción y mantiene el mínimo estándar de 2 evaluadores sin exhibir un error crítico.

#### Scenario: Visualización de excepción autorizada habilitando asignación de 1 evaluador
- **GIVEN** un usuario con permiso `comites:gestionar` que consulta una postulación en el panel de asignaciones de `/comites`
- **WHEN** `GET .../excepcion-evaluador-unico` retorna `200 OK`
- **THEN** la interfaz muestra el estado de **Excepción de Evaluador Único autorizada** y permite enviar el formulario de asignación con `1` solo evaluador en lugar de exigir el mínimo estándar de `2`.

### Requirement: Selector de Postulación por Código con Autocompletado y Confidencialidad
El sistema SHALL ofrecer un selector de Postulación con lista desplegable en vivo alimentada de forma *best-effort* por `GET /api/v1/postulaciones` (parámetro `busqueda`, filtros opcionales de convocatoria y estado), mostrando solo código, estado legible y fecha de envío, sin exponer nombre, documento ni correo del postulante.

#### Scenario: Sugerencias al enfocar y al escribir el código de postulación
- **GIVEN** un usuario cuyo token permite listar las postulaciones del equipo
- **WHEN** enfoca el selector o escribe parte del código de postulación
- **THEN** tras una breve espera (aproximadamente 250–300 ms) el sistema consulta `GET /api/proxy/postulaciones/api/v1/postulaciones` con el término escrito y muestra opciones con código, estado legible (por ejemplo **En evaluación**) y fecha de envío
- **AND** una respuesta tardía de una consulta anterior nunca reemplaza a la de la consulta más reciente.

#### Scenario: Ausencia de datos personales del postulante
- **GIVEN** una respuesta del listado que incluye nombre, documento de identidad y correo del postulante
- **WHEN** el selector construye y muestra sus opciones, el historial reciente y los comprobantes
- **THEN** ninguno de esos tres datos se renderiza, se almacena en el navegador ni se envía a otro componente, preservando la evaluación ciega.

#### Scenario: Degradación limpia ante falta de permiso o fallo del listado
- **GIVEN** un usuario con `comites:gestionar` que no posee permisos de lectura de postulaciones del equipo
- **WHEN** el listado responde `403`, `503` o falla la red
- **THEN** el selector muestra un aviso breve no bloqueante y se convierte en un campo de **referencia de postulación** con historial reciente de códigos, sin bloquear la asignación ni la consulta de excepciones.

### Requirement: Selector de Usuarios Internos por Nombre, Apellido o Correo
El sistema SHALL permitir elegir a la persona de Jefatura y a los Evaluadores Internos escribiendo su nombre, apellido o correo en un buscador desplegable alimentado de forma *best-effort* por el catálogo de usuarios internos de `ms-plt`, resolviendo su identificador de sesión sin exigir su ingreso manual.

#### Scenario: Autocompletado y resolución del identificador del usuario elegido
- **GIVEN** un usuario con acceso al catálogo de usuarios internos de `ms-plt`
- **WHEN** escribe parte del nombre, apellido o correo en el campo de Jefatura o de evaluador y elige una opción
- **THEN** el formulario envía a `ms-postulaciones` el identificador de sesión (Keycloak) del usuario elegido, obtenido del detalle del usuario y conservado en una caché en memoria para no repetir consultas
- **AND** una respuesta tardía de una carga anterior no sobrescribe el estado de la más reciente.

#### Scenario: Degradación a campo manual en español natural y atajo de usuario actual
- **GIVEN** un catálogo de usuarios internos que responde `403`, error o lista vacía
- **WHEN** el usuario abre el modal de conformación o de incorporación de miembro
- **THEN** el modal muestra un aviso breve no bloqueante y un campo manual de **identificador de la persona** sin usar los términos `UUID` ni `GUID`
- **AND** el modal de conformación conserva la acción **"Usar mi usuario actual"** para asignar la Jefatura.

#### Scenario: Nombres resueltos en las tablas de miembros y carga
- **GIVEN** un Comité Evaluador con miembros y asignaciones cuyos usuarios fueron resueltos en memoria durante la sesión
- **WHEN** se renderizan la tabla de miembros, la carga de evaluadores y las asignaciones
- **THEN** cada fila muestra el nombre completo de la persona cuando está resuelto y, en caso contrario, una referencia acotada.

### Requirement: Búsqueda de Comité por Nombre con Historial Local y Modo por Referencia
El sistema SHALL priorizar la consulta del Comité Evaluador por nombre de Programa de Beca y de Convocatoria, mantener un historial local de comités con búsqueda por nombre de comité y ofrecer el modo alterno **"Por referencia de comité"**.

#### Scenario: Sugerencias en vivo por nombre del comité
- **GIVEN** un historial local de comités creados o consultados en el mismo navegador
- **WHEN** el usuario enfoca el buscador de comités o escribe parte del nombre del comité, del Programa de Beca o de la Convocatoria
- **THEN** la lista desplegable muestra las coincidencias y, al elegir una, carga el comité correspondiente
- **AND** el historial persistido contiene únicamente referencia, nombre del comité, nombre del Programa de Beca y nombre de la Convocatoria, sin datos personales.

#### Scenario: Consulta por referencia de comité
- **GIVEN** el usuario en `/comites` que alterna al modo **"Por referencia de comité"**
- **WHEN** ingresa una referencia válida y confirma
- **THEN** el sistema consulta `GET /api/proxy/postulaciones/api/v1/comites-evaluadores/{id}` y rotula el campo sin los términos `UUID` ni `GUID`.

### Requirement: Lenguaje Ubicuo Estricto y Estados Legibles en Comités y Asignaciones
El sistema SHALL presentar en `/comites`, sus modales y paneles únicamente términos oficiales del dominio en español, con el eyebrow uniforme **"Evaluación y Comité"** y estados en español natural.

#### Scenario: Pantalla y diálogos sin códigos internos
- **GIVEN** cualquier estado de `/comites`, incluidos los modales de conformación, incorporación de miembro, desvinculación y confirmación de excepción, y los paneles de asignación y excepción
- **WHEN** se renderiza la interfaz
- **THEN** ningún texto visible (etiquetas, placeholders, cabeceras de tabla, botones, validaciones, mensajes de éxito) contiene `RF-`, `HU `, `RN-`, `DEC-`, `UUID`, `GUID`, `DTO` ni estados `UPPER_SNAKE` como `EN_EVALUACION`
- **AND** los estados se muestran con su etiqueta legible (por ejemplo **En evaluación**) y los tipos de miembro como **Evaluador Interno** y **Evaluador Externo**.

### Requirement: Acceso Contextual a Configuración de Recordatorios desde Comités Evaluadores
El sistema SHALL ofrecer en `/comites` un botón secundario discreto **Configurar recordatorios**, protegido exclusivamente mediante `<PermissionGate permission="mensajeria:atender_postulaciones">`, que navegue a `/administracion/recordatorios` trasladando el parámetro `?programaId=...` cuando exista un Programa de Beca seleccionado en la pantalla.

#### Scenario: Navegación contextual preservando el Programa de Beca seleccionado
- **GIVEN** un usuario autenticado en `/comites` cuyos permisos incluyen `mensajeria:atender_postulaciones`
- **WHEN** visualiza el encabezado de `/comites` con o sin un Programa de Beca seleccionado y pulsa **Configurar recordatorios**
- **THEN** el enlace navega a `/administracion/recordatorios?programaId=<id>` si hay un programa válido seleccionado, o a `/administracion/recordatorios` en caso contrario
- **AND** si el usuario carece de `mensajeria:atender_postulaciones`, el botón **Configurar recordatorios** no se renderiza.
