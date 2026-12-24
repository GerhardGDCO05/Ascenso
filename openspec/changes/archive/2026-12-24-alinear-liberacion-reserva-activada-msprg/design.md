# Design

## Context

Ver `proposal.md` (sección *Why*) para la motivación de negocio y la contradicción actual detectada entre `docs/Explicacion_del_DDD_V7.md`, `openspec/specs/ms-prg/presupuesto/spec.md`, `ReservaPresupuestaria.cs`, `ProgramaBeca.cs` y los clientes HTTP reales de `MS-BEC`.

Estado técnico verificado en el repositorio:
- En `MS-PRG`:
  - `ReservaPresupuestaria.LiberarInterna` solo acepta `Estado is Reservada or Confirmada`, lanzando `TransicionEstadoReservaInvalidaException` (`409`) si `Estado == Activada`.
  - `ProgramaBeca.LiberarReservaInterna` ya tiene el `case EstadoReservaPresupuestaria.Activada:` que descuenta `ComprometidoBecasActivas -= reserva.Monto` y `CuposOcupados -= reserva.Cupos`, pero hoy es código muerto y usa `InvalidOperationException` si los acumuladores no alcanzan.
  - `ProgramasInternosController` expone `/reservas`, `/reservas/{id}/{confirmar|activar|liberar}` y `/movimientos-presupuesto`, pero **no** expone aún `/cupos/{becaId}/liberaciones`.
  - La tabla `programas.idempotencia_operaciones` (gestionada por `IIdempotenciaOperacionStore`) ya persiste `(clave_idempotencia, operacion)` con huella SHA-256 y respuesta serializada, admitiendo claves de hasta `200` caracteres.
- En `MS-BEC` (`Apps/services/ms-becas/Ascenso.Becas.Infrastructure/Clientes/`):
  - `ProgramasClient.cs` invoca `POST /internal/v1/programas/{programaBecaId}/reservas/{reservaId}/{confirmar|activar|liberar}` con `Idempotency-Key: {operacion}-{referenciaId}` y **sin cuerpo JSON**.
  - `MovimientosPresupuestoProgramaClient.cs` invoca `POST /internal/v1/programas/{programaBecaId}/movimientos-presupuesto` para `DESEMBOLSO_CONFIRMADO`, `SUSPENSION`, `REANUDACION` y `REVOCACION` (bandera `Clientes:Programas:MovimientosPresupuestoContratoConfirmado = false`).
  - `LiberacionCupoProgramaClient.cs` invoca `POST /internal/v1/programas/{programaBecaId}/cupos/{becaId}/liberaciones` con `Idempotency-Key: concluir-beca-{becaId}-{periodoVigenteId}` y payload `{ periodoAcademicoId, motivo: "CONCLUSION_RENOVACION" }`, exigiendo `200 OK` con `{ liberacionId, programaBecaId, becaId, periodoAcademicoId, claveIdempotencia, estado: "LIBERADO" }` (bandera `Clientes:Programas:LiberacionCupoOcupadoContratoConfirmado = false`).

## Goals / Non-Goals

**Goals:**
- Habilitar la transición de dominio `ACTIVADA -> LIBERADA` en `ReservaPresupuestaria.LiberarInterna` y consolidar `ProgramaBeca.LiberarReservaInterna` con excepciones de dominio `409 Conflict` en lugar de `InvalidOperationException`.
- Establecer una matriz inequívoca de responsabilidades y exclusión mutua entre `/reservas/{id}/liberar`, `/movimientos-presupuesto` (`REVOCACION`) y `/cupos/{becaId}/liberaciones` para que sea imposible descontar dos veces fondos o cupos.
- Implementar `POST /internal/v1/programas/{programaBecaId:guid}/cupos/{becaId:guid}/liberaciones` en `MS-PRG` con contrato 1:1 respecto a `LiberacionCupoProgramaClient.cs` e idempotencia estricta vía `IIdempotenciaOperacionStore`.
- Documentar el inventario exacto de rutas y DTOs pendientes en `ms-becas/Clientes/` para Etapas 2 y 3.

