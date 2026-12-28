# ms-aud/reporte-financiero Specification

## Purpose

Permitir a la Fundación consultar el estado financiero de un programa y compartir con sus donantes un reporte agregado a partir de los movimientos de MS-PRG (`RF-23`, `HU 23.1`).

## Requirements

### Requirement: Proyección idempotente por programa
MS-AUD SHALL consumir exclusivamente MovimientoFinancieroPrograma v1 para RF-23 y presentar el corte de mayor versión conforme a RN-PRG-03 y DEC-03.

#### Scenario: Reentrega y desorden
- **WHEN** llega una versión anterior o se repite un eventId
- **THEN** se conserva el saldo más reciente y cada revocación definitiva del periodo se contabiliza una vez

### Requirement: Consulta y exportación protegidas
MS-AUD SHALL entregar al personal autorizado con segundo factor el detalle de compromisos, ejecución, saldo disponible y cupos.

#### Scenario: Exportación institucional
- **WHEN** un coordinador autorizado exporta un programa de su alcance
- **THEN** obtiene un XLSX agregado sin datos personales y se registra la huella del archivo

#### Scenario: Acceso fuera de alcance
- **WHEN** un coordinador consulta otro programa
- **THEN** recibe 403 antes de leer los datos
