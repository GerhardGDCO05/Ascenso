# ms-pos/postulaciones Specification

## Purpose

Extender `ms-pos/postulaciones` con la revisión documental del coordinador, la subsanación versionada de documentos rechazados con plazo de gracia, el vencimiento automático a `NO_ELEGIBLE`, la reapertura excepcional de subsanación y el avance automático hacia `EN_EVALUACION` (HU 3.4 / RF-03, DEC-09, RN-POS-03, RN-POS-08).

## ADDED Requirements

### Requirement: Revisión documental y rechazo con plazo por el coordinador

El sistema `MS-POS` SHALL permitir únicamente al `COORDINADOR_PROGRAMA` sin conflicto de interés aprobar o rechazar documentos de una postulación en `EN_VERIFICACION` cuya elegibilidad automática esté `APROBADA` o `ANULADA_POR_EXCEPCION`, exigiendo motivo obligatorio y `fechaLimiteCorreccion` al rechazar y publicando `DocumentoPostulacionRechazado`.

#### Scenario: Rechazo de documento con motivo y asignación de plazo de gracia

- **GIVEN** un coordinador sin conflicto de interés revisando una postulación en `EN_VERIFICACION` con elegibilidad aprobada
- **WHEN** rechaza un documento proporcionando un motivo válido
- **THEN** el documento cambia a `RECHAZADO` con el motivo y la `fechaLimiteCorreccion` (por defecto `Convocatoria.FechaLimiteSubsanacionDocumentos`), queda habilitado para subsanación y se publica `DocumentoPostulacionRechazado`.

#### Scenario: Rechazo de acceso a miembro del comité o coordinador con conflicto de interés

- **GIVEN** un usuario con rol `MIEMBRO_COMITE` o un coordinador con conflicto de interés declarado sobre la postulación
- **WHEN** intenta aprobar, rechazar o reabrir documentos de la postulación
- **THEN** el sistema bloquea la operación (`403 Forbidden` o `409 Conflict`) sin alterar el estado del expediente.

### Requirement: Subsanación versionada dentro del plazo de corrección

El sistema `MS-POS` SHALL permitir al postulante titular subir un archivo corregido (`<= 5 MB`, PDF/PNG/JPG) exclusivamente para un documento en estado `RECHAZADO` o `NO_SUBSANADO` reabierto mientras `Postulacion.Estado == EN_VERIFICACION` y `ahora <= fechaLimiteCorreccion`, incluso si la convocatoria global ya cerró, creando la versión `N+1` inmutable en `HistorialDocumentoPostulacion`, cambiando el documento a `CORREGIDO` y publicando `DocumentoPostulacionSubsanado`.

#### Scenario: Subsanación exitosa con convocatoria global cerrada pero plazo de corrección vigente

- **GIVEN** un postulante cuyo documento está `RECHAZADO` con `ahora <= fechaLimiteCorreccion` aunque `Convocatoria.FechaCierre` ya expiró
- **WHEN** sube un archivo PDF/PNG/JPG válido de tamaño `<= 5 MB` mediante `PUT /api/v1/postulaciones/{postulacionId}/documentos/{documentoRequeridoId}/subsanar`
- **THEN** el sistema guarda el archivo como versión `N+1` sin eliminar la versión previa, registra el historial inmutable, cambia el documento a `CORREGIDO` y publica `DocumentoPostulacionSubsanado`.

#### Scenario: Bloqueo por plazo de subsanación vencido

- **GIVEN** un documento en `RECHAZADO` cuya `fechaLimiteCorreccion` ya fue superada (`ahora > fechaLimiteCorreccion`)
- **WHEN** el postulante intenta subir la corrección
- **THEN** el sistema responde `409 Conflict` con `codigo = PLAZO_SUBSANACION_VENCIDO` y no modifica el documento.

### Requirement: Vencimiento automático de subsanaciones expiradas

El sistema `MS-POS` SHALL ejecutar un proceso periódico en segundo plano (`VencerSubsanacionDocumentosJob`) que, cuando `ahora > fechaLimiteCorreccion` sin subsanación, transicione el documento a `NO_SUBSANADO` y la postulación de `EN_VERIFICACION` a `NO_ELEGIBLE` con `causaNoElegibilidad = DOCUMENTACION_NO_SUBSANADA`, respetando concurrencia optimista.

#### Scenario: Vencimiento automático hacia No Elegible por documentación no subsanada

- **GIVEN** una postulación en `EN_VERIFICACION` con un documento en `RECHAZADO` cuyo plazo venció (`ahora > fechaLimiteCorreccion`)
- **WHEN** se ejecuta el proceso de vencimiento de subsanaciones
- **THEN** el documento pasa a `NO_SUBSANADO` y la postulación pasa a `NO_ELEGIBLE` con `causaNoElegibilidad = DOCUMENTACION_NO_SUBSANADA`.

### Requirement: Reapertura excepcional de subsanación documental

El sistema `MS-POS` SHALL permitir al `COORDINADOR_PROGRAMA` sin conflicto de interés reabrir la subsanación documental únicamente en postulaciones `NO_ELEGIBLE` por `DOCUMENTACION_NO_SUBSANADA`, exigiendo justificación (`>= 10` caracteres) y nueva fecha futura, devolviendo a `EN_VERIFICACION`, registrando auditoría RF-35 y publicando `SubsanacionDocumentalReabierta`.

#### Scenario: Reapertura exitosa y posterior subsanación de documento no subsanado

- **GIVEN** una postulación en `NO_ELEGIBLE` por `DOCUMENTACION_NO_SUBSANADA`
- **WHEN** el coordinador sin conflicto ejecuta la reapertura con justificación válida (`>= 10` caracteres) y una fecha futura
- **THEN** la postulación vuelve a `EN_VERIFICACION`, los documentos `NO_SUBSANADO` quedan habilitados hasta la nueva fecha límite (permitiendo `NO_SUBSANADO → CORREGIDO`), se audita la acción y se publica `SubsanacionDocumentalReabierta`.

#### Scenario: Rechazo de reapertura por causa distinta a documentación no subsanada

- **GIVEN** una postulación en `NO_ELEGIBLE` con `causaNoElegibilidad = REGLA_ELEGIBILIDAD`
- **WHEN** el coordinador intenta ejecutar `ReabrirSubsanacionDocumental`
- **THEN** el sistema rechaza la operación (`409 Conflict`) sin modificar el estado de la postulación.

### Requirement: Avance automático a evaluación al aprobar todos los documentos obligatorios

El sistema `MS-POS` SHALL transicionar automáticamente la postulación de `EN_VERIFICACION` a `EN_EVALUACION` cuando todos los documentos obligatorios alcanzan el estado `APROBADO` y la elegibilidad automática se encuentra `APROBADA` o `ANULADA_POR_EXCEPCION`.

#### Scenario: Transición automática a En Evaluación al aprobar el último obligatorio

- **GIVEN** una postulación en `EN_VERIFICACION` con elegibilidad aprobada o anulada por excepción y un último documento obligatorio pendiente de aprobación
- **WHEN** el coordinador aprueba ese documento obligatorio
- **THEN** el documento pasa a `APROBADO` y la postulación transiciona automáticamente a `EN_EVALUACION`.
