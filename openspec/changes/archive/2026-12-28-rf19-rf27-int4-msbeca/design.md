# Design

## Context

Ver `proposal.md` para la motivación. El estado de partida es un `MS-BEC` con implementación local y pruebas para RF-19 a RF-27, pero con 30 tareas abiertas del bootstrap archivado `2026-12-24-tech-bootstrap-int4-msbeca` por contratos externos no aceptados, conciliaciones incompletas y ausencia de E2E con servicios reales.

La base técnica condiciona el diseño:

- Arquitectura hexagonal estricta con capas `Domain`, `Application`, `Infrastructure` y `Api`; dominio puro, agregados en español y puertos en `Application`.
- Outbox transaccional en PostgreSQL con `EventoIntegracion<T>`, publicación *at-least-once* a RabbitMQ y deduplicación por `eventId` en los consumidores.
- Intenciones durables e idempotencia por clave estable ya usadas en aceptación de oferta, reservas, ciclo de vida, renovación y pausa; Hangfire con cola `critical` para jobs y reconciliación.
- Clientes HTTP existentes (`ProgramasClient`, `OtpClient`, `PoliticaPausaProgramaClient`, `MovimientosPresupuestoProgramaClient`, clientes de calendario, renovación y periodo) deshabilitados o sin aceptación formal; las banderas `Clientes:Programas:*ContratoConfirmado` y `Clientes:Plataforma:PeriodoPorIdContratoConfirmado` permanecen en `false` por defecto.
- `MS-PRG` ya expuso rutas internas de renovación, plan de desembolsos, calendario académico, liberación de cupo ocupado y política de pausa; `MS-PLT` ya expone `GET /internal/v1/otp/consumos/{claveIdempotencia}`. Esto no equivale a aceptación funcional ni a E2E.

## Goals / Non-Goals

**Goals:**

- Cerrar en `MS-BEC` las brechas de RF-19 a RF-27 y sus aportes a RF-18, RF-23, RF-28, RF-29 y RF-30 manteniendo la arquitectura hexagonal y las responsabilidades exclusivas del servicio.
- Convertir cada integración pendiente en una compuerta explícita y verificable, con fallo cerrado mientras el contrato externo no esté aceptado.
- Garantizar idempotencia y recuperación ante caídas entre servicios sin transacciones distribuidas, usando intenciones durables, claves estables, Outbox y reconciliación.
- Definir una estrategia de pruebas y evidencia que distinga pruebas locales, contratos simulados con WireMock y E2E real con `MS-PRG`, `MS-PLT`, `MS-POS` y `MS-AUD`.

**Non-Goals:**

- Implementar código, migraciones, banderas activas o cambios en otros microservicios en esta fase.
- Reabrir o modificar el change archivado del bootstrap, moverlo de `openspec/changes/archive/` o cambiar roadmaps sin evidencia.
- Asumir la propiedad de programas, presupuestos, cupos, calendarios académicos, planes de desembolso, política de pausa, movimientos presupuestarios, identidad/RBAC, periodos, OTP, notificaciones, plazos o auditoría de los servicios colaboradores.
- Introducir tablas espejo, consumidores de catálogo de `MS-PRG` o una tabla local de política de pausa.
- Garantizar transacciones distribuidas o ausencia absoluta de movimientos remotos huérfanos sin un contrato de conciliación con el proveedor.

## Decisions

### 1. Mantener el modelo hexagonal y reutilizar los agregados existentes

Los cambios de aplicación se implementan con los agregados y casos de uso ya existentes: `Beca`, `CalendarioDesembolso`, `Desembolso`, `DatosPagoBecario`, `SuspensionDesembolso`, `ReporteAcademico`, `EvaluacionPermanencia`, `SolicitudRenovacion`, `PausaAplazamiento`, `HistorialEstadoBeca` y `OfertaBeca`. Los puertos nuevos o ampliados se declaran en `Application` y sus adaptadores HTTP, persistencia y mensajería en `Infrastructure`.

