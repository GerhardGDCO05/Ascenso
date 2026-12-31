# Tasks

## 1. Backend MS-BEC — Grupo 1: Dominio y Contratos de Lectura

- [x] 1.1 Extender de forma retrocompatible `BecaActivadaEvento` y el payload de integración `BecaActivada` agregando `Guid? PostulanteEstudianteId = null` al final; poblarlo en `Beca.AceptarOferta(...)` y actualizar `MapeadorEventosIntegracion` sin exponer PII. Verificación: `dotnet test` de `Ascenso.Becas.Domain.Tests` en `Release` con 0 fallos.
- [x] 1.2 Definir los DTOs y filtros inmutables de lectura en `Ascenso.Becas.Application/`: `DesembolsoListadoDto`, `DatosPagoResumenDto`, `RenovacionResumenDto`, `PausaResumenDto`, `ReporteAcademicoResumenDto` y sus filtros paginados (`pagina >= 1`, `tamanoPagina` en `1..50`), confirmando que no se requieren migraciones EF Core y que `DatosPagoResumenDto` nunca expone `NumeroCuentaCifradoAesGcm` ni el número de cuenta completo. Verificación: `dotnet build Apps/services/ms-becas/Ascenso.Becas.Application/Ascenso.Becas.Application.csproj -c Release --warnaserror` en verde.

## 2. Backend MS-BEC — Grupo 2: Aplicación (CQRS-Lite + Pruebas Unitarias)

- [x] 2.1 Ampliar los puertos de lectura necesarios (`IConsultasBeca` o puertos dedicados por módulo) con `ListarDesembolsosAsync`, `ListarDatosPagoAsync`, `ListarRenovacionesAsync`, `ListarPausasAsync` y `ListarReportesAcademicosAsync` recibiendo `CancellationToken` por defecto. Verificación: compilación limpia de `Ascenso.Becas.Application`.
- [x] 2.2 Implementar las Queries, Validators (`pagina >= 1`, `tamanoPagina` en `1..50`, enums válidos) y Handlers CQRS-Lite para desembolsos, datos de pago seguros, renovaciones, pausas y reportes académicos, registrándolos en DI. Verificación: `dotnet build` de `Application` en `Release --warnaserror` sin advertencias.
- [x] 2.3 Agregar pruebas unitarias en `Ascenso.Becas.Application.Tests` con Fakes/Stubs (cero `Verify` en consultas) cubriendo paginación, valores límite (`pagina=0`, `pagina=1`, `tamanoPagina=50`, `tamanoPagina=51`), filtros y compatibilidad de `BecaActivada` con `PostulanteEstudianteId`. Verificación: `Application.Tests` y `ArchitectureTests` en `Release` con 0 fallos.

## 3. Backend MS-BEC — Grupo 3: Infraestructura (EF Core + PostgreSQL real)

- [x] 3.1 Implementar las consultas `AsNoTracking()` con `EF.Functions.ILike`, *joins* sin N+1 y `Skip`/`Take` en PostgreSQL para desembolsos (proyectando `incidenciaAbiertaId` abierta), datos de pago (sin exponer ciphertext ni cuenta completa), renovaciones, pausas y reportes académicos (proyectando `evaluacion` cuando exista). Verificación: `dotnet build` de `Infrastructure` en `Release --warnaserror` limpio.
- [x] 3.2 Actualizar todos los dobles/implementaciones en `tests/` y agregar pruebas de integración PostgreSQL 17 real para los 5 listados/consultas (filtros combinados, insensibilidad a mayúsculas, orden determinista, `incidenciaAbiertaId` y paginación exacta). Verificación: pruebas de persistencia en `IntegrationTests` en verde.

## 4. Backend MS-BEC — Grupo 4: API REST, Seguridad, OpenAPI y CI

- [x] 4.1 Exponer los endpoints con documentación OpenAPI y autorización fail-closed reutilizando/extendiendo `ResolvedorAlcanceListado`: `GET /api/v1/becas/desembolsos` y `GET /api/v1/becas/{becaId}/datos-pago` en `DesembolsosController` (habilitando `DIRECCION` solo en lectura sin abrir escrituras financieras), `GET /api/v1/becas/renovaciones` en `RenovacionesController`, `GET /api/v1/pausas` en `PausasController` (con `urlSoportePdf` resuelta) y `GET /api/v1/becas/reportes-academicos` en `ReportesAcademicosController` (con `urlComprobanteNotasFirebase` resuelta y soporte fail-closed para `ENLACE_UNIVERSIDAD`). Verificación: compilación `--warnaserror` y esquemas OpenAPI válidos.
- [x] 4.2 Agregar pruebas HTTP en `IntegrationTests` verificando `200`, `400`, `401`, `403` (claim ausente, programa ajeno, `DIRECCION` denegada en `POST` de desembolsos, `BECARIO` intacto en `CompromisosController`), auditar todas las fábricas `WebApplicationFactory<Program>` de `MS-BEC` y ejecutar los 5 pasos exactos de CI (`restore --locked-mode`, `build Release --warnaserror`, `format --verify-no-changes`, pruebas unitarias/arquitectura y suite completa `IntegrationTests` en `Release`). Verificación: 100% en verde.

