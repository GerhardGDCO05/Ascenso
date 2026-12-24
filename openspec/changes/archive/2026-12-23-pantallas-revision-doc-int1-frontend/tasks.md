# Tareas: Fase 4 — Bandeja y Visor de Revisión Documental y Anulación de Elegibilidad

## Grupo 1 — Backend `MS-POS`: Consultas de Equipo y Visor Binario
- [x] **1.1** Extender `IAlmacenamientoArchivosBorrador` con `AbrirLecturaAsync` y `ResultadoLecturaArchivo`, implementándolo en `AlmacenamientoLocalArchivosBorrador` (validando ruta dentro del directorio base) y en `AlmacenamientoFirebaseArchivosBorrador` (`DescargarAsync`).
- [x] **1.2** Extender `IPostulacionRepository` y `PostulacionRepository` con método paginado/filtrable (`convocatoriaId`, `estado`, `busqueda`, `programasAutorizados`, `pagina`, `tamanioPagina`) y `ObtenerPostulanteResumen` sin N+1.
- [x] **1.3** Crear política PBAC `LecturaPostulacionesEquipo` (`postulaciones:leer_todas` o `postulaciones:revisar_documentos`) en `PoliticasAutorizacionDocumentosPostulacion.cs` y registrarla en `Program.cs`.
- [x] **1.4** Implementar `ListarPostulacionesEquipoQuery` (`DTOs`, `Validator`, `Handler`), extender `ObtenerMiPostulacionQuery` para acceso administrativo con `programa_ids` y resumen `Postulante`, e implementar `ObtenerArchivoDocumentoPostulacionQuery` (con soporte de `?version=N`).
- [x] **1.5** Exponer `GET /api/v1/postulaciones` y `GET /api/v1/postulaciones/{postulacionId}/documentos/{documentoRequeridoId}/archivo` en `PostulacionesController.cs` y actualizar `GET /api/v1/postulaciones/{postulacionId}` y `DependencyInjection.cs`.
- [x] **1.6** Agregar pruebas unitarias (Domain/Application) y de integración (usando relojes deterministas `FakeTimeProvider`), revisar **todas** las fábricas de `Ascenso.Postulaciones.IntegrationTests/` y ejecutar `dotnet build -c Release --warnaserror`, `dotnet format --verify-no-changes` (archivos tocados) y `dotnet test ... -c Release` completo en verde.

## Grupo 2 — Infraestructura Frontend: Navegación, Seguridad y Capa API
- [x] **2.1** Crear `frontend/src/components/admision/admision-subnav.tsx` (animación deslizante igual a `AdministracionSubnav`) e integrarlo en `/convocatorias`.
- [x] **2.2** Proteger `/postulaciones` y `/postulaciones/:path*` en `frontend/src/middleware.ts` dentro de `RUTAS_SOLO_EQUIPO_INTERNO` y `config.matcher`.
- [x] **2.3** Crear `frontend/src/lib/api/ms-pos/revision-postulaciones.types.ts` y `frontend/src/lib/api/ms-pos/revision-postulaciones.service.ts` 1:1 con `MS-POS` sobre `/api/proxy/postulaciones/...`.

## Grupo 3 — Pantalla 1: Bandeja de Revisión (`/postulaciones`)
- [x] **3.1** Crear ruta `frontend/src/app/(dashboard)/postulaciones/page.tsx` y componente `frontend/src/components/admision/postulaciones-bandeja-view.tsx` respetando las capturas aprobadas de Stitch y `docs/design_system.md`.
- [x] **3.2** Implementar filtros (convocatoria por nombre desde `MS-PRG`, estado, búsqueda por código/nombre/cédula), tabla paginada con progreso documental y alertas de subsanación/plazo vencido, `Skeleton`, `EmptyState` y `ProblemAlert` humanizado.

