# Spec Delta

## ADDED Requirements

### Requirement: Revisión de pausa por identificador de pausa

MS-PLT SHALL gestionar la revisión de pausa con la configuración de recordatorios de suspensión y referencia `pausaId`. El expediente de la beca aporta el programa, el periodo y la identidad del postulante para resolver al usuario.

#### Scenario: Alta de revisión

- **WHEN** llega `PausaBecaAprobada` con fecha obligatoria y su suspensión técnica sin fecha
- **THEN** se abre un único plazo por pausa y se envía como máximo un recordatorio por anticipación y usuario
- **AND** la reanudación de la suspensión técnica no cierra la revisión de la pausa

#### Scenario: Cierre definitivo de la revisión

- **WHEN** llega `BecaReactivadaTrasPausa`
- **THEN** la revisión de la pausa queda cerrada incluso si la aprobación llega tarde
- **AND** las reentregas no generan nuevos plazos ni recordatorios
