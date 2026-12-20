import { getApp, getApps, initializeApp, type FirebaseApp } from "firebase/app";
import { getDownloadURL, getStorage, ref, uploadBytes } from "firebase/storage";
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
    const storage = getStorage(app);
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
