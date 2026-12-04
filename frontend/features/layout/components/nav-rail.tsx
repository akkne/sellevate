"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { Icon } from "@/shared/components/icon";
import { useMainNavigation } from "@/features/layout/hooks/use-main-navigation";
import { useAuthStore } from "@/shared/stores/auth-store";
import { useFriendRequests } from "@/features/friends/hooks/use-friends";
import { NotificationBell } from "@/features/notifications/components/notification-bell";

import { UserAvatar } from "@/shared/components/user-avatar";
import { useProfile } from "@/features/profile/hooks/use-profile";
import { useHydrated } from "@/shared/hooks/use-hydrated";

const RAIL_ICON_SIZE = 28;

export function NavRail() {
    const pathname = usePathname();
    const { authenticatedUser } = useAuthStore();
    const { data: friendRequests } = useFriendRequests();

    const { avatarSrc } = useProfile();
    const profileLabel = useHydrated() && navigator.language.toLowerCase().startsWith("en") ? "Profile" : "Профиль";

    const incomingRequestCount =
        friendRequests?.filter((r) => r.direction === "incoming").length ?? 0;

    const onProfile = pathname.startsWith("/profile");

    const { rail } = useMainNavigation();

    return (
        <aside className="rail" aria-label="Навигация">
            {/* Avatar → /profile */}
            <Link
                href="/profile"
                className="rail-avatar"
                data-active={onProfile}
                title={profileLabel}
                aria-label={profileLabel}
                aria-current={onProfile ? "page" : undefined}
            >
                <UserAvatar
                    key={avatarSrc}
                    avatarUrl={avatarSrc}
                    seed={authenticatedUser?.id ?? "default"}
                    size={36}
                    className="size-full! rounded-[10px]! [&_svg]:size-full"
                />
            </Link>

            {/* Divider */}
            <span className="rail-divider" aria-hidden="true" />

            {/* Main nav items */}
            {rail.map((item) => {
                const isActive = pathname.startsWith(item.href);
                const isFriends = item.href === "/friends";
                return (
                    <Link
                        key={item.href}
                        href={item.href}
                        className={`rail-item${isActive ? " active" : ""}`}
                        title={item.label}
                        aria-label={item.label}
                        aria-current={isActive ? "page" : undefined}
                    >
                        <Icon name={item.icon} size={RAIL_ICON_SIZE} />
                        {isFriends && incomingRequestCount > 0 && (
                            <span className="rail-badge" aria-label={`Заявок в друзья: ${incomingRequestCount}`}>
                                {incomingRequestCount > 9 ? "9+" : incomingRequestCount}
                            </span>
                        )}
                    </Link>
                );
            })}

            {/* Spacer */}
            <span className="rail-spacer" aria-hidden="true" />

            {/* Notifications bell (preserved, above settings) */}
            <span className="rail-bell" title="Уведомления">
                <NotificationBell iconSize={RAIL_ICON_SIZE} />
            </span>

            {/* Settings pinned at bottom */}
            <Link
                href="/settings"
                className={`rail-item bottom-1${pathname.startsWith("/settings") ? " active" : ""}`}
                title="Настройки"
                aria-label="Настройки"
                aria-current={pathname.startsWith("/settings") ? "page" : undefined}
            >
                <Icon name="settings" size={RAIL_ICON_SIZE} />
            </Link>
        </aside>
    );
}