**Razón:** evitar duplicar el modelo de dominio y conservar las invariantes ya probadas (`RN-BEC-02`, `RN-BEC-03`, máquina de estados de cuotas, snapshots inmutables e índice `ux_beca_cadena_periodo`).

**Alternativas descartadas:** crear agregados paralelos o mover la lógica a controladores; romperían el aislamiento de capas y dispersarían invariantes.

### 2. Compuertas de contrato externas con fallo cerrado

Cada cliente hacia un contrato no aceptado queda detrás de una bandera o compuerta equivalente que falla cerrado con `503 DEPENDENCIA_NO_DISPONIBLE` antes de mutar estado o consumir OTP. Las banderas existentes permanecen en `false` por defecto; para integraciones sin bandera actual, como la conciliación OTP y la política de pausa, se agrega una compuerta equivalente en la configuración del adaptador. Ninguna prueba local ni despliegue de desarrollo activa una bandera.

**Razón:** la aceptación formal no se puede inferir de que el otro servicio tenga una ruta o de que una prueba con dobles pase. El fallo cerrado evita datos inventados y efectos financieros irreversibles.

**Alternativas descartadas:** activar banderas por entorno de desarrollo con valores por defecto optimistas o "best effort" con valores sustitutos; produciría cuotas, fechas o políticas falsas y riesgo contable.

### 3. Fronteras de responsabilidad explícitas

- **`MS-BEC`:** beca, oferta, compromiso, calendario y desembolsos, datos de pago cifrados, suspensiones, revocaciones, reportes académicos, evaluaciones de permanencia, consecuencias, renovación, pausa, historial local, Outbox, intenciones durables y API/eventos propios.
- **`MS-PRG`:** programas, condiciones, cobertura, arancel, convenios, presupuestos, cupos, reservas, calendario académico, planes de desembolso y renovación, política de pausa y movimientos presupuestarios.
- **`MS-PLT`:** identidad/RBAC, periodos institucionales, OTP transaccional y conciliación por clave, hitos de comunicación, plazos vigilados, recordatorios, plantillas y resolución del destinatario.
- **`MS-POS`:** adjudicabilidad, otorgamiento de postulación y estado de la operación.
- **`MS-AUD`:** consumo, proyección, historial por persona/programa/periodo, reportes institucionales, auditoría y constancias de acceso.

`MS-BEC` no accede a bases de datos ajenas ni crea tablas espejo; toda interacción es HTTP interno o evento de integración.

### 4. Idempotencia y recuperación sin transacción distribuida

Para cada operación con efectos remotos se sigue el patrón ya usado en el servicio:

1. Bloquear el agregado local (`SELECT ... FOR UPDATE` sobre `Beca` cuando aplica).
2. Validar reglas locales, OTP y datos oficiales antes de consumir efectos irreversibles.
3. Persistir una intención durable con claves idempotentes estables por fase y sin secretos (sin código OTP).
4. Invocar el servicio remoto con `Idempotency-Key` y exigir un acuse explícito y coincidente.
5. En la misma transacción local, aplicar la transición, encolar eventos Outbox y eliminar o marcar la intención según corresponda.
6. Si el proceso cae entre el ACK remoto y el commit local, el job de reconciliación reintenta con la misma clave y cuerpo; el proveedor debe devolver el mismo acuse sin duplicar efectos.

Para movimientos presupuestarios se conserva una intención por operación (`DESEMBOLSO_CONFIRMADO`, `SUSPENSION`, `REANUDACION`, `REVOCACION`, `CONCLUSION_RENOVACION`) y se rechazan respuestas `204`, `409` ambiguo, vacías o de otra operación. No se asume que un evento informativo como `BecaRevocadaDefinitivamente` ejecute el movimiento financiero.

**Razón:** no existe transacción distribuida; la intención durable es la única forma de recuperar consistencia eventual sin duplicar pagos ni consumir dos veces un OTP.

**Alternativas descartadas:** reintentar automáticamente el OTP tras fallo; es incorrecto porque el OTP es de un solo uso y el consumo puede haber ocurrido. Otra alternativa es asumir que el ACK siempre llega; no resiste caídas.

