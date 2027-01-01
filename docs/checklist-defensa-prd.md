# Checklist Maestro de Defensa y Pruebas Manuales — PRD Ascenso (`RF-01` a `RF-40`)

> **Fuente de verdad:** `docs/Enunciado/PRD Desarrollo.md` cruzado con `openspec/roadmaps/por_integrante.md`, `openspec/roadmaps/por_microservicio.md`, `openspec/specs/`, `frontend/src/app/` y `Apps/services/`.
> **Corte general:** 2026-12-23. Revisión de RF-19 a RF-26 el 2026-12-31.
> **Nota transversal de seguridad (PRD):** Los 6 roles internos (`DIRECCION`, `COORDINADOR_PROGRAMA`, `MIEMBRO_COMITE`, `ADMIN_FINANCIERO`, `AUDITOR_INTERNO`, `AUDITOR_EXTERNO`) exigen **2FA (TOTP en Keycloak, marca `EXIGE_2FA`)**. Los roles externos (`POSTULANTE`, `BECARIO`, `ENLACE_UNIVERSIDAD`) no exigen 2FA. Las operaciones financieras/legales críticas (`RF-20`, `RF-22` y cambios de datos de pago) exigen **OTP transaccional**.

---

## A. Resumen ejecutivo por responsable

> Los totales suman las filas por integrante. Para el integrante 4, los checks indican implementación respaldada por las evidencias de [RF-19 a RF-22](contratos/ms-bec/evidencia-rf.md), [RF-23](contratos/ms-aud/evidencia-rf23.md), [RF-24](contratos/ms-bec/evidencia-rf24.md), [RF-25](contratos/ms-bec/evidencia-rf25.md) y [RF-26](contratos/ms-bec/evidencia-rf26.md). Las demás filas conservan su corte anterior.

| Integrante | Módulo asignado | RFs asignados | Completados | Pendientes / Parciales | Cobertura UI vs. Solo API |
| :--- | :--- | :--- | :---: | :---: | :--- |
| **Integrante 1** | Admisión, Registro, Convocatorias y Plataforma base (`MS-POS`, `MS-PRG`, `MS-PLT`) | `RF-01`, `RF-02`, `RF-03`, `RF-04`, `RF-05`, `RF-32`, `RF-37`, `RF-38` (8) | **8** | **0** | 3 con UI completa (`RF-32`, `RF-37`, `RF-38`), 2 mixtos UI/Solo API (`RF-02`, `RF-03`), 3 Solo API (`RF-01`, `RF-04`, `RF-05`) |
| **Integrante 2** | Evaluación, Comités, Selección de Mérito e Indicadores (`MS-POS`, `MS-PLT`, `MS-AUD`) | `RF-06`, `RF-07`, `RF-08`, `RF-09`, `RF-10`, `RF-31`, `RF-39`, `RF-40` (8) | **8** | **0** | **8 con UI** (`/comites`, `/rubricas`, `/evaluaciones`, `/ranking`, `/notificaciones` + `/administracion/recordatorios`, `/conflictos-interes`, `/indicadores`) |
| **Integrante 3** | Programas, Fondos, Donantes, Convenios y Otorgamiento (`MS-PRG`, `MS-BEC`, `MS-AUD`) | `RF-11`, `RF-12`, `RF-13`, `RF-14`, `RF-15`, `RF-16`, `RF-17`, `RF-18` (8) | **8** | **0** | **8 con UI** (`/programas`, `/presupuesto`, `/donantes`, `/universidades`, `/becas/otorgamiento`, `/becas/ofertas`, `/becas/otorgadas`, `/becas/historial`) |
| **Integrante 4** | Desembolsos, Pagos y Seguimiento Académico (`MS-BEC`, `MS-PRG`, `MS-AUD`) | `RF-19`, `RF-20`, `RF-21`, `RF-22`, `RF-23`, `RF-24`, `RF-25`, `RF-26` (8) | **8** | **0** | 8 con UI en `/becas/*`, `/mis-becas` y `/presupuesto` (Reporte financiero) |
| **Integrante 5** | Pausas, Auditoría, Reportería y Comunicaciones (`MS-BEC`, `MS-AUD`, `MS-PLT`) | `RF-27`, `RF-28`, `RF-29`, `RF-30`, `RF-33`, `RF-34`, `RF-35`, `RF-36` (8) | **8** | **0** | 8 con UI (`RF-27` en `/becas/pausas`, `RF-28` en `/becas/historial`, `RF-29` en `/notificaciones`, `RF-30` en `/administracion/recordatorios`, `RF-33` en `/auditoria/impacto-donantes` + `/mis-becas/consentimientos`, `RF-34` en `/becas/reportes` pestaña institucional, `RF-35` en `/auditoria`, `RF-36` en `/auditoria/externa`) |
| **TOTAL** | **5 microservicios + Portal Next.js** | **40 RFs (`RF-01` a `RF-40`)** | **40** | **0** | **37 con UI** (incluye 2 mixtos) · **3 Solo API** |

---

## B. Checklist maestro ordenado de `RF-01` a `RF-40`

### RF-01: Registro de postulantes · **Responsable:** Integrante 1 · **Microservicio(s):** `MS-POS` (consulta `MS-PRG`, `MS-PLT`) · **Estado en roadmap:** `Implementado`

- [ ] **HU 1.1: Registro de datos personales y académicos base**
  - **Responsable:** Integrante 1
  - **Dónde probar:** Solo API (probar vía Swagger/curl/Postman) — `POST /api/v1/postulantes` y `GET /api/v1/postulantes/mio` (`MS-POS`)
  - **Rol / Precondición:** `POSTULANTE` (sin 2FA). Requiere `UniversidadAliada` con convenio vigente en `MS-PRG` y `PeriodoAcademico` activo en `MS-PLT`.
  - **Qué verificar (criterio de paso):** `201 Created` con perfil creado en estado incompleto; `GET /api/v1/postulantes/mio` retorna datos personales/académicos; intento duplicado de cédula/cuenta retorna `409 Conflict`.

- [ ] **HU 1.2: Registro del perfil socioeconómico y grupo familiar**
  - **Responsable:** Integrante 1
  - **Dónde probar:** Solo API (probar vía Swagger/curl/Postman) — `PUT /api/v1/postulantes/mio/socioeconomico` (`MS-POS`)
  - **Rol / Precondición:** `POSTULANTE` con perfil base registrado en HU 1.1.
  - **Qué verificar (criterio de paso):** `200 OK`, calcula automáticamente total de integrantes e ingreso familiar mensual y transiciona el perfil a `COMPLETO` manteniendo confidencialidad socioeconómica.

---

### RF-02: Publicación de convocatorias · **Responsable:** Integrante 1 · **Microservicio(s):** `MS-PRG`, `MS-POS` · **Estado en roadmap:** `Implementado`

- [ ] **HU 2.1: Creación, configuración y publicación de convocatorias**
  - **Responsable:** Integrante 1
  - **Dónde probar:** UI `/convocatorias` · API `POST /api/v1/convocatorias`, `PUT /api/v1/convocatorias/{convocatoriaId}`, `POST /api/v1/convocatorias/{convocatoriaId}/publicar` (`MS-PRG`)
  - **Rol / Precondición:** `COORDINADOR_PROGRAMA` o `DIRECCION` (2FA + permisos `convocatorias:crear|editar|publicar`). Requiere programa `CONFIGURADO` en `MS-PRG`, periodo válido en `MS-PLT` y al menos un documento requerido (`HU 3.1`) antes de publicar.
  - **Qué verificar (criterio de paso):** Convocatoria creada en `BORRADOR`, pasa a `PUBLICADA` al publicarla (visible en `/convocatorias` y expuesta en `GET /api/v1/convocatorias/abiertas` de `MS-POS`); rechaza edición posterior a publicación.

- [ ] **HU 2.2: Visualización de convocatorias vigentes e inicio/retomado de borrador de postulación**
  - **Responsable:** Integrante 1
  - **Dónde probar:** Solo API (probar vía Swagger/curl/Postman) — `GET /api/v1/convocatorias/abiertas`, `GET /api/v1/convocatorias/{convocatoriaId}`, `POST /api/v1/borradores-postulacion`, `GET /api/v1/borradores-postulacion/mios` (`MS-POS`)
  - **Rol / Precondición:** `POSTULANTE` con perfil `COMPLETO` y sin beca activa incompatible (`MS-BEC` `/internal/v1/becas/activas`). Convocatoria dentro de ventana `[fechaApertura, fechaCierre]`.
  - **Qué verificar (criterio de paso):** Lista convocatorias abiertas; `POST /api/v1/borradores-postulacion` crea o retoma borrador único (`201`/`200`) y rechaza fuera de ventana o con doble beneficio activo.

---

### RF-03: Carga de documentos de soporte · **Responsable:** Integrante 1 · **Microservicio(s):** `MS-PRG`, `MS-POS` · **Estado en roadmap:** `Implementado`

- [ ] **HU 3.1: Configuración de documentos requeridos por convocatoria**
  - **Responsable:** Integrante 1
  - **Dónde probar:** UI `/convocatorias` (drawer *Documentos requeridos*) · API `GET/POST /api/v1/convocatorias/{convocatoriaId}/documentos-requeridos`, `PUT/DELETE .../documentos-requeridos/{documentoId}` (`MS-PRG`)
  - **Rol / Precondición:** `COORDINADOR_PROGRAMA` (2FA + `convocatorias:editar`). Convocatoria en estado `BORRADOR`.
  - **Qué verificar (criterio de paso):** Permite agregar, editar y eliminar requisitos documentales (tipo, obligatoriedad, MIME y tamaño máximo MB) y los muestra en el drawer de `/convocatorias`.

- [ ] **HU 3.2: Carga y gestión de documentos de soporte en borrador**
  - **Responsable:** Integrante 1
  - **Dónde probar:** Solo API (probar vía Swagger/curl/Postman) — `PUT/DELETE /api/v1/borradores-postulacion/{borradorId}/documentos/{documentoRequeridoId}`, `GET .../previsualizacion` (`MS-POS`)
  - **Rol / Precondición:** `POSTULANTE` propietario del borrador. Requiere Firebase Storage (o Firebase Storage Emulator).
  - **Qué verificar (criterio de paso):** Sube/reemplaza archivo en Firebase Storage validando MIME/tamaño (`200 OK`), devuelve URL firmada temporal en `previsualizacion` y bloquea mutaciones si la convocatoria cerró.