**Non-Goals:**
- Modificar código C# o `appsettings.json` de `MS-BEC` en esta etapa (las banderas `MovimientosPresupuestoContratoConfirmado` y `LiberacionCupoOcupadoContratoConfirmado` se mantendrán en `false` hasta la validación E2E).
- Implementar contratos de Etapa 2 (`calendario-academico`, `plan-desembolsos`) o Etapa 3 (`renovacion`, `siguiente`, `plan-renovacion`, `disponibilidad-renovacion`, `politica-pausa`).
- Crear migraciones destructivas de base de datos (los enums de `TipoMovimientoPresupuestario` se persisten como `VARCHAR`, y la idempotencia reutiliza `programas.idempotencia_operaciones`).

## Decisions

### 1. Matriz de Responsabilidades y Regla Anti-Doble Contabilización

Para eliminar cualquier ambigüedad sobre qué operación libera reserva/cupo y cuál registra movimientos financieros al cerrar una beca:

| Escenario de negocio en `MS-BEC` | Operación en `MS-PRG` | Efecto contable en `ProgramaBeca` | ¿Puede combinarse con otra ruta de cierre sobre la misma beca/reserva? |
| :--- | :--- | :--- | :--- |
| Oferta rechazada / anulada / expirada o renovación no aprobada (reserva `PENDIENTE` o `CONFIRMADA`) | `POST /internal/v1/programas/{id}/reservas/{reservaId}/liberar` | `PresupuestoReservado -= monto`, `CuposReservados -= cupos`, reserva `-> LIBERADA`, mov. `LIBERACION_RESERVA` | **No** (reserva nunca se activó). |
| Revocación definitiva de beca activa o suspendida (`CasosUsoCicloVidaBeca`, `AplicarConsecuenciaPermanenciaHandler`) | `POST /internal/v1/programas/{id}/movimientos-presupuesto` (`tipoMovimiento = "REVOCACION"`) | Descuenta el saldo *remanente* `monto` y `1` cupo de la bolsa vigente (activa o suspendida), mov. `REVOCACION_BECA` con `becaId` | **No**. `MS-BEC` no debe invocar además `/reservas/{id}/liberar` ni `/cupos/{becaId}/liberaciones` para esa beca. |
| Conclusión de beca por vencimiento de renovación (`ConcluirBecaPorVencimientoHandler`, `ExpirarSolicitudRenovacionHandler`) | `POST /internal/v1/programas/{id}/cupos/{becaId}/liberaciones` | `CuposOcupados -= 1` (sin tocar `PresupuestoEjecutado`), mov. `CONCLUSION_BECA` con `becaId` y `monto = 0.00` | En `ExpirarSolicitudRenovacionHandler`, `/reservas/{solicitud.ReservaPresupuestoId}/liberar` libera la reserva **nueva** de renovación (`PENDIENTE`/`CONFIRMADA`) y `/cupos/{becaId}/liberaciones` libera el cupo ocupado de la beca **vigente** que concluye. Son entidades distintas; nunca se duplican. |
| Cierre directo / reversión de una reserva `ACTIVADA` sin liquidación previa por movimientos | `POST /internal/v1/programas/{id}/reservas/{reservaId}/liberar` | `ComprometidoBecasActivas -= reserva.Monto`, `CuposOcupados -= reserva.Cupos`, reserva `-> LIBERADA`, mov. `LIBERACION_RESERVA` | **No**. Si ya existe `REVOCACION_BECA` o `CONCLUSION_BECA` para la referencia/beca o si los acumuladores son insuficientes, rechaza con `409 Conflict`. |

**Alternativa considerada**: Redirigir internamente `LiberacionCupoProgramaClient` hacia `/reservas/{reservaId}/liberar`.
**Por qué se descartó**: `ConcluirBecaPorVencimientoHandler` y `ExpirarSolicitudRenovacionHandler` en `MS-BEC` no conocen ni necesitan enviar un `reservaId` para la beca vigente que concluye (solo poseen `programaBecaId`, `becaId` y `periodoVigenteId`), y además al concluir un período ya desembolsado `ComprometidoBecasActivas` suele ser `0.00`, por lo que intentar restar `reserva.Monto` original fallaría o corrompería el balance. Exponer `/cupos/{becaId}/liberaciones` respeta el contrato exacto de `LiberacionCupoProgramaClient.cs` y protege la invariante contable `RN-PRG-03`.

### 2. Guarda de Dominio en `ReservaPresupuestaria.cs` y `ProgramaBeca.cs`