### 5. OTP conciliable y fallo cerrado ante respuestas ambiguas

`OtpClient` debe transportar y conservar el recibo de consumo, la huella y la clave idempotente (`otp-{autorizacionOtpId:N}`). Un `200` sin `consumido: true` o sin recibo conciliable se trata como ambiguo y bloquea el reintento. Un `401`/`403` de autenticación S2S se trata como `503 DEPENDENCIA_NO_DISPONIBLE`, no como rechazo de negocio. Un rechazo OTP inequívoco (`OTP_EXPIRADO`, `OTP_BLOQUEADO`, `OTP_INVALIDO`, `OTP_YA_CONSUMIDO`, `OTP_IDEMPOTENCIA_CONFLICTO`) se propaga como rechazo sin cambio local. Tras timeout o caída se consulta `GET /internal/v1/otp/consumos/{claveIdempotencia}` en `MS-PLT` y solo `estado = CONSUMIDO` con recibo, autorización y huella coincidentes permite continuar la operación; `PENDIENTE`, `EXPIRADO` o `BLOQUEADO` no confirman consumo. El código OTP nunca se persiste ni se reenvía para conciliar.

**Razón:** el contrato de `MS-PLT` ya expone la consulta de conciliación; `MS-BEC` necesita distinguir consumo propio, rechazo y consumo ajeno sin duplicar un OTP de un solo uso.

**Alternativas descartadas:** consultar el estado por el ID de autorización únicamente o reintentar el consumo con otro código; no permite distinguir consumo previo ni evita dobles efectos.

### 6. Coordinación de pausa reutilizando suspensión y reanudación

La pausa aprobada reutiliza `Beca.Suspender`, `SuspensionDesembolso` de tipo `PAUSA_APLAZAMIENTO` y la suspensión de cuotas. La política de duración máxima se consulta a `MS-PRG` en `GET /internal/v1/programas/{programaBecaId}/politica-pausa?periodoId=...` y se exige respuesta vigente que repita programa y periodo, duración no negativa y `estado = ACTIVO`; ausencia, inactividad o periodo distinto fallan cerrado de forma diferenciable. La reactivación exige un `ReporteAcademico` nuevo aprobado con `EvaluacionPermanencia` confirmada favorable y coordinador con 2FA y alcance; sin esa evidencia la beca y las cuotas permanecen suspendidas. Para evitar plazos duplicados, el evento de suspensión asociado a pausa lleva `fechaRevisionProgramada = null` y solo `PausaBecaAprobada` abre el plazo con `pausaId`.

**Razón:** reutilizar el ciclo de suspensión/reanudación ya probado evita dos máquinas de estado para pausa y suspensión y mantiene consistentes saldos, cupos y cuotas.

**Alternativa descartada:** un estado de beca exclusivo para pausa; duplicaría transiciones y efectos financieros.

### 7. Contratos externos y semántica acordada

La ejecución de RF-27 amplía el alcance inicial por autorización expresa. MS-PRG conserva el 404 existente y desglosa la causa. MS-PLT reutiliza la revisión de suspensión con la referencia de la pausa, sin otra tabla. MS-AUD conserva el catálogo institucional. Por RN-BEC-04 se reserva DESEMBOLSO_REVERTIDO hasta que exista una reversión formal posterior a la confirmación.

