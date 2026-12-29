// Las ofertas usan 15 dígitos del UUID de beca y las renovaciones 19 del de solicitud.
export function codigoVisible(codigo: string): string {
  return /^(?:BECA-[a-f0-9]{15}|B[a-f0-9]{19}|[a-f0-9]{8}(?:-[a-f0-9]{4}){3}-[a-f0-9]{12})$/i.test(codigo)
    ? ""
    : codigo;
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
  numeroDocumentoEstudiante: string;
} | null): string {
  if (!beca) return "la beca seleccionada";
  const codigo = codigoVisible(beca.codigoBeca);
  if (codigo) return codigo;
  const documento = beca.numeroDocumentoEstudiante.trim();
  return documento ? `Becario · ${documento}` : "Beca del estudiante";
}

export const referenciaBecaPago = referenciaBeca;