- En `ReservaPresupuestaria.LiberarInterna`:
  - Permitir `Estado is Reservada or Confirmada or Activada`.
  - Mantener el rechazo con `TransicionEstadoReservaInvalidaException` (`409 TRANSICION_ESTADO_RESERVA_INVALIDA`) únicamente cuando `Estado == Liberada` (con una `Idempotency-Key` nueva; si es la misma `Idempotency-Key`, `IIdempotenciaOperacionStore` devuelve el `200 OK` cacheado antes de tocar el agregado).
- En `ProgramaBeca.LiberarReservaInterna`:
  - En el `case EstadoReservaPresupuestaria.Activada:`:
    - Recibir un parámetro booleano `bool yaLiquidadaPorMovimientoTerminal = false` (resuelto por el handler vía repositorio) y si es `true` lanzar `ReservaYaLiquidadaPorMovimientoException` (`409 RESERVA_YA_LIQUIDADA_POR_MOVIMIENTO`).
    - Reemplazar `InvalidOperationException` por excepciones de dominio existentes: `CupoComprometidoInsuficienteException` (`409 CUPO_COMPROMETIDO_INSUFICIENTE`) si `CuposOcupados < reserva.Cupos`, y `SaldoComprometidoInsuficienteException` (`409 SALDO_COMPROMETIDO_INSUFICIENTE`) si `ComprometidoBecasActivas < reserva.Monto`.
- Nuevo valor en `TipoMovimientoPresupuestario`:
  - Agregar `ConclusionBeca = 13` mapeado en EF Core a `"CONCLUSION_BECA"` (en la configuración existente de `MovimientoPresupuestarioConfiguracion.cs` que usa conversión `VARCHAR`), permitiendo distinguir con claridad contable la liberación de cupo por conclusión respecto a `RevocacionBeca` (`REVOCACION_BECA`) y `LiberacionReserva` (`LIBERACION_RESERVA`).
- Verificación de cierre terminal previo en repositorio (`IProgramaBecaRepository`):
  - Agregar consulta `BecaTieneCierreTerminalEnProgramaAsync(Guid programaBecaId, Guid becaId, CancellationToken cancellationToken)` (verificando existencia de `RevocacionBeca` o `ConclusionBeca` para `(programaBecaId, becaId)`) y `ReferenciaTieneCierreTerminalEnProgramaAsync(Guid programaBecaId, Guid referenciaExternaId, CancellationToken cancellationToken)` para proteger tanto `RegistrarRevocacionBeca`, `RegistrarConclusionBeca` (liberación de cupo ocupado) como `LiberarReservaInterna` desde `Activada`.
  - Cuando ya exista un cierre terminal previo y llegue una nueva solicitud con distinta `Idempotency-Key`, lanzar `BecaYaLiquidadaException` (`409 BECA_YA_LIQUIDADA`) o `ReservaYaLiquidadaPorMovimientoException` (`409 RESERVA_YA_LIQUIDADA_POR_MOVIMIENTO`).

### 3. Contrato HTTP Exacto de `POST /internal/v1/programas/{programaBecaId:guid}/cupos/{becaId:guid}/liberaciones`

Alineado 1:1 con `LiberacionCupoProgramaClient.cs`:
- **Ruta**: `POST /internal/v1/programas/{programaBecaId:guid}/cupos/{becaId:guid}/liberaciones`
- **Autorización**: `[Authorize(Policy = PermisosPrograma.AsignarCupos)]` (`programas:asignar_cupos`)
- **Encabezados**:
  - `Idempotency-Key` (obligatorio, longitud `1..200`, sin caracteres de control; `MS-BEC` envía `concluir-beca-{becaId}-{periodoVigenteId}`).
  - `X-Correlation-Id` (opcional, propagado como `CorrelationId` en el movimiento).
- **Cuerpo JSON**:
  ```json
  {
    "periodoAcademicoId": "uuid",
    "motivo": "CONCLUSION_RENOVACION"
  }
  ```
- **Operación de idempotencia**: `PROGRAMA_CUPO_LIBERAR` en `programas.idempotencia_operaciones`, con huella SHA-256 sobre `(Operacion, programaBecaId, becaId, periodoAcademicoId, motivoNormalizado)`.
- **Respuesta `200 OK`**:
  ```json
  {
    "liberacionId": "uuid (Id del MovimientoPresupuestario ConclusionBeca)",
    "programaBecaId": "uuid",
    "becaId": "uuid",
    "periodoAcademicoId": "uuid",
    "claveIdempotencia": "string",
    "estado": "LIBERADO"
  }
  ```