- **Renovación:** `MS-PRG` expone rutas internas de ventana, periodo siguiente, plan del nuevo periodo, reserva `RENOVACION`, confirmar/activar/liberar y liberación de cupo ocupado. El plan aporta `periodoSiguienteId`, `costoMatriculaReferenciaId`, `requiereNuevaFirma`, `urlPlantillaCompromiso`, `nombrePrograma` y `permiteAcumulacion`. La aprobación solo crea sucesora con reserva confirmada y activada; la conclusión por vencimiento exige acuse `200` coincidente con `liberacionId`, identidades, clave y `estado = LIBERADO` antes del commit local y nunca interpreta `204`, `409` o cuerpo incompleto como éxito. Queda pendiente con `MS-PRG` decidir si la liberación de cupo ocupado también registra el movimiento contable de conclusión.
- **Desembolsos y calendario:** el plan oficial de `MS-PRG` y el periodo institucional de `MS-PLT` deben contrastar identidades y fechas; si falta configuración se falla cerrado sin cuotas supuestas. La reconciliación de becas activas sin calendario es paginada e idempotente.
- **Seguimiento académico:** `fechaLimiteReporteAcademico` proviene de `CalendarioAcademicoPrograma`; la evaluación usa el snapshot inmutable de condiciones de oferta o sucesora, nunca configuración vigente. Los campos aditivos `postulanteEstudianteId` en `ReporteAcademicoEntregado`/`ConsecuenciaPermanenciaAplicada` y `programaBecaId` en `EvaluacionPermanenciaRegistrada` se acuerdan con `MS-PLT`/`MS-AUD`; no se publican como contrato cerrado hasta su aceptación. La beca conserva la universidad verificada al otorgar. El enlace resuelve un código exacto y el POST comprueba de nuevo origen, identidad universitaria y vínculo S2S vigente. Sin origen, claim o autorización se deniega la entrega universitaria. El hecho institucional incluye el promedio que exige MS-AUD, separado de los avisos.
- **Eventos y auditoría:** `DecisionAuditable` cubre `OTORGAMIENTO`, `ACTIVACION`, `CIERRE_OFERTA`, `SUSPENSION`, `REANUDACION`, `REVOCACION` y `RENOVACION`; `HechoReportable` cubre `BECA_ACTIVADA`, `BECA_FINALIZADA`, `DESEMBOLSO_CONFIRMADO` y `RESULTADO_ACADEMICO_REGISTRADO`. Cada evento usa el `eventId` estable del hecho de dominio para deduplicación; `MS-AUD` debe verificar la recepción y proyección sin errores.
- **Plazos y notificaciones:** los hitos y plazos se publican con `eventId`, `correlationId` y `accionEsperada` controlada, sin datos sensibles. `MS-BEC` envía `postulanteEstudianteId`, no `usuarioDestinatarioId`; `MS-PLT` resuelve el destinatario autorizado, la plantilla, el canal y la deduplicación. El acuerdo de apertura/cierre de `PlazoVigilado` se valida con `MS-PLT`.
- **Adjudicabilidad y reservas:** documentar y revisar con `MS-POS` y `MS-PRG` las rutas existentes, `Idempotency-Key`, scopes, errores y reintentos; conservar `409 TRANSICION_ESTADO_RESERVA_INVALIDA` como rechazo de negocio y no como `503`.

### 8. Estrategia de pruebas y evidencia por niveles

- **Dominio y aplicación:** pruebas unitarias de invariantes, transiciones, snapshots, autorización por actor y casos de uso; cobertura combinada `Domain` + `Application` ≥ 80%.
- **Arquitectura:** pruebas que impiden dependencias prohibidas entre capas y que controlan el registro de clientes y banderas.
- **Integración local:** API + PostgreSQL + Outbox con WireMock o dobles de servicios externos; verifican códigos HTTP, persistencia, reintentos, rollback tras ACK y ausencia de datos sensibles.
- **Contrato simulado:** validar rutas, payloads, acuses y errores documentados; **no** cuenta como aceptación externa.
- **E2E real:** obligatorio para cerrar integraciones: `MS-BEC` contra `MS-PRG`, `MS-PLT`, `MS-POS` y `MS-AUD` reales con RabbitMQ real, verificando movimientos, consumos OTP, plazos, correos únicos y ausencia de mensajes en colas de error. Debe registrar fecha, versión, escenario, `eventId` publicados/proyectados y resultado. La desconexión de red o servicios no se simula solo con dobles.
- **Calidad de cierre:** `dotnet build -warnaserror`, `dotnet format --verify-no-changes`, suite completa (`Domain`, `Application`, `Architecture`, `Integration`) y `openspec validate --strict`. Las tareas con contrato externo no aceptado permanecen en `[ ]` aunque la suite local pase.

