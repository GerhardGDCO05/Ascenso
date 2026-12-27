import { Suspense } from "react";
import { OtorgadasView } from "@/components/becas/otorgadas-view";
import { Skeleton } from "@/components/ui/skeleton";

export default function BecasOtorgadasPage() {
  return (
    <Suspense
      fallback={
        <div className="space-y-6">
          <Skeleton className="h-12 w-full rounded-xl" />
          <Skeleton className="h-24 w-full rounded-xl" />
          <Skeleton className="h-64 w-full rounded-xl" />
        </div>
      }
    >
      <OtorgadasView />
    </Suspense>
  );
}