- [ ] **HU 3.3: Envío formal de postulación y congelamiento de documentos**
  - **Responsable:** Integrante 1
  - **Dónde probar:** Solo API (probar vía Swagger/curl/Postman) — `GET /api/v1/borradores-postulacion/{borradorId}/resumen-envio`, `POST /api/v1/borradores-postulacion/{borradorId}/enviar`, `GET /api/v1/postulaciones/mias` (`MS-POS`)
  - **Rol / Precondición:** `POSTULANTE` con todos los documentos obligatorios cargados en el borrador y convocatoria vigente.
  - **Qué verificar (criterio de paso):** Bloquea envío si falta un documento obligatorio; al estar completo crea `Postulacion` en `RECIBIDA` (o transiciona tras elegibilidad), congela documentos y emite `PostulacionRecibida`.

- [ ] **HU 3.4: Revisión documental, subsanación versionada y reapertura excepcional**
  - **Responsable:** Integrante 1
  - **Dónde probar:** Solo API (probar vía Swagger/curl/Postman) — `POST /api/v1/postulaciones/{postulacionId}/documentos/{documentoRequeridoId}/aprobar|rechazar`, `PUT .../subsanar`, `POST /api/v1/postulaciones/{postulacionId}/reabrir-subsanacion` (`MS-POS`)
  - **Rol / Precondición:** Revisión y reapertura: `COORDINADOR_PROGRAMA` (2FA + `postulaciones:revisar_documentos`). Subsanación: `POSTULANTE` dentro del plazo límite.
  - **Qué verificar (criterio de paso):** Rechazo exige motivo y fecha límite; `subsanar` guarda nueva versión en Firebase; aprobar todos los obligatorios avanza a `EN_EVALUACION`; reapertura excepcional exige justificación `>= 10` caracteres y nueva fecha futura.

---

### RF-04: Verificación automática de elegibilidad básica · **Responsable:** Integrante 1 · **Microservicio(s):** `MS-POS` · **Estado en roadmap:** `Implementado`

- [ ] **HU 4.1 / Verificación automática al enviar postulación y consulta del dictamen**
  - **Responsable:** Integrante 1
  - **Dónde probar:** Solo API (probar vía Swagger/curl/Postman) — se ejecuta automáticamente en `POST /api/v1/borradores-postulacion/{borradorId}/enviar`; consultar en `GET /api/v1/postulaciones/{postulacionId}/verificacion-elegibilidad` (`MS-POS`)
  - **Rol / Precondición:** `POSTULANTE` (ve su dictamen) o `COORDINADOR_PROGRAMA` (2FA).
  - **Qué verificar (criterio de paso):** Si incumple reglas básicas (promedio, carrera, ingreso, doble beneficio), la postulación pasa a `NO_ELEGIBLE` con motivo explícito y dictamen `VerificacionElegibilidad` inmutable visible para el postulante.

- [ ] **HU 4.2 / Anulación excepcional del dictamen de elegibilidad por coordinador**
  - **Responsable:** Integrante 1
  - **Dónde probar:** Solo API (probar vía Swagger/curl/Postman) — `POST /api/v1/postulaciones/{postulacionId}/anular-elegibilidad` (`MS-POS`)
  - **Rol / Precondición:** `COORDINADOR_PROGRAMA` (2FA, permiso de anulación de elegibilidad, sin conflicto de interés). Postulación en `NO_ELEGIBLE`.
  - **Qué verificar (criterio de paso):** `200 OK` con justificación obligatoria registrada; postulación sale de `NO_ELEGIBLE` para continuar hacia verificación/evaluación y genera trazabilidad auditable.

---

### RF-05: Retiro voluntario de una postulación · **Responsable:** Integrante 1 · **Microservicio(s):** `MS-POS` · **Estado en roadmap:** `Implementado`

- [ ] **HU 5.1 / Retiro voluntario antes del inicio de evaluación**
  - **Responsable:** Integrante 1
  - **Dónde probar:** Solo API (probar vía Swagger/curl/Postman) — `POST /api/v1/postulaciones/{postulacionId}/retirar` (`MS-POS`)
  - **Rol / Precondición:** `POSTULANTE` propietario. Postulación en estado anterior a `EN_EVALUACION` (`RECIBIDA` o `EN_VERIFICACION`).
  - **Qué verificar (criterio de paso):** Transiciona a `RETIRADA` y conserva el registro en historial/reportería; si la postulación ya está `EN_EVALUACION` o posterior, rechaza con `409 Conflict` / `422`.

---

### RF-06: Conformación de comités evaluadores por programa · **Responsable:** Integrante 2 · **Microservicio(s):** `MS-POS` · **Estado en roadmap:** `Implementado`

- [ ] **HU 6.1: Conformación del comité evaluador por programa y convocatoria**
  - **Responsable:** Integrante 2
  - **Dónde probar:** UI `/comites` · API `POST /api/v1/comites-evaluadores`, `GET /api/v1/comites-evaluadores/programas/{programaBecaId}/convocatorias/{convocatoriaId}`, `POST /api/v1/comites-evaluadores/{id}/miembros`, `DELETE .../miembros/{miembroId}` (`MS-POS`)
  - **Rol / Precondición:** `COORDINADOR_PROGRAMA` (2FA + `comites:gestionar`); consulta también para `DIRECCION` / `MIEMBRO_COMITE` según rol.
  - **Qué verificar (criterio de paso):** Crea el comité, agrega evaluadores internos/externos y realiza baja lógica conservando fecha de desvinculación en historial; visible en `/comites`.

- [ ] **HU 6.2: Asignación de postulaciones a evaluadores del comité**
  - **Responsable:** Integrante 2
  - **Dónde probar:** UI `/comites` (pestaña/panel de asignaciones y carga) · API `POST /api/v1/asignaciones-evaluacion`, `GET /api/v1/asignaciones-evaluacion/comites/{comiteId}/carga`, `GET /api/v1/asignaciones-evaluacion/mis-asignaciones` (`MS-POS`)
  - **Rol / Precondición:** `COORDINADOR_PROGRAMA` (2FA) para asignar; `MIEMBRO_COMITE` (2FA) para `mis-asignaciones`. Postulación en `EN_EVALUACION`.
  - **Qué verificar (criterio de paso):** Asigna al menos 2 evaluadores activos sin duplicados ni conflictos de interés, muestra balance de carga en `/comites` y el evaluador ve solo sus expedientes en `mis-asignaciones`.

- [ ] **HU 6.3: Autorización de excepción de evaluador único por el coordinador**
  - **Responsable:** Integrante 2
  - **Dónde probar:** UI `/comites` (modal/sección de excepción) · API `POST/GET /api/v1/asignaciones-evaluacion/postulaciones/{postulacionId}/excepcion-evaluador-unico` (`MS-POS`)
  - **Rol / Precondición:** `COORDINADOR_PROGRAMA` (2FA + `asignaciones:autorizar_excepcion`, sin conflicto de interés con la postulación).
  - **Qué verificar (criterio de paso):** Autoriza y persiste la excepción con justificación obligatoria, habilitando consolidación posterior con 1 evaluador; si el coordinador declaró conflicto de interés en RF-39, responde `403 CONFLICTO_INTERES_DECISOR`.

---

### RF-07: Rúbrica de evaluación configurable por programa · **Responsable:** Integrante 2 · **Microservicio(s):** `MS-POS` · **Estado en roadmap:** `Implementado`

- [ ] **HU 7.1: Gestión de criterios, pesos porcentuales y publicación de rúbricas**
  - **Responsable:** Integrante 2
  - **Dónde probar:** UI `/rubricas` · API `POST /api/v1/rubricas`, `POST/PUT/DELETE /api/v1/rubricas/{id}/criterios`, `POST /api/v1/rubricas/{id}/publicar` (`MS-POS`)
  - **Rol / Precondición:** `COORDINADOR_PROGRAMA` (2FA + `rubricas:gestionar`). `ADMIN_FINANCIERO` debe ser rechazado (`403`).
  - **Qué verificar (criterio de paso):** Indicador de suma de pesos exige exactamente `100%` para habilitar publicación; al publicar pasa a `PUBLICADA` y rechaza ediciones de criterios.

- [ ] **HU 7.2: Bloqueo de rúbricas publicadas al iniciar evaluación o primera calificación**
  - **Responsable:** Integrante 2
  - **Dónde probar:** UI `/rubricas` (vista solo lectura con badge de bloqueo) · API `GET /api/v1/rubricas/{id}` y prueba de mutación sobre rúbrica bloqueada (`MS-POS`)
  - **Rol / Precondición:** `COORDINADOR_PROGRAMA` o `MIEMBRO_COMITE` (2FA). Rúbrica asociada a una convocatoria con evaluación iniciada o primera calificación registrada.
  - **Qué verificar (criterio de paso):** `/rubricas` muestra la rúbrica en modo solo lectura con indicador de inalterabilidad; cualquier intento de edición/borrado vía API retorna error explicativo (`409`/`422`).

- [ ] **HU 7.3: Duplicación y plantillas de rúbricas para futuros ciclos**
  - **Responsable:** Integrante 2
  - **Dónde probar:** UI `/rubricas` (acción *Clonar rúbrica*) · API `POST /api/v1/rubricas/{rubricaOrigenId}/clonar` (`MS-POS`)
  - **Rol / Precondición:** `COORDINADOR_PROGRAMA` (2FA). Rúbrica origen existente y convocatoria destino válida.
  - **Qué verificar (criterio de paso):** Genera nueva rúbrica independiente en estado `BORRADOR` copiando criterios/pesos y guardando referencia de clonación; editable y publicable sin afectar la original.

---

### RF-08: Registro de puntuaciones y comentarios de evaluadores · **Responsable:** Integrante 2 · **Microservicio(s):** `MS-POS` · **Estado en roadmap:** `Implementado`

