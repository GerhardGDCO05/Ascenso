# Design

## Context

`MS-AUD` ya tiene su propia base (`ascenso_auditoria`), separada de las bases transaccionales de `MS-POS`, `MS-BEC` y `MS-PRG`. Aun así, las agregaciones del panel compiten con la proyección de eventos de `MS-AUD` por conexiones y CPU.

## Goals / Non-Goals

**Goals:** que la consulta habitual no ejecute agregaciones, acotar el costo de cada consulta y poder mover la reportería a una réplica sin tocar código.

**Non-Goals:** actualización en tiempo real (`RF-40`) y caché distribuida entre réplicas de la API.

## Decisions

1. **Cortes en memoria con vigencia.** Son más simples que una tabla resumen: los filtros combinan cuatro dimensiones y los conteos distintos no se pueden sumar entre cortes. Cada corte guarda su fecha de corte; el número de cortes en memoria está acotado.
2. **`BackgroundService` para el corte global.** Es la vista más consultada, así que queda siempre caliente.
3. **Restricciones en la conexión.** `default_transaction_read_only` y `statement_timeout` se aplican como parámetros de inicio de PostgreSQL. El pool es propio (`ApplicationName = ms-aud-reporteria`, `MaxPoolSize` = consultas simultáneas máximas) y el tiempo del cliente es el del servidor más 5 s.
4. **Semáforo de concurrencia.** Tras esperar turno se vuelve a revisar el corte, para no calcular dos veces lo mismo.
5. **Mismo `AuditoriaDbContext`.** Se crea con opciones propias desde una fábrica, sin un segundo tipo de contexto que obligue a usar `--context` en las migraciones.

| Parámetro (`Reporteria`)         | Valor por defecto |
| :------------------------------- | :---------------- |
| `TiempoMaximoConsultaSegundos`   | 30                |
| `VigenciaCorteSegundos`          | 300               |
| `IntervaloActualizacionSegundos` | 300               |
| `ConsultasSimultaneasMaximas`    | 2                 |
| `MaximoCortesEnMemoria`          | 256               |
| `ActualizacionHabilitada`        | `true`            |

## Risks / Trade-offs

- **[Trade-off] Datos con hasta `VigenciaCorteSegundos` de antigüedad** → aceptable para un reporte ejecutivo; la fecha de corte lo deja explícito.
- **[Riesgo] Varias instancias de la API calculan cada una su corte** → el costo está acotado por el límite de concurrencia de cada instancia.
