# Bitácora de RF-24

28 de diciembre de 2026. Rama `feature/rf24-reportes-academicos-periodicos`, base `79755e2` de develop.

## Primera corrida

- MS-BEC aceptó entregas del titular y del enlace con Keycloak aislado para este último. La repetición devolvió el mismo reporte. El envío con otra clave recibió 409.
- MS-PRG confirmó convenio y calendario. MS-PLT envió la alerta tardía al coordinador. El acuse del titular falló con `DESTINATARIO_SIN_CORREO`.
- Se corrigió el promedio ausente en el hecho institucional y se verificó una fila en MS-AUD después de la reentrega.
- Pasaron 1.177 pruebas de MS-BEC. Se omitió la del emulador de Firebase. Pasaron formato, TypeScript y ESLint de los archivos modificados. El recorrido se ejecutó por API.

## Corrección y verificación del 28 de diciembre de 2026

Sobre `5fc66d0` se corrigió la resolución de identidad en MS-PLT. El recorrido por API y navegador dejó cinco acuses, una alerta tardía y cuatro plazos cumplidos. Se envió un recordatorio preventivo y se verificó que no se repitiera después de entregar. La reentrega de eventos conservó los conteos. Pasaron 764 pruebas de MS-PLT y 1.177 de MS-BEC, con una omitida del emulador de Firebase.

En el realm compartido local se verificaron los dos clientes con PKCE. La consulta de destino devolvió 403 sin universidad o con una diferente y 200 con el vínculo válido. Tras alinear el emisor S2S, vínculo y calendario respondieron 200. La entrega y su repetición devolvieron 201, otra clave recibió 409 y se confirmó una sola fila.

## Cierre

Se registró la [aceptación funcional autorizada por el equipo](../../../../docs/contratos/ms-bec/evidencia-rf24.md#aceptación-funcional-de-rf-24) y se marcaron las 13 subtareas y ambos roadmaps. La evaluación de permanencia sigue en RF-25. El despliegue productivo queda fuera de este registro.