- [ ] **HU 8.1: Registro de puntuaciones y comentarios de evaluadores sobre postulaciones asignadas**
  - **Responsable:** Integrante 2
  - **Dónde probar:** UI `/evaluaciones` · API `PUT /api/v1/evaluaciones/asignaciones/{asignacionEvaluacionId}/borrador`, `POST /api/v1/evaluaciones/asignaciones/{asignacionEvaluacionId}/enviar`, `GET /api/v1/evaluaciones/mis-evaluaciones` (`MS-POS`)
  - **Rol / Precondición:** `MIEMBRO_COMITE` (2FA + `evaluaciones:calificar`) con asignación activa y dentro de la ventana de revisión.
  - **Qué verificar (criterio de paso):** Valida rango de puntaje por criterio; rechaza envío definitivo si falta algún criterio de la rúbrica; tras `enviar`, calcula puntaje ponderado y bloquea ediciones posteriores (inmutable).

- [ ] **HU 8.2: Visibilidad post-cierre entre coevaluadores y validación del cierre del periodo de revisión**
  - **Responsable:** Integrante 2
  - **Dónde probar:** UI `/evaluaciones` · API `GET /api/v1/evaluaciones/postulaciones/{postulacionId}/coevaluadores` y `GET /api/v1/evaluaciones/postulaciones/{postulacionId}` (`MS-POS`)
  - **Rol / Precondición:** `MIEMBRO_COMITE` (2FA) para `/coevaluadores`; `COORDINADOR_PROGRAMA` / `DIRECCION` (2FA) para supervisión.
  - **Qué verificar (criterio de paso):** Durante la ventana abierta, un evaluador NO puede ver puntuaciones de sus pares (evaluación ciega); una vez cerrado el periodo de revisión, `/coevaluadores` habilita la lectura cruzada.

---

### RF-09: Consolidación y ranking de postulantes · **Responsable:** Integrante 2 · **Microservicio(s):** `MS-POS` (consulta `MS-PRG`) · **Estado en roadmap:** `Implementado`

- [ ] **HU 9.1: Consolidación automática de puntuaciones definitivas, alertas de discrepancia y excepción de evaluador único**
  - **Responsable:** Integrante 2
  - **Dónde probar:** UI `/ranking` · API `POST /api/v1/resultados-consolidados/postulaciones/{postulacionId}`, `POST .../discrepancia/revisar`, `GET /api/v1/resultados-consolidados/convocatorias/{convocatoriaId}` (`MS-POS`)
  - **Rol / Precondición:** `COORDINADOR_PROGRAMA` (2FA + `evaluaciones:consolidar`). Todas las evaluaciones asignadas enviadas (o excepción de HU 6.3 activa).
  - **Qué verificar (criterio de paso):** Calcula puntaje consolidado determinista; si hay discrepancia alta entre evaluadores levanta alerta y permite marcarla revisada con trazabilidad.

- [ ] **HU 9.2: Ranking de postulantes, línea de corte por cupo/presupuesto y confirmación final**
  - **Responsable:** Integrante 2
  - **Dónde probar:** UI `/ranking` · API `GET /api/v1/rankings/convocatorias/{convocatoriaId}` y `POST /api/v1/rankings/convocatorias/{convocatoriaId}/confirmar` (`MS-POS`)
  - **Rol / Precondición:** `COORDINADOR_PROGRAMA` (2FA). Disponibilidad consultada en `MS-PRG` (`/internal/v1/programas/{id}/disponibilidad`). Sin empates sin resolver en la línea de corte.
  - **Qué verificar (criterio de paso):** Ordena elegibles y traza línea de corte respetando cupo y presupuesto; bloquea confirmación si hay empate sin resolver (`RN-POS-07`); al confirmar pasa de `PROVISIONAL` a `CONFIRMADO` y habilita adjudicabilidad para `MS-BEC`.

---

### RF-10: Resolución de empates y casos límite · **Responsable:** Integrante 2 · **Microservicio(s):** `MS-POS` (consulta `MS-PRG`) · **Estado en roadmap:** `Implementado`

- [ ] **HU 10.1: Resolución de empates y casos límite con justificación obligatoria**
  - **Responsable:** Integrante 2
  - **Dónde probar:** UI `/ranking` · API `POST /api/v1/rankings/convocatorias/{convocatoriaId}/casos-limite/resolver` (`MS-POS`)
  - **Rol / Precondición:** `COORDINADOR_PROGRAMA` o `DIRECCION` (2FA, sin conflicto de interés con los involucrados). Ranking provisional con empate o límite presupuestario.
  - **Qué verificar (criterio de paso):** Exige justificación obligatoria, registra decisión inalterable (`RN-AUD-01`), desbloquea la confirmación del ranking y clasifica no seleccionados en `LISTA_DE_ESPERA`.

- [ ] **HU 10.2: Gestión de lista de espera y reasignación por vacante**
  - **Responsable:** Integrante 2
  - **Dónde probar:** UI `/ranking` · API `GET /api/v1/lista-espera/convocatorias/{convocatoriaId}`, `GET .../siguiente`, `POST .../vacantes-liberadas`, `POST .../promover-siguiente` (`MS-POS`)
  - **Rol / Precondición:** `COORDINADOR_PROGRAMA` (2FA). Ranking confirmado con candidatos en `LISTA_DE_ESPERA`.
  - **Qué verificar (criterio de paso):** Genera entradas FIFO al confirmar ranking; al registrar vacante liberada marca al siguiente como `ELEGIBLE_POR_VACANTE` (sin autopromover); `promover-siguiente` valida presupuesto en `MS-PRG` y promueve en orden estricto.

---

### RF-11: Registro y configuración de programas de becas · **Responsable:** Integrante 3 · **Microservicio(s):** `MS-PRG` · **Estado en roadmap:** `Implementado`

- [x] **HU 11.1: Creación de estructura base y parámetros del programa de becas**
  - **Responsable:** Integrante 3
  - **Dónde probar:** UI `/programas` (Paso 1 del wizard *Nuevo programa*) · API `POST /api/v1/programas`, `GET /api/v1/programas`, `GET /api/v1/programas/{programaId}` (`MS-PRG`)
  - **Rol / Precondición:** `COORDINADOR_PROGRAMA` o `DIRECCION` (2FA).
  - **Qué verificar (criterio de paso):** Crea programa en estado `BORRADOR` con política de cobertura (`TOTAL`, `PARCIAL` o `MONTO_FIJO`), cupo y duración; rechaza código duplicado (`409`) o fechas inválidas.

- [x] **HU 11.2: Asignación atómica de presupuesto de donantes al programa y reajustes**
  - **Responsable:** Integrante 3
  - **Dónde probar:** UI `/programas` (Paso 2 del wizard / detalle de asignaciones) · API `POST /api/v1/programas/{programaId}/asignaciones-presupuesto`, `POST .../reajustar` (`MS-PRG`)
  - **Rol / Precondición:** `COORDINADOR_PROGRAMA` o `ADMIN_FINANCIERO` (2FA). Requiere al menos un `Donante` `ACTIVO` con saldo disponible (`RF-13`).
  - **Qué verificar (criterio de paso):** Descuenta saldo del donante e incrementa `presupuestoTotalAsignado` en una sola transacción (admite multi-donante); rechaza si el saldo es insuficiente (`409`) o al intentar reducir fondos en un programa `ACTIVO`.

- [x] **HU 11.3: Configuración de criterios de elegibilidad, permanencia y transición a `CONFIGURADO`**
  - **Responsable:** Integrante 3
  - **Dónde probar:** UI `/programas` (Paso 3 del wizard) · API `PUT /api/v1/programas/{programaId}/configuracion-elegibilidad` (`MS-PRG`)
  - **Rol / Precondición:** `COORDINADOR_PROGRAMA` o `DIRECCION` (2FA). Presupuesto asignado `> 0`, cupo `> 0` y universidades seleccionadas con convenio `VIGENTE` (`RF-14`).
  - **Qué verificar (criterio de paso):** Valida promedio en `[0.00, 20.00]` y vigencia de convenios (`422` si falla); al guardar, el programa transiciona a `CONFIGURADO` y aparece habilitado para convocatorias.

---

### RF-12: Gestión de presupuesto y disponibilidad de cupos · **Responsable:** Integrante 3 · **Microservicio(s):** `MS-PRG` · **Estado en roadmap:** `Implementado`

- [x] **HU 12.1: Consulta de balance presupuestario en tiempo real y bitácora inmutable de movimientos**
  - **Responsable:** Integrante 3
  - **Dónde probar:** UI `/presupuesto` · API `GET /api/v1/programas/{programaId}/balance`, `GET /api/v1/programas/{programaId}/movimientos` (`MS-PRG`)
  - **Rol / Precondición:** `COORDINADOR_PROGRAMA`, `ADMIN_FINANCIERO` o `DIRECCION` (2FA).
  - **Qué verificar (criterio de paso):** Muestra en `/presupuesto` el desglose exacto (`presupuestoTotalAsignado`, ejecutado, comprometido en ofertas/activas/suspendidas/renovaciones, disponible y cupos) y la bitácora paginada/exportable a CSV de movimientos inmutables.

- [x] **HU 12.2: Reservas atómicas (`C2`), confirmación/liberación y cierre contable de período**
  - **Responsable:** Integrante 3
  - **Dónde probar:** UI `/presupuesto` (modal *Cierre de período*) · API `POST /api/v1/programas/{programaId}/reservas`, `.../confirmar`, `.../liberar`, `POST /api/v1/programas/{programaId}/cerrar-periodo` (y `/internal/v1/programas/{id}/reservas/...`) (`MS-PRG`)
  - **Rol / Precondición:** `ADMIN_FINANCIERO` o `DIRECCION` (2FA) / Service Account interno con `Idempotency-Key`.
  - **Qué verificar (criterio de paso):** Reserva exige `cuposDisponibles >= 1` y `presupuestoDisponible >= monto` (`409 SIN_CUPO_O_PRESUPUESTO` si no alcanza); confirmación/liberación actualiza balance sin doble conteo; cierre de período bloquea si existen reservas pendientes.

---

### RF-13: Alta y gestión de donantes o patrocinadores · **Responsable:** Integrante 3 · **Microservicio(s):** `MS-PRG` · **Estado en roadmap:** `Implementado`

