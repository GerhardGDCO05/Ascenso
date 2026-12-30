## Context

RF-15, RF-16, RF-19, RF-22, RF-23, RF-24 a RF-27 y DEC-03/04. MS-PRG es autoridad de fondos. MS-BEC coordina intenciones y transiciones. El plazo y las condiciones de una oferta no garantizan la renovación.

## Goals / Non-Goals

Conservar pagos previos y un único cupo durante la continuidad, liberar el remanente una vez y mantener la trazabilidad de los documentos. No cambiar el ranking, las credenciales, los roles, los OTP ni los datos históricos.

## Decisions

La reserva inicial nueva cubre el periodo. La duración sigue en la oferta. El importe nullable distingue las ofertas anteriores. En renovación, cupos representa el incremento neto, cero para una sustitución vinculada y validada. No se libera y se vuelve a ocupar el cupo en dos peticiones. Las liberaciones por oferta rechazada y las revocaciones definitivas conservan sus distintas causas. Se mantiene conciliación por clave y se exige la identidad de la reserva para revocar una oferta pendiente.

## Risks / Trade-offs

Validar MS-PRG antes de desplegar el consumidor. Rechazar acuses incompatibles. Los casos históricos con dos cupos ya activados necesitan conciliación individual verificable. No deducir su corrección a partir del saldo agregado ni actualizar en masa. Las migraciones son aditivas y los informes históricos conservan valores desconocidos.
