# Spec Delta

## ADDED Requirements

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