- [x] **HU 13.1: Registro y gestión del perfil de donante (contacto, desactivación y reactivación)**
  - **Responsable:** Integrante 3
  - **Dónde probar:** UI `/donantes` · API `POST/GET /api/v1/donantes`, `GET /api/v1/donantes/{donanteId}`, `PUT .../contacto`, `POST .../desactivar|reactivar` (`MS-PRG`)
  - **Rol / Precondición:** `COORDINADOR_PROGRAMA`, `ADMIN_FINANCIERO` o `DIRECCION` (2FA).
  - **Qué verificar (criterio de paso):** Crea donante con saldos en `0.00`, rechaza RIF/identificación fiscal duplicada (`409`), permite actualizar contacto y bloquea desactivación (`409 DONANTE_CON_FONDOS`) si tiene fondos comprometidos en programas activos.

- [x] **HU 13.2: Registro transaccional de aportes financieros e historial con comprobante Firebase**
  - **Responsable:** Integrante 3
  - **Dónde probar:** UI `/donantes` (drawer/panel de aportes con carga de comprobante) · API `POST/GET /api/v1/donantes/{donanteId}/aportes` (`MS-PRG`)
  - **Rol / Precondición:** `ADMIN_FINANCIERO` o `DIRECCION` (2FA). Requiere Firebase Storage (o Emulator) para subir el comprobante.
  - **Qué verificar (criterio de paso):** Sube comprobante a Firebase, incrementa saldo disponible del donante atómicamente, aparece en el historial cronológico y rechaza referencia bancaria duplicada (`409`) o ausencia de comprobante (`400`).

---

### RF-14: Convenios con universidades aliadas · **Responsable:** Integrante 3 · **Microservicio(s):** `MS-PRG` · **Estado en roadmap:** `Implementado`

- [x] **HU 14.1: Registro de universidad aliada, convenios en Firebase Storage y vencimiento**
  - **Responsable:** Integrante 3
  - **Dónde probar:** UI `/universidades` · API `POST/GET /api/v1/universidades`, `POST /api/v1/universidades/{universidadId}/convenios`, `POST .../convenios/{convenioId}/vencer` (`MS-PRG`)
  - **Rol / Precondición:** `COORDINADOR_PROGRAMA` o `DIRECCION` (2FA). Requiere Firebase Storage (o Emulator) para PDF de convenio.
  - **Qué verificar (criterio de paso):** Registra universidad con convenio PDF vigente; al marcarlo `VENCIDO`, conserva becas activas pero bloquea nuevas postulaciones/ofertas vinculadas (`422 CONVENIO_VENCIDO`).

- [x] **HU 14.2: Catálogo de carreras elegibles y versionado histórico inmutable de costos de matrícula**
  - **Responsable:** Integrante 3
  - **Dónde probar:** UI `/universidades` (detalle de carreras y tabla histórica de aranceles) · API `POST /api/v1/universidades/{universidadId}/carreras`, `POST/GET .../carreras/{carreraId}/costos-matricula` (`MS-PRG`)
  - **Rol / Precondición:** `COORDINADOR_PROGRAMA` o `DIRECCION` (2FA). Periodo académico válido.
  - **Qué verificar (criterio de paso):** Al registrar un nuevo costo positivo, la versión anterior pasa a `HISTORICO` inmutable y la nueva (`N+1`) queda `VIGENTE` sin alterar snapshots de becas anteriores.

---

### RF-15: Emisión de carta de otorgamiento · **Responsable:** Integrante 3 · **Microservicio(s):** `MS-BEC` (integra `MS-POS`, `MS-PRG`, `MS-AUD`) · **Estado en roadmap:** `Implementado`

- [x] **HU 15.1: Emisión de carta de otorgamiento y oferta formal de beca**
  - **Responsable:** Integrante 3
  - **Dónde probar:** UI `/becas/otorgamiento` y `/becas/ofertas` · API `POST /api/v1/becas/ofertas`, `GET /api/v1/becas/ofertas/{ofertaId}` (`MS-BEC`)
  - **Rol / Precondición:** `COORDINADOR_PROGRAMA` o `DIRECCION` (2FA). Postulación adjudicable en `MS-POS`, convenio vigente y presupuesto/cupo disponible en `MS-PRG`, RabbitMQ activo.
  - **Qué verificar (criterio de paso):** Crea beca en `OTORGADA` y oferta en `PENDIENTE_RESPUESTA` con vencimiento a 15 días, fotografía inmutable de cobertura/condiciones/arancel, reserva confirmada en `MS-PRG` y postulación marcada `OTORGADA` en `MS-POS`.

- [x] **HU 15.2: Expiración automática de ofertas vencidas**
  - **Responsable:** Integrante 3
  - **Dónde probar:** UI `/becas/ofertas` (verificar estado `EXPIRADA`) · Job de expiración en `MS-BEC` + consulta `GET /api/v1/becas/ofertas/{ofertaId}`
  - **Rol / Precondición:** Oferta en `PENDIENTE_RESPUESTA` que supera `fechaVencimientoAceptacion` (15 días).
  - **Qué verificar (criterio de paso):** El job idempotente marca oferta `EXPIRADA`, cierra la beca (`OFERTA_EXPIRADA`), libera reserva en `MS-PRG` y notifica vacante liberada hacia lista de espera (`MS-POS`).

- [x] **HU 15.3: Anulación administrativa de oferta pendiente**
  - **Responsable:** Integrante 3
  - **Dónde probar:** UI `/becas/ofertas` (acción *Anular oferta*) · API `POST /api/v1/becas/ofertas/{ofertaId}/anular` (`MS-BEC`)
  - **Rol / Precondición:** `COORDINADOR_PROGRAMA` o `DIRECCION` (2FA; sin OTP adicional según `DEC-07`). Oferta en `PENDIENTE_RESPUESTA`.
  - **Qué verificar (criterio de paso):** Exige justificación `>= 10` caracteres, pasa oferta a `ANULADA_POR_COORDINACION`, cierra beca (`OFERTA_ANULADA`), libera reserva en `MS-PRG` y registra `DecisionAuditable` en `MS-AUD`.

---

### RF-16: Aceptación o rechazo formal de la beca · **Responsable:** Integrante 3 · **Microservicio(s):** `MS-BEC` (integra `MS-PRG`, `MS-POS`, `MS-AUD`) · **Estado en roadmap:** `Implementado`

- [x] **HU 16.1: Aceptación formal de la oferta y activación de la beca (con regla de no doble beneficio)**
  - **Responsable:** Integrante 3
  - **Dónde probar:** UI `/becas/ofertas` (botón *Aceptar oferta*) · API `POST /api/v1/becas/ofertas/{ofertaId}/aceptar` (`MS-BEC`)
  - **Rol / Precondición:** `POSTULANTE` propietario de la oferta (sin 2FA). Oferta vigente en `PENDIENTE_RESPUESTA`. Funciona desacoplado de `RF-19` si aún no existe plan oficial de desembolsos.
  - **Qué verificar (criterio de paso):** Valida no doble beneficio (`RN-BEC-01`); pasa oferta a `ACEPTADA` y beca a `ACTIVA`, activa reserva en `MS-PRG` y proyecta `HechoHistorialBecario`, `DecisionAuditable` y `HechoReportable` (`BECA_ACTIVADA`) en `MS-AUD`.

- [x] **HU 16.2: Rechazo formal de la oferta y liberación de cupo/presupuesto**
  - **Responsable:** Integrante 3
  - **Dónde probar:** UI `/becas/ofertas` (botón *Rechazar oferta*) · API `POST /api/v1/becas/ofertas/{ofertaId}/rechazar` (`MS-BEC`)
  - **Rol / Precondición:** `POSTULANTE` propietario de la oferta vigente.
  - **Qué verificar (criterio de paso):** Pasa oferta a `RECHAZADA_POR_POSTULANTE`, cierra beca (`OFERTA_RECHAZADA`), libera reserva en `MS-PRG` (visible en `/presupuesto`) y habilita consideración de lista de espera (`MS-POS`).

---

### RF-17: Firma de compromiso del becario · **Responsable:** Integrante 3 · **Microservicio(s):** `MS-BEC` · **Estado en roadmap:** `Implementado`

- [x] **HU 17.1: Carga de compromiso firmado en PDF por el becario**
  - **Responsable:** Integrante 3
  - **Dónde probar:** UI `/becas/otorgadas` (sección *Compromiso del becario*) · API `POST /api/v1/becas/{becaId}/compromisos` (`MS-BEC`)
  - **Rol / Precondición:** `BECARIO` propietario (sin 2FA). Beca activa de un programa que exige compromiso; Firebase Storage/Emulator disponible.
  - **Qué verificar (criterio de paso):** Persiste PDF en almacenamiento privado con hash SHA-256, IP y fecha; estado del compromiso pasa a `EN_REVISION`.

- [x] **HU 17.2: Revisión (aprobación o rechazo) del compromiso por coordinación**
  - **Responsable:** Integrante 3
  - **Dónde probar:** UI `/becas/otorgadas` (acción *Revisar compromiso*) · API `POST /api/v1/becas/compromisos/{compromisoId}/revision` (`MS-BEC`)
  - **Rol / Precondición:** `COORDINADOR_PROGRAMA` o `DIRECCION` (2FA). Compromiso en `EN_REVISION`.
  - **Qué verificar (criterio de paso):** Al aprobar, pasa a `APROBADO` y habilita `habilitadaParaDesembolso = true` (sin él, desembolsos devuelven `412 COMPROMISO_NO_FIRMADO`); al rechazar permite reintento incrementando `numeroIntentoCarga`.

---

### RF-18: Historial de becas por postulante o becario · **Responsable:** Integrante 3 · **Microservicio(s):** `MS-AUD`, `MS-BEC` · **Estado en roadmap:** `Implementado`

- [x] **HU 18.1: Proyección E2E `MS-BEC → RabbitMQ → MS-AUD` y consulta del historial por persona, programa o periodo**
  - **Responsable:** Integrante 3
  - **Dónde probar:** UI `/becas/historial` · API `GET /api/v1/historial/becarios`, `GET /api/v1/historial/becarios/{postulanteId}` (`MS-AUD`)
  - **Rol / Precondición:** `COORDINADOR_PROGRAMA`, `ADMIN_FINANCIERO` o `DIRECCION` (2FA + `historial:leer`). RabbitMQ activo entre `MS-BEC` y `MS-AUD`.
  - **Qué verificar (criterio de paso):** Eventos de `RF-15`, `RF-16` y `RF-17` se proyectan sin mensajes en colas `*_error`; `/becas/historial` muestra todas las becas de la persona filtrables por programa/periodo, alerta de doble beneficio y registra constancia de acceso.

