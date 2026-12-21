# Spec Delta: MS-AUD Reportería en Segundo Plano (HU-34B)

## Purpose

Garantizar que la reportería institucional no compita por recursos con las operaciones transaccionales (`RF-34`, `HU-34B`).

## ADDED Requirements

### Requirement: Cortes precalculados en segundo plano

`MS-AUD` SHALL servir el panel de Dirección desde cortes precalculados, reutilizados mientras estén vigentes, y SHALL recalcular periódicamente el corte global en segundo plano. Cada respuesta SHALL indicar su fecha de corte, y un fallo del recálculo no SHALL detener el servicio.

#### Scenario: Corte vigente

- **GIVEN** un corte del panel calculado hace menos que la vigencia configurada
- **WHEN** la Dirección vuelve a consultar con el mismo filtro
- **THEN** recibe el mismo corte, con su fecha de corte, sin ejecutar agregaciones

#### Scenario: Corte vencido

- **GIVEN** un corte más antiguo que la vigencia configurada
- **WHEN** la Dirección consulta
- **THEN** el panel se recalcula y la respuesta lleva la nueva fecha de corte

#### Scenario: Recálculo en segundo plano

- **GIVEN** el servicio iniciado con la actualización habilitada
- **WHEN** se cumple el intervalo configurado
- **THEN** el corte global se recalcula, y si la base falla se reintenta en el siguiente ciclo

### Requirement: Aislamiento de la carga de reportería

Las consultas de reportería SHALL ejecutarse con un pool de conexiones propio y limitado, en transacciones de solo lectura y con un tiempo máximo por consulta, y no SHALL ejecutarse más consultas de reportería a la vez que las configuradas.

#### Scenario: Intento de escritura

- **GIVEN** la conexión de reportería
- **WHEN** se intenta escribir en la base
- **THEN** PostgreSQL rechaza la operación por ser de solo lectura

#### Scenario: Consulta demasiado larga

- **GIVEN** un tiempo máximo de consulta configurado
- **WHEN** una consulta de reportería lo supera
- **THEN** PostgreSQL la cancela sin afectar a otras conexiones

#### Scenario: Muchas consultas a la vez

- **GIVEN** un máximo de una consulta de reportería simultánea
- **WHEN** varios usuarios piden filtros distintos al mismo tiempo
- **THEN** las consultas se ejecutan de una en una
