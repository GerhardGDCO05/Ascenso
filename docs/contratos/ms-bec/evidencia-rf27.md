# RF-27 · Pausa o aplazamiento de beca

## Aceptación funcional de RF-27

El 28 de diciembre de 2026 el responsable de MS-BEC registró por delegación expresa comunicada en este trabajo la aceptación de MS-PRG, MS-PLT y MS-AUD para los contratos v1 indicados abajo. Base `f46c9b4`, rama `feature/rf27-pausa-aplazamiento-becas`, con los cambios de RF-27. Es una decisión por delegación sobre la versión ensayada en desarrollo. No acredita un despliegue en producción ni una firma independiente.

- **MS-PRG, 6.1–6.3.** Se acepta [política de pausa](../ms-prg/politica-pausa.md) con la extensión aditiva `causa`. Las pruebas de contratos internos pasaron en Application (13) e Integration (8), incluidos calendario ausente e inactivo. Por S2S se obtuvo 200 para el programa activo con máximo 2 y 404 con `CALENDARIO_ACADEMICO_NO_ENCONTRADO` para otro periodo. La política no se replica en MS-BEC.
- **MS-PLT, 6.3–6.4 y 7.1.1–7.3.1.** Se aceptan la verificación de periodo actual y [el plazo por pausaId](../ms-plt/hitos-postulante-becario.md). Para los otros flujos se mantienen las aceptaciones de [reportes](evidencia-rf24.md), [permanencia](evidencia-rf25.md) y [renovación](evidencia-rf26.md).
- **MS-AUD, 6.4 y 7.4.1.** Se acepta la proyección de pausa y el [catálogo aplicable](eventos.md) con montos de pagos confirmados y finalización por conclusión o revocación. Conforme a RN-BEC-04 y el diagrama de desembolsos del DDD V7, FALLIDO y DEVUELTO parten de EN_PROCESO y nunca suman al ejecutado. Se reserva DESEMBOLSO_REVERTIDO hasta que exista una reversión formal de un pago confirmado. No se simuló tal transición ni se habilitó su publicación.

## Recorrido conjunto

Se ejecutó una variante temporal de `CicloBecaCompletoLocalTests` en servidor HTTP de pruebas de MS-BEC con PostgreSQL 17 aislado. La preparación hasta la beca sucesora usó dobles de los puertos externos. Para el tramo de pausa se usaron los clientes HTTP reales de periodo actual, política y movimientos, con token de servicio de Keycloak. Se reservó, confirmó y activó presupuesto en MS-PRG para la sucesora antes de solicitar la pausa. La identidad de usuario y el segundo factor fueron de prueba. La fecha del ciclo académico del servidor de pruebas se controló por reloj. La prueba verifica el identificador y vigencia del periodo, no un cambio de periodo global en tiempo real.

Se solicitó la pausa por API con soporte PDF de prueba, se aprobó y se comprobó la suspensión de la beca y su cuota. Se entregó y evaluó un nuevo reporte por API. Se confirmó la evaluación favorable mediante el handler de aplicación y se reactivó por API. Se verificaron beca ACTIVA, pausa REACTIVADA y cuota PROGRAMADA. Los eventos capturados se reenviaron dos veces por el Outbox real de MassTransit y RabbitMQ a los consumidores de desarrollo. El reenvío se probó por separado de la transacción original del servidor de pruebas.

| Registro de la corrida final | Resultado verificado |
| --- | --- |
| Beca `01a2bd97-bf4f-7724-980b-6f8bd4d909a5` | MS-PRG registró una SUSPENSION_BECA y una REANUDACION_BECA de 1.600 USD cada una. |
| Pausa `01a2bd97-e558-7bd0-b7fe-4f5450ae1b65` | MS-AUD guardó una SOLICITADA, una APROBADA_ACTIVA y una REACTIVADA. El motivo médico de prueba no apareció en esas filas. |
| Suspensión `01a2bd97-e604-7e29-860a-ab09303009e5` | Sin plazo propio. MS-PLT guardó un único plazo por la pausa con fecha 2027-01-31, cumplido y con usuario distinto del postulante. |
| Alta `01a2bd97-e604-7274-a5f0-05b099f639c5` y cierre `01a2bd98-1e1b-7d2f-82a6-d580fdef1dac` | Una fila de Inbox por tipo y beca. Ningún mensaje pendiente en colas de error o descartados. |
| Hecho `01a2bd97-ba63-7443-b8ab-80ba96ef22c8` | Una fila DESEMBOLSO_CONFIRMADO de 100 USD en MS-AUD tras reentrega. La ejecución del pago usó el doble local de OTP. |

La primera copia de Plataforma carecía de la migración de revisión de suspensión y PostgreSQL rechazó el plazo (23514). Se aplicó `20261228061213_AgregarRevisionSuspension` en la copia y se repitió con otra beca. Se observaron conflictos de unicidad 23505 al solapar reentregas. No se duplicaron filas persistidas. El correo de prueba se verificó por separado en `RevisionSuspensionRabbitMqTests` con PostgreSQL, RabbitMQ, Mailpit, reloj controlado y resolvedor de identidad de prueba. Se obtuvo un correo por la pausa, adicional al de suspensión directa, sin duplicar al repetir el barrido ni después del cierre. También se probó cierre previo a la apertura.

## Reproducción local

Desde la raíz, con Docker y el SDK del repositorio disponibles, ejecutar

```bash
dotnet test Apps/services/ms-prg/Ascenso.Programas.sln -c Release --filter FullyQualifiedName~ContratosInternos
dotnet test Apps/services/ms-plt/tests/Ascenso.Plataforma.IntegrationTests -c Release --filter FullyQualifiedName~RevisionSuspensionRabbitMqTests
dotnet test Apps/services/ms-becas/Ascenso.Becas.sln -c Release --filter 'FullyQualifiedName~Pausa|FullyQualifiedName~CicloBecaCompletoLocalTests'
```

El ciclo local conserva una sola cadena desde otorgamiento. WireMock devuelve 503 en la aprobación y en la reactivación. Antes de reintentar, se verifica la intención durable y el estado anterior en PostgreSQL. Tras el acuse se compara la clave y el cuerpo, se comprueba la eliminación de la intención y se verifica la cuota. Las pruebas de aplicación cubren el máximo, cero, ausencia de política, periodo distinto y rechazo sin evidencia académica. `PlazosLocalesTests` verifica que el sobre no publica motivo, documento, correo ni identidad personal.

## Validación de OpenSpec

El 28 de diciembre de 2026 se verificaron `openspec validate rf19-rf27-int4-msbeca --strict`, `openspec status --change rf19-rf27-int4-msbeca --json` y `openspec list --json`. Los contratos aditivos de MS-PLT y MS-PRG se incluyen como especificaciones del cambio. El bootstrap previo permanece archivado. La sincronización y el archivado del cambio completo son posteriores a la validación y a las aceptaciones.
