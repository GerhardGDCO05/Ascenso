## Why

RF-23 y HU 23.1 requieren consultar y compartir el estado financiero de cada programa sin consultar la base transaccional de MS-PRG.

## What Changes

- Consumir MovimientoFinancieroPrograma v1 y proyectar sus cortes en MS-AUD.
- Consultar y exportar el último corte por programa con 2FA y autorización.

## Capabilities

### New Capabilities

- `ms-aud/reporte-financiero`: consulta y exportación financiera por programa.

## Impact

MS-AUD incorpora una cola, almacenamiento de lectura y una API. Se conserva HechoReportable para otros requisitos.
