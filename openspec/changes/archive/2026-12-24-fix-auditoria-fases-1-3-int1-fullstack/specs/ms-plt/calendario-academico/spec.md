# Spec Delta

## ADDED Requirements

### Requirement: Máquina de estados de periodos académicos, contratos internos fail-closed y verificación de uso
El agregado `PeriodoAcademico` SHALL centralizar sus transiciones en `MaquinaEstadosPeriodoAcademico` + `TransicionarEstado(...)` (con prueba de arquitectura), `OpcionesSeguridadPlataforma.ExigirAutenticacionContratosInternos` SHALL ser `true` por defecto (*fail-closed*), y los errores de calendario e identidad interna SHALL emitirse en español sin exponer `Keycloak`, `RN-PLT-XX`, `MS-PLT` ni UUIDs crudos.

#### Scenario: Transiciones de periodo académico centralizadas y auditadas
- **WHEN** un periodo académico cambia de estado (`PROGRAMADO` a `VIGENTE` o `VIGENTE` a `FINALIZADO`)
- **THEN** toda transición pasa exclusivamente por `TransicionarEstado(...)` validada por `MaquinaEstadosPeriodoAcademico`

#### Scenario: Contrato interno protegido por defecto sin configuración explícita
- **WHEN** un servicio no autenticado invoca un endpoint interno de `MS-PLT` con la configuración de seguridad por defecto
- **THEN** el sistema rechaza la solicitud exigiendo autenticación interna válida
