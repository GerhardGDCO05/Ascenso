# Proposal

## Why

`MS-BEC` cuenta con implementación local y pruebas para buena parte de RF-19 a RF-27, pero el bootstrap archivado dejó 30 tareas pendientes que impiden declarar cerrados esos requisitos y sus contribuciones a RF-18, RF-28, RF-29 y RF-30. Las brechas principales son la aceptación y verificación real de contratos con `MS-PRG`, `MS-PLT`, `MS-POS` y `MS-AUD`, la conciliación idempotente de movimientos presupuestarios y consumos OTP, las fechas y planes oficiales, el vínculo universidad-beca, los eventos de auditoría incompletos y la ausencia de una verificación E2E entre servicios reales.

Este cambio cierra esas brechas sin reabrir el bootstrap archivado, sin implementar código en esta fase de planificación y sin asumir responsabilidades de otros microservicios.

## What Changes

- Cerrar las 30 tareas pendientes del bootstrap archivado correspondientes a `13.17`, `14.2`, `14.3`, `16.10`, `16.11`, `16.13`, `16.14`, `17.6`, `17.7`, `17.9`, `18.5`–`18.11`, `19.2`–`19.6`, `19.8`, `20.4`, `21.4`, `21.6`, `22.1`, `22.2`, `22.5` y `22.6`, manteniendo trazabilidad con cada tarea de origen.
- **Identidad y contratos:** alinear y documentar claims de Keycloak/RBAC con `MS-PLT` e identidad, y documentar/validar con `MS-POS` y `MS-PRG` los contratos de adjudicabilidad y reservas. Ninguna bandera de contrato se activa sin aceptación y verificación externa.
- **Desembolsos y pagos (`RF-19`, `RF-20`, aporte a `RF-23`):** cerrar el movimiento contable idempotente de confirmación, el recibo conciliable de consumo OTP, el contraste del plan oficial de desembolsos con el periodo de `MS-PLT`, la API administrativa y códigos de enumeración, y la prueba E2E con `MS-PRG`/`MS-PLT`.
- **Suspensión, reanudación y revocación (`RF-21`, `RF-22`):** integrar los movimientos de saldo/cupo con `MS-PRG`, publicar `BecaRevocadaDefinitivamente`, cerrar las rutas administrativas con OTP y verificar la liberación de cupo y la concurrencia con confirmación de pagos.
- **Seguimiento académico (`RF-24`, `RF-25`):** cerrar comandos, consultas, autorización del becario y del `ENLACE_UNIVERSIDAD`, calendario oficial y snapshot de permanencia, entrega tardía, consecuencias y eventos completos con `MS-PLT`/`MS-AUD`.
- **Renovación y conclusión (`RF-26`):** cerrar elegibilidad, evaluación, reserva de renovación, creación de la beca sucesora, conclusión por vencimiento, liberación del cupo ocupado y publicación de eventos con `MS-PRG`/`MS-PLT`.
- **Pausa y aplazamiento (`RF-27`):** resolver la política oficial de duración máxima con `MS-PRG`, aplicar la reactivación académica y coordinar los movimientos financieros reutilizando el ciclo de suspensión/reanudación.
- **Plazos, auditoría y notificaciones (`RF-18`, `RF-28`, `RF-29`, `RF-30`):** publicar y cerrar plazos vigilados de forma idempotente, acordar el destinatario con `MS-PLT`, completar `DecisionAuditable`/`HechoReportable` hacia `MS-AUD` y verificar la ausencia de duplicados en consumidores reales.
- **Cierre integral:** ejecutar la suite completa, la cobertura mínima, la matriz de evidencia por RF, la actualización de roadmaps solo con evidencia y la validación `openspec validate --strict`.

**Dependencias externas explícitas:** `MS-PRG` es propietario de programas, presupuestos, cupos, calendarios académicos, planes de desembolso, política de pausa y movimientos presupuestarios; `MS-PLT` de identidad/RBAC, periodos institucionales, OTP transaccional, plazos y notificaciones; `MS-POS` de adjudicabilidad/otorgamiento y del vínculo de postulación; `MS-AUD` del consumo, proyección y auditoría de eventos. Este cambio solo planifica e implementa el lado `MS-BEC` y las verificaciones conjuntas necesarias; las correcciones o contratos de los demás servicios son dependencias a acordar, no trabajo de este repositorio de `MS-BEC`.

## Capabilities

### New Capabilities

- `ms-beca/seguimiento-academico`: registro, autorización y evaluación de reportes académicos, permanencia, consecuencias y eventos de seguimiento de RF-24/RF-25.
- `ms-beca/renovacion-conclusion`: elegibilidad, solicitud, evaluación, reserva, beca sucesora, conclusión por vencimiento y eventos de RF-26.
- `ms-beca/pausa-aplazamiento`: política oficial de duración, solicitud/evaluación y reactivación académica de RF-27.
- `ms-beca/plazos-notificaciones`: publicación y cierre idempotente de plazos vigilados e hitos de comunicación aportados a RF-29/RF-30.

### Modified Capabilities

- `ms-beca/desembolsos-pagos`: movimientos contables idempotentes, recibo OTP conciliable, calendario oficial contrastado, API administrativa, movimientos de suspensión/reanudación/revocación y cierre de sus contratos.
- `ms-beca/historial-integracion-auditoria`: cobertura completa de `DecisionAuditable` y `HechoReportable`, proyección sin errores y deduplicación en `MS-AUD`.
- `ms-beca/otorgamiento-integraciones`: documentación y validación formal de los contratos de adjudicabilidad y reservas con `MS-POS`/`MS-PRG`.
- `ms-beca/fundacion-servicio`: contrato de claims/RBAC con `MS-PLT`/identidad y compuertas de configuración para contratos externos no aceptados.

## Impact

- **Código y pruebas de `MS-BEC`:** únicamente `Apps/services/ms-becas/` y su documentación en `docs/contratos/ms-bec/`; se reutilizan los agregados, puertos, clientes HTTP, Outbox, Hangfire, migraciones y pruebas existentes. Esta fase no modifica código.
- **APIs y eventos de `MS-BEC`:** se completan rutas administrativas de desembolsos y ciclo de vida, consultas/eventos de seguimiento, renovación, pausa y plazos; los campos aditivos de eventos académicos se acuerdan con `MS-PLT`/`MS-AUD`.
- **Configuración:** todas las banderas de contrato externo (`Clientes:Programas:*ContratoConfirmado` y `Clientes:Plataforma:PeriodoPorIdContratoConfirmado`) permanecen en `false` por defecto y no se activan hasta la aceptación verificada. Las integraciones sin bandera actual (`política de pausa`, `OTP`) deben quedar con fallo cerrado equivalente mientras falte aceptación.
- **Dependencias externas:** contratos y verificaciones conjuntas con `MS-PRG`, `MS-PLT`, `MS-POS` y `MS-AUD`; el alcance original de planificación excluía cambios en esos servicios. Para RF-27 se autorizó expresamente añadir la causa de indisponibilidad en `ms-prg/programas` y el consumidor de plazos en `ms-plt/hitos-postulante`, con sus pruebas y contratos. No se modifica MS-POS ni MS-AUD.
- **OpenSpec:** el change archivado `2026-12-24-tech-bootstrap-int4-msbeca` permanece intacto en `openspec/changes/archive/`; los roadmaps solo cambian cuando exista evidencia y aceptación verificable.
