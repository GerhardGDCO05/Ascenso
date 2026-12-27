# Tasks

## 1. Dominio

- [x] 1.1 Ampliar `TipoHitoNotificacion` y `TipoPlazoVencimiento`, agregar `Notificacion.CrearParaPostulante`, `PlazoVigilado.RegistrarParaPostulante` y `Reprogramar`, y días por defecto por tipo.
- [x] 1.2 Crear la entidad `ExpedienteDestinatario` y su repositorio.

## 2. Aplicación

- [x] 2.1 Implementar `ProcesarHitosPostulanteCommandHandler` con los textos de `ConstructorMensajePostulante`.
- [x] 2.2 Implementar `EnviarRecordatoriosPlazosBecarioCommandHandler` y generalizar la configuración por tipo de plazo.

## 3. Infraestructura y API

- [x] 3.1 Adaptadores Keycloak (`postulante_id`) y calendario de `MS-PRG`, con variantes sin operación.
- [x] 3.2 Contratos y consumidores de `MS-POS` y `MS-BEC`, colas y reintentos.
- [x] 3.3 Migración `AgregarHitosYPlazosBecario` y job de recordatorios ampliado.
- [x] 3.4 Rutas `configuracion-recordatorios` y `configuracion-recordatorios/{tipoPlazo}`.
- [x] 3.5 Nombres de exchange explícitos en `MS-POS`.

## 4. Frontend

- [x] 4.1 Selector de tipo de plazo en `/administracion/recordatorios` y etiquetas de los nuevos hitos en `/notificaciones`.

## 5. Verificación

- [x] 5.1 Pruebas de dominio y aplicación de hitos y recordatorios; build Release, `dotnet format` y migración aplicada y revertida en PostgreSQL.
- [x] 5.2 `tsc --noEmit` y `eslint` del frontend sin errores.
