"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { Icon } from "@/shared/components/icon";
import { useMainNavigation } from "@/features/layout/hooks/use-main-navigation";

export function BottomNav() {
    const currentPathname = usePathname();
    const { bottom } = useMainNavigation();

    return (
        <nav className="bottom-nav md:hidden">
            {bottom.map((navItem) => {
                const isActive = currentPathname.startsWith(navItem.href);
                return (
                    <Link
                        key={navItem.href}
                        href={navItem.href}
                        aria-label={navItem.label}
                        aria-current={isActive ? "page" : undefined}
                        className={isActive ? "active" : undefined}
                    >
                        <Icon
                            name={navItem.icon}
                            size="md"
                        />
                        <span>{navItem.shortLabel ?? navItem.label}</span>
                    </Link>
                );
            })}
        </nav>
    );
}
