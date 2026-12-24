# Proposal

## Why

Actualmente existe una contradicción entre la especificación de `ms-prg/presupuesto`, el código de dominio de `MS-PRG` y el modelo DDD (`Explicacion_del_DDD_V7.md`) respecto al ciclo de vida oficial de reservas (`PENDIENTE -> CONFIRMADA -> ACTIVADA -> LIBERADA`) y la liberación de cupo ocupado al concluir una beca:
- `ReservaPresupuestaria.LiberarInterna` bloquea la transición `ACTIVADA -> LIBERADA`, dejando inalcanzable la rama ya implementada en `ProgramaBeca.LiberarReservaInterna` que ajusta `ComprometidoBecasActivas` y `CuposOcupados`.
- `MS-BEC` consume dos contratos separados para cerrar becas activas (`POST /internal/v1/programas/{programaBecaId}/movimientos-presupuesto` con `REVOCACION`, y `POST /internal/v1/programas/{programaBecaId}/cupos/{becaId}/liberaciones` para conclusión por vencimiento de renovación), pero `MS-PRG` aún no expone la ruta de liberación de cupo ocupado ni garantiza formalmente la exclusión mutua para impedir doble contabilización de fondos o cupos.

Esta **Etapa 1** resuelve primero la especificación y alinea `MS-PRG` con `MS-BEC` en ciclo de reservas, liberación de cupo ocupado y consistencia financiera idempotente, dejando preparadas las bases para Etapas 2 y 3 sin mezclar alcances.

## What Changes

- **Corrección de especificación (`ms-prg/presupuesto`)**:
  - Actualizar el requisito de transiciones internas de reservas para habilitar `ACTIVADA -> LIBERADA` únicamente en cierres de negocio acordados (revocación o conclusión de beca) cuando la beca/reserva no haya sido liquidada previamente por otro mecanismo, manteniendo vigentes `RESERVADA | CONFIRMADA -> LIBERADA`.
  - Definir la regla explícita de **liquidación única sin doble contabilización** entre `/reservas/{reservaId}/liberar`, `/movimientos-presupuesto` (`REVOCACION`) y `/cupos/{becaId}/liberaciones`.
  - Incorporar el contrato interno `POST /internal/v1/programas/{programaBecaId:guid}/cupos/{becaId:guid}/liberaciones` alineado 1:1 con `LiberacionCupoProgramaClient.cs` de `MS-BEC`, cubierto por `Idempotency-Key` en `programas.idempotencia_operaciones`.
- **Alineación de Dominio y Aplicación en `MS-PRG`**:
  - Actualizar la guarda de `ReservaPresupuestaria.LiberarInterna` para permitir `Activada -> Liberada` y asegurar que `ProgramaBeca.LiberarReservaInterna` ejecute el ajuste de `ComprometidoBecasActivas` y `CuposOcupados` lanzando conflictos de dominio `409` (no `InvalidOperationException` `500`) si los acumuladores son insuficientes o si la reserva ya fue liquidada por un movimiento terminal.
  - Implementar el comando `LiberarCupoOcupadoInternoCommand` + handler + validador + endpoint en `ProgramasInternosController` para `POST /internal/v1/programas/{programaBecaId:guid}/cupos/{becaId:guid}/liberaciones` con `programas:asignar_cupos` e idempotencia estricta.
  - Reforzar `RegistrarMovimientoPresupuestoInternoCommandHandler` (`REVOCACION`) y `LiberarReservaInternaCommandHandler` para verificar la no duplicación de cierres terminales sobre la misma beca/reserva.
- **Pruebas y verificación de contrato en `MS-PRG`**:
  - Actualizar y ampliar pruebas de dominio, aplicación e integración cubriendo `PENDIENTE -> CONFIRMADA -> ACTIVADA -> LIBERADA`, reintentos idempotentes con `Idempotency-Key`, liberación de cupo ocupado por conclusión y escenarios de prevención de doble descuento.
- **Fuera de alcance explícito (Etapas 2 y 3)**:
  - No se implementan en este cambio las rutas internas de calendario académico (`RF-24`), plan de desembolsos (`RF-19`), ventana/plan/disponibilidad/período siguiente de renovación (`RF-26`) ni política de pausa (`RF-27`). Tampoco se encienden aún las banderas de `appsettings.json` en `MS-BEC` hasta validar el despliegue E2E.

## Capabilities

### New Capabilities
<!-- Ninguna capacidad nueva; todos los requisitos pertenecen al módulo presupuestario de MS-PRG. -->

### Modified Capabilities
- `ms-prg/presupuesto`: Habilitar la transición interna `ACTIVADA -> LIBERADA` en cierres de negocio acordados, agregar el contrato interno idempotente `POST /internal/v1/programas/{programaBecaId:guid}/cupos/{becaId:guid}/liberaciones` para conclusión de beca y establecer las garantías de exclusión mutua para evitar doble contabilización con `movimientos-presupuesto`.

## Impact

- **Specs**: `openspec/specs/ms-prg/presupuesto/spec.md` (vía delta en este cambio).
- **Código `MS-PRG` (`Apps/services/ms-prg/`)**:
  - `Domain`: `ReservaPresupuestaria.cs`, `ProgramaBeca.cs`, excepciones de dominio (`ReservaYaLiquidadaException` / conflictos `409`), `TipoMovimientoPresupuestario.cs` (si se agrega `ConclusionBeca` mapeado a `VARCHAR` sin migración destructiva).
  - `Application`: `LiberarReservaInternaCommandHandler.cs`, `RegistrarMovimientoPresupuestoInternoCommandHandler.cs`, nuevo caso de uso `LiberarCupoOcupadoInterno`, abstracciones de repositorio (`IProgramaBecaRepository`).
  - `Infrastructure`: `ProgramaBecaRepository.cs` (consulta de cierre previo por beca/reserva), `ManejadorExcepcionesDominio.cs` (si aplica).
  - `Api`: `ProgramasInternosController.cs` (nuevo endpoint `POST /internal/v1/programas/{programaBecaId:guid}/cupos/{becaId:guid}/liberaciones`).
  - `Tests`: `ReservasInternasDomainTests.cs`, `MovimientosYExpiracionDomainTests.cs`, `ContratosInternosApplicationTests.cs`, `ContratosInternosApiIntegrationTests.cs`.
- **Código `MS-BEC` (`Apps/services/ms-becas/`)**: Sin cambios de código ni de `appsettings.json` en esta etapa; las banderas `Clientes:Programas:MovimientosPresupuestoContratoConfirmado` y `Clientes:Programas:LiberacionCupoOcupadoContratoConfirmado` permanecen en `false` hasta validación E2E posterior.