---

### RF-19: Programación de desembolsos por becario · **Responsable:** Integrante 4 · **Microservicio(s):** `MS-BEC` · **Estado en roadmap:** `Completado`

- [x] **HU 19.1 / Programación del calendario de cuotas por becario activo**
  - **Responsable:** Integrante 4
  - **Dónde probar:** UI `/becas/desembolsos` · API `POST /api/v1/becas/{becaId}/calendarios-desembolso`, `GET /api/v1/becas/{becaId}/calendarios-desembolso`, `GET /api/v1/becas/calendarios-desembolso/{calendarioId}/cuotas` (`MS-BEC`)
  - **Rol / Precondición:** `ADMIN_FINANCIERO` o `COORDINADOR_PROGRAMA` (2FA). Beca `ACTIVA` y compromiso `APROBADO` si el programa lo exige.
  - **Qué verificar (criterio de paso):** Crea calendario con frecuencia (mensual/semestral/directo a universidad) y destinatario; la suma de cuotas no supera el monto aprobado en la oferta (`RN-BEC-03`).

- [x] **HU 19.2 / Actualización de datos bancarios/de pago del becario con OTP**
  - **Responsable:** Integrante 4
  - **Dónde probar:** UI `/becas/desembolsos` · API `POST /api/v1/becas/{becaId}/datos-pago` (`MS-BEC`)
  - **Rol / Precondición:** `ADMIN_FINANCIERO` o `COORDINADOR_PROGRAMA` (2FA + **OTP transaccional**).
  - **Qué verificar (criterio de paso):** Exige OTP válido antes de modificar datos de pago del becario y deja rastro auditable del cambio.

---

### RF-20: Registro y confirmación de desembolsos realizados · **Responsable:** Integrante 4 · **Microservicio(s):** `MS-BEC` (integra `MS-PRG`, `MS-PLT`) · **Estado en roadmap:** `Completado`

- [x] **HU 20.1 / Registro de ejecución de desembolso (becario o universidad)**
  - **Responsable:** Integrante 4
  - **Dónde probar:** UI `/becas/desembolsos` · API `POST /api/v1/becas/calendarios-desembolso/{calendarioId}/cuotas/{numeroCuota}/ejecucion` (`MS-BEC`)
  - **Rol / Precondición:** `ADMIN_FINANCIERO` (2FA). Cuota programada vigente.
  - **Qué verificar (criterio de paso):** Pasa la cuota a `EN_PROCESO` registrando fecha, monto, método y destinatario (`BECARIO` o `UNIVERSIDAD`).

- [x] **HU 20.2 / Gestión de desembolso fallido o devuelto y reintento**
  - **Responsable:** Integrante 4
  - **Dónde probar:** UI `/becas/desembolsos` · API `POST .../cuotas/{numeroCuota}/incidencias`, `POST .../incidencias/{incidenciaId}/resolver`, `POST .../reintentar` (`MS-BEC`)
  - **Rol / Precondición:** `ADMIN_FINANCIERO` (2FA). Cuota en proceso con falla bancaria.
  - **Qué verificar (criterio de paso):** Marca incidencia con observación bancaria sin contar el monto como pagado; exige resolver la incidencia antes de habilitar el reintento enlazado.

- [x] **HU 20.3 / Confirmación definitiva de pago con OTP y asiento contable**
  - **Responsable:** Integrante 4
  - **Dónde probar:** UI `/becas/desembolsos` · API `POST /api/v1/becas/calendarios-desembolso/{calendarioId}/cuotas/{numeroCuota}/confirmar` (`MS-BEC`)
  - **Rol / Precondición:** `ADMIN_FINANCIERO` (2FA + **OTP transaccional**). Requiere contrato financiero activo con `MS-PRG` y consumo OTP en `MS-PLT`.
  - **Qué verificar (criterio de paso):** Rechaza sin OTP válido; al confirmar, registra movimiento en `MS-PRG` (mueve saldo de comprometido a ejecutado) y marca cuota `PAGADO`; si falla `MS-PRG`, falla cerrado sin consumir OTP.

---

### RF-21: Suspensión temporal de desembolsos · **Responsable:** Integrante 4 · **Microservicio(s):** `MS-BEC` (integra `MS-PRG`, `MS-PLT`) · **Estado en roadmap:** `Completado`

- [x] **HU 21.1 / Suspensión temporal de beca y cuotas futuras con motivo y fecha de revisión**
  - **Responsable:** Integrante 4
  - **Dónde probar:** UI `/becas/otorgadas` (acción *Suspender*) · API `POST /api/v1/becas/{becaId}/suspender` (`MS-BEC`)
  - **Rol / Precondición:** `COORDINADOR_PROGRAMA` o `DIRECCION` (2FA). Beca en estado `ACTIVA`.
  - **Qué verificar (criterio de paso):** Pasa beca a `SUSPENDIDA` y cuotas futuras a `SUSPENDIDO` exigiendo motivo, requisitos de resolución y fecha de revisión (o marca indefinida), transfiriendo saldo a bolsa suspendida en `MS-PRG`.

- [x] **HU 21.2 / Reanudación de beca suspendida y restauración de cuotas**
  - **Responsable:** Integrante 4
  - **Dónde probar:** UI `/becas/otorgadas` (acción *Reanudar*) · API `POST /api/v1/becas/{becaId}/reanudar` (`MS-BEC`)
  - **Rol / Precondición:** `COORDINADOR_PROGRAMA` o `DIRECCION` (2FA). Beca en estado `SUSPENDIDA`.
  - **Qué verificar (criterio de paso):** Retorna beca a `ACTIVA`, reactiva cuotas pendientes y registra transición en `HistorialEstadoBeca`.

---

### RF-22: Revocación de una beca · **Responsable:** Integrante 4 · **Microservicio(s):** `MS-BEC` (integra `MS-PRG`, `MS-PLT`, `MS-AUD`) · **Estado en roadmap:** `Completado`

- [x] **HU 22.1 / Revocación definitiva con justificación y OTP**
  - **Responsable:** Integrante 4
  - **Dónde probar:** UI `/becas/otorgadas` (acción *Revocar*) · API `POST /api/v1/becas/{becaId}/revocar` (`MS-BEC`)
  - **Rol / Precondición:** `COORDINADOR_PROGRAMA` o `DIRECCION` (2FA + **OTP transaccional**). Beca en estado `ACTIVA` o `SUSPENDIDA`.
  - **Qué verificar (criterio de paso):** Exige justificación y OTP; pasa beca a `REVOCADA` (terminal irreversible), conserva montos ya pagados, cancela cuotas futuras y libera saldo no ejecutado y cupo en `MS-PRG`.

---

### RF-23: Reporte de estado financiero por programa · **Responsable:** Integrante 4 · **Microservicios:** `MS-PRG`, `MS-AUD` · **Estado en roadmap:** `Completado`

- [x] **HU 23.1 / Vista y exportación del reporte financiero por programa**
  - **Dónde probar:** UI `/presupuesto` → **Reporte financiero** → seleccionar programa → **Exportar Excel**. En MS-AUD, `GET /api/v1/reportes/programas/{programaId}/financiero` y la misma ruta con `/exportacion` para el XLSX.
  - **Rol / Precondición:** `ADMIN_FINANCIERO`, `COORDINADOR_PROGRAMA` del programa o `DIRECCION`, con 2FA y `programas:leer`. La cola debe haber recibido los movimientos.
  - **Qué verificar:** Verificar fecha, período y moneda del último corte. Comparar los compromisos, el desembolso, el disponible y los cupos con `GET /api/v1/programas/{programaId}/balance` en MS-PRG. Revisar el XLSX y distinguir ofertas cerradas de revocaciones. [Evidencia del 28 de diciembre](contratos/ms-aud/evidencia-rf23.md).

---

### RF-24: Registro de reportes académicos periódicos · **Responsable:** Integrante 4 · **Microservicio(s):** `MS-BEC` · **Estado en roadmap:** `Completado`

- [x] **HU 24.1 / Entrega de reporte académico por becario o enlace universitario con detección de entrega tardía**
  - **Responsable:** Integrante 4
  - **Dónde probar:** UI `/mis-becas` (becario) o `/becas/reportes` (enlace) · API `POST /api/v1/becas/{becaId}/reportes-academicos`, `GET /api/v1/becas/{becaId}/reportes-academicos/{reporteId}` (`MS-BEC`)
  - **Rol / Precondición:** `BECARIO` o `ENLACE_UNIVERSIDAD` (sin 2FA). Beca `ACTIVA` y comprobante de notas.
  - **Qué verificar (criterio de paso):** Registra promedio, materias aprobadas/reprobadas y matrícula; si supera la fecha límite del periodo marca `entregaTardia = true` y publica alerta al coordinador.

---

### RF-25: Evaluación de cumplimiento de condiciones de permanencia · **Responsable:** Integrante 4 · **Microservicio(s):** `MS-BEC` · **Estado en roadmap:** `Completado`

- [x] **HU 25.1 / Evaluación del reporte académico contra condiciones fotografiadas**
  - **Responsable:** Integrante 4
  - **Dónde probar:** UI `/becas/reportes` · API `POST /api/v1/becas/{becaId}/reportes-academicos/{reporteId}/evaluaciones`, `GET .../evaluacion` (`MS-BEC`)
  - **Rol / Precondición:** `COORDINADOR_PROGRAMA` (2FA). Reporte académico registrado en RF-24.
  - **Qué verificar (criterio de paso):** Evalúa cada condición (promedio mínimo, avance) y genera recomendación (`LLAMADO_ATENCION`, `SUSPENSION` o `REVOCACION`) con detalle claro visible para el becario.

- [x] **HU 25.2 / Aplicación y confirmación de consecuencia de permanencia**
  - **Responsable:** Integrante 4
  - **Dónde probar:** UI `/becas/reportes` · API `POST .../reportes-academicos/{reporteId}/consecuencia`, `POST .../evaluaciones/confirmacion` (`MS-BEC`)
  - **Rol / Precondición:** `COORDINADOR_PROGRAMA` (2FA; **OTP** si la consecuencia es revocación).
  - **Qué verificar (criterio de paso):** Llamado de atención mantiene la beca `ACTIVA`; suspensión o revocación dispara los casos de uso protegidos de RF-21/RF-22 e informa al becario cuál condición incumplió y el siguiente paso.

