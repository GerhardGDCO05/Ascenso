# Spec Delta

## ADDED Requirements

### Requirement: Control de concurrencia optimista en el perfil del postulante
El sistema `MS-POS` SHALL exponer la propiedad `Version` en `PostulanteDto` y SHALL aceptar un campo opcional `VersionEsperada` al actualizar el perfil socioeconómico, rechazando con `409 Conflict` cualquier actualización con versión desactualizada sin romper consumidores que omitan el campo.

#### Scenario: Actualización socioeconómica con versión desactualizada
- **WHEN** un postulante envía la actualización socioeconómica con `VersionEsperada` menor a la versión actual en base de datos
- **THEN** el sistema responde `409 Conflict` con un mensaje claro en español para que recargue su perfil

#### Scenario: Compatibilidad retroactiva al omitir `VersionEsperada`
- **WHEN** un cliente actualiza el perfil socioeconómico sin incluir `VersionEsperada`
- **THEN** el sistema procesa la actualización con normalidad y devuelve el `PostulanteDto` con la `Version` incrementada
