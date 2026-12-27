# frontend/portal-postulante Specification

## Purpose
TBD - created by archiving change pantallas-postulante-int1-frontend. Update Purpose after archive.

## Requirements

### Requirement: Navegación y redirección diferenciada para el Postulante
El sistema MUST presentar una navegación exclusiva de portal externo para usuarios cuya sesión corresponda únicamente a roles externos (`POSTULANTE` y/o `BECARIO`), ocultando menús administrativos internos, enlazando **Mis Ofertas** a `/mis-ofertas` y **Mis Becas** a `/mis-becas`, protegiendo todas las rutas en `middleware.ts` y redirigiendo `/` y `/becas/*` de forma limpia.

#### Scenario: Postulante inicia sesión y accede a la raíz
- **WHEN** un usuario autenticado con rol únicamente `POSTULANTE` accede a `/`
- **THEN** el sistema lo redirige automáticamente a `/convocatorias-abiertas`
- **AND** el encabezado muestra el distintivo **Portal del Postulante** y los enlaces del portal externo (**Mis Ofertas** → `/mis-ofertas`, **Mis Becas** → `/mis-becas`) sin enlaces administrativos internos.

#### Scenario: Becario navega con el encabezado del Portal del Postulante
- **WHEN** un usuario autenticado cuya sesión contiene el rol `BECARIO` (con o sin `POSTULANTE`, incluyendo `historial:leer_propio`, `mensajeria:atender_becas` y `consentimiento:gestionar_propio`) accede a `/` o navega por el portal
- **THEN** el encabezado muestra el distintivo **Portal del Postulante** con **Mis Ofertas** → `/mis-ofertas` y **Mis Becas** → `/mis-becas`, ocultando **Panel de Becas**, **Donantes**, **Universidades**, **Programas** y **Control Presupuestario**
- **AND** al acceder a `/`, el sistema lo redirige a `/mis-becas`.

#### Scenario: Postulante o Becario intenta abrir manualmente una ruta bajo `/becas/*` u otra ruta interna
- **WHEN** un usuario con sesión exclusivamente externa (`POSTULANTE` o `BECARIO`) accede directamente por URL a `/becas/ofertas`, `/becas`, `/becas/otorgadas` o cualquier otra subruta bajo `/becas/*`, o a rutas internas (`/programas`, `/donantes`, `/universidades`, `/presupuesto`)
- **THEN** `middleware.ts` bloquea el acceso en el servidor y redirige `/becas/ofertas` a `/mis-ofertas` (preservando `?ofertaId=`), cualquier otro `/becas*` a `/mis-becas` (preservando `?becaId=`) y las demás rutas internas al portal externo sin renderizar la interfaz administrativa.

#### Scenario: Usuario no autenticado intenta abrir una ruta del portal
- **WHEN** un visitante sin sesión intenta abrir `/mi-perfil`, `/convocatorias-abiertas`, `/mis-postulaciones`, `/mis-ofertas` o `/mis-becas`
- **THEN** `middleware.ts` lo redirige a `/login` conservando `callbackUrl`.

### Requirement: Registro y actualización del Perfil del Postulante (`/mi-perfil`)
El sistema MUST permitir al postulante registrar sus datos personales y académicos (`RF-01.1`) seleccionando Universidad, Carrera y Periodo Académico desde catálogos institucionales sin ingresar UUIDs manuales, y completar o actualizar su perfil socioeconómico y grupo familiar (`RF-01.2`), persistiendo borradores locales automáticos en `localStorage`.

#### Scenario: Postulante registra su perfil inicial y completa datos socioeconómicos
- **WHEN** el postulante accede a `/mi-perfil` por primera vez (`GET /api/v1/postulantes/mio` retorna `404`)
- **THEN** el sistema muestra el formulario de registro inicial (`POST /api/v1/postulantes`) con validación controlada y consentimiento de tratamiento de datos
- **AND** una vez registrado, habilita la sección de perfil socioeconómico y grupo familiar (`PUT /api/v1/postulantes/mio/socioeconomico`) mostrando el estado del perfil (`Incompleto` / `Completo`) y el ingreso familiar total calculado

### Requirement: Exploración de Convocatorias Abiertas e inicio de postulación (`/convocatorias-abiertas`)
El sistema MUST listar las convocatorias abiertas disponibles para el postulante (`GET /api/v1/convocatorias/abiertas`) con información legible de programa, fechas, cupos, criterios de elegibilidad y documentos requeridos, permitiendo iniciar o retomar un borrador de postulación de forma idempotente (`POST /api/v1/borradores-postulacion`).

#### Scenario: Postulante inicia o retoma una postulación desde una convocatoria abierta
- **WHEN** el postulante hace clic en **Postularme** (o **Retomar borrador**) en una convocatoria abierta
- **THEN** el sistema invoca `POST /api/v1/borradores-postulacion` con el `convocatoriaId` seleccionado y redirige a `/mis-postulaciones/{borradorId}?origen=borrador`
- **AND** si el perfil del postulante aún no está registrado o completo, muestra un aviso claro con acceso directo a `/mi-perfil`

