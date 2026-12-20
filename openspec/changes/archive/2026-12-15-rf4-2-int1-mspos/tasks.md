# Tareas de Implementación: HU 4.2 (`rf4-2-int1-mspos`)

> **Regla operativa:** ejecutar estrictamente grupo por grupo. No tocar `ms-prg`, `ms-becas` ni módulos del Integrante 2. Seguir `docs/est_ndar_de_testing_net_ddd_hexagonal .md` y `.agents/rules/ms-postulaciones-verificacion-y-ci.md`.

---

## 1. Dominio: excepción `403`, evento sin PII socioeconómica, textos legibles y pruebas puras

- [x] 1.1 **Crear excepción de dominio `AccesoVerificacionElegibilidadDenegadoException` (`Domain/Excepciones/AccesoVerificacionElegibilidadDenegadoException.cs`):**
  - Heredar de `DomainException`.
  - Constructor por defecto con `mensaje = "No tiene permisos para consultar el dictamen de verificación de elegibilidad de esta postulación."`, `codigo = "ACCESO_VERIFICACION_ELEGIBILIDAD_DENEGADO"`, `estadoHttp = 403`.
  - Usar *file-scoped namespace* `Ascenso.Postulaciones.Domain.Excepciones`.

- [x] 1.2 **Sanitizar `PostulacionDictaminadaNoElegibleEvento` para garantizar cero PII socioeconómica (Criterio 3 / DDD §6.1):**
  - En `Domain/Postulaciones/Eventos/PostulacionDictaminadaNoElegibleEvento.cs`:
    - Reemplazar `string MotivoNoElegibilidad` por:
      - `IReadOnlyList<CodigoReglaElegibilidad> CodigosReglasIncumplidas`
      - `string ResumenSinPii`
      - `string UrlAccion`
      - `bool PermiteConsultaMensajeria`
      - `int VersionAgregado`
    - Conservar `EventoId` (heredado de `EventoDominio`), `PostulacionId`, `CodigoPostulacion`, `PostulanteId`, `ConvocatoriaId`, `CausaNoElegibilidad`, `FechaDictamen`.
  - En `Domain/Postulaciones/Agregados/Postulacion.cs` dentro de `AplicarVerificacionElegibilidad(...)`:
    - Calcular `codigosIncumplidos = verificacion.ReglasEvaluadas.Where(r => r.EsExcluyente && !r.Cumple).Select(r => r.Codigo).ToArray()`.
    - Emitir `PostulacionDictaminadaNoElegibleEvento` con:
      - `codigosReglasIncumplidas`: `codigosIncumplidos`
      - `resumenSinPii`: `"Tu postulación fue dictaminada como No elegible por incumplimiento de requisitos básicos de la convocatoria. Ingresa al portal para ver el detalle completo o comunicarte con la Fundación."`
      - `urlAccion`: `$"/postulaciones/{Id}/verificacion-elegibilidad"`
      - `permiteConsultaMensajeria`: `true`
      - `versionAgregado`: `Version` (después de `ActualizarAuditoria(...)`).

- [x] 1.3 **Pulir textos legibles en español de `valorObtenido` en `MotorElegibilidadBasica.cs`:**
  - En `Domain/Postulaciones/Servicios/MotorElegibilidadBasica.cs`:
    - En `EvaluarUniversidad`: usar `$"{universidad.Nombre} ({universidad.Estado.ACodigo()}, {(universidad.TieneConvenioVigente ? "convenio vigente" : "sin convenio vigente")})"`.
    - En `EvaluarCarrera`: usar `carrera is null ? "Carrera no registrada en la universidad" : $"{carrera.Nombre} ({(carrera.Activa ? "activa" : "inactiva")})"`.

- [x] 1.4 **Actualizar y agregar pruebas unitarias en `Domain.Tests`:**
  - En `tests/Ascenso.Postulaciones.Domain.Tests/Postulaciones/VerificacionElegibilidadPostulacionTests.cs`:
    - Actualizar la prueba de dictamen `NO_ELEGIBLE` para verificar que `PostulacionDictaminadaNoElegibleEvento` tiene `EventoId != Guid.Empty`, `CodigosReglasIncumplidas` con los códigos exactos, `UrlAccion == $"/postulaciones/{postulacion.Id}/verificacion-elegibilidad"`, `PermiteConsultaMensajeria == true`, `VersionAgregado == postulacion.Version`.
    - Agregar prueba dedicada `AplicarVerificacionElegibilidad_PorExcesoIngresoFamiliar_EventoNoContieneMontosNiDatosFamiliares` verificando explícitamente que ni `ResumenSinPii` ni `UrlAccion` contienen los montos (`"1500"`, `"1000"`).
    - Agregar prueba para `AccesoVerificacionElegibilidadDenegadoException` verificando `EstadoHttp == 403` y `Codigo == "ACCESO_VERIFICACION_ELEGIBILIDAD_DENEGADO"`.
  - Ejecutar: `dotnet test Apps\services\ms-postulaciones\tests\Ascenso.Postulaciones.Domain.Tests\Ascenso.Postulaciones.Domain.Tests.csproj --configuration Release /p:TreatWarningsAsErrors=true`.

