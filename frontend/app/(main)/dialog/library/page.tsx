import { Suspense } from "react";
import { BuyerCatalog } from "@/features/dialog/components/buyer-catalog";

export const metadata = { title: "Библиотека переговоров · Sellevate" };

export default function BuyerLibraryPage() {
    return (
        <Suspense fallback={<p className="container py-8" role="status">Открываем библиотеку…</p>}>
            <BuyerCatalog />
        </Suspense>
    );
}
