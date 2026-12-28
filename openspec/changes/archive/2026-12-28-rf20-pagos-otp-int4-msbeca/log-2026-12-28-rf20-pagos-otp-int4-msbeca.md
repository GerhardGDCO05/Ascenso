# Bitácora de cierre de RF-20 — MS-BEC

28 de diciembre de 2026. Rama `feature/rf20-confirmacion-pagos-otp-ms-beca`, base `d355182` con cambios locales. Se conserva la numeración del plan conjunto.

## Recorrido con servicios reales

La [evidencia de 2.12](../../../../docs/contratos/ms-bec/evidencia-rf.md#destino-rf20) registra la aprobación de MS-PRG y la prueba local con Keycloak, MS-BEC, MS-PRG, MS-PLT y PostgreSQL aislado. Para BECA-E2E-RF20 se verificó el destino oficial cifrado frente a un valor distinto de la solicitud. El OTP vencido produjo 403 sin pago. Tras solicitar otro, la confirmación y su repetición devolvieron 200. Se verificaron un pago de 1.000 USD, un movimiento y ningún pendiente de conciliación. No hubo transferencia bancaria real.

## Corrección posterior y pruebas

El formulario enviaba la cuenta vacía y la API la rechazaba con 400. Se eliminó esa exigencia y se actualizó OpenAPI. Las pruebas HTTP con PostgreSQL y proveedores simulados cubrieron el campo vacío, nulo, omitido y ajeno. El recorrido real anterior utilizó una página temporal y no se repitió desde el formulario ordinario tras la corrección.

MS-BEC aprobó 213 pruebas de dominio, 221 de aplicación, 8 de arquitectura y 693 de integración. Se omitió una de Firebase. Pasó la verificación de formato. En el recorrido previo pasaron 343 pruebas de MS-PRG y 58 de OTP de MS-PLT.

## Alcance

El cierre consta en los roadmaps [por integrante](../../../roadmaps/por_integrante.md) y [por microservicio](../../../roadmaps/por_microservicio.md). Se mantienen las banderas desactivadas por defecto. La prueba con clave efímera no certifica la custodia de claves de producción.
