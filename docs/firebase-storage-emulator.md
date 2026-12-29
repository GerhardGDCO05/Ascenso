# Firebase Storage Emulator (Desarrollo Local sin Plan Blaze)

Guía para levantar almacenamiento real de PDFs en local sin tarjeta de facturación ni plan Blaze. Compatible con el SDK modular ya configurado en `frontend/`.

## Requisitos previos
- Node.js instalado (`npx` / `npx.cmd`).
- Java 11 o superior en el `PATH` (obligatorio para que el emulador compile `storage.rules`). Verificar con `java -version`.

## Arranque integrado

`make dev-up` o `py -3 -u scripts/dev.py up` prepara `.local/firebase-emulator/ascenso.json`
y `ascenso.rules`, inicia solo Storage en `127.0.0.1:9199` y comprueba el bucket.
El primer arranque puede descargar la CLI y el emulador. El portal usa el SDK
contra ese host. Las reglas locales admiten PDF menores de 10 MiB y lectura
sin credenciales en el equipo. Usa exclusivamente archivos ficticios.

En una instalación nueva con Java, MS-BEC y MS-POS también usan el emulador.
`STORAGE_PROVIDER=Local` o `STORAGE_PROVIDER=Firebase` en el entorno o en `.env`
elige el proveedor de las API. Si no hay selección y ya existen archivos en
sus directorios locales, ambas conservan el proveedor local para no interrumpir
la descarga de documentos previos. Cambiar de proveedor no migra los archivos.
El bucket puede configurarse con `FIREBASE_STORAGE_BUCKET`. Sin Java solo queda
disponible el almacenamiento en disco de las API.

Detén el lanzador con Ctrl+C y espera a que termine la exportación. El siguiente
arranque importa la última copia en `.local/firebase-emulator/datos-*/`. Los
cierres forzados pueden perder lo que todavía esté en memoria. Revisa
`.local/ascenso/firebase.log` si hay errores. El modo integrado no inicia la UI
de Firebase. Los pasos siguientes son para la ejecución manual por separado.

## Paso 1: Crear configuración local del emulador (UTF-8 sin BOM)
Crear la carpeta `.local/firebase-emulator/` (ignorada por Git) con los siguientes dos archivos guardados en UTF-8 **sin BOM**:

### `.local/firebase-emulator/firebase.json`
```json
{
  "storage": {
    "rules": "storage.rules"
  },
  "emulators": {
    "storage": {
      "host": "127.0.0.1",
      "port": 9199
    },
    "ui": {
      "enabled": true,
      "host": "127.0.0.1",
      "port": 4000
    }
  }
}
```

### `.local/firebase-emulator/storage.rules`
```javascript
rules_version = '2';
service firebase.storage {
  match /b/{bucket}/o {
    match /{allPaths=**} {
      allow read: if true;
      allow write: if request.resource == null
                   || (request.resource.size < 10 * 1024 * 1024
                       && request.resource.contentType == 'application/pdf');
    }
  }
}
```

> Nota para agentes en Windows: no usar `Set-Content -Encoding UTF8` en PowerShell 5.1 porque inserta un BOM UTF-8 y hace fallar las reglas con `403 Storage Emulator has no loaded ruleset`. Escribir siempre con UTF-8 sin BOM:
> `[System.IO.File]::WriteAllText($rutaAbsoluta, $contenido, (New-Object System.Text.UTF8Encoding $false))`

## Paso 2: Variables de entorno en `frontend/.env.local`
Configurar las variables de Firebase (pedir valores del proyecto `ascenso-dev-6def3` al equipo o usar valores dummy para pruebas puramente locales) y habilitar el host del emulador:

```env
NEXT_PUBLIC_FIREBASE_API_KEY=<api-key>
NEXT_PUBLIC_FIREBASE_AUTH_DOMAIN=ascenso-dev-6def3.firebaseapp.com
NEXT_PUBLIC_FIREBASE_PROJECT_ID=ascenso-dev-6def3
NEXT_PUBLIC_FIREBASE_STORAGE_BUCKET=ascenso-dev-6def3.firebasestorage.app
NEXT_PUBLIC_FIREBASE_MESSAGING_SENDER_ID=<sender-id>
NEXT_PUBLIC_FIREBASE_APP_ID=<app-id>
NEXT_PUBLIC_FIREBASE_STORAGE_EMULATOR_HOST=127.0.0.1:9199
```

Si `ms-prg` corre en Docker (`docker compose --profile ms-prg up -d`), asegurarse de apuntar al puerto publicado por Docker:
```env
MS_PRG_API_URL=http://127.0.0.1:8083
```

## Paso 3: Levantar el emulador
En una terminal dedicada:

- **Windows (PowerShell):**
  ```powershell
  cd .local/firebase-emulator
  npx.cmd --yes firebase-tools emulators:start --only storage --project ascenso-dev-6def3
  ```
- **macOS / Linux:**
  ```bash
  cd .local/firebase-emulator
  npx --yes firebase-tools emulators:start --only storage --project ascenso-dev-6def3
  ```

