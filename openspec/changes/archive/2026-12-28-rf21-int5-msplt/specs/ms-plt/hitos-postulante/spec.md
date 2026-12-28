# Revisión de suspensión de desembolsos

## ADDED Requirements

### Requirement: Revisión de suspensión temporal

MS-PLT SHALL vigilar la fecha de revisión comunicada por MS-BEC y enviar recordatorios configurables al titular mientras el plazo esté pendiente.

#### Scenario: Suspensión con revisión programada

- **WHEN** llega `DesembolsosBecaSuspendidos` con fecha vigente
- **THEN** se abre un único plazo por `suspensionId` para el usuario de identidad del titular
- **AND** solo se genera un recordatorio por anticipación configurada aunque se repita el trabajo

#### Scenario: Reanudación y eventos fuera de orden

- **WHEN** llega `DesembolsosBecaReanudados`
- **THEN** se cierra la revisión de esa suspensión y no se envían más recordatorios
- **AND** una apertura tardía no vuelve a habilitar el plazo

#### Scenario: Revisión sin fecha

- **WHEN** la suspensión es indefinida o corresponde a una pausa con plazo propio
- **THEN** no se registra una fecha ni se genera recordatorio de revisión de suspensión
