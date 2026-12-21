# Proposal

## Why

`HU-34B` (`RF-34`) exige que consultar el reporte consolidado no afecte el rendimiento de las operaciones diarias (postulaciones, evaluaciones, desembolsos), aunque crezca el volumen de datos. En `HU-34A` el panel se calcula al vuelo en cada consulta, sobre la misma conexión que usa la proyección de eventos.

## What Changes

- **Cortes precalculados:** `CorteReporteInstitucional` sirve el panel desde cortes en memoria con vigencia configurable. La fecha de corte de cada respuesta indica cuándo se calcularon los datos.
- **Procesamiento en segundo plano:** `ActualizadorCorteInstitucional` (`BackgroundService`) recalcula periódicamente el corte global; un fallo se registra sin detener el servicio.
- **Conexión aislada:** `FabricaContextoReportes` usa un pool propio y limitado (`ms-aud-reporteria`), transacciones de solo lectura, `statement_timeout` y consultas sin seguimiento. Admite una réplica mediante `ConnectionStrings:AuditoriaReportes`.
- **Límite de concurrencia:** nunca se ejecutan más consultas de reportería a la vez que las configuradas.
- **Configuración:** nueva sección `Reporteria` en `appsettings.json`.

## Capabilities

### New Capabilities

- Ninguna.

### Modified Capabilities

- `ms-aud/reporte-institucional`: se agrega el aislamiento de la carga de reportería.

## Impact

- **Código:** solo `Apps/services/ms-aud/`. El endpoint y el contrato `HechoReportable` no cambian.
- **Operación:** opcionalmente se puede apuntar `ConnectionStrings:AuditoriaReportes` a una réplica de solo lectura de `ascenso_auditoria`.