---

## 2. Aplicación: vista contextualizada de elegibilidad, control de acceso `403`, sobre `EventoIntegracion<T>` y pruebas

- [x] 2.1 **Enriquecer `VerificacionElegibilidadDto` y `PostulacionMapeador` (Criterios 1 y 2):**
  - En `Application/Postulaciones/DTOs/PostulacionDtos.cs`, agregar a `VerificacionElegibilidadDto`:
    - `string EstadoPostulacion`
    - `string? CausaNoElegibilidad`
    - `IReadOnlyList<DetalleReglaEvaluadaDto> ReglasIncumplidas`
    - `string MensajeEstadoPostulante`
    - `bool PuedeConsultarFundacion`
    - `string? UrlCanalConsultas`
  - En `Application/Postulaciones/DTOs/PostulacionMapeador.cs`:
    - Actualizar `ADto(this VerificacionElegibilidad verificacion, Postulacion postulacion)` para poblar:
      - `EstadoPostulacion = postulacion.Estado.ACodigo()`
      - `CausaNoElegibilidad = postulacion.CausaNoElegibilidad?.ACodigo()`
      - `ReglasIncumplidas`: cuando `verificacion.EsElegible` es `false`, filtrar `verificacion.ReglasEvaluadas.Where(r => r.EsExcluyente && !r.Cumple).Select(r => r.ADto()).ToArray()`; cuando es `true`, devolver arreglo vacío `[]`.
      - `MensajeEstadoPostulante`:
        - `EstadoPostulacion.NoElegible` + `CausaNoElegibilidad.ReglaElegibilidad`: `"Tu postulación fue dictaminada como No elegible por incumplimiento de uno o más requisitos básicos de la convocatoria. Revisa el detalle de reglas incumplidas o contacta a la Fundación si consideras que existe un error o caso límite."`
        - `EstadoPostulacion.EnVerificacion` + `verificacion.AnuladaPorCoordinador`: `"El dictamen previo de no elegibilidad fue anulado por el coordinador del programa. Tu postulación se encuentra en verificación."`
        - `EstadoPostulacion.EnVerificacion`: `"Tu postulación superó la verificación automática de requisitos básicos y se encuentra pendiente de revisión documental."`
        - `EstadoPostulacion.EnEvaluacion`: `"Tu postulación superó la verificación automática de elegibilidad y avanzó a la etapa de evaluación."`
        - Otros estados: `"El resultado de verificación automática de tu postulación fue registrado."`
      - `PuedeConsultarFundacion`: `postulacion.Estado == EstadoPostulacion.NoElegible && postulacion.CausaNoElegibilidad == CausaNoElegibilidad.ReglaElegibilidad`.
      - `UrlCanalConsultas`: si `PuedeConsultarFundacion`, `$"/postulaciones/{postulacion.Id}/consultas"`; si no, `null`.
    - Actualizar `postulacion.ADto(...)` para llamar `postulacion.UltimaVerificacionElegibilidad?.ADto(postulacion)`.

- [x] 2.2 **Crear contrato canónico `EventoIntegracion<TPayload>` y `PostulacionDictaminadaNoElegiblePayload` (Criterio 3 / DDD §6.1):**
  - Crear `Application/IntegracionEventos/EventoIntegracion.cs` (alineado con `ms-becas` y DDD §6.1):
    - `EventId` (`eventId`), `OccurredAt` (`occurredAt`), `CorrelationId` (`correlationId`), `Producer` (`producer`), `AggregateId` (`aggregateId`), `AggregateVersion` (`aggregateVersion`), `AccionEsperada` (`accionEsperada`, ignorado si es `null`), `Payload` (`payload`).
  - Crear `Application/IntegracionEventos/PostulacionDictaminadaNoElegiblePayload.cs`:
    - Propiedades JSON en camelCase: `postulacionId`, `codigoPostulacion`, `postulanteId`, `convocatoriaId`, `causaNoElegibilidad`, `codigosReglasIncumplidas`, `resumenSinPii`, `urlAccion`, `permiteConsultaMensajeria`, `urlCanalConsultas`, `fechaDictamenUtc`.
    - Método estático `EventoIntegracion<PostulacionDictaminadaNoElegiblePayload> CrearSobreIntegracion(PostulacionDictaminadaNoElegibleEvento evento)` con `Producer = "ms-postulaciones"` y `AccionEsperada = "NOTIFICAR_POSTULACION_NO_ELEGIBLE"`.

