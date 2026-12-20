## MODIFIED Requirements

### Requirement: Revisión documental y rechazo con plazo por el coordinador

El sistema `MS-POS` SHALL permitir únicamente a usuarios autenticados con permiso atómico `postulaciones:revisar_documentos` (PBAC estricto, sin conflicto de interés) aprobar o rechazar documentos de una postulación en `EN_VERIFICACION` con elegibilidad `APROBADA` o `ANULADA_POR_EXCEPCION`, exigiendo motivo y `fechaLimiteCorreccion` al rechazar y publicando `DocumentoPostulacionRechazado`.

#### Scenario: Rechazo de documento con motivo y asignación de plazo de gracia

- **GIVEN** un usuario autenticado con permiso `postulaciones:revisar_documentos` (incluso con un rol personalizado nuevo) sin conflicto de interés revisando una postulación en `EN_VERIFICACION` con elegibilidad aprobada
- **WHEN** rechaza un documento proporcionando un motivo válido
- **THEN** el documento cambia a `RECHAZADO` con el motivo y la `fechaLimiteCorreccion` (por defecto `Convocatoria.FechaLimiteSubsanacionDocumentos`), queda habilitado para subsanación y se publica `DocumentoPostulacionRechazado`.

#### Scenario: Rechazo de acceso a miembro del comité o coordinador con conflicto de interés

- **GIVEN** un usuario con rol `MIEMBRO_COMITE` sin el permiso `postulaciones:revisar_documentos` o un operador con conflicto de interés declarado sobre la postulación
- **WHEN** intenta aprobar, rechazar o reabrir documentos de la postulación
- **THEN** el sistema bloquea la operación (`403 Forbidden` con `codigo = PERMISO_DENEGADO` o `409 Conflict`) sin alterar el estado del expediente.

#### Scenario: Rechazo de acceso por rol sin permiso PBAC y acceso permitido con rol personalizado

- **GIVEN** un usuario con rol `COORDINADOR_PROGRAMA` sin `postulaciones:revisar_documentos`, y otro usuario con un rol personalizado nuevo que sí posee `postulaciones:revisar_documentos`
- **WHEN** ambos intentan aprobar, rechazar o reabrir subsanación documental
- **THEN** el primero recibe `403 Forbidden` (`codigo = PERMISO_DENEGADO`) y el segundo es autorizado sin cambios de código.

---

### Requirement: Reapertura excepcional de subsanación documental

El sistema `MS-POS` SHALL permitir únicamente a usuarios autenticados con permiso atómico `postulaciones:revisar_documentos` (sin conflicto de interés) reabrir la subsanación documental en postulaciones `NO_ELEGIBLE` por `DOCUMENTACION_NO_SUBSANADA`, exigiendo justificación (`>= 10` caracteres) y nueva fecha futura, devolviendo a `EN_VERIFICACION`, registrando auditoría RF-35 y publicando `SubsanacionDocumentalReabierta`.

#### Scenario: Reapertura exitosa y posterior subsanación de documento no subsanado

- **GIVEN** una postulación en `NO_ELEGIBLE` por `DOCUMENTACION_NO_SUBSANADA` y un usuario con permiso `postulaciones:revisar_documentos` sin conflicto de interés
- **WHEN** ejecuta la reapertura con justificación válida (`>= 10` caracteres) y una fecha futura
- **THEN** la postulación vuelve a `EN_VERIFICACION`, los documentos `NO_SUBSANADO` quedan habilitados hasta la nueva fecha límite (permitiendo `NO_SUBSANADO → CORREGIDO`), se audita la acción y se publica `SubsanacionDocumentalReabierta`.

#### Scenario: Rechazo de reapertura por causa distinta a documentación no subsanada

- **GIVEN** una postulación en `NO_ELEGIBLE` con `causaNoElegibilidad = REGLA_ELEGIBILIDAD` y un usuario con permiso `postulaciones:revisar_documentos`
- **WHEN** intenta ejecutar `ReabrirSubsanacionDocumental`
- **THEN** el sistema rechaza la operación (`409 Conflict`) sin modificar el estado de la postulación.
