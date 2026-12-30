# RF-26 · Renovación y conclusión

> Alcance histórico. La aceptación del 28 de diciembre cubre la versión entonces probada. Para el cambio posterior de reserva incremental, continuidad del cupo y cierre con saldo, consultar el [ciclo financiero](ciclo-financiero.md).

## Alcance del 28 de diciembre de 2026

Base `f980b3d`, rama `feature/rf26-renovacion-becas`. Se usaron copias aisladas de PostgreSQL 17, RabbitMQ, Mailpit y servicios de Programas, Plataforma y Auditoría del proyecto. El token de servicio de MS-BEC se obtuvo en Keycloak. MS-BEC ejecutó sus rutas en el servidor de pruebas de .NET con identidad de usuario y segundo factor simulados. No se realizó un inicio de sesión humano por PKCE para RF-26.

La prueba conjunta fue temporal. Para repetirla, partir de `RenovacionExtremoAExtremoTests` y sustituir los dobles de calendario, disponibilidad, plan, reservas, liberación y periodos por los adaptadores HTTP de producción contra esas copias con S2S. En un despliegue de pruebas equivalen a las opciones de `Clientes:Programas` para plan, ventana, siguiente, presupuesto y liberación de cupo ocupado, más `Clientes:Plataforma:PeriodoPorIdContratoConfirmado`. Permanecen deshabilitadas por defecto. No reutilizar los identificadores de esta ejecución como credenciales o datos de producción.

## Recorrido

1. Preparar una beca activa de dos periodos con evaluación académica favorable confirmada, importe anterior de 1.500 USD y un programa con presupuesto y cupos. Vincular el calendario de origen 2026-1 al siguiente 2027-1. Configurar cobertura total, costo vigente de 1.600 USD y una cuota de 1.600 USD para enero de 2027.
2. MS-PLT respondió 200 para el periodo actual y para el sucesor por ID, `PROGRAMADO` y `esActual=false`. MS-PRG respondió 200 en `siguiente`, `renovacion`, `disponibilidad-renovacion` y `plan-renovacion`. Las fechas de ambos contratos de ventana coincidieron.
3. Como titular, solicitar el periodo destino mediante `POST /api/v1/becas/{becaId}/renovaciones` (201). Como coordinador del programa, aprobar en `POST /api/v1/renovaciones/{solicitudId}/evaluacion` (200). Verificar en PostgreSQL una sola sucesora activa con cadena común, nombre, acumulación, arancel y calendario nuevos, monto anterior intacto y sin intención pendiente. Saliente `01a2bd75-127b-7267-a2f5-fc56ad2c64d8`, sucesora `01a2bd75-5350-7e9f-a52d-f82655bf72f4`.
4. En pruebas independientes de la API interna de MS-PRG, repetir cada POST con su clave original. La reserva devolvió 201 y 200 con igual cuerpo. Liberar la reserva pendiente `01a2bd6d-0501-7d19-9aad-bd9a939fe1f7` dos veces produjo un movimiento. Confirmar y activar la reserva `01a2bd6d-0573-76be-8d5b-b56da56d26ab` dos veces devolvió 200 y acuses idénticos por fase. La liberación de cupo ocupado repetida devolvió el mismo `liberacionId` (`01a2bd6d-05fa-788f-9d81-8f0dbb17e8d0`). El fallo entre el acuse y el guardado se simula en las pruebas PostgreSQL de MS-BEC.
5. Con ventana vencida el 27 de diciembre y sin excepción tardía, ejecutar dos veces `ConcluirBecaJob` para la beca de prueba `01a2bd76-975d-7d1d-bdc0-7b29d1151166`. Se obtuvo una conclusión, un movimiento `CONCLUSION_BECA` en MS-PRG y un hecho `BECA_FINALIZADA` en MS-AUD (`01a2bd76-c484-78e2-82fa-8c4b3ea50bb6`). La operación de MS-PRG reduce un cupo y registra monto cero. No acredita liquidación de saldos pendientes.

## Plazos y reentrega

Se tomaron los eventos capturados por el servidor de pruebas y se publicaron dos veces por el Outbox real de MS-BEC con el mismo eventId. La prueba permanente `RenovacionPublicaLosCuatroContratosConIdentidadesSinDatosPersonales` verifica además la entrega de los cuatro contratos por RabbitMQ. Los mensajes de auditoría tienen su propio contrato.

