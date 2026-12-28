## Context

La universidad del formulario debe corresponder a la adjudicación. La fecha límite procede del calendario de MS-PRG.

## Decisions

- Guardar la universidad de origen y preservarla en renovaciones. Denegar la entrega universitaria en registros históricos sin origen acreditado.
- Comprobar el vínculo al resolver el código y al registrar el PDF. Limitar la consulta a los identificadores necesarios.
- Bloquear la beca durante el registro. Repetir una petición idéntica devuelve el mismo reporte. Una segunda entrega con clave distinta recibe 409.
- Separar el promedio institucional de las notificaciones. El hecho de MS-AUD conserva el identificador del evento de entrega.
- Emitir `universidad_id` como atributo único administrado en Keycloak para `ascenso-web` y `ms-bec`. Comprobar el vínculo en el servidor.
- Resolver al titular en MS-PLT mediante Keycloak. Para eventos históricos, usar destinatarios válidos del plazo cerrado. Evitar el envío a un identificador de postulante sin verificar.
- Cerrar por beca y periodo y deduplicar por evento. Al cumplir el plazo cesan los recordatorios.

## Risks / Trade-offs

La autoridad del token S2S debe coincidir con la configurada en MS-PRG. La aceptación cubre el realm compartido local y los ensayos aislados. Las compuertas permanecen deshabilitadas por defecto. Cada entorno debe asignar la universidad verificada al enlace y aplicar los mappers antes de habilitar la integración.
