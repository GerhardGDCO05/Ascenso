## Why

El postulante y el becario no reciben hoy ningún aviso automático de los hitos de su proceso (postulación recibida, documentos observados, resultado de elegibilidad, oferta, activación, desembolsos, suspensión, renovación) ni recordatorios antes de que venzan sus plazos. Se enteran tarde, pierden subsanaciones o aceptaciones de oferta y la coordinación termina avisando a mano. `RF-29` (HU-29A) y `RF-30` (HU-30A), a cargo del Integrante 5, cierran esa brecha en `MS-PLT` (BC-08 Comunicaciones) reutilizando la infraestructura de notificaciones, plazos vigilados y recordatorios creada para `RF-31`.

## What Changes

- **RF-29 — Notificación de hitos:** `MS-PLT` consume los eventos de `MS-POS` (`PostulacionRecibida`, `DocumentoPostulacionRechazado`, `DocumentoPostulacionSubsanado`, `SubsanacionDocumentalReabierta`, `PostulacionElegibleParaEvaluacion`, `PostulacionDictaminadaNoElegible`) y de `MS-BEC` (`HechoHistorialBecario`, `OfertaBecaEmitida`, `DesembolsoConfirmadoConOTP`, `DesembolsoFallido`, `RenovacionBecaSolicitada`) y genera una `Notificacion` por correo y bandeja interna con título, mensaje, **acción esperada** y enlace a la sección correspondiente del portal.
- **Destinatario real:** el `PostulanteId` se traduce al usuario de Keycloak (atributo `postulante_id`) para que la notificación aparezca en la bandeja del usuario autenticado. Una proyección local `ExpedienteDestinatario` recuerda el titular de cada postulación y beca para los eventos que solo traen `BecaId` o `PostulacionId`.
- **RF-30 — Plazos vigilados del postulante y becario:** se abren `PlazoVigilado` de tipo `SUBSANACION_DOCUMENTAL`, `ACEPTACION_OFERTA`, `ENTREGA_REPORTE_ACADEMICO` (fecha del calendario académico de `MS-PRG`) y `SOLICITUD_RENOVACION` (fin de la ventana de renovación de `MS-PRG`), y se cierran cuando el hecho se cumple (documento subsanado, oferta respondida, reporte entregado, renovación solicitada, beca revocada o concluida).
- **Recordatorios configurables:** el job `EnviarRecordatoriosPreventivosJob` también barre estos plazos y envía recordatorios idempotentes a 7 y 2 días por defecto; la coordinación configura días y activación por programa y tipo de plazo en `api/v1/programas/{id}/configuracion-recordatorios/{tipoPlazo}` (2FA).
- **MS-POS (cambio de configuración):** nombres de exchange explícitos `Ascenso.Postulaciones:<Evento>` para los seis eventos, sin cambiar los mensajes.
- **Frontend:** la pantalla `/administracion/recordatorios` permite elegir el tipo de plazo; la bandeja `/notificaciones` muestra los nuevos hitos con su etiqueta.
- Fuera de alcance: plantillas editables de notificación, envíos masivos y canales distintos de correo y bandeja interna.

## Capabilities

### New Capabilities

- `ms-plt/hitos-postulante`: notificación de hitos del postulante y becario, plazos vigilados de su proceso y recordatorios configurables por programa.

### Modified Capabilities

<!-- Ninguna: `comunicacion-comite` sigue igual; solo se generaliza internamente el caso de uso de configuración para aceptar el tipo de plazo. -->

## Impact

- **Código:** `Apps/services/ms-plt/` (Domain, Application, Infrastructure, Api y pruebas), `Apps/services/ms-postulaciones/Ascenso.Postulaciones.Infrastructure/DependencyInjection.cs` y `frontend/`.
- **Base de datos:** nueva tabla `plataforma.expedientes_destinatario` y ampliación de `ck_plazos_vigilados_tipo_plazo` (migración `AgregarHitosYPlazosBecario`).
- **Mensajería:** colas nuevas `ms-plt.hitos-postulacion` y `ms-plt.hitos-becario` con reintentos exponenciales.
- **Dependencias externas:** Keycloak Admin (ya configurado en `MS-PLT`) y endpoints internos de `MS-PRG` (`calendario-academico`, `siguiente`). Si están apagados, las notificaciones se crean igual y los plazos sin fecha no se registran.
- **Seguridad:** sin permisos nuevos; la configuración reutiliza `mensajeria:atender_postulaciones` y el segundo factor. Los mensajes no incluyen montos ni datos personales.
