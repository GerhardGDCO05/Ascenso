# ciclo-financiero Specification

## Purpose
Preservar la reserva, el cupo y la trazabilidad de una beca durante su revocación, renovación, retorno y conclusión.

## Requirements

### Requirement: Alcance de la reserva y revocación

MS-BEC SHALL reservar el importe del periodo vigente y diferenciar las reservas anteriores. En una revocación con oferta pendiente SHALL exigir OTP y acuse vinculado a esa oferta y su reserva.

#### Scenario: Pérdida del acuse de revocación
- **WHEN** el programa confirma la revocación de una oferta pendiente y se pierde la respuesta
- **THEN** se concilia por clave, referencia, reserva y huella sin consumir dos veces el código ni afectar otra beca

### Requirement: Continuidad y cierre de la cadena

MS-BEC SHALL renovar sin duplicar el cupo, distinguir rechazos definitivos de resultados inciertos y liberar el saldo pendiente al concluir por vencimiento o por duración.

#### Scenario: Continuidad en programa lleno
- **WHEN** se aprueba la renovación de una beca con recursos suficientes y sin cupos adicionales
- **THEN** la sucesora mantiene el cupo de la saliente y su calendario propio

### Requirement: Retorno y dimensiones académicas

MS-BEC SHALL conservar las dimensiones conocidas de la adjudicación en los hechos reportables y admitir evidencia académica posterior a una pausa aunque ya exista un reporte ordinario.

#### Scenario: Informe antes de la pausa
- **WHEN** el becario con informe previo presenta evidencia de retorno tras aprobar su pausa
- **THEN** se conserva la anterior y se exige una nueva evaluación favorable para reactivar