- [x] 2.3 **Actualizar `ObtenerVerificacionElegibilidadQuery` y `ObtenerVerificacionElegibilidadQueryHandler` para `403 Forbidden` (Criterio 5):**
  - En `ObtenerVerificacionElegibilidadQuery.cs`: usar `bool PermitirAccesoAdministrativo = false`.
  - En `ObtenerVerificacionElegibilidadQueryHandler.cs`:
    1. Buscar `postulacion = await _postulacionRepository.ObtenerPorIdAsync(query.PostulacionId, cancellationToken) ?? throw new PostulacionNoEncontradaException();`.
    2. Si `!query.PermitirAccesoAdministrativo`:
       - Obtener `usuarioId = _usuarioActual.ObtenerUsuarioIdRequerido()`.
       - Buscar `postulante = await _postulanteRepository.ObtenerPorUsuarioIdAsync(usuarioId, cancellationToken)`.
       - Si `postulante is null || postulacion.PostulanteId != postulante.Id`, lanzar `new AccesoVerificacionElegibilidadDenegadoException()` (`403`).
    3. Obtener `verificacion = postulacion.UltimaVerificacionElegibilidad ?? throw new PostulacionNoEncontradaException(...)`.
    4. Retornar `verificacion.ADto(postulacion)`.

- [x] 2.4 **Evitar PII socioeconómica en el detalle de auditoría de `EnviarPostulacionCommandHandler.cs`:**
  - En `EnviarPostulacionCommandHandler.cs` al publicar `EventoAuditoriaRevisionDocumental` con `AccionElegibilidadDictaminada`:
    - Enviar en `Detalle` únicamente los códigos de reglas incumplidas (ej. `"REGLAS_INCUMPLIDAS:TOPE_INGRESO_FAMILIAR"` o `"ELEGIBLE"`), nunca `MotivoNoElegibilidad` con montos exactos.

- [x] 2.5 **Actualizar y ampliar pruebas unitarias en `Application.Tests`:**
  - En `tests/Ascenso.Postulaciones.Application.Tests/Postulaciones/ValidacionElegibilidadApplicationTests.cs`:
    - Actualizar `ObtenerVerificacionElegibilidad_ComoOtroPostulante` para verificar `AccesoVerificacionElegibilidadDenegadoException` (`403` y código `"ACCESO_VERIFICACION_ELEGIBILIDAD_DENEGADO"`).
    - Agregar prueba para usuario sin perfil de postulante y sin rol administrativo (ej. evaluador `MIEMBRO_COMITE`) -> lanza `AccesoVerificacionElegibilidadDenegadoException` (`403`).
    - Verificar en `NO_ELEGIBLE` que `VerificacionElegibilidadDto` trae `EstadoPostulacion == "NO_ELEGIBLE"`, `ReglasIncumplidas` con exactamente la regla fallida (`ValorEsperado`, `ValorObtenido`, `Mensaje`), `PuedeConsultarFundacion == true`, `UrlCanalConsultas != null`.
    - Verificar en `EN_VERIFICACION` y `EN_EVALUACION` que `ReglasIncumplidas` está vacío, `MotivoNoElegibilidad == null`, `PuedeConsultarFundacion == false`, `EstadoPostulacion` corresponde y `MensajeEstadoPostulante` refleja el estado sin rechazo.
    - Agregar prueba para `PostulacionDictaminadaNoElegiblePayload.CrearSobreIntegracion(...)` verificando `EventId`, `Producer == "ms-postulaciones"`, `AccionEsperada`, `UrlAccion`, `PermiteConsultaMensajeria == true` y que la serialización JSON no contiene montos de ingresos.
  - Ejecutar: `dotnet test Apps\services\ms-postulaciones\tests\Ascenso.Postulaciones.Application.Tests\Ascenso.Postulaciones.Application.Tests.csproj --configuration Release /p:TreatWarningsAsErrors=true`.

---

## 3. Infraestructura: publicación MassTransit/RabbitMQ condicional (Opción A), `packages.lock.json` y pruebas en memoria