### Requirement: Gestión de Borradores, Carga Documental y Envío Formal (`/mis-postulaciones` y `/mis-postulaciones/[id]`)
El sistema MUST mostrar en `/mis-postulaciones` los borradores en curso y las postulaciones enviadas del usuario autenticado, y en `/mis-postulaciones/[id]` permitir cargar, reemplazar, eliminar y previsualizar documentos requeridos del borrador (`multipart/form-data`), revisar el resumen previo y confirmar el envío formal (`RF-03.2`, `RF-03.3`).

#### Scenario: Postulante carga documentos y envía su postulación formal
- **WHEN** el postulante sube los archivos requeridos (`PUT /api/v1/borradores-postulacion/{id}/documentos/{docReqId}`) y confirma el envío desde el resumen previo (`POST /api/v1/borradores-postulacion/{id}/enviar`)
- **THEN** el expediente se congela, el sistema redirige al detalle de la postulación enviada (`/mis-postulaciones/{postulacionId}`) y muestra el código de postulación junto con el resultado de verificación de elegibilidad

### Requirement: Seguimiento de Elegibilidad, Subsanación Documental y Retiro Voluntario (`/mis-postulaciones/[id]`)
El sistema MUST mostrar en el detalle de una postulación enviada el resultado de verificación de elegibilidad (`RF-04`) y el historial de estados, permitir subsanar documentos rechazados antes de la fecha límite (`RF-03.4`) y permitir el retiro voluntario enviando `versionEsperada` (`RF-05`).

#### Scenario: Postulante subsana un documento rechazado o retira su postulación
- **WHEN** una postulación enviada tiene un documento en estado `RECHAZADO` con `puedeSubsanar = true`
- **THEN** el sistema muestra el motivo de rechazo, la fecha límite y permite subir el archivo corregido (`PUT /api/v1/postulaciones/{id}/documentos/{docReqId}/subsanar`)
- **AND** cuando `puedeRetirar = true`, permite confirmar el retiro voluntario enviando `versionEsperada` (`POST /api/v1/postulaciones/{id}/retirar`) con manejo claro de errores humanizados

### Requirement: Visualización integral de prórroga activa y subsanación reabierta
El portal del postulante SHALL determinar si un documento admite corrección basándose en `puedeSubsanar` y no únicamente en el estado `RECHAZADO`, mostrando claramente las prórrogas activas tanto en el listado `/mis-postulaciones` como en el detalle `/mis-postulaciones/[id]`.

#### Scenario: Documento no subsanado con prórroga excepcional activa
- **WHEN** el postulante abre un expediente donde un documento `NO_SUBSANADO` tiene `puedeSubsanar = true`
- **THEN** la interfaz destaca el documento con badge **Prórroga activa**, muestra `motivoRechazo`, la nueva `fechaLimiteCorreccion` con fecha y hora y la `justificacionUltimaReapertura`
- **AND** la lista `/mis-postulaciones` refleja que el expediente requiere subsanación

#### Scenario: Documento con plazo de subsanación vencido
- **WHEN** el documento está en estado `RECHAZADO` o `NO_SUBSANADO` con `puedeSubsanar = false`
- **THEN** la interfaz muestra explícitamente **Plazo vencido** y deshabilita la carga de reemplazo

### Requirement: Modo solo lectura efectivo en borradores no editables y banners superiores de estado
El portal del postulante SHALL bloquear toda mutación en borradores enviados, descartados o de convocatorias cerradas mostrando su estado real en un banner superior, y SHALL mostrar banners contextuales en la parte superior del expediente para estados terminales o de solo lectura.

#### Scenario: Borrador enviado, descartado o de convocatoria cerrada
- **WHEN** el postulante visualiza un borrador cuyo estado no es `EN_PROGRESO` o cuya convocatoria ya cerró
- **THEN** la vista muestra el estado real del borrador, un banner superior de solo lectura y deshabilita carga, reemplazo, eliminación y descarte
- **AND** si recibe un error `409`, refresca el estado desde el servidor

#### Scenario: Expediente en estado terminal o en evaluación
- **WHEN** el postulante abre un expediente en estado `RETIRADA`, `OTORGADA`, `RECHAZADA`, `EN_EVALUACION` o `NO_ELEGIBLE`
- **THEN** la vista muestra un banner superior explicando el estado actual (distinguiendo `DOCUMENTACION_NO_SUBSANADA` de `REGLA_ELEGIBILIDAD`) y limita el motivo de retiro a `500` caracteres con contador visible

### Requirement: Validaciones de perfil, nombres de convocatorias cerradas y humanización de errores sin fugas técnicas
El portal del postulante SHALL validar rangos de fecha de nacimiento (`1900-01-01` hasta hoy) y teléfono (7–15 dígitos) en `/mi-perfil`, resolver los nombres de convocatorias cerradas en `/mis-postulaciones`, y traducir todos los estados y códigos de error sin exponer nombres internos ni enums crudos.

