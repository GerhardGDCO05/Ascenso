# Spec Delta

## ADDED Requirements

### Requirement: Reactivación segura de borrador descartado ante condición de carrera y control de versión
El sistema `MS-POS` SHALL reactivar un borrador en estado `DESCARTADO` cuando una colisión de unicidad concurrente ocurre al iniciar o retomar la postulación, y SHALL exponer `Version` en el DTO del borrador aceptando `VersionEsperada` opcional al descartar para mantener retrocompatibilidad.

#### Scenario: Colisión de unicidad concurrente sobre borrador descartado
- **WHEN** dos solicitudes simultáneas intentan iniciar borrador para la misma convocatoria y el registro existente está en estado `DESCARTADO`
- **THEN** el manejador recarga el borrador para actualización, invoca `Reactivar(usuarioId, ahora)`, persiste los cambios y devuelve el borrador activo en `EN_PROGRESO`

#### Scenario: Descarte de borrador con `VersionEsperada` desactualizada
- **WHEN** el usuario intenta descartar un borrador enviando una `VersionEsperada` distinta a la versión persistida
- **THEN** el sistema responde `409 Conflict` con código de conflicto de concurrencia en español
