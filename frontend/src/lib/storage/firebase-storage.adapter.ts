import { getApp, getApps, initializeApp, type FirebaseApp } from "firebase/app";
import {
  connectStorageEmulator,
  getDownloadURL,
  getStorage,
  ref,
  uploadBytes,
  type FirebaseStorage,
} from "firebase/storage";
import { construirRutaDocumento } from "@/lib/storage/paths";
import {
  type OpcionesCargaDocumento,
  type ResultadoCargaDocumento,
  type StorageAdapter,
  StorageConfigError,
} from "@/lib/storage/types";
import { validarArchivoParaCarga } from "@/lib/storage/validation";

interface ConfiguracionFirebase {
  apiKey: string;
  authDomain: string;
  projectId: string;
  storageBucket: string;
  appId: string;
}

function leerConfiguracionFirebase(): ConfiguracionFirebase {
  const apiKey = process.env.NEXT_PUBLIC_FIREBASE_API_KEY?.trim() ?? "";
  const authDomain = process.env.NEXT_PUBLIC_FIREBASE_AUTH_DOMAIN?.trim() ?? "";
  const projectId = process.env.NEXT_PUBLIC_FIREBASE_PROJECT_ID?.trim() ?? "";
  const storageBucket = process.env.NEXT_PUBLIC_FIREBASE_STORAGE_BUCKET?.trim() ?? "";
  const appId = process.env.NEXT_PUBLIC_FIREBASE_APP_ID?.trim() ?? "";

  const faltantes: string[] = [];
  if (!apiKey) faltantes.push("NEXT_PUBLIC_FIREBASE_API_KEY");
  if (!authDomain) faltantes.push("NEXT_PUBLIC_FIREBASE_AUTH_DOMAIN");
  if (!projectId) faltantes.push("NEXT_PUBLIC_FIREBASE_PROJECT_ID");
  if (!storageBucket) faltantes.push("NEXT_PUBLIC_FIREBASE_STORAGE_BUCKET");
  if (!appId) faltantes.push("NEXT_PUBLIC_FIREBASE_APP_ID");

  if (faltantes.length > 0) {
    throw new StorageConfigError(faltantes);
  }

  return { apiKey, authDomain, projectId, storageBucket, appId };
}

function obtenerFirebaseApp(): FirebaseApp {
  if (getApps().length > 0) {
    return getApp();
  }

  return initializeApp(leerConfiguracionFirebase());
}

const STORAGE_EMULATOR_CONNECTED_SYMBOL = Symbol.for(
  "ascenso.firebase.storage.emulatorConnected",
);

function obtenerRegistroEmulador(): WeakSet<FirebaseStorage> {
  const registroGlobal = globalThis as Record<PropertyKey, unknown>;
  const existente = registroGlobal[STORAGE_EMULATOR_CONNECTED_SYMBOL];
  if (existente instanceof WeakSet) {
    return existente as WeakSet<FirebaseStorage>;
  }

  const nuevo = new WeakSet<FirebaseStorage>();
  registroGlobal[STORAGE_EMULATOR_CONNECTED_SYMBOL] = nuevo;
  return nuevo;
}

function parsearEmulatorHost(valor: string): { host: string; port: number } | null {
  const limpio = valor.trim().replace(/^https?:\/\//i, "");
  if (!limpio) {
    return null;
  }

  const separador = limpio.lastIndexOf(":");
  if (separador <= 0 || separador === limpio.length - 1) {
    return null;
  }

  const host = limpio.slice(0, separador).trim().replace(/^\[|\]$/g, "");
  const port = Number(limpio.slice(separador + 1).trim());

  if (!host || !Number.isInteger(port) || port <= 0) {
    return null;
  }

  return { host, port };
}

function obtenerFirebaseStorage(app: FirebaseApp): FirebaseStorage {
  const storage = getStorage(app);
  const emulatorHost = process.env.NEXT_PUBLIC_FIREBASE_STORAGE_EMULATOR_HOST?.trim();

  if (!emulatorHost) {
    return storage;
  }

  const destino = parsearEmulatorHost(emulatorHost);
  if (!destino) {
    return storage;
  }

  const conectadas = obtenerRegistroEmulador();
  if (!conectadas.has(storage)) {
    connectStorageEmulator(storage, destino.host, destino.port);
    conectadas.add(storage);
  }

  return storage;
}

/**
 * Adaptador modular de Firebase Storage con inicialización perezosa (lazy init).
 * Permite arrancar y compilar la app aun sin variables `NEXT_PUBLIC_FIREBASE_*` definidas.
 */
export class FirebaseStorageAdapter implements StorageAdapter {
  async subirDocumento(
    archivo: File,
    opciones: OpcionesCargaDocumento,
  ): Promise<ResultadoCargaDocumento> {
    validarArchivoParaCarga(archivo, opciones.perfil, opciones.entidadId, opciones.maxBytes);

    const app = obtenerFirebaseApp();
    const storage = obtenerFirebaseStorage(app);
    const ruta = construirRutaDocumento(opciones.perfil, opciones.entidadId, archivo.type);
    const referencia = ref(storage, ruta);

    await uploadBytes(referencia, archivo, {
      contentType: archivo.type,
    });

    const uri = await getDownloadURL(referencia);

    return {
      uri,
      ruta,
      nombreOriginal: archivo.name,
      tipoMime: archivo.type,
      tamanoBytes: archivo.size,
    };
  }
}

export const firebaseStorageAdapter: StorageAdapter = new FirebaseStorageAdapter();
