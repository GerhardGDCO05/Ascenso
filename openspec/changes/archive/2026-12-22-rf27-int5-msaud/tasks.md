# Tasks

## 1. Dominio

- [x] 1.1 Declarar `HitosPausaBeca` y `ContextoBecaNoDisponibleException`.

## 2. Aplicación

- [x] 2.1 Implementar `IContextoBecaHistorial` y `RegistrarHitoPausaCommand`, verificando las claves tomadas de la beca, la excepción reintentable sin hechos, el rechazo sin `becaId` y la reentrega sin duplicar.

## 3. Infraestructura

- [x] 3.1 Implementar `ContextoBecaHistorialLectura`, verificando contra PostgreSQL 17 las claves del último hecho y la ausencia de contexto.
- [x] 3.2 Declarar los contratos locales y `PausaBecaConsumidor` en `ms-aud.pausas-beca`, verificando con el arnés de MassTransit el URN de `MS-BEC`, el ciclo solicitud–aprobación–reactivación, la reentrega y el fallo sin contexto.
- [x] 3.3 Verificar contra PostgreSQL que los hitos aparecen en la línea de tiempo del becario y que el estado vigente de la beca sigue siendo el de `tipoEntidad = BECA`.

## 4. Verificación y cierre

- [x] 4.1 Ejecutar build Release con `--warnaserror`, `dotnet format --verify-no-changes` y `dotnet test`, con el 100 % en verde.
- [x] 4.2 Documentar los contratos en `docs/contratos/ms-aud/eventos.md`.
- [x] 4.3 Validar con `openspec validate --strict`, crear la bitácora y registrar el aporte de `MS-AUD` a `RF-27` en el roadmap.
