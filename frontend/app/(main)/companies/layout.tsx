import type { ReactNode } from "react";

export default function CompaniesLayout({ children }: { children: ReactNode }) {
    return (
        <div className="pt-3 [&_.animate-pulse]:max-w-full md:pt-5">
            {children}
        </div>
    );
}