- **Errores**: `400` (`IDEMPOTENCY_KEY_REQUERIDA` / `VALIDACION_INVALIDA`), `401`, `403 PERMISO_DENEGADO`, `404 PROGRAMA_BECA_NO_ENCONTRADO`, `409` (`IDEMPOTENCY_KEY_CONFLICTO`, `BECA_YA_LIQUIDADA`, `CUPO_COMPROMETIDO_INSUFICIENTE`).

### 4. Banderas de Configuración en `MS-BEC` (`appsettings.json`)

- En esta **Etapa 1** no se modifica `Apps/services/ms-becas/Ascenso.Becas.Api/appsettings.json`.
- Las banderas `Clientes:Programas:MovimientosPresupuestoContratoConfirmado` y `Clientes:Programas:LiberacionCupoOcupadoContratoConfirmado` deben permanecer en `false` hasta completar la implementación de `MS-PRG`, pasar toda su suite de integración y validar E2E ambos servicios levantados juntos. Una vez validado E2E, ambas banderas podrán activarse a `true` de forma segura.

## Risks / Trade-offs

- **[Riesgo] Prueba de dominio existente que hoy exige fallo en `ACTIVADA -> LIBERADA`** → Mitigación: actualizar `ReservasInternasDomainTests.cs` para reflejar la nueva regla aprobada (éxito en `ACTIVADA -> LIBERADA` descontando `ComprometidoBecasActivas`/`CuposOcupados` y rechazo en `LIBERADA -> LIBERADA` o cuando ya existe liquidación previa).
- **[Riesgo] `ReservaPresupuestaria` almacena `ReferenciaExternaId` (normalmente `ofertaId` o `solicitudRenovacionId`) mientras `MovimientoPresupuestario` usa `BecaId` + `ReferenciaExternaId`** → Mitigación: la guarda en `LiberarReservaInterna` verifica tanto `ReferenciaTieneCierreTerminalEnProgramaAsync` como suficiencia de `ComprometidoBecasActivas >= reserva.Monto` y `CuposOcupados >= reserva.Cupos`, traduciendo cualquier insuficiencia a `409 Conflict` determinista.
- **[Riesgo] `ManejadorExcepcionesDominio.cs` podría no mapear las nuevas excepciones de dominio a `409 Conflict`** → Mitigación: verificar y registrar explícitamente `BecaYaLiquidadaException` y `ReservaYaLiquidadaPorMovimientoException` en el middleware de excepciones de `MS-PRG` y cubrirlo con pruebas de integración HTTP.

## Inventario de Rutas y DTOs Pendientes para Etapas 2 y 3 (Auditoría `ms-becas/Clientes/`)

Para evitar repetir la auditoría de `Apps/services/ms-becas/Ascenso.Becas.Infrastructure/Clientes/`, se deja inventario exacto de los contratos propuestos que quedan **fuera de Etapa 1**:

### Etapa 2 — Calendario Académico (`RF-24`) y Plan de Desembolsos (`RF-19`)
1. **`CalendarioAcademicoProgramaClient.cs`** (flag `Clientes:Programas:CalendarioAcademicoContratoConfirmado`, default `false`):
   - **Ruta**: `GET /internal/v1/programas/{programaBecaId}/periodos/{periodoAcademicoId}/calendario-academico`
   - **DTO `200 OK`** (`404` -> `null`): `{ programaBecaId: Guid, periodoAcademicoId: Guid, fechaLimiteReporteAcademico: DateOnly, activo: bool }` (exige `activo == true`).
