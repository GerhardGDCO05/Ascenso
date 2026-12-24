# frontend/revision-documental-postulaciones Specification

## Purpose
TBD - created by archiving change pantallas-revision-doc-int1-frontend. Update Purpose after archive.

## Requirements

### Requirement: Navegación del Módulo Admisión y Protección de Rutas
El sistema SHALL agrupar la gestión de convocatorias y la revisión documental de postulaciones bajo el módulo **Admisión** mediante una barra secundaria animada (`AdmisionSubnav`), restringiendo el acceso a `/postulaciones` y `/postulaciones/[id]` exclusivamente al equipo interno autorizado.

#### Scenario: Cambio entre Convocatorias y Revisión de Postulaciones
- **WHEN** un usuario interno autorizado navega entre `/convocatorias` y `/postulaciones`
- **THEN** visualiza `AdmisionSubnav` con indicador deslizante en la pestaña activa
- **AND** ambas rutas mantienen resaltado el ítem principal **Admisión** en la barra superior

#### Scenario: Bloqueo de acceso a sesiones exclusivamente de Postulante
- **WHEN** una sesión con rol exclusivo `POSTULANTE` intenta acceder a `/postulaciones` o `/postulaciones/[id]`
- **THEN** el middleware redirige a `/convocatorias-abiertas`
- **AND** la interfaz no renderiza controles administrativos

### Requirement: Bandeja Paginada y Filtrable de Postulaciones (`/postulaciones`)
El equipo interno con permisos `postulaciones:leer_todas` o `postulaciones:revisar_documentos` MUST poder consultar las postulaciones en una tabla paginada y filtrable sin tarjetas KPI redundantes ni identificadores técnicos UUID visibles.

#### Scenario: Filtrado por convocatoria, estado y búsqueda
- **WHEN** el usuario ingresa a `/postulaciones` y filtra por nombre de convocatoria (catálogo `MS-PRG`), estado del expediente o texto de búsqueda (código, nombre o cédula del postulante)
- **THEN** el frontend consulta `GET /api/v1/postulaciones` a través del proxy BFF `/api/proxy/postulaciones/...`
- **AND** muestra en cada fila el código de expediente, nombre y cédula del postulante, convocatoria legible, fecha de envío, progreso documental, estado en formato título y alertas visuales cuando requiere subsanación o tiene plazo vencido

### Requirement: Visor de Expediente, Revisión Documental y Versionado (`/postulaciones/[id]`)
El equipo interno autorizado MUST poder revisar un expediente completo en `/postulaciones/[id]` con previsualización embebida de PDF e imágenes (versión actual y versiones históricas), aprobación, rechazo con motivo y plazo, y reapertura excepcional de plazo vencido.

#### Scenario: Previsualización embebida e historial de versiones
- **WHEN** el revisor selecciona un documento en la columna izquierda del expediente
- **THEN** el panel derecho muestra el archivo embebido (PDF o imagen) consumiendo el endpoint binario a través del proxy BFF
- **AND** permite seleccionar cualquier versión previa del historial para inspeccionarla en el mismo visor

#### Scenario: Aprobación del último documento obligatorio
- **WHEN** el revisor con permiso `postulaciones:revisar_documentos` aprueba un documento obligatorio pendiente o corregido
- **THEN** el frontend ejecuta `POST /api/v1/postulaciones/{id}/documentos/{docReqId}/aprobar` y refresca el expediente
- **AND** si todos los documentos obligatorios quedan aprobados, refleja el nuevo estado **En evaluación** y el registro correspondiente en el **Historial de estados**

#### Scenario: Rechazo con motivo obligatorio y fecha límite de subsanación
- **WHEN** el revisor selecciona **Rechazar** sobre un documento
- **THEN** el modal validado con `noValidate` exige un motivo no vacío y una fecha límite posterior a la fecha y hora actuales explicando el porqué en español
- **AND** al confirmar ejecuta `POST /api/v1/postulaciones/{id}/documentos/{docReqId}/rechazar` y actualiza el documento y el expediente

#### Scenario: Reapertura excepcional de plazo de subsanación
- **WHEN** el expediente tiene al menos un documento no subsanado o con plazo vencido y el usuario con permiso `postulaciones:revisar_documentos` presiona **Reabrir plazo de subsanación**
- **THEN** el modal exige justificación de al menos 10 caracteres y nueva fecha límite futura
- **AND** al confirmar ejecuta `POST /api/v1/postulaciones/{id}/reabrir-subsanacion` y actualiza el estado del expediente

### Requirement: Verificación de Elegibilidad y Anulación Excepcional (`RF-04`)
El detalle del expediente SHALL mostrar el dictamen de elegibilidad en lenguaje de negocio (sin referencias internas `(DEC-XX)` ni estados `SNAKE_CASE`) y habilitar la anulación excepcional únicamente cuando el servidor informe `puedeAnularElegibilidad = true`.

#### Scenario: Anulación excepcional exitosa con control de concurrencia
- **WHEN** el usuario autorizado (Coordinador de Programa o Dirección sin conflicto de interés) confirma la anulación con una justificación de al menos 10 caracteres
- **THEN** el frontend envía `POST /api/v1/postulaciones/{id}/anular-elegibilidad` incluyendo `versionEsperada`
- **AND** ante `409 Conflict` muestra alerta humanizada con opción **Recargar expediente**
- **AND** si el servidor exige segundo factor de autenticación, muestra un mensaje claro de negocio sobre verificación en dos pasos (2FA) sin mencionar infraestructura interna
