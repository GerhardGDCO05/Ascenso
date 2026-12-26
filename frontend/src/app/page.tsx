import { redirect } from "next/navigation";
import { auth } from "@/auth";
import { obtenerRolesFuncionales } from "@/lib/auth/token";

const ROLES_EXTERNOS_PORTAL = new Set(["POSTULANTE", "BECARIO"]);
const PERMISOS_SOLO_EXTERNOS = new Set([
  "convocatorias:leer",
  "programas:leer",
  "postulaciones:crear",
  "postulaciones:leer_propias",
  "historial:leer_propio",
  "consentimientos:gestionar_propio",
]);

export default async function HomePage() {
  const session = await auth();
  const rolesFuncionales = obtenerRolesFuncionales(session?.user?.roles ?? []);
  const permissions = session?.user?.permissions ?? [];
  const esSoloExterno =
    rolesFuncionales.length > 0 &&
    rolesFuncionales.every((rol) => ROLES_EXTERNOS_PORTAL.has(rol.trim().toUpperCase())) &&
    permissions.every((permiso) => PERMISOS_SOLO_EXTERNOS.has(permiso));

  if (esSoloExterno) {
    redirect("/convocatorias-abiertas");
  }

  redirect("/programas");
}
