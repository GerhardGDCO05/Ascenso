// Solo para textos de presentación. Las claves de las opciones y de las API conservan su valor.
const identificadorInterno =
  /(?:\bBECA-[a-f\d]{15}\b|\bB[a-f\d]{19}\b|(?:BECA-|PAU-)?(?:[a-f\d]{8}(?:-[a-f\d]{4}){3}-[a-f\d]{12}|(?<![a-f\d])[a-f\d]{32}(?![a-f\d])|[a-f\d]{8}(?:\.\.\.|…)[a-f\d]{4}))/gi;

export function contieneIdentificadorInterno(valor: string): boolean {
  return valor.search(identificadorInterno) !== -1;
}

export function textoVisible(texto?: string | null, alternativa = ""): string {
  const valor = texto?.trim();
  if (!valor) return alternativa;
  return valor.replace(identificadorInterno, (coincidencia) =>
    coincidencia === valor ? alternativa : "el registro seleccionado",
  );
}

// Distingue opciones sin nombre en un mismo catálogo. Esta etiqueta no es un código
// oficial ni una clave de búsqueda, y nunca decide qué registro se envía al servicio.
export function referenciaVisible(id: string | null | undefined, entidad: string): string {
  if (!id?.trim()) return entidad;
  let numero = 2166136261;
  for (const letra of id.trim().toLowerCase()) {
    numero = Math.imul(numero ^ letra.charCodeAt(0), 16777619);
  }
  return `${entidad} · ref. ${String((numero >>> 0) % 100000000).padStart(8, "0")}`;
}