---

### RF-26: Solicitud y evaluación de renovación · **Responsable:** Integrante 4 · **Microservicio(s):** `MS-BEC` (integra `MS-PRG`, `MS-PLT`) · **Estado en roadmap:** `Completado`

- [x] **HU 26.1 / Solicitud de renovación por becario dentro de la ventana oficial**
  - **Responsable:** Integrante 4
  - **Dónde probar:** UI `/mis-becas` · API `POST /api/v1/becas/{becaId}/renovaciones`, `GET /api/v1/becas/{becaId}/renovaciones` (`MS-BEC`)
  - **Rol / Precondición:** `BECARIO` propietario (sin 2FA). Beca `ACTIVA`, cumplimiento académico favorable (RF-25) y dentro de la ventana de renovación.
  - **Qué verificar (criterio de paso):** Registra `SolicitudRenovacion` sin crear aún la beca sucesora; rechaza fuera de ventana salvo excepción de renovación tardía.

- [x] **HU 26.2 / Evaluación de renovación y creación de beca sucesora en cadena (o conclusión por no renovación)**
  - **Responsable:** Integrante 4
  - **Dónde probar:** UI `/becas/renovaciones` · API `POST /api/v1/renovaciones/{solicitudId}/evaluacion`, `GET /api/v1/renovaciones/{solicitudId}` (`MS-BEC`)
  - **Rol / Precondición:** `COORDINADOR_PROGRAMA` (2FA). Presupuesto/cupo disponible en `MS-PRG`.
  - **Qué verificar (criterio de paso):** Al aprobar, la beca saliente pasa a `RENOVADA` y nace una sucesora `ACTIVA` con el mismo `cadenaBecaId` y `periodosCursados + 1`; si la ventana vence sin solicitud, la beca pasa a `CONCLUIDA`.

---

### RF-27: Solicitud de pausa o aplazamiento · **Responsable:** Integrante 5 · **Microservicio(s):** `MS-BEC`, `MS-AUD` · **Estado en roadmap:** `Implementado`

- [ ] **HU 27A / Solicitud y evaluación de pausa temporal**
  - **Responsable:** Integrante 5
  - **Dónde probar:** UI `/becas/pausas` · API `POST /api/v1/becas/{becaId}/pausas` y `POST /api/v1/pausas/{pausaId}/evaluacion` (`MS-BEC`)
  - **Rol / Precondición:** Solicitud: `BECARIO` (sin 2FA) con soporte y duración dentro del máximo del programa. Evaluación: `COORDINADOR_PROGRAMA` (2FA).
  - **Qué verificar (criterio de paso):** Al aprobarse, la beca pasa a `SUSPENDIDA` deteniendo desembolsos sin concluirla, y el hito de pausa se proyecta en la línea de tiempo de `MS-AUD` (`/becas/historial`).

- [ ] **HU 27B / Reactivación tras pausa verificando estatus académico**
  - **Responsable:** Integrante 5
  - **Dónde probar:** UI `/becas/pausas` y `/becas/historial` · API `POST /api/v1/pausas/{pausaId}/reactivacion` (`MS-BEC`)
  - **Rol / Precondición:** `COORDINADOR_PROGRAMA` (2FA). Requiere nuevo `ReporteAcademico` con evaluación de permanencia favorable.
  - **Qué verificar (criterio de paso):** Reactiva la beca (`SUSPENDIDA → ACTIVA`), rechaza reactivación si falta validación académica favorable y registra el hito en `MS-AUD`.

---

### RF-28: Historial completo del becario · **Responsable:** Integrante 5 · **Microservicio(s):** `MS-AUD` · **Estado en roadmap:** `Implementado`

- [ ] **HU-28A: Consulta personal del historial de beca (línea de tiempo propia)**
  - **Responsable:** Integrante 5
  - **Dónde probar:** UI `/becas/historial` · API `GET /api/v1/historial/mi-historial` (`MS-AUD`)
  - **Rol / Precondición:** `BECARIO` (sin 2FA, permiso `historial:leer_propio`).
  - **Qué verificar (criterio de paso):** Muestra línea de tiempo cronológica e inmutable propia (otorgamiento, desembolsos, reportes, renovaciones, suspensiones, pausas) agrupada por `cadenaBecaId`, sin exponer datos de otros becarios.

- [ ] **HU-28B: Auditoría del historial integral por la Fundación**
  - **Responsable:** Integrante 5
  - **Dónde probar:** UI `/becas/historial` · API `GET /api/v1/historial/becarios`, `GET /api/v1/historial/becarios/{postulanteId}` (`MS-AUD`)
  - **Rol / Precondición:** `COORDINADOR_PROGRAMA`, `ADMIN_FINANCIERO` o `DIRECCION` (2FA + `historial:leer`).
  - **Qué verificar (criterio de paso):** Permite buscar por persona, programa o periodo, muestra ficha integral y alerta de doble beneficio activo, y deja un `RegistroAccesoConsulta` inmutable en BD.

---

### RF-29: Notificaciones automáticas de hitos clave · **Responsable:** Integrante 5 · **Microservicio(s):** `MS-PLT` (consumiendo eventos de `MS-POS` y `MS-BEC`) · **Estado en roadmap:** `Implementado`

- [ ] **HU-29A / Emisión asíncrona de notificaciones por correo en hitos clave**
  - **Responsable:** Integrante 5
  - **Dónde probar:** UI `/notificaciones` (sesión del `POSTULANTE` o `BECARIO`) · API `GET /api/v1/notificaciones/mias` y `POST /api/v1/notificaciones/{notificacionId}/lectura` (`MS-PLT`). Disparar un hito real: enviar una postulación o rechazar un documento (`MS-POS`), emitir una oferta, activar o suspender una beca, o confirmar un desembolso con OTP (`MS-BEC`).
  - **Rol / Precondición:** RabbitMQ activo (colas `ms-plt.hitos-postulacion` y `ms-plt.hitos-becario`). El usuario de Keycloak debe tener el atributo `postulante_id` (lo resuelve `KeycloakAdmin` en `MS-PLT`). SMTP opcional: sin él la notificación queda en bandeja con correo `FALLIDA`.
  - **Qué verificar (criterio de paso):** Llega una notificación por hito con qué ocurrió, la **acción esperada** y el botón a la sección del portal (`/mis-postulaciones`, `/mis-ofertas`, `/mis-becas`); el correo sale en segundo plano sin bloquear la operación; repetir el evento no duplica la notificación; los mensajes no muestran montos ni datos personales. Hitos cubiertos: postulación recibida, documento observado, subsanación reabierta, elegible / no elegible, oferta emitida, beca activada / reactivada / suspendida / renovada / finalizada, desembolso confirmado / fallido y compromiso observado.

---

### RF-30: Recordatorios antes de un vencimiento · **Responsable:** Integrante 5 · **Microservicio(s):** `MS-PLT` (fechas del calendario de `MS-PRG`) · **Estado en roadmap:** `Implementado`

- [ ] **HU-30A / Configuración y envío preventivo idempotente de recordatorios antes de plazos**
  - **Responsable:** Integrante 5
  - **Dónde probar:** UI `/administracion/recordatorios` (selector **Tipo de plazo**) · API `GET /api/v1/programas/{programaBecaId}/configuracion-recordatorios` y `GET/PUT .../configuracion-recordatorios/{tipoPlazo}` con `subsanacion-documental`, `aceptacion-oferta`, `entrega-reporte-academico` o `solicitud-renovacion` (`MS-PLT`). El envío lo hace el job de Hangfire `EnviarRecordatoriosPreventivosJob`.
  - **Rol / Precondición:** `COORDINADOR_PROGRAMA` (2FA + `mensajeria:atender_postulaciones`). Los plazos se abren solos: documento observado (subsanación), oferta emitida (aceptación) y beca activada (reporte académico y renovación, con las fechas del calendario del programa en `MS-PRG`).
  - **Qué verificar (criterio de paso):** Sin configuración propia usa 7 y 2 días; al guardar otros días el job los respeta; el recordatorio llega a la bandeja y al correo con la fecha límite y la acción esperada; no se repite para el mismo plazo y día, y no se envía si el `PlazoVigilado` ya está `Cumplido` (documento subsanado, oferta respondida, reporte entregado, renovación solicitada o beca revocada / concluida) (`RN-PLT-06`). Un tipo de plazo desconocido responde `404 TIPO_PLAZO_NO_ENCONTRADO`.

---

### RF-31: Comunicación al comité evaluador · **Responsable:** Integrante 2 · **Microservicio(s):** `MS-PLT` (consumiendo eventos de `MS-POS`) · **Estado en roadmap:** `Implementado`

- [ ] **HU 31.1: Notificación agrupada y confidencial de nuevas asignaciones al evaluador**
  - **Responsable:** Integrante 2
  - **Dónde probar:** UI `/notificaciones` · API `GET /api/v1/notificaciones/mias` y `POST /api/v1/notificaciones/{notificacionId}/lectura` (`MS-PLT`) tras asignar en `MS-POS` (RF-06/RF-39)
  - **Rol / Precondición:** `MIEMBRO_COMITE` (2FA). RabbitMQ activo entre `MS-POS` y `MS-PLT`.
  - **Qué verificar (criterio de paso):** Genera 1 notificación agrupada por operación con `codigoExpediente`, programa, fecha límite y enlace a rúbrica, **sin incluir PII** (nombre, cédula ni ingresos del postulante).

- [ ] **HU 31.2: Configuración y envío de recordatorios preventivos antes del cierre de evaluación**
  - **Responsable:** Integrante 2
  - **Dónde probar:** UI `/administracion/recordatorios` (tipo de plazo `evaluacion-comite`) · API `GET/PUT /api/v1/programas/{programaBecaId}/configuracion-recordatorios/evaluacion-comite` (`MS-PLT`)
  - **Rol / Precondición:** `COORDINADOR_PROGRAMA` (2FA + `mensajeria:atender_postulaciones`).
  - **Qué verificar (criterio de paso):** Guarda días de anticipación por programa; el job envía recordatorio agrupado solo por asignaciones pendientes y cancela automáticamente el plazo al completarse la evaluación o retirarse por conflicto de interés.

---

