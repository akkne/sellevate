import type { ReactNode } from "react";

export default function CompaniesLayout({ children }: { children: ReactNode }) {
    return (
        <div className="pt-3 [&_.animate-pulse]:max-w-full [zoom:1.1] md:pt-5 md:[zoom:1.2]">
            {children}
        </div>
    );
}
