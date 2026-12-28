# Bitácora de cierre de RF-19 — MS-BEC

El 28 de diciembre de 2026 se registró el cierre en la rama local `feature/rf19-movimientos-presupuesto-ms-beca`. La numeración conserva la referencia al plan conjunto y recoge solo el alcance de RF-19.

## Integración real anterior a las correcciones finales

El job generó un calendario de una cuota de 1000 USD y mantuvo un único calendario tras la segunda ejecución. MS-PRG y MS-PLT respondieron HTTP 200. El recorrido de usuario rechazó 1001 USD con `422 EXCEDE_OFERTA`. La [matriz de evidencia](../../../../docs/contratos/ms-bec/evidencia-rf.md#cierre-rf-19) registra los identificadores, las aceptaciones y el procedimiento.

## Regresión local tras las correcciones

Se aprobaron 213 pruebas de dominio, 221 de aplicación, 8 de arquitectura y 667 de integración de MS-BEC. En total, 1109 aprobadas, ninguna fallida y una omitida del emulador de Firebase. Pasaron la verificación de formato y la validación estricta del cambio de origen. El recorrido real no se repitió tras las correcciones 2.7 a 2.9.

## Alcance documental

El cierre figura en [integrantes](../../../roadmaps/por_integrante.md) y [microservicios](../../../roadmaps/por_microservicio.md). El plan conjunto y sus especificaciones permanecen activos. Este registro no acredita despliegue en producción.