### RF-32: Mensajería de postulantes y becarios hacia la Fundación · **Responsable:** Integrante 1 · **Microservicio(s):** `MS-PLT` · **Estado en roadmap:** `Implementado`

- [ ] **HU 32.1: Creación de consultas y mensajería en tiempo real lado postulante/becario**
  - **Responsable:** Integrante 1
  - **Dónde probar:** UI `/consultas` · API `POST /api/v1/consultas`, `GET /api/v1/consultas/mias`, `GET/POST /api/v1/consultas/{consultaId}/mensajes` y SignalR `/hubs/consultas` (`MS-PLT`)
  - **Rol / Precondición:** `POSTULANTE` o `BECARIO` (sin 2FA) propietario de la postulación o beca asociada.
  - **Qué verificar (criterio de paso):** Crea consulta ligada a postulación/beca en estado `ABIERTA`, entrega mensajes en tiempo real por SignalR sin recargar y bloquea acceso a consultas ajenas (`403`).

- [ ] **HU 32.2: Bandeja de seguimiento, respuesta en tiempo real y cierre de consultas lado Fundación**
  - **Responsable:** Integrante 1
  - **Dónde probar:** UI `/consultas` · API `GET /api/v1/equipo/consultas`, `GET /api/v1/equipo/consultas/{consultaId}`, `POST .../respuestas`, `POST .../cerrar` (`MS-PLT`)
  - **Rol / Precondición:** `COORDINADOR_PROGRAMA` o personal con 2FA + `mensajeria:atender_postulaciones` / `mensajeria:atender_becas` y alcance del programa.
  - **Qué verificar (criterio de paso):** Al responder pasa a `RESPONDIDA` y llega en tiempo real al estudiante; al cerrar pasa a `CERRADA` (solo lectura) bloqueando nuevos mensajes; soporta control de concurrencia optimista.

---

### RF-33: Reporte de impacto por programa o donante · **Responsable:** Integrante 5 · **Microservicio(s):** `MS-AUD` · **Estado en roadmap:** `Implementado`

- [ ] **HU-33A: Reporte de impacto anonimizado y gestión de consentimiento del becario**
  - **Responsable:** Integrante 5
  - **Dónde probar:** UI `/auditoria/impacto-donantes` y `/mis-becas/consentimientos` · API `GET /api/v1/reportes/donantes/{donanteId}/impacto` y `POST/GET /api/v1/consentimientos`, `GET /api/v1/consentimientos/mios`, `POST /api/v1/consentimientos/{consentimientoId}/revocacion` (`MS-AUD`)
  - **Rol / Precondición:** Reporte: `COORDINADOR_PROGRAMA`, `ADMIN_FINANCIERO` o `DIRECCION` (2FA + `reportes:leer_impacto_donante`). Consentimiento: `BECARIO` (`consentimiento:gestionar_propio`).
  - **Qué verificar (criterio de paso):** Expone número de becarios, ejecución presupuestaria y datos académicos agregados con seudónimos y rango de ingreso (nunca ingreso exacto); solo identifica a un becario si otorgó consentimiento vigente no revocado.

- [ ] **HU-33B: Exportación del reporte de impacto con sello institucional y constancia verificable**
  - **Responsable:** Integrante 5
  - **Dónde probar:** UI `/auditoria/impacto-donantes` (botón de exportación) · API `GET /api/v1/reportes/donantes/{donanteId}/impacto/exportacion` y `GET /api/v1/reportes/exportaciones/{codigoVerificacion}` (`MS-AUD`)
  - **Rol / Precondición:** `COORDINADOR_PROGRAMA` o `DIRECCION` (2FA + `reportes:exportar_impacto_donante`).
  - **Qué verificar (criterio de paso):** Descarga archivo PDF o Excel (hojas protegidas) con sello institucional, fecha de corte y `codigoVerificacion` comprobable posteriormente en `/api/v1/reportes/exportaciones/{codigoVerificacion}`.

---

### RF-34: Reporte consolidado institucional · **Responsable:** Integrante 5 · **Microservicio(s):** `MS-AUD` · **Estado en roadmap:** `Implementado`

- [ ] **HU-34A y HU-34B: Cuadro de mando consolidado institucional y cortes precalculados en segundo plano**
  - **Responsable:** Integrante 5
  - **Dónde probar:** UI `/becas/reportes` pestaña **Institucionales** · API `GET /api/v1/reportes/institucional` (`MS-AUD`)
  - **Rol / Precondición:** `DIRECCION` (2FA + `reportes:leer_institucional`). Proyecciones CQRS alimentadas por eventos en `MS-AUD`.
  - **Qué verificar (criterio de paso):** Retorna `200 OK` con total de postulantes, becarios activos y presupuesto gestionado/desembolsado filtrable por periodo, universidad y carrera, consultado desde esquema CQRS de lectura sin impactar los servicios transaccionales.

---

### RF-35: Trazabilidad y auditoría de decisiones · **Responsable:** Integrante 5 · **Microservicio(s):** `MS-AUD` · **Estado en roadmap:** `Implementado`

- [ ] **HU-35A: Registro automático, inmutable y encadenado de bitácora de decisiones**
  - **Responsable:** Integrante 5
  - **Dónde probar:** Solo API / BD — ejecutar cualquier decisión auditable (ej. emisión/anulación/aceptación en `MS-BEC`, resolución en `MS-POS`, cambio de rol en `MS-PLT`) y verificar consumo en `MS-AUD`
  - **Rol / Precondición:** RabbitMQ activo entre microservicios y `MS-AUD`.
  - **Qué verificar (criterio de paso):** Se inserta `RegistroAuditoria` en esquema `audit` con autor, rol, fecha UTC, estado anterior/nuevo, motivo y `hashRegistro` encadenado; BD bloquea `UPDATE`/`DELETE` mediante trigger (`RN-AUD-01`).

- [ ] **HU-35B: Búsqueda de bitácora y verificación criptográfica de integridad por la Dirección**
  - **Responsable:** Integrante 5
  - **Dónde probar:** UI `/auditoria` (bitácora, detalle y botón de verificación de integridad) · API `GET /api/v1/auditoria/registros` y `GET /api/v1/auditoria/integridad` (`MS-AUD`)
  - **Rol / Precondición:** `DIRECCION` o `AUDITOR_INTERNO` (2FA + `auditoria:leer`).
  - **Qué verificar (criterio de paso):** `/registros` devuelve bitácora paginada y filtrable (solo lectura, sin endpoints de edición/borrado); `/integridad` recalcula hashes SHA-256 de toda la cadena y confirma integridad válida.

---

### RF-36: Exportación de información para auditorías externas · **Responsable:** Integrante 5 · **Microservicio(s):** `MS-AUD` · **Estado en roadmap:** `Implementado`

- [ ] **HU-36A: Configuración y gestión de plantillas de parámetros para auditorías externas**
  - **Responsable:** Integrante 5
  - **Dónde probar:** UI `/auditoria/externa` · API `GET/POST /api/v1/auditoria-externa/plantillas`, `GET/PUT .../plantillas/{plantillaId}`, `POST .../desactivacion` (`MS-AUD`)
  - **Rol / Precondición:** `ADMIN_FINANCIERO`, `DIRECCION` o `AUDITOR_EXTERNO` (**2FA obligatorio** + `auditoria:exportar_externa`).
  - **Qué verificar (criterio de paso):** Crea, actualiza y desactiva plantillas reutilizables con filtros por periodo, programa, donante y universidad; rechaza acceso sin 2FA (`403`).

- [ ] **HU-36B: Generación de paquete descargable con sumas verificadas y hash SHA-256**
  - **Responsable:** Integrante 5
  - **Dónde probar:** UI `/auditoria/externa` · API `POST /api/v1/auditoria-externa/plantillas/{plantillaId}/paquetes` y `GET /api/v1/auditoria-externa/paquetes/{codigoVerificacion}` (`MS-AUD`)
  - **Rol / Precondición:** `ADMIN_FINANCIERO`, `DIRECCION` o `AUDITOR_EXTERNO` (**2FA obligatorio** + `auditoria:exportar_externa`).
  - **Qué verificar (criterio de paso):** Genera paquete descargable verificando sumatoria de desembolsos antes de entregar, registra hash SHA-256 y devuelve constancia verificable por `codigoVerificacion`.

---

### RF-37: Gestión de usuarios internos y sus permisos · **Responsable:** Integrante 1 · **Microservicio(s):** `MS-PLT` (sincroniza Keycloak) · **Estado en roadmap:** `Implementado`

- [ ] **HU 37.1: Gestión dinámica de roles y permisos granulares RBAC**
  - **Responsable:** Integrante 1
  - **Dónde probar:** UI `/administracion/roles` · API `GET /api/v1/permisos`, `GET/POST/PUT/DELETE /api/v1/roles` (`MS-PLT`)
  - **Rol / Precondición:** `DIRECCION` (2FA + `roles:gestionar`). Keycloak admin client (`ascenso-plt-admin`) operativo.
  - **Qué verificar (criterio de paso):** Lista los 9 roles base protegidos (`EsSistema = true`) y 31+ permisos; permite crear/editar roles personalizados sincronizándolos con Keycloak y bloquea eliminar roles de sistema.

- [ ] **HU 37.2: Alta, asignación de alcance por programa, 2FA obligatorio y desactivación de usuarios internos**
  - **Responsable:** Integrante 1
  - **Dónde probar:** UI `/administracion/usuarios` · API `GET/POST /api/v1/usuarios-internos`, `PUT .../asignaciones`, `POST .../desactivar|activar` (`MS-PLT`)
  - **Rol / Precondición:** `DIRECCION` (2FA + `usuarios:asignar_roles`).
  - **Qué verificar (criterio de paso):** Crea usuario interno en `MS-PLT` y Keycloak (con `CONFIGURE_TOTP` si el rol exige 2FA y `programa_ids`), permite actualizar alcance y al desactivar revoca sesiones de inmediato en Keycloak.

---

### RF-38: Gestión del calendario académico institucional · **Responsable:** Integrante 1 · **Microservicio(s):** `MS-PLT` · **Estado en roadmap:** `Implementado`