2. **`PlanDesembolsoProgramaClient.cs`** (flags `Clientes:Programas:PlanDesembolsosContratoConfirmado` + `Clientes:Plataforma:PeriodoPorIdContratoConfirmado`, ambos `false`):
   - **Ruta `MS-PRG`**: `GET /internal/v1/programas/{programaBecaId}/periodos/{periodoAcademicoId}/plan-desembolsos`
   - **DTO `200 OK`** (`404` -> `null`): `{ programaBecaId: Guid, periodoAcademicoId: Guid, frecuencia: "MENSUAL"|"SEMESTRAL", destinatario: "BECARIO"|"INSTITUCION", fechaInicio: DateOnly, fechaFin: DateOnly, cuotas: [{ numeroCuota: int (1..N), fechaProgramada: DateOnly, monto: decimal(2) }] }`.
   - **Dependencia `MS-PLT`**: `GET /internal/v1/periodos-academicos/{periodoAcademicoId}` -> `{ periodoAcademicoId: Guid, fechaInicio: DateOnly, fechaFin: DateOnly }`.

### Etapa 3 — Renovación (`RF-26`) y Política de Pausa (`RF-27`)
3. **`VentanaRenovacionProgramaClient.cs`** (flag `Clientes:Programas:VentanaRenovacionContratoConfirmado`, default `false`):
   - **Ruta**: `GET /internal/v1/programas/{programaBecaId}/periodos/{periodoSolicitadoId}/renovacion`
   - **DTO `200 OK`** (`404` -> `null`): `{ programaBecaId: Guid, periodoAcademicoId: Guid, ventanaRenovacionInicio: DateOnly, ventanaRenovacionFin: DateOnly, activo: bool, permiteRenovacionTardiaExcepcional: bool }`.
4. **`PeriodoSiguienteRenovacionProgramaClient.cs`** (flag `Clientes:Programas:PeriodoSiguienteContratoConfirmado`, default `false`):
   - **Ruta**: `GET /internal/v1/programas/{programaBecaId}/periodos/{periodoOrigenId}/siguiente`
   - **DTO `200 OK`** (`404` -> `null`): `{ programaBecaId: Guid, periodoOrigenId: Guid, periodoSiguienteId: Guid, ventana: { periodoAcademicoId: Guid, ventanaRenovacionInicio: DateOnly, ventanaRenovacionFin: DateOnly, activo: bool, permiteRenovacionTardiaExcepcional: bool } }`.
5. **`PlanNuevoPeriodoProgramaClient.cs`** (flags `Clientes:Programas:PlanRenovacionContratoConfirmado` + `Clientes:Plataforma:PeriodoPorIdContratoConfirmado`, ambos `false`):
   - **Ruta `MS-PRG`**: `GET /internal/v1/programas/{programaBecaId}/periodos/{periodoSolicitadoId}/plan-renovacion`
   - **DTO `200 OK`** (`404` -> `null`): `{ programaBecaId, periodoAcademicoId, nombrePrograma, permiteAcumulacion, costoMatricula: { costoMatriculaReferenciaId, periodoAcademicoId, montoReferenciaMatricula, moneda: "USD", numeroVersion, fechaVigenciaDesde, fechaVigenciaHasta, estado: "VIGENTE" }, politicaCobertura: { modalidad, porcentajeCobertura, montoFijoPeriodo, moneda }, condicionesPermanencia: { promedioMinimoRenovacion, materiasMinimasAprobadas, maximoMateriasReprobadas, horasServicioPorPeriodo, consecuenciaIncumplimiento }, requiereCompromisoFirmado, requiereNuevaFirma, urlPlantillaCompromiso, frecuencia, destinatario, fechaInicio, fechaFin, cuotas: [{ numeroCuota, fechaProgramada, monto }] }`.
6. **`PresupuestoRenovacionProgramaClient.cs`** (flag `Clientes:Programas:PresupuestoRenovacionContratoConfirmado`, default `false`):
   - **Ruta**: `GET /internal/v1/programas/{programaBecaId}/periodos/{periodoSolicitadoId}/disponibilidad-renovacion?montoSolicitado={0.00}`
   - **DTO `200 OK`** (`404` -> `null`): `{ programaBecaId: Guid, periodoAcademicoId: Guid, montoSolicitado: decimal, tieneDisponibilidad: bool }`.
7. **`PoliticaPausaProgramaClient.cs`** (siempre registrado en DI sin flag):
   - **Ruta**: `GET /internal/v1/programas/{programaBecaId}/politica-pausa?periodoId={periodoAcademicoId}`
   - **DTO `200 OK`** (`404` -> `null`): `{ programaBecaId: Guid, periodoAcademicoId: Guid, duracionMaximaPausaPeriodos: int (>= 0), estado: "ACTIVO" }`.