- [x] 3.1 **Agregar referencias NuGet de MassTransit y actualizar lock files:**
  - En `Ascenso.Postulaciones.Infrastructure/Ascenso.Postulaciones.Infrastructure.csproj`: agregar `<PackageReference Include="MassTransit" />` y `<PackageReference Include="MassTransit.RabbitMQ" />` (versiones ya definidas en `Directory.Packages.props`).
  - En `tests/Ascenso.Postulaciones.IntegrationTests/Ascenso.Postulaciones.IntegrationTests.csproj`: verificar/agregar `<PackageReference Include="MassTransit.TestFramework" />`.
  - Ejecutar `dotnet restore Apps\services\ms-postulaciones\Ascenso.Postulaciones.sln --force-evaluate` para actualizar `packages.lock.json`.

- [x] 3.2 **Implementar `OpcionesMensajeria`, `PublicadorEventosPostulacionMassTransit` y actualizar `PublicadorEventosPostulacionSinOperacion`:**
  - Crear `Infrastructure/Adapters/Mensajeria/OpcionesMensajeria.cs` (`Seccion = "Mensajeria"`, `Habilitada = false`, `Host = "localhost"`, `Puerto = 5672`, `VirtualHost = "/"`, `Usuario = "guest"`, `Contrasena = "guest"`).
  - Crear `Infrastructure/Adapters/Mensajeria/PublicadorEventosPostulacionMassTransit.cs` implementando `IPublicadorEventosPostulacion` con `IPublishEndpoint` y `ILogger<PublicadorEventosPostulacionMassTransit>`:
    - En `PublicarPostulacionDictaminadaNoElegibleAsync`: construir `PostulacionDictaminadaNoElegiblePayload.CrearSobreIntegracion(evento)` y publicar mediante `await _publishEndpoint.Publish(sobre, cancellationToken);`.
    - En los demás métodos (`PublicarPostulacionRecibidaAsync`, `PublicarPostulacionElegibleParaEvaluacionAsync`, `PublicarDocumentoRechazadoAsync`, `PublicarDocumentoSubsanadoAsync`, `PublicarSubsanacionReabiertaAsync`): publicar el evento correspondiente vía `_publishEndpoint.Publish(...)`.
  - Actualizar `Infrastructure/Adapters/PublicadorEventosPostulacionSinOperacion.cs` para registrar `evento.EventoId`, `evento.PostulacionId`, `evento.CodigoPostulacion` y `string.Join(",", evento.CodigosReglasIncumplidas)` (sin PII).

- [x] 3.3 **Registrar MassTransit condicional en `Infrastructure/DependencyInjection.cs`:**
  - Leer `OpcionesMensajeria` desde `configuration?.GetSection(OpcionesMensajeria.Seccion)`.
  - Si `opcionesMensajeria.Habilitada` es `true`:
    - Registrar `services.AddMassTransit(x => x.UsingRabbitMq((ctx, cfg) => ...))` usando `Host`, `Puerto`, `VirtualHost`, `Usuario`, `Contrasena`.
    - Registrar `services.AddScoped<IPublicadorEventosPostulacion, PublicadorEventosPostulacionMassTransit>();`.
  - Si es `false` (defecto en CI/tests):
    - Mantener `services.AddScoped<IPublicadorEventosPostulacion, PublicadorEventosPostulacionSinOperacion>();`.
  - Verificar orden alfabético de directivas `using`.

- [x] 3.4 **Crear pruebas de publicación MassTransit en memoria (`IntegrationTests/Mensajeria/PublicadorEventosPostulacionMassTransitTests.cs`):**
  - Configurar `ServiceCollection` con `AddMassTransitTestHarness()` + `PublicadorEventosPostulacionMassTransit`.
  - Verificar que al llamar `PublicarPostulacionDictaminadaNoElegibleAsync`:
    - El `ITestHarness` confirma exactamente 1 mensaje publicado de tipo `EventoIntegracion<PostulacionDictaminadaNoElegiblePayload>`.
    - Validar `EventId == evento.EventoId`, `Producer == "ms-postulaciones"`, `AggregateId == evento.PostulacionId`, `AggregateVersion == evento.VersionAgregado`, `AccionEsperada == "NOTIFICAR_POSTULACION_NO_ELEGIBLE"`, `Payload.UrlAccion`, `Payload.PermiteConsultaMensajeria == true`, `Payload.CodigosReglasIncumplidas`.
    - Serializar el sobre publicado a JSON y confirmar que NO contiene montos numéricos de ingresos ni datos familiares.
  - Ejecutar: `dotnet test Apps\services\ms-postulaciones\tests\Ascenso.Postulaciones.IntegrationTests\Ascenso.Postulaciones.IntegrationTests.csproj --configuration Release --filter "PublicadorEventosPostulacionMassTransitTests" /p:TreatWarningsAsErrors=true`.