## Risks / Trade-offs

- **[Dependencias externas bloquean el cierre de RF]** → Mitigación: planificar tareas por compuerta, registrar la aceptación externa como requisito explícito y no marcar tareas ni RF como completados hasta tener evidencia real; mantener el contrato simulado como avance local, no como aceptación.
- **[ACK remoto perdido o caída entre ACK y commit local]** → Mitigación: intenciones durables con claves estables, reintento idempotente y reconciliación; exigir del proveedor acuses idempotentes y consulta por clave cuando se acuerde.
- **[OTP consumido sin commit local]** → Mitigación: no reintentar el código automáticamente; conciliar con `MS-PLT` por `claveIdempotencia`, bloquear intentos mientras el consumo sea ambiguo y distinguir rechazo inequívoco de error S2S.
- **[Movimientos financieros huérfanos o duplicados]** → Mitigación: no declarar garantizada la ausencia de huérfanos hasta acordar conciliación o compensación con `MS-PRG`; registrar discrepancias en lugar de confirmar con acuses ambiguos.
- **[Plazos o alertas duplicados entre pausa y suspensión]** → Mitigación: `PausaBecaAprobada` abre el plazo con `pausaId`; el evento de suspensión asociado lleva fecha de revisión `null`; `MS-PLT` deduplica por `eventId` y por clave lógica.
- **[Campos aditivos de eventos rompen consumidores]** → Mitigación: acordar los campos con `MS-PLT`/`MS-AUD`, publicarlos solo cuando el contrato esté aceptado y mantener el mismo `eventId` del hecho de dominio.
- **[Activación accidental de banderas de contrato]** → Mitigación: valores por defecto `false`, compuertas de fallo cerrado, pruebas que verifiquen la configuración predeterminada y prohibición de activar sin evidencia formal.
- **[Interpretar pruebas locales como E2E]** → Mitigación: separar explícitamente niveles de evidencia en tareas, documentación y matriz de evidencia; no cerrar RF con WireMock.
- **[Cola de pago o calendario parcial por datos incompletos]** → Mitigación: fallar cerrado con `422`/`503` según corresponda, no inventar fechas, montos ni destinatarios y reconciliar becas activas sin calendario de forma idempotente.

## Migration Plan

Esta fase es solo de planificación y no aplica migraciones ni cambios de configuración. Para la implementación posterior:

1. **Orden de dependencias:** documentar y acordar contratos de identidad (`MS-PLT`), adjudicabilidad/reservas (`MS-POS`/`MS-PRG`) y gates de configuración antes de habilitar cualquier flujo productivo.
2. **Desembolsos y ciclo de vida:** completar cliente financiero, conciliación OTP y API administrativa con banderas en `false`; verificar con WireMock y luego con E2E real.
3. **Seguimiento académico:** conectar calendario oficial, snapshot de permanencia, autorización universitaria cuando exista vínculo verificable y eventos completos.
4. **Renovación y pausa:** validar contratos de ventana, plan, reserva, liberación de cupo, política de pausa y movimientos; mantener fallo cerrado hasta aceptación.
5. **Auditoría, plazos y cierre:** completar catálogo de eventos, acordar plazos y destinatario con `MS-PLT`, ejecutar E2E reales, actualizar matriz de evidencia y solo entonces evaluar activación de banderas y roadmaps.
6. **Despliegue y rollback:** cambios de esquema aditivos y compatibles hacia atrás; si un contrato no se acepta o falla la verificación real, mantener o volver a poner la bandera en `false` y conservar la intención durable para conciliación. No se eliminan columnas ni datos existentes como parte de este cierre.
7. **Archivo del change:** ejecutar `openspec validate rf19-rf27-int4-msbeca --strict`, archivar y sincronizar solo cuando las tareas aplicables estén completas y las dependencias externas tengan evidencia registrada; si quedan bloqueos, no archivar como completado.