## 5. Backend MS-PLT — Grupo 5: Puertos de Dominio (Keycloak)

- [x] 5.1 Ampliar `ISincronizadorUsuariosKeycloak` con el enum `ResultadoAsignacionRolExterno` (`Asignado`, `YaTeniaRol`, `UsuarioNoEncontrado`) y el método `AsignarRolRealmPorPostulanteIdAsync(Guid postulanteId, string codigoRol, CancellationToken ct = default)`. Verificación: `dotnet build Apps/services/ms-plt/Ascenso.Plataforma.Domain/Ascenso.Plataforma.Domain.csproj -c Release --warnaserror` en verde.

## 6. Backend MS-PLT — Grupo 6: Aplicación (Caso de uso + Pruebas Unitarias)

- [x] 6.1 Implementar `ProcesarBecaActivadaCommand`, `ProcesarBecaActivadaResultado` y `ProcesarBecaActivadaCommandHandler` con deduplicación por `EventId` vía `IEventoIntegracionProcesadoRepository`, advertencias terminales ante `postulanteEstudianteId` nulo/vacío o `UsuarioNoEncontrado` y propagación de `DependenciaNoDisponibleException` ante fallos transitorios sin registrar el evento como procesado. Verificación: compilación limpia de `Ascenso.Plataforma.Application`.
- [x] 6.2 Agregar pruebas unitarias en `Ascenso.Plataforma.Application.Tests` con Fakes/Spies cubriendo: asignación exitosa, rol ya asignado, evento duplicado, `postulanteEstudianteId` ausente, usuario no encontrado y propagación de error transitorio sin persistir deduplicación. Verificación: `Application.Tests` y `ArchitectureTests` en `Release` con 0 fallos.

## 7. Backend MS-PLT — Grupo 7: Infraestructura (Keycloak HTTP + MassTransit/RabbitMQ)

- [x] 7.1 Implementar `AsignarRolRealmPorPostulanteIdAsync` en `SincronizadorUsuariosKeycloakHttp` (búsqueda por atributo exacto `postulante_id` y `POST .../role-mappings/realm` estrictamente aditivo sin revocar sesiones ni alterar `POSTULANTE` o roles técnicos) y no-op en `SincronizadorUsuariosKeycloakSinOperacion`. Verificación: compilación limpia de `Infrastructure`.
- [x] 7.2 Crear el contrato local `BecaActivadaMensaje` (con `[MessageUrn]` exacto de `MS-BEC`), `BecaActivadaConsumidor` y registrar la cola dedicada `ms-plt.asignacion-rol-becario` (`ConfigureConsumeTopology = false`, `endpoint.Bind("Ascenso.Becas:BecaActivada")` y `UseMessageRetry` exponencial) en `DependencyInjection.cs`. Verificación: `dotnet build` de `Ascenso.Plataforma.sln` en `Release --warnaserror` sin advertencias.

## 8. Backend MS-PLT — Grupo 8: Pruebas de Integración Reales y CI

- [x] 8.1 Agregar pruebas de integración reales (`WireMock.Net` para Keycloak Admin API + `MassTransit.Testing` + PostgreSQL 17 real) verificando asignación aditiva de `BECARIO`, coincidencia exacta de `postulante_id`, idempotencia por `EventId`, advertencias sin bucle infinito y reintento ante `503`/timeout. Auditar todas las fábricas `WebApplicationFactory<Program>` de `MS-PLT`.
- [x] 8.2 Ejecutar los 5 pasos exactos de `.github/workflows/ci-cd.yml` para `Apps/services/ms-plt/Ascenso.Plataforma.sln` (`restore --locked-mode`, `build Release --warnaserror`, `format --verify-no-changes`, unitarias/arquitectura y suite completa `IntegrationTests` en `Release`). Verificación: 100% en verde.

## 9. Frontend — Pantalla 1: Capa API y `/becas/desembolsos`