## Grupo 4 — Pantalla 2: Visor de Expediente y Revisión (`/postulaciones/[id]`)
- [x] **4.1** Crear ruta `frontend/src/app/(dashboard)/postulaciones/[id]/page.tsx` y componente `frontend/src/components/admision/expediente-revision-view.tsx` con cabecera, breadcrumb y datos del postulante/convocatoria.
- [x] **4.2** Implementar espacio de 2 columnas: lista de documentos (con nombres reales desde `MS-PRG`) y visor embebido PDF/imagen consumiendo `/archivo?version=N`, selector de versiones históricas y enlace de respaldo para abrir en pestaña nueva.
- [x] **4.3** Implementar acciones **Aprobar**, modal **Rechazar documento** (`noValidate`, motivo obligatorio + fecha límite futura) y modal **Reabrir plazo de subsanación** (justificación ≥ 10 caracteres + nueva fecha límite futura), refrescando el expediente real tras cada operación.
- [x] **4.4** Implementar bloque **Verificación de elegibilidad** humanizado, modal **Anular dictamen por excepción** (`RF-04`, `versionEsperada`, manejo `409 Conflict` con recarga y aviso limpio de 2FA) e **Historial de estados** al pie.

## Grupo 5 — Auditoría, Verificación en Vivo y Cierre
- [x] **5.1** Probar flujo completo en vivo (bandeja, visor PDF/imagen, historial de versiones, aprobar, rechazar, reabrir, anular elegibilidad) con datos reales en local.
- [x] **5.2** Ejecutar auditoría de Lenguaje Ubicuo (cero UUIDs, cero `(DEC-XX)`, cero `Keycloak`/`TOTP`/`SNAKE_CASE` visible, `humanizarErrorServidor` + `ProblemAlert ocultarMetadatosTecnicos`).
- [x] **5.3** Ejecutar auditoría técnica (sin llamadas directas `localhost:500x`, sin contaminación de `.gitignore` ni `Validar2Fa=false` en repo, restaurar `package-lock.json` si aplica).
- [x] **5.4** Detener servidores locales, correr `npm run typecheck`, `npm run lint`, `npm run build` y `openspec validate pantallas-revision-doc-int1-frontend --strict` (todos exit 0) antes de proponer commit.

## Correcciones de Auditoría
- [x] **A.1** Introducir máquina de estados declarativa (`MaquinaEstadosPostulacion`) + punto único `TransicionarEstado(...)` en `Postulacion` con prueba de arquitectura (`EncapsulamientoTests`) y ciclo de vida completo (`MaquinaEstadosPostulacionTests`), registrando todas las transiciones en `HistorialEstados` y emitiendo/publicando `PostulacionElegibleParaEvaluacionEvento` al aprobar el último documento obligatorio.
- [x] **A.2** Validar en `MS-POS` (`422`) y en `DateTimePicker` reutilizable los topes de fecha de la convocatoria (`<= FechaLimiteSubsanacionDocumentos` en rechazo y `<= FechaCierreEvaluacion` en reapertura, mínimo desde mañana).
- [x] **A.3** Alinear alcance por programa (`programa_ids`) y PBAC en `AprobarDocumento`, `RechazarDocumento`, `ReabrirSubsanacion` y `ObtenerVerificacionElegibilidad`, y filtrar `Topbar` / `AdmisionSubnav` por permisos reales.
- [x] **A.4** Corregir representación de prórroga activa (`NO_SUBSANADO` descongelado y vigente) en `PostulacionMapeador.AEquipoResumenDto` y en `expediente-revision-view.tsx` (ocultar botón de reapertura cuando no aplica, badge/banner ámbar **Prórroga activa** y barra inferior coherente).
- [x] **A.5** Mejorar UX de revisión documental: banner superior de modo solo lectura, `<select>` de versiones históricas, modal de confirmación al aprobar con alerta de opcionales pendientes y humanización de enums `SNAKE_CASE` en `humanizarErrorServidor`.
- [x] **A.6** Actualizar `.agents/skills/implementar-hu-ascenso/SKILL.md` e `implementar-frontend-ascenso/SKILL.md` con reglas generalizadas de diseño preventivo (máquinas de estados, reutilización) y auditoría funcional end-to-end.