- MS-PLT abrió un plazo de solicitud con fin el 30 de diciembre para un usuario distinto del identificador de postulante. A dos días del vencimiento, dos barridos de `EnviarRecordatoriosPlazosBecarioCommandHandler` produjeron un envío y una omisión por idempotencia. Mailpit recibió un correo. Tras solicitar, el plazo quedó cumplido y dos barridos adicionales produjeron cero envíos. Se observó una notificación por cada hito de activación, recordatorio y renovación de la beca original.
- MS-AUD registró una activación inicial, una transición a RENOVADA, una activación de la sucesora y una decisión RENOVACION del coordinador. La decisión compartió `01a2bd75-5379-7b30-ab53-792d60cd72f5` con el historial de renovación.
- Las reentregas concurrentes produjeron conflictos de unicidad 23505 en los registros de MS-PLT y MS-AUD. No hubo duplicados persistidos. La primera copia de MS-AUD carecía de la migración de RF-23. Tras aplicar `ReporteFinancieroPrograma` y reprocesar los dos mensajes financieros se verificaron sus eventId en `audit.corte_financiero`. El recorrido posterior terminó sin mensajes pendientes en colas de error.

## Aceptación funcional de RF-26

**Dictamen del 28 de diciembre de 2026 — APROBADO para RF-26.** El responsable
de MS-BEC registra la decisión por delegación expresa de los equipos de
MS-PRG y MS-PLT, según la autorización comunicada en este trabajo.
Se revisaron los contratos internos HTTP v1 y los eventos v1 de la base
`f980b3d3da93a55b9512b136c4d0af82733c6148` con los cambios locales de RF-26
descritos en esta acta. Aplican el [PRD](../../Enunciado/PRD%20Desarrollo.md),
BC-07 y RN-BEC-05 del [DDD V7](../../Explicacion_del_DDD_V7.md) y la
[especificación de renovación](../../../openspec/specs/ms-beca/renovacion-conclusion/spec.md).

### MS-PRG — aprobado

Se aceptan las [rutas y acuses](acuerdos-pendientes.md#ms-prg-renovación-y-liberación-del-cupo-ocupado)
y el [ciclo de reserva](renovacion.md) verificados en los pasos 1 a 5.
El sucesor debe corresponder al origen y ambas consultas deben coincidir
en ventana, actividad y excepción tardía. Consultar disponibilidad no reserva
fondos. El plan fija nombre, acumulación, costo vigente en USD, cobertura,
permanencia, firma y cuotas del destino. El importe debe coincidir con la
solicitud, el plan y la reserva de un cupo. La aprobación es explícita y exige
activación de la reserva antes de crear la sucesora. Se aceptan los reintentos
por fase con la misma clave y contenido. Al vencer sin solicitud ni excepción,
el acuse de liberación del cupo ocupado incluye el movimiento de conclusión.
No se autoriza un segundo descuento ni se presume liquidación de saldos.

### MS-PLT — aprobado

Se ratifica para RF-26 el [contrato de periodos](../ms-plt/periodos-academicos.md)
aceptado en 2.4. El origen coincide con el periodo vigente y el destino
se consulta por ID aunque todavía no sea actual. Se acepta que el historial
de activación abra el plazo `SOLICITUD_RENOVACION` por beca con la fecha
oficial de MS-PRG y que `RenovacionBecaSolicitada` lo cierre por `becaId`.
La identidad del destinatario se resuelve separadamente del postulante.
La sección de plazos documenta la entrega a dos días del vencimiento,
la deduplicación y el cese de recordatorios tras la solicitud.

La decisión cubre la integración funcional de RF-26 en el entorno descrito.
Conserva las incidencias y límites de prueba registrados arriba. No certifica
el inicio de sesión interactivo, el despliegue productivo ni los flujos de pausa.
Activar las banderas requiere un cambio explícito independiente.

## Verificación local

La ejecución completa de Release registró 215 pruebas de dominio, 224 de aplicación, 8 de arquitectura y 753 de integración aprobadas. Se omitió la prueba opcional del emulador Firebase. Tras añadir el caso de cambio de sucesor durante el vencimiento se repitió la selección de renovación, conclusión y ciclo local con 87 pruebas aprobadas (11 de dominio, 19 de aplicación y 57 de integración). Formato y validación estricta de OpenSpec correctos.

Desde `Apps/services/ms-becas`, con Docker disponible, ejecutar `dotnet test Ascenso.Becas.sln -c Release` y `dotnet format Ascenso.Becas.sln --no-restore --verify-no-changes`. La suite permanente utiliza dobles de los proveedores HTTP. El recorrido entre servicios descrito arriba es independiente.
