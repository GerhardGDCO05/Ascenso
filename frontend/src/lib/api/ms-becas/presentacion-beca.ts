import { contieneIdentificadorInterno } from "@/lib/presentacion";

// Una beca o solicitud puede llevar un folio público o un código derivado de un UUID.
export function codigoVisible(codigo?: string | null): string {
  const valor = codigo?.trim() ?? "";
  return contieneIdentificadorInterno(valor) ? "" : valor;
}

const clave = "ascenso.mis-becas.seleccion";

export function recordarBeca(id: string) {
  try {
    sessionStorage.setItem(clave, id);
  } catch {
    // El portal también puede utilizarse con almacenamiento del navegador desactivado.
  }
}

export function ultimaBeca(): string | null {
  try {
    return sessionStorage.getItem(clave);
  } catch {
    return null;
  }
}

// Los listados de becas incluyen el documento del titular, pero no su nombre.
export function referenciaBeca(beca: {
  codigoBeca: string;
  numeroDocumentoEstudiante?: string | null;
  nombrePrograma?: string | null;
} | null | undefined): string {
  if (!beca) return "la beca seleccionada";
  const codigo = codigoVisible(beca.codigoBeca);
  if (codigo) return codigo;
  const documento = codigoVisible(beca.numeroDocumentoEstudiante);
  if (documento) return `Becario · ${documento}`;
  return codigoVisible(beca.nombrePrograma) || "Beca del estudiante";
}

export const referenciaBecaPago = referenciaBeca;