- [x] 9.1 Actualizar `frontend/src/lib/api/ms-becas/` (`types.ts`, `desembolsos.service.ts`, `renovaciones.service.ts`, `pausas.service.ts`, `reportes-academicos.service.ts`) con los nuevos contratos `GET` de `MS-BEC`, y crear `frontend/src/lib/api/ms-aud/reportes.service.ts` para `GET /api/v1/reportes/institucional`. Verificación: `npm --prefix frontend run typecheck` y `lint` en verde.
- [x] 9.2 Rediseñar `/becas/desembolsos` según captura PNG de Stitch: bandeja paginada real contra `GET /api/v1/becas/desembolsos`, programación eligiendo beca/periodo por nombre, datos de pago con OTP (`MS-PLT`), ejecución eligiendo cuenta desde `GET /{becaId}/datos-pago`, resolución de incidencia usando `incidenciaAbiertaId`, reintento y confirmación OTP, validaciones en vivo (`lib/validation/*`) y errores humanizados sin UUIDs. Verificación: auditoría + `typecheck` y `lint` en verde.

## 10. Frontend — Pantalla 2: `/becas/renovaciones`

- [x] 10.1 Rediseñar `/becas/renovaciones` según captura PNG de Stitch: listado paginado real contra `GET /api/v1/becas/renovaciones`, filtros legibles por programa/periodo/estado, drawer de detalle y evaluación con confirmación + validación en vivo sin UUIDs. Verificación: auditoría + `typecheck` y `lint` en verde.

## 11. Frontend — Pantalla 3: `/becas/pausas`

- [x] 11.1 Rediseñar `/becas/pausas` según captura PNG de Stitch: listado paginado real contra `GET /api/v1/pausas`, descarga de soporte PDF, dictamen (aprobación con `fechaRevisionObligatoria` acotada / rechazo) y reactivación seleccionando reporte académico desde `GET /api/v1/becas/reportes-academicos?becaId=...`, sin UUIDs. Verificación: auditoría + `typecheck` y `lint` en verde.

## 12. Frontend — Pantalla 4: `/becas/historial` y `/becas/historial/[id]`

- [x] 12.1 Rediseñar `/becas/historial` (directorio paginado contra `MS-AUD` `GET /api/v1/historial/becarios` enriquecido con códigos/nombres de `MS-BEC`, `MS-PRG` y `MS-PLT`) y crear `/becas/historial/[id]` (`src/app/(dashboard)/becas/historial/[id]/page.tsx`) consumiendo `GET /api/v1/historial/becarios/{postulanteId}` con línea de tiempo paginada y alertas de doble beneficio, sin UUIDs visibles. Verificación: auditoría + `typecheck` y `lint` en verde.

## 13. Frontend — Pantalla 5: `/becas/reportes`

- [x] 13.1 Rediseñar `/becas/reportes` según captura PNG de Stitch con dos pestañas alineadas al DDD: **Seguimiento Académico** (`MS-BEC` `GET /api/v1/becas/reportes-academicos` + evaluar/confirmar/aplicar consecuencia con OTP en revocación) y **Reportes Institucionales** (`MS-AUD` `GET /api/v1/reportes/institucional` con filtros reales por Programa, Periodo, Universidad y Carrera), retirando el uso de stubs inexistentes. Verificación: auditoría + `typecheck` y `lint` en verde.

## 14. Frontend — Pantalla 6: Trámites del becario en `/mis-becas`

- [x] 14.1 Integrar en `frontend/src/components/becas/mis-becas-view.tsx` los 3 flujos del becario sin UUIDs (`solicitarRenovacion`, `solicitarPausa`, `registrarReporteAcademico`, tomando contratos de referencia de `components/postulante/mis-becas-view.tsx`) con selectores de Periodo (`MS-PLT`) y Universidad Aliada (`MS-PRG`), lectura de sus propias solicitudes/reportes por `becaId`, validación en vivo y preservación de las guardas RBAC de `roles-portal.ts` y `beca-session.ts`. Verificación: auditoría + `typecheck` y `lint` en verde.

## 15. Verificación Integrada en Vivo, Auditoría Final y Cierre

- [x] 15.1 Levantar servicios locales (`MS-PLT`, `MS-PRG`, `MS-POS`, `MS-BEC`, `MS-AUD`, `next dev`) y probar de extremo a extremo las 6 vistas y el flujo real RabbitMQ + Keycloak de aceptación de oferta → asignación automática del rol `BECARIO` (validando logs y estado en Keycloak local).
- [x] 15.2 Ejecutar auditoría final (lenguaje ubicuo, cero UUIDs visibles, cero fugas técnicas, `Validar2Fa` intacto en repo, `.gitignore` raíz local excluido), detener daemons locales y correr `npm --prefix frontend run typecheck`, `lint`, `build`, `node --test frontend/src/lib/auth/roles-portal.test.mjs` y `openspec validate rf19-rf27-int1-msbeca --strict`. Verificación: todos con código `0`.
- [x] 15.3 Proponer título y descripción detallada del commit al usuario, esperar confirmación explícita, commitear con `git commit -F`, hacer push y entregar el enlace del PR hacia `develop`.
