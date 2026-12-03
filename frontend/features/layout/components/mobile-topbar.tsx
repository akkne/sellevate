"use client";

import { useMainNavigation } from "@/features/layout/hooks/use-main-navigation";
import Link from "next/link";
import { usePathname } from "next/navigation";
import { Icon } from "@/shared/components/icon";
import { Wordmark } from "@/shared/components/wordmark";
import { NotificationBell } from "@/features/notifications/components/notification-bell";

export function MobileTopbar() {
    const currentPathname = usePathname();
    const { top } = useMainNavigation();

    return (
        <header className="mobile-topbar" aria-label="Верхняя панель">
            <Link href="/tree" aria-label="На главную">
                <Wordmark size={24} />
            </Link>

            <div className="mobile-topbar-actions">
                {top.map((topbarLink) => (
                    <Link
                        key={topbarLink.href}
                        href={topbarLink.href}
                        className={`icon-btn${currentPathname.startsWith(topbarLink.href) ? " active" : ""}`}
                        aria-label={topbarLink.label}
                        aria-current={currentPathname.startsWith(topbarLink.href) ? "page" : undefined}
                        title={topbarLink.label}
                    >
                        <Icon name={topbarLink.icon} size={18} />
                    </Link>
                ))}
                <NotificationBell />
            </div>
        </header>
    );
}
