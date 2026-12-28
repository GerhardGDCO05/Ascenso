## Context

La renovación depende de la evaluación de permanencia del periodo de origen, la ventana oficial y la disponibilidad presupuestaria. La consulta de disponibilidad no reserva fondos.

## Decisions

MS-BEC comprueba la coincidencia entre las consultas de periodo sucesor y ventana. Guarda el plan y el contexto del coordinador antes de reservar. Tras cada acuse guarda la fase para reanudar con las mismas claves. Una transacción confirma la beca anterior RENOVADA, la sucesora ACTIVA con sus propios datos y calendario y los eventos del Outbox.

Al vencer sin excepción aplicable, MS-PRG registra CONCLUSION_BECA al liberar el cupo ocupado. MS-BEC espera ese acuse antes de concluir y publica BECA_FINALIZADA con el identificador de la conclusión. MS-PLT cierra el plazo por beca al recibir la solicitud.

## Risks / Trade-offs

La aceptación funcional no activa las banderas de despliegue. El recorrido empleó autenticación S2S real y usuarios simulados en la API de MS-BEC. La [evidencia](../../../../docs/contratos/ms-bec/evidencia-rf26.md) conserva las incidencias y su resolución.