#### Scenario: Convocatoria cerrada en listado de postulaciones
- **WHEN** el postulante tiene una postulación en una convocatoria que ya no aparece en convocatorias abiertas
- **THEN** `/mis-postulaciones` obtiene y muestra el nombre legible de la convocatoria sin duplicar nombres ni mostrar UUIDs

#### Scenario: Traducción completa de estados y errores de backend
- **WHEN** el servidor devuelve códigos como `PERFIL_INCOMPLETO`, `IDENTIDAD_DUPLICADA`, `DOBLE_BENEFICIO`, `TRANSICION_INVALIDA` o estados como `SIN_REGISTRO` o `NO_REQUERIDA`
- **THEN** la interfaz muestra etiquetas y mensajes en español orientados al usuario sin `MS-*`, `Keycloak`, `TOTP` ni `Idempotency-Key`

### Requirement: Vista dedicada de Mis Becas para el Portal del Postulante (`/mis-becas`)
El sistema MUST exponer la ruta `/mis-becas` para usuarios con rol `POSTULANTE` o `BECARIO`, replicando el estilo visual limpio de `/mis-postulaciones` (cabecera **Mis Becas**, tarjetas propias y estado vacío limpio), sin KPIs globales, sin columna `BENEFICIARIO`, sin etiqueta `Gestión de becas` y sin botón `← Volver al panel de becas`.

#### Scenario: Becario consulta sus becas otorgadas e historial propio en `/mis-becas`
- **WHEN** un usuario autenticado con rol `BECARIO` (o con permiso `historial:leer_propio`) accede a `/mis-becas`
- **THEN** el sistema consulta `GET /api/v1/historial/mi-historial` para identificar sus becas propias y enriquece cada una mediante `GET /api/v1/becas/{becaId}` y `GET /api/v1/programas`
- **AND** muestra una tarjeta por beca con código, estado, programa, período vigente, avance, cobertura/montos, estado del compromiso y su línea de tiempo propia, sin redirigir a `/becas/*`.

#### Scenario: Postulante sin becas otorgadas accede a `/mis-becas`
- **WHEN** un usuario autenticado con rol `POSTULANTE` (sin permiso `historial:leer_propio`) accede a `/mis-becas`
- **THEN** el sistema no invoca endpoints administrativos ni `GET /api/v1/historial/mi-historial`, evitando banners de error `403`
- **AND** muestra un estado vacío limpio indicando que aún no tiene becas otorgadas, con acceso a `/convocatorias-abiertas`, `/mis-ofertas` y consulta opcional por identificador de beca si dispone de uno.

#### Scenario: Becario ejecuta sus acciones propias desde `/mis-becas` sin entrar a `/becas/*`
- **WHEN** un `BECARIO` selecciona desde su beca propia **Cargar compromiso**, **Solicitar renovación**, **Solicitar pausa** o **Registrar reporte académico**
- **THEN** el sistema abre el modal correspondiente dentro de `/mis-becas`, valida los requisitos de dominio (incluyendo PDF de hasta 5 MB y huella SHA-256 cuando aplique) y envía el comando al endpoint real de `ms-becas` con `Idempotency-Key`
- **AND** actualiza el estado visible sin navegar a rutas administrativas bajo `/becas/*`.

### Requirement: Vista dedicada de Mis Ofertas para el Portal del Postulante (`/mis-ofertas`)
El sistema MUST exponer la ruta `/mis-ofertas` para usuarios con rol `POSTULANTE` o `BECARIO`, alineada con el estilo visual limpio de `/mis-postulaciones`, permitiendo consultar una oferta propia por `?ofertaId=` o buscador puntual (`GET /api/v1/becas/ofertas/{ofertaId}`) y responderla (**Aceptar** / **Rechazar**), sin exponer cromo ni botones administrativos.

#### Scenario: Postulante consulta y responde una oferta propia en `/mis-ofertas`
- **WHEN** un `POSTULANTE` accede a `/mis-ofertas` con un `ofertaId` válido (por parámetro URL o consulta directa)
- **THEN** el sistema invoca `GET /api/v1/becas/ofertas/{ofertaId}`, muestra las condiciones de cobertura, carta PDF, fecha de vencimiento y estado de la oferta
- **AND** si está en `PENDIENTE_RESPUESTA`, habilita únicamente **Aceptar oferta** y **Rechazar oferta** (sin botones de emitir ni anular) y enlaza a `/mis-becas?becaId={becaId}` tras aceptar.

#### Scenario: Postulante sin oferta seleccionada abre `/mis-ofertas`
- **WHEN** un `POSTULANTE` o `BECARIO` accede a `/mis-ofertas` sin `ofertaId`
- **THEN** el sistema no invoca el listado administrativo `GET /api/v1/becas/ofertas`, evitando errores `403` o avisos de cartera institucional
- **AND** presenta una vista limpia para ingresar el identificador recibido en su notificación o volver a `/mis-postulaciones`.
