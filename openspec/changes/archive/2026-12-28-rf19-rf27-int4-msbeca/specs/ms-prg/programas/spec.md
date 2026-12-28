# Spec Delta

## ADDED Requirements

### Requirement: Causa de indisponibilidad de política de pausa

MS-PRG SHALL conservar el código HTTP 404 y `codigo = POLITICA_PAUSA_NO_ENCONTRADA` del contrato v1 e identificar la causa mediante una extensión de ProblemDetails.

#### Scenario: Programa sin condiciones

- **WHEN** el programa activo carece de condiciones válidas de permanencia
- **THEN** la causa es `POLITICA_PAUSA_NO_CONFIGURADA`

#### Scenario: Periodo sin calendario

- **WHEN** el programa tiene condiciones válidas pero no tiene calendario activo para el periodo solicitado
- **THEN** la causa es `CALENDARIO_ACADEMICO_NO_ENCONTRADO`
