# continuidad-financiera Specification

## Purpose
Definir cómo se liquidan las reservas vinculadas a ofertas y renovaciones sin duplicar cupos ni liberar fondos ejecutados.

## Requirements

### Requirement: Liquidación de reservas vinculadas

MS-PRG SHALL liquidar revocaciones pendientes contra su reserva confirmada, mantener un único cupo en una renovación vinculada y liberar al cierre únicamente el saldo sin ejecutar.

#### Scenario: Revocación antes de aceptar
- **WHEN** llega una revocación definitiva vinculada a una oferta confirmada sin activar
- **THEN** libera la reserva propia sin disminuir compromisos activos o suspendidos y el reintento no repite el movimiento

#### Scenario: Sustitución de un periodo
- **WHEN** se activa la reserva de continuidad validada
- **THEN** se sustituye el compromiso anterior, se mantiene un cupo ocupado y se conservan los importes ejecutados