## Paso 4: Verificación rápida
1. Comprobar que el puerto `9199` responde sin error `403`:
   - PowerShell: `Invoke-RestMethod "http://127.0.0.1:9199/v0/b/ascenso-dev-6def3.firebasestorage.app/o"`
   - macOS / Linux: `curl http://127.0.0.1:9199/v0/b/ascenso-dev-6def3.firebasestorage.app/o`
2. Abrir la UI local en `http://localhost:4000/storage` y cambiar el selector superior de bucket a `ascenso-dev-6def3.firebasestorage.app` (por defecto la UI abre `.appspot.com`). El aviso de Realtime Database inactivo es normal.
3. Reiniciar `npm --prefix frontend run dev` (o `npm.cmd` en Windows) para cargar `.env.local` y probar una subida de PDF en `/universidades` o `/donantes`.

## MS-BEC: ejecutar y comprobar el adaptador .NET

El backend conserva `Local` como predeterminado. Para probarlo contra este mismo emulador, inicia MS-BEC en el host con el bucket de desarrollo y sin credenciales cloud:

```bash
Storage__Provider=Firebase \
Storage__Firebase__Bucket=ascenso-dev-6def3.firebasestorage.app \
Storage__Firebase__EmulatorHost=127.0.0.1:9199 \
Storage__Firebase__EmulatorPublicHost=127.0.0.1:9199 \
make run
```

La prueba de integración optativa valida una subida con el cliente Google Cloud Storage, descarga el contenido mediante el enlace del emulador y elimina el objeto:

```bash
FIREBASE_STORAGE_EMULATOR_HOST=127.0.0.1:9199 \
FIREBASE_STORAGE_EMULATOR_PUBLIC_HOST=127.0.0.1:9199 \
FIREBASE_STORAGE_BUCKET=ascenso-dev-6def3.firebasestorage.app \
dotnet test Apps/services/ms-becas/Ascenso.Becas.sln \
  --filter FullyQualifiedName~FirebaseStorageEmulatorTests
```

Si no se definen las variables de la prueba, xUnit la marca como omitida. `FIREBASE_STORAGE_EMULATOR_HOST` es el host de conexión del backend; `FIREBASE_STORAGE_EMULATOR_PUBLIC_HOST` es el host de descarga que debe resolver el navegador. Al correr MS-BEC en el host, ambos usan `127.0.0.1:9199`.

Para ejecutar la API en Compose, configura en `.env` `STORAGE_PROVIDER=Firebase`, `FIREBASE_STORAGE_BUCKET`, `FIREBASE_STORAGE_EMULATOR_HOST_API=host.docker.internal:9199` y `FIREBASE_STORAGE_EMULATOR_PUBLIC_HOST=127.0.0.1:9199`. El emulador debe escuchar en una interfaz accesible desde el contenedor, no solo en `127.0.0.1`; enlazarlo a `0.0.0.0` puede exponerlo a la red local, así que úsalo solo en una red de desarrollo confiable. `host.docker.internal` es solo para tráfico contenedor→host; no debe aparecer en enlaces devueltos al navegador.

El enlace de lectura del emulador no está firmado. En desarrollo, la lectura directa queda sujeta a las reglas locales cargadas en el emulador; la regla de lectura permisiva de esta guía es solo para datos locales. El bucket cloud mantiene sus reglas y URLs firmadas, sin cambios.

## MS-POS: ejecutar y comprobar documentos de postulación

MS-POS también conserva `Local` como predeterminado. Para probar documentos de borrador contra el emulador desde un proceso ejecutado en el host, configura estas variables al iniciar la API:

```bash
Almacenamiento__Proveedor=Firebase \
Almacenamiento__Firebase__Bucket=ascenso-dev-6def3.firebasestorage.app \
Almacenamiento__Firebase__EmulatorHost=127.0.0.1:9199 \
Almacenamiento__Firebase__EmulatorPublicHost=127.0.0.1:9199 \
dotnet run --no-restore --project Apps/services/ms-postulaciones/Ascenso.Postulaciones.Api
```

No se necesitan credenciales cloud cuando `EmulatorHost` está configurado. Para ejecutar la prueba de integración opcional de MS-POS:

```bash
FIREBASE_STORAGE_EMULATOR_HOST=127.0.0.1:9199 \
FIREBASE_STORAGE_EMULATOR_PUBLIC_HOST=127.0.0.1:9199 \
FIREBASE_STORAGE_BUCKET=ascenso-dev-6def3.firebasestorage.app \
dotnet test Apps/services/ms-postulaciones/tests/Ascenso.Postulaciones.IntegrationTests \
  --filter FullyQualifiedName~FirebaseStorageEmulatorTests
```

Al igual que en MS-BEC, la previsualización usa una URL directa del emulador, no una URL firmada; la lectura depende de las reglas locales y no debe usarse con documentos reales.

## Para cambiar a Firebase Cloud (producción / demo con Blaze)
Eliminar o comentar `NEXT_PUBLIC_FIREBASE_STORAGE_EMULATOR_HOST` en `frontend/.env.local` y reiniciar Next.js. No requiere cambios de código.