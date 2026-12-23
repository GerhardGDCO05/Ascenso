import { redirect } from "next/navigation";
import { auth } from "@/auth";
import { obtenerRolesFuncionales } from "@/lib/auth/token";

export default async function HomePage() {
  const session = await auth();
  const rolesFuncionales = obtenerRolesFuncionales(session?.user?.roles ?? []);
  const esSoloPostulante =
    rolesFuncionales.length > 0 &&
    rolesFuncionales.every((rol) => rol.trim().toUpperCase() === "POSTULANTE");

  if (esSoloPostulante) {
    redirect("/convocatorias-abiertas");
  }

  redirect("/programas");
}