---

## 4. API, OpenAPI, auditoría de todas las fábricas de prueba y verificación integral

- [x] 4.1 **Actualizar `PostulacionesController.cs` (roles internos autorizados y respuesta `403`):**
  - Definir conjunto de roles administrativos internos autorizados para consultar elegibilidad: `COORDINADOR_PROGRAMA`, `DIRECCION`, `AUDITOR_INTERNO`, `AUDITOR_EXTERNO` (excluyendo explícitamente `MIEMBRO_COMITE` y `ADMIN_FINANCIERO`).
  - En `GET /api/v1/postulaciones/{postulacionId:guid}/verificacion-elegibilidad`:
    - Agregar `[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]`.
    - Evaluar `esRolAdministrativoAutorizado = _rolesAdministrativosElegibilidad.Any(User.IsInRole)` y pasarlo a `new ObtenerVerificacionElegibilidadQuery(postulacionId, esRolAdministrativoAutorizado)`.

- [x] 4.2 **Auditar TODAS las fábricas de pruebas de integración (regla `.agents/rules/ms-postulaciones-verificacion-y-ci.md`):**
  - Revisar todos los archivos que usan `WebApplicationFactory<Program>`, `IClassFixture<WebApplicationFactory<Program>>`, `ConfigureTestServices` y `WithWebHostBuilder` en `tests/Ascenso.Postulaciones.IntegrationTests/`.
  - Confirmar que todas construyen los handlers y controladores sin fallos con `Mensajeria:Habilitada = false` y dependencias registradas.

- [x] 4.3 **Actualizar pruebas HTTP y aserciones OpenAPI:**
  - En `tests/Ascenso.Postulaciones.IntegrationTests/Controllers/PostulacionesControllerTests.cs`:
    - Actualizar `GetVerificacionElegibilidad_ComoOtroPostulante_Retorna403Forbidden` (verificando `HttpStatusCode.Forbidden` y código `"ACCESO_VERIFICACION_ELEGIBILIDAD_DENEGADO"`).
    - Agregar `GetVerificacionElegibilidad_ComoMiembroComite_Retorna403Forbidden` (verificando que un evaluador con rol `MIEMBRO_COMITE` recibe `403 Forbidden`).
    - Agregar `GetVerificacionElegibilidad_ComoDireccion_Retorna200Ok` (verificando acceso de rol interno autorizado de la Fundación).
    - Verificar en `GetVerificacionElegibilidad_ComoPropietarioYCoordinador_Retorna200Ok` los campos `EstadoPostulacion`, `ReglasIncumplidas`, `MensajeEstadoPostulante`, `PuedeConsultarFundacion == true` y `UrlCanalConsultas`.
    - Agregar prueba HTTP para vista favorable (`EN_VERIFICACION` y `EN_EVALUACION`) confirmando `ReglasIncumplidas` vacío, `MotivoNoElegibilidad == null`, `PuedeConsultarFundacion == false` y mensaje positivo.
  - En `tests/Ascenso.Postulaciones.IntegrationTests/Controllers/SwaggerApiTests.cs`:
    - Actualizar `/api/v1/postulaciones/{postulacionId}/verificacion-elegibilidad` (`get`) para validar `["200", "400", "401", "403", "404"]` y esquema `"VerificacionElegibilidadDto"`.

- [x] 4.4 **Verificación integral final (CI local):**
  - Ejecutar `dotnet restore Apps\services\ms-postulaciones\Ascenso.Postulaciones.sln --locked-mode`.
  - Ejecutar `dotnet build Apps\services\ms-postulaciones\Ascenso.Postulaciones.sln --no-restore --configuration Release /p:TreatWarningsAsErrors=true` (0 advertencias, 0 errores).
  - Ejecutar `dotnet format` solo sobre archivos `.cs` modificados/nuevos y confirmar `--verify-no-changes --no-restore` (`EXIT=0`).
  - Ejecutar **toda** la suite en `Release --no-build` con `Mensajeria__Habilitada="false"` (sin `ASPNETCORE_ENVIRONMENT`) y Docker activo: `Domain.Tests`, `Application.Tests`, `ArchitectureTests` e `IntegrationTests` (0 fallos, 0 omitidas).
  - Ejecutar `openspec validate rf4-2-int1-mspos --strict`.
