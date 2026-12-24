# frontend/portal-postulante Specification

## Purpose
TBD - created by archiving change pantallas-postulante-int1-frontend. Update Purpose after archive.

## Requirements

### Requirement: Navegación y redirección diferenciada para el Postulante
El sistema MUST presentar una navegación exclusiva de portal externo para usuarios cuya sesión corresponda únicamente al rol `POSTULANTE`, ocultando menús administrativos internos, protegiendo las rutas del portal en `middleware.ts` y redirigiendo `/` a `/convocatorias-abiertas`.

#### Scenario: Postulante inicia sesión y accede a la raíz
- **WHEN** un usuario autenticado con rol `POSTULANTE` accede a `/`
- **THEN** el sistema lo redirige automáticamente a `/convocatorias-abiertas`
- **AND** el encabezado muestra únicamente las secciones **Convocatorias**, **Mis Postulaciones** y **Mi Perfil** sin enlaces administrativos internos

#### Scenario: Usuario no autenticado intenta abrir una ruta del portal
- **WHEN** un visitante sin sesión intenta abrir `/mi-perfil`, `/convocatorias-abiertas` o `/mis-postulaciones`
- **THEN** `middleware.ts` lo redirige a `/login` conservando `callbackUrl`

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
