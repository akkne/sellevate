"use client";

import { useAdminText } from "@/features/admin/hooks/use-admin-text";
import { adminRoleName, adminSignInMethod } from "@/features/admin/lib/admin-account-labels";
import { useEffect, useState } from "react";
import {
    useAdminUser,
    useChangeUserRole,
    useDeleteUserAvatar,
    useUpdateUser,
} from "@/features/admin/hooks/use-admin";
import { TeamMembershipEditor } from "@/features/admin/components/team-membership-editor";
import { usePlatformTeamCopy } from "@/features/admin/hooks/use-platform-team-copy";
import { UserAvatar } from "@/shared/components/user-avatar";

// The three platform roles (docs/decisions/README.md, 2026-08-16). `Admin` was reinstated at its
// original numeric value; organization roles are a different axis and are never assignable here.
const ROLES = ["User", "Admin", "SuperAdmin"];

interface UserDetailModalProps {
    userId: string;
    /// Everything this modal can change — the photo, the display name and the role — is an
    /// add/remove/re-role-a-user operation, which the backend gates behind RequireSuperAdmin.
    /// A platform `Admin` opens the modal read-only rather than being shown buttons that 403.
    canManageUser: boolean;
    isSelf: boolean;
    onClose: () => void;
}

export function UserDetailModal({ userId, canManageUser, isSelf, onClose }: UserDetailModalProps) {
    const t = usePlatformTeamCopy();
    const tr = useAdminText();
    const { data: user, isLoading } = useAdminUser(userId);
    const updateUser = useUpdateUser();
    const changeRole = useChangeUserRole();
    const deleteAvatar = useDeleteUserAvatar();

    const [nameDraft, setDisplayName] = useState<string | null>(null);
    const displayName = nameDraft ?? user?.displayName ?? "";
    // Cache-busts the avatar <img> after we reset it server-side.
    const [avatarVersion, setAvatarVersion] = useState(0);


    // This modal predates shared/components/modal.tsx and isn't a drop-in swap for it: the
    // header here is a rich avatar/name/badges block, not the plain string title Modal's own
    // header supports, so switching would mean redesigning the header layout rather than a
    // small safe change. Escape-to-close is added directly instead, matching Modal's behavior.
    useEffect(() => {
        const handleKeyDown = (event: KeyboardEvent) => {
            if (event.key === "Escape") onClose();
        };
        document.addEventListener("keydown", handleKeyDown);
        return () => document.removeEventListener("keydown", handleKeyDown);
    }, [onClose]);

    const trimmedName = displayName.trim();
    const nameValid = trimmedName.length >= 2 && trimmedName.length <= 50;
    const nameChanged = !!user && trimmedName !== user.displayName;

    const avatarUrl = user
        ? avatarVersion > 0
            ? `${user.avatarUrl}?v=${avatarVersion}`
            : user.avatarUrl
        : undefined;

    return (
        <div
            className="fixed inset-0 z-50 flex items-center justify-center bg-black/40 p-4"
            onClick={onClose}
        >
            <div
                role="dialog"
                aria-modal="true"
                aria-label={t.userSettings}
                className="w-full max-w-lg max-h-[min(90dvh,100%)] overflow-y-auto rounded-xl bg-surface p-6 text-ink shadow-xl"
                onClick={(e) => e.stopPropagation()}
            >
                {isLoading || !user ? (
                    <p role="status" className="text-sm text-ink-3">{t.loading}</p>
                ) : (
                    <>
                        <div className="mb-5 flex items-start gap-4">
                            <UserAvatar
                                avatarUrl={avatarUrl}
                                seed={user.displayName}
                                size={64}
                                circle
                            />
                            <div className="min-w-0 flex-1">
                                <h2 className="truncate text-lg font-bold text-ink">
                                    {user.displayName}
                                    {isSelf && (
                                        <span className="ml-1 text-xs text-ink-4">({t.you})</span>
                                    )}
                                </h2>
                                <p className="truncate text-sm text-ink-3">{user.email}</p>
                                <div className="mt-1 flex flex-wrap gap-1.5 text-xs">
                                    <span className="rounded-full bg-bg-2 px-2 py-0.5 text-ink-3">
                                        {adminSignInMethod(user.authProvider, tr)}
                                    </span>
                                    <span
                                        className={`rounded-full px-2 py-0.5 ${
                                            user.isEmailVerified
                                                ? "bg-olive-soft text-olive"
                                                : "bg-bg-2 text-ink-3"
                                        }`}
                                    >
                                        {user.isEmailVerified ? t.emailVerified : t.emailUnverified}
                                    </span>
                                </div>
                            </div>
                            <button
                                onClick={onClose}
                                className="text-ink-3 hover:text-ink"
                                aria-label={t.close}
                            >
                                ✕
                            </button>
                        </div>

                        {canManageUser && <TeamMembershipEditor userId={user.id} />}

                        {/* Photo moderation */}
                        <section className="mb-5">
                            <h3 className="mb-1.5 text-xs font-medium text-ink-3">{t.photo}</h3>
                            {!canManageUser ? (
                                <p className="text-xs text-ink-4">
                                    {user.hasCustomAvatar
                                        ? t.customPhoto
                                        : t.defaultAvatar}
                                </p>
                            ) : user.hasCustomAvatar ? (
                                <button
                                    onClick={() =>
                                        deleteAvatar.mutate(user.id, {
                                            onSuccess: () => setAvatarVersion((v) => v + 1),
                                        })
                                    }
                                    disabled={deleteAvatar.isPending}
                                    className="rounded border border-bad/40 px-3 py-1.5 text-xs text-bad hover:bg-bad-soft disabled:opacity-50"
                                >
                                    {deleteAvatar.isPending
                                        ? t.removingPhoto
                                        : t.removePhoto}
                                </button>
                            ) : (
                                <p className="text-xs text-ink-4">{t.defaultAvatar}</p>
                            )}
                        </section>

                        {/* Display name */}
                        <section className="mb-5">
                            <h3 className="mb-1.5 text-xs font-medium text-ink-3">{t.displayName}</h3>
                            {!canManageUser ? (
                                <p className="text-sm text-ink">{user.displayName}</p>
                            ) : (
                            <>
                            <div className="flex gap-2">
                                <input
                                    aria-label={t.displayName}
                                    value={displayName}
                                    onChange={(e) => setDisplayName(e.target.value)}
                                    maxLength={50}
                                    className="min-w-0 flex-1 rounded border border-line px-2 py-1.5 text-sm focus:outline-none focus:ring-1 focus:ring-indigo/30"
                                />
                                <button
                                    onClick={() =>
                                        updateUser.mutate({ id: user.id, displayName: trimmedName })
                                    }
                                    disabled={!nameValid || !nameChanged || updateUser.isPending}
                                    className="rounded bg-primary px-3 py-1.5 text-xs font-medium text-on-primary disabled:opacity-50"
                                >
                                    {updateUser.isPending ? t.saving : t.saveName}
                                </button>
                            </div>
                            {!nameValid && (
                                <p className="mt-1 text-xs text-bad">
                                    {t.invalidDisplayName}
                                </p>
                            )}
                            </>
                            )}
                        </section>

                        {/* Role */}
                        <section className="mb-5">
                            <h3 className="mb-1.5 text-xs font-medium text-ink-3">{t.platformRole}</h3>
                            {!canManageUser ? (
                                <p className="text-sm text-ink">{adminRoleName(user.role, tr)}</p>
                            ) : isSelf ? (
                                <p className="text-xs text-ink-4">
                                    {t.ownRole}
                                </p>
                            ) : (
                                <select
                                    aria-label={t.platformRole}
                                    value={user.role}
                                    disabled={changeRole.isPending}
                                    onChange={(e) =>
                                        changeRole.mutate({ id: user.id, role: e.target.value })
                                    }
                                    className="rounded border border-line px-2 py-1.5 text-sm focus:outline-none focus:ring-1 focus:ring-indigo/30 disabled:opacity-50"
                                >
                                    {ROLES.map((r) => (
                                        <option key={r} value={r}>
                                            {adminRoleName(r, tr)}
                                        </option>
                                    ))}
                                </select>
                            )}
                        </section>

                        {/*
                          * Only fields identity-service actually knows. The XP, streak, skill and
                          * average-score fields on this DTO are hard-coded zeros — identity stopped
                          * owning learning data at the microservices split, and gamification was
                          * removed from the product entirely. Rendering them showed every user as
                          * "0 XP, 0/0 skills, avg score 0" regardless of what they had done. Team
                          * progress lives on the org dashboard (/org), which reads learning-service.
                          */}
                        <section className="mb-2">
                            <h3 className="mb-2 text-xs font-medium text-ink-3">{t.account}</h3>
                            <div className="grid grid-cols-2 gap-2 text-sm sm:grid-cols-3">
                                <Stat
                                    label={t.registered}
                                    value={new Date(user.createdAt).toLocaleDateString(tr.locale)}
                                />
                            </div>
                            {user.persona && (
                                <p className="mt-3 text-xs text-ink-3">
                                    <span className="text-ink-4">{t.persona}:</span> {user.persona}
                                </p>
                            )}
                        </section>
                    </>
                )}
            </div>
        </div>
    );
}

function Stat({ label, value }: { label: string; value: string | number }) {
    return (
        <div className="rounded-lg bg-bg-2 px-3 py-2">
            <div className="text-xs text-ink-4">{label}</div>
            <div className="font-semibold text-ink">{value}</div>
        </div>
    );
}