- [ ] **HU 38.1: Gestión de periodos académicos, secuencia, mutabilidad y contratos internos**
  - **Responsable:** Integrante 1
  - **Dónde probar:** UI `/administracion/calendario` · API `GET/POST/PUT/DELETE /api/v1/periodos-academicos`, `GET /internal/v1/periodos-academicos/actual` (`MS-PLT`)
  - **Rol / Precondición:** `DIRECCION` o `COORDINADOR_PROGRAMA` (2FA + `calendario:gestionar`).
  - **Qué verificar (criterio de paso):** Crea periodos secuenciales (`PROGRAMADO`), controla edición según estado, impide borrar periodos en uso y expone `/internal/v1/periodos-academicos/{id}` a `MS-PRG`/`MS-POS`/`MS-BEC`.

- [ ] **HU 38.2: Activación manual del periodo actual (`C7`) y continuidad de trámites en curso**
  - **Responsable:** Integrante 1
  - **Dónde probar:** UI `/administracion/calendario` (modal de doble confirmación *Activar periodo*) · API `GET /api/v1/periodos-academicos/estado-activacion`, `POST /api/v1/periodos-academicos/{periodoAcademicoId}/activar` (`MS-PLT`)
  - **Rol / Precondición:** `DIRECCION` (2FA + `calendario:activar_periodo`).
  - **Qué verificar (criterio de paso):** Garantiza un único periodo `VIGENTE` a la vez, clausura atómicamente el anterior manteniéndolo consultable y publica `PeriodoAcademicoActivado` sin interrumpir renovaciones en curso.

---

### RF-39: Registro de conflictos de interés · **Responsable:** Integrante 2 · **Microservicio(s):** `MS-POS` · **Estado en roadmap:** `Implementado`

- [ ] **HU 39.1: Declaración de conflicto de interés por parte del evaluador**
  - **Responsable:** Integrante 2
  - **Dónde probar:** UI `/conflictos-interes` · API `POST /api/v1/postulaciones/{postulacionId}/conflictos-interes`, `GET /api/v1/conflictos-interes` (`MS-POS`)
  - **Rol / Precondición:** `MIEMBRO_COMITE` (2FA + `conflictos_interes:gestionar`). Consolidación aún no `CONFIRMADA`.
  - **Qué verificar (criterio de paso):** Registra conflicto irreversible con motivo obligatorio, invalida su asignación/evaluación, reasigna automáticamente (o crea alerta de reemplazo pendiente) y bloquea con `409 CONSOLIDACION_CERRADA` si el ranking ya está confirmado.

- [ ] **HU 39.2: Declaración de conflicto de interés por parte del coordinador y delegación**
  - **Responsable:** Integrante 2
  - **Dónde probar:** UI `/conflictos-interes` · API `POST /api/v1/postulaciones/{postulacionId}/conflictos-interes` y `POST .../conflictos-interes/{conflictoId}/delegacion` (`MS-POS`)
  - **Rol / Precondición:** `COORDINADOR_PROGRAMA` (2FA) para declarar; `DIRECCION` (2FA) para asignar delegado.
  - **Qué verificar (criterio de paso):** Deja el caso en `DELEGACION_PENDIENTE` y bloquea al coordinador con `403 CONFLICTO_INTERES_DECISOR` al intentar resolver casos límite (RF-10) o autorizar excepción de evaluador único (RF-06) sobre esa postulación, sin bloquear otras.

---

### RF-40: Panel de indicadores para dirección · **Responsable:** Integrante 2 · **Microservicio(s):** `MS-AUD` · **Estado en roadmap:** `Implementado`

- [x] **HU 40.1 / Panel de KPIs en tiempo real para Dirección (postulantes, aprobación, presupuesto, becarios en riesgo)**
  - **Responsable:** Integrante 2
  - **Dónde probar:** UI `/indicadores` · API `GET /api/v1/indicadores/direccion` (`IndicadoresDireccionController`) y SignalR `/hubs/indicadores-direccion` (`IndicadoresDireccionHub`) en `MS-AUD`
  - **Rol / Precondición:** `DIRECCION` (2FA + política `IndicadoresDireccion`). Proyección CQRS `IndicadorDireccion` (migración `20261225190555_IndicadoresDireccion`) y hub SignalR activos en `MS-AUD`.
  - **Qué verificar (criterio de paso):** Muestra KPIs ejecutivos globales y desglose por programa, periodo y moneda actualizados en vivo por eventos vía SignalR sin recargar la página y sin competir con los servicios transaccionales.

---

## C. Rutas rápidas de prueba por orden de flujo E2E

> Secuencia recomendada para ejecutar una demostración en vivo de principio a fin sin chocar con precondiciones. Los pasos marcados con **`⭐ INTEGRANTE 3`** corresponden directamente a tu módulo.

1. **Plataforma base (`MS-PLT` — Integrante 1)**
   - `/login` → Iniciar sesión con Keycloak (`DIRECCION` con 2FA TOTP).
   - `/administracion/calendario` (`RF-38`) → Crear/verificar periodo académico `VIGENTE` (ej. `2026-2`).
   - `/administracion/roles` y `/administracion/usuarios` (`RF-37`) → Verificar roles RBAC y usuarios internos con alcance por programa.

2. **⭐ INTEGRANTE 3 — Configuración de Fondos, Convenios y Programas (`MS-PRG`)**
   - `/donantes` (`RF-13`) → Crear donante y registrar aporte con comprobante PDF en Firebase Storage Emulator.
   - `/universidades` (`RF-14`) → Crear universidad aliada con convenio PDF vigente, agregar carrera elegible y costo de matrícula vigente.
   - `/programas` (`RF-11`) → Wizard 3 pasos: crear programa, asignar presupuesto desde el donante, configurar elegibilidad/permanencia → verificar estado `CONFIGURADO`.
   - `/presupuesto` (`RF-12`) → Confirmar balance inicial en tiempo real y movimiento inmutable de asignación.

3. **Convocatoria, Postulación y Evaluación (`MS-PRG` + `MS-POS` + `MS-PLT` — Integrantes 1 y 2)**
   - `/convocatorias` (`RF-02` HU 2.1 + `RF-03` HU 3.1 — Integrante 1) → Crear convocatoria para el programa configurado, añadir documentos requeridos y publicar.
   - Swagger `MS-POS` (`RF-01`, `RF-02` HU 2.2, `RF-03` HU 3.2–3.4, `RF-04`, `RF-05` — Integrante 1) → Registrar postulante (`POSTULANTE`), crear borrador, subir documentos, enviar (verificar elegibilidad automática) y aprobar documentos para pasar a `EN_EVALUACION`.
   - `/rubricas` (`RF-07` — Integrante 2) → Crear rúbrica con suma `100%` y publicar.
   - `/comites` (`RF-06` — Integrante 2) → Conformar comité y asignar evaluadores (o excepción de evaluador único).
   - `/evaluaciones`, `/conflictos-interes`, `/ranking`, `/notificaciones` y `/administracion/recordatorios` (`RF-08`, `RF-31`, `RF-39`, `RF-09`, `RF-10` — Integrante 2) → Registrar puntuaciones, revisar avisos/recordatorios del comité, declarar o delegar conflictos de interés, consolidar, resolver empates si aplica y **confirmar ranking** (deja la postulación adjudicable).

4. **⭐ INTEGRANTE 3 — Otorgamiento, Aceptación y Compromiso (`MS-BEC` ↔ `MS-PRG` ↔ `MS-POS` ↔ `MS-AUD`)**
   - `/becas/otorgamiento` y `/becas/ofertas` (`RF-15`) → Como `COORDINADOR_PROGRAMA`, emitir carta/oferta formal → verificar reserva en `/presupuesto` (`MS-PRG`) y beca `OTORGADA`. *(Opcional: probar anulación en otra oferta para demostrar liberación de cupo).*
   - `/becas/ofertas` (`RF-16`) → Cambiar a usuario `POSTULANTE` y **Aceptar oferta** → verificar beca `ACTIVA` y reserva activada en `/presupuesto`. *(Opcional: probar rechazo en segunda oferta).*
   - `/becas/otorgadas` (`RF-17`) → Como `BECARIO`, subir PDF de compromiso firmado; volver como `COORDINADOR_PROGRAMA` y aprobar compromiso → verificar habilitación para desembolso.

5. **Desembolsos, Seguimiento y Pausas (`MS-BEC` — Integrantes 4 y 5)**
   - `/becas/desembolsos` (`RF-19`, `RF-20`), `/becas/otorgadas` (`RF-21`, `RF-22`), `/becas/reportes` (`RF-24`, `RF-25`), `/becas/renovaciones` (`RF-26`), `/becas/pausas` (`RF-27`) → Confirmar un pago con OTP y revisar la permanencia. Solicitar la renovación desde `/mis-becas` y verificar la continuidad tras su aprobación. Usar becas distintas para suspensión, revocación y pausa.
   - `/presupuesto` → **Reporte financiero** (`RF-23`) → Comparar los importes y cupos del mismo corte con el balance y descargar el Excel.

6. **⭐ INTEGRANTE 3 + Integrante 5 — Historial E2E, Reportería y Auditoría (`MS-AUD`)**
   - **`⭐ INTEGRANTE 3` (`RF-18`) + Integrante 5 (`RF-28`)** → `/becas/historial` → Verificar que los eventos de `RF-15`, `RF-16` y `RF-17` llegaron por RabbitMQ a `MS-AUD`, consultar la ficha por persona/programa/periodo y comprobar vista personal (`BECARIO`).
   - `/auditoria/impacto-donantes`, `/becas/reportes` (pestaña institucional), `/auditoria` y `/auditoria/externa` (`RF-33`, `RF-34`, `RF-35`, `RF-36` — Integrante 5) → Consultar reporte de impacto anonimizado y exportación con sello, panel institucional CQRS, bitácora inmutable con verificación de integridad, y generación de paquete de auditoría externa con 2FA.
   - `/notificaciones` y `/administracion/recordatorios` (`RF-29`, `RF-30` — Integrante 5) → Tras los pasos anteriores, entrar como el postulante o becario y ver en la bandeja los avisos de cada hito con su acción esperada; como coordinación, elegir un tipo de plazo del becario y cambiar sus días de recordatorio.
   - `/indicadores` (`RF-40` — Integrante 2) → Verificar KPIs ejecutivos en tiempo real para `DIRECCION` alimentados por eventos en `MS-AUD`.
   - `/consultas` (`RF-32` — Integrante 1) → Probar consulta contextual de postulante/becario y respuesta del equipo en tiempo real.
