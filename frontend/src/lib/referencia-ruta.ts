// Representación compacta y reversible para enlaces compartibles. No sustituye
// la autorización del servidor. Los enlaces antiguos con UUID siguen funcionando.
const uuid = /^[a-f\d]{8}(?:-[a-f\d]{4}){3}-[a-f\d]{12}$/i;

export function referenciaRuta(id: string): string {
  if (!uuid.test(id)) return id;
  const bytes = id.replaceAll("-", "").match(/../g)!;
  const binario = bytes.map((par) => String.fromCharCode(parseInt(par, 16))).join("");
  return "r-" + btoa(binario).slice(0, 22).replaceAll("+", "-").replaceAll("/", "_");
}

export function idDeRuta<T extends string | null | undefined>(valor: T): T extends string ? string : T;
export function idDeRuta(valor?: string | null): string | null | undefined {
  if (!valor || !/^r-[A-Za-z0-9_-]{21}[AQgw]$/.test(valor)) return valor;
  const binario = atob(valor.slice(2).replaceAll("-", "+").replaceAll("_", "/") + "==");
  const hex = Array.from(binario, (c) => c.charCodeAt(0).toString(16).padStart(2, "0")).join("");
  return [hex.slice(0, 8), hex.slice(8, 12), hex.slice(12, 16), hex.slice(16, 20), hex.slice(20)].join("-");
}

export function compactarRuta(url: URL): boolean {
  let cambio = false;
  const ruta = url.pathname.replace(
    /^(\/(?:mis-postulaciones|postulaciones|becas\/historial)\/)([^/]+)(\/?)$/,
    (_, prefijo, id, fin) => prefijo + referenciaRuta(id) + fin,
  );
  if (ruta !== url.pathname) {
    url.pathname = ruta;
    cambio = true;
  }
  for (const clave of new Set(url.searchParams.keys())) {
    if (!clave.endsWith("Id")) continue;
    const valores = url.searchParams.getAll(clave);
    if (!valores.some((valor) => uuid.test(valor))) continue;
    url.searchParams.delete(clave);
    for (const valor of valores) url.searchParams.append(clave, referenciaRuta(valor));
    cambio = true;
  }
  return cambio;
}

// Acepta referencias históricas y los enlaces que comparte el portal. Nunca
// navega al texto pegado ni lo usa como destino de una solicitud.
export function leerReferencia(texto: string, tipo?: "comite" | "rubrica"): string {
  let valor = texto.trim();
  if (tipo && /^(?:https?:\/\/|\/)/i.test(valor)) {
    try {
      const url = new URL(valor, "https://portal.invalid");
      if (url.pathname !== "/" + tipo + "s") return "";
      valor = url.searchParams.get(tipo + "Id") ?? "";
    } catch {
      return "";
    }
  }
  const id = idDeRuta(valor);
  return uuid.test(id) ? id.toLowerCase() : "";
}
