"use client";

import { formatAdminError } from "@/features/admin/lib/admin-error-text";
import { useAdminText } from "@/features/admin/hooks/use-admin-text";
import { useState } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { canManagePlatformUsers, useAuthStore } from "@/shared/stores/auth-store";
import { beginImpersonationSession } from "@/features/admin/lib/impersonation-session";
import {
    useBootstrapOrganizationAdmin,
    useCreateOrganization,
    useImpersonationAudit,
    usePlatformOrganizations,
    useSetOrganizationStatus,
    useStartImpersonation,
    type OrganizationAdminRole,
    type PlatformOrganization,
} from "@/features/admin/hooks/use-organizations";
import { usePlatformTeamCopy } from "@/features/admin/hooks/use-platform-team-copy";
import { AdminErrorState } from "@/features/admin/components/admin-error-state";

const defaultAdminRole: OrganizationAdminRole = "TenancyAdmin";

const statusBadgeClass: Record<string, string> = {
    Active: "bg-olive-soft text-olive",
    Suspended: "bg-bg-2 text-ink-3",
};

export default function AdminOrganizationsPage() {
    const tr = useAdminText();
    const router = useRouter();
    const t = usePlatformTeamCopy();
    const adminRoleLabels: Record<OrganizationAdminRole, string> = { TenancyAdmin: t.leader, TenancySuperAdmin: t.legacyLeader };
    const { accessToken, setAccessToken, authenticatedUser } = useAuthStore();

    const canManageUsers = canManagePlatformUsers(authenticatedUser?.role);

    // R-6 (Q-14): both gates use `isLoadingError` (first load failed, no data) rather than bare
    // `isError` — a background refetch failing must not discard an already-rendered list.
    const { data: organizations = [], isLoading, isLoadingError: isError, refetch } = usePlatformOrganizations();
    const {
        data: impersonations = [],
        isLoadingError: isImpersonationsError,
        refetch: refetchImpersonations,
    } = useImpersonationAudit(canManageUsers);
    const createOrganization = useCreateOrganization();
    const setOrganizationStatus = useSetOrganizationStatus();
    const bootstrapOrganizationAdmin = useBootstrapOrganizationAdmin();
    const startImpersonation = useStartImpersonation();

    const [newOrganizationName, setNewOrganizationName] = useState("");
    const [newOrganizationSlug, setNewOrganizationSlug] = useState("");
    const [adminEmailByOrganizationId, setAdminEmailByOrganizationId] = useState<Record<string, string>>({});
    const [adminRoleByOrganizationId, setAdminRoleByOrganizationId] = useState<
        Record<string, OrganizationAdminRole>
    >({});
    const [feedback, setFeedback] = useState<string | null>(null);
    const [errorMessage, setErrorMessage] = useState<string | null>(null);

    const submitNewOrganization = async (event: React.FormEvent) => {
        event.preventDefault();
        setFeedback(null);
        setErrorMessage(null);
        try {
            const organization = await createOrganization.mutateAsync({
                name: newOrganizationName.trim(),
                slug: newOrganizationSlug.trim() || undefined,
            });
            setNewOrganizationName("");
            setNewOrganizationSlug("");
            setFeedback(`${t.teamCreated} · ${organization.name}`);
        } catch {
            setErrorMessage(t.createError);
        }
    };

    // Callable as often as the customer needs: an organization may hold any number of admins and
    // superadmins, so this row's form stays usable after the first one (docs/decisions/README.md,
    // 2026-08-27). The address field is cleared on success so the next one can be typed straight in.
    const inviteAdmin = async (organization: PlatformOrganization) => {
        const email = (adminEmailByOrganizationId[organization.id] ?? "").trim();
        if (!email) return;
        const role = adminRoleByOrganizationId[organization.id] ?? defaultAdminRole;

        setFeedback(null);
        setErrorMessage(null);
        try {
            await bootstrapOrganizationAdmin.mutateAsync({
                organizationId: organization.id,
                email,
                role,
            });
            setAdminEmailByOrganizationId((current) => ({ ...current, [organization.id]: "" }));
            setFeedback(`${t.inviteSent} · ${email} · ${organization.name}`);
        } catch {
            setErrorMessage(t.operationError);
        }
    };

    const changeStatus = async (organization: PlatformOrganization) => {
        setFeedback(null);
        setErrorMessage(null);
        const nextStatus = organization.status === "Suspended" ? "Active" : "Suspended";
        try {
            await setOrganizationStatus.mutateAsync({ id: organization.id, status: nextStatus });
            setFeedback(`${organization.name} · ${nextStatus === "Active" ? t.active : t.suspended}`);
        } catch {
            setErrorMessage(t.operationError);
        }
    };

    // Impersonation always asks for a reason: it is written to the audit record, and a crossing
    // nobody can justify afterwards is the one nobody can review.
    const impersonate = async (organization: PlatformOrganization) => {
        const reason = window.prompt(
            `${t.reason} · ${organization.name}`
        );
        if (!reason || !reason.trim()) return;

        setFeedback(null);
        setErrorMessage(null);
        try {
            const issuedToken = await startImpersonation.mutateAsync({
                organizationId: organization.id,
                reason: reason.trim(),
            });

            if (accessToken) {
                beginImpersonationSession({
                    platformAccessToken: accessToken,
                    organizationName: issuedToken.organization.name,
                    expiresAt: issuedToken.expiresAt,
                });
            }
            setAccessToken(issuedToken.accessToken);
            router.push("/tree");
        } catch {
            setErrorMessage(t.operationError);
        }
    };

    return (
        <div>
            <h1 className="text-xl font-bold text-ink mb-6">{t.teams}</h1>
            {canManageUsers && <Link className="mb-5 inline-block font-semibold text-indigo-ink hover:underline" href="/admin/users">{t.manageMembers}</Link>}

            {feedback && (
                <p className="mb-4 text-sm text-olive" role="status">
                    {feedback}
                </p>
            )}
            {errorMessage && (
                <p className="mb-4 text-sm text-red-600" role="alert">
                    {formatAdminError(errorMessage)}
                </p>
            )}

            {canManageUsers && <form onSubmit={submitNewOrganization} className="mb-8 flex flex-wrap items-end gap-3">
                <label className="flex flex-col gap-1 text-xs text-ink-3">
                    {t.name}
                    <input
                        value={newOrganizationName}
                        onChange={(event) => setNewOrganizationName(event.target.value)}
                        required
                        className="px-3 py-2 text-sm rounded-xl border border-line bg-surface text-ink"
                        placeholder={tr("Acme Sales")}
                    />
                </label>
                <label className="flex flex-col gap-1 text-xs text-ink-3">
                    {t.slug}
                    <input
                        value={newOrganizationSlug}
                        onChange={(event) => setNewOrganizationSlug(event.target.value)}
                        className="px-3 py-2 text-sm rounded-xl border border-line bg-surface text-ink"
                        placeholder="acme-sales"
                    />
                </label>
                <button
                    type="submit"
                    disabled={createOrganization.isPending}
                    className="px-4 py-2 text-sm rounded-xl bg-indigo-soft text-indigo-ink font-medium disabled:opacity-50"
                >
                    {createOrganization.isPending ? t.saving : t.createTeam}
                </button>
            </form>}

            {isLoading ? (
                <p className="text-sm text-ink-3">{t.loading}</p>
            ) : isError ? (
                <AdminErrorState onRetry={() => refetch()} />
            ) : (
                <div className="overflow-x-auto -mx-4 px-4">
                    <table className="w-full text-sm border-collapse min-w-[820px]">
                        <thead>
                            <tr className="border-b border-line">
                                <th className="text-left py-2 px-3 text-xs text-ink-3 font-medium">{t.name}</th>
                                <th className="text-left py-2 px-3 text-xs text-ink-3 font-medium">{t.address}</th>
                                <th className="text-left py-2 px-3 text-xs text-ink-3 font-medium">{t.status}</th>
                                <th className="text-left py-2 px-3 text-xs text-ink-3 font-medium">{t.inviteLeader}</th>
                                <th className="py-2 px-3" />
                            </tr>
                        </thead>
                        <tbody>
                            {organizations.map((organization) => (
                                <tr key={organization.id} className="border-b border-line align-top">
                                    <td className="py-2.5 px-3 text-ink">{organization.name}</td>
                                    <td className="py-2.5 px-3 text-ink-3 text-xs">{organization.slug}</td>
                                    <td className="py-2.5 px-3">
                                        <span
                                            className={`inline-block px-2 py-0.5 text-xs rounded-full ${
                                                statusBadgeClass[organization.status] ?? "bg-bg-2 text-ink-3"
                                            }`}
                                        >
                                            {organization.status === "Active" ? t.active : t.suspended}
                                        </span>
                                    </td>
                                    <td className="py-2.5 px-3">
                                        {!canManageUsers ? (
                                            <span className="text-xs text-ink-4">
                                                {tr("Superadmins only")}
                                            </span>
                                        ) : (
                                        <div className="flex items-center gap-2">
                                            <input
                                                type="email"
                                                aria-label={`${t.leaderEmail} · ${organization.name}`}
                                                value={adminEmailByOrganizationId[organization.id] ?? ""}
                                                onChange={(event) =>
                                                    setAdminEmailByOrganizationId((current) => ({
                                                        ...current,
                                                        [organization.id]: event.target.value,
                                                    }))
                                                }
                                                placeholder="admin@customer.com"
                                                className="px-2 py-1 text-xs rounded-lg border border-line bg-surface text-ink"
                                            />
                                            <select
                                                aria-label={`${t.role} · ${organization.name}`}
                                                value={adminRoleByOrganizationId[organization.id] ?? defaultAdminRole}
                                                onChange={(event) =>
                                                    setAdminRoleByOrganizationId((current) => ({
                                                        ...current,
                                                        [organization.id]: event.target.value as OrganizationAdminRole,
                                                    }))
                                                }
                                                className="px-2 py-1 text-xs rounded-lg border border-line bg-surface text-ink"
                                            >
                                                {(Object.keys(adminRoleLabels) as OrganizationAdminRole[]).map((role) => (
                                                    <option key={role} value={role}>
                                                        {adminRoleLabels[role]}
                                                    </option>
                                                ))}
                                            </select>
                                            <button
                                                type="button"
                                                onClick={() => inviteAdmin(organization)}
                                                disabled={bootstrapOrganizationAdmin.isPending}
                                                className="text-xs text-indigo-ink hover:underline disabled:opacity-50"
                                            >
                                                {t.invite}
                                            </button>
                                        </div>
                                        )}
                                    </td>
                                    <td className="py-2.5 px-3 text-right whitespace-nowrap">
                                        <button
                                            type="button"
                                            onClick={() => changeStatus(organization)}
                                            disabled={setOrganizationStatus.isPending}
                                            className="text-xs text-indigo-ink hover:underline disabled:opacity-50"
                                        >
                                            {organization.status === "Suspended" ? t.resume : t.suspend}
                                        </button>
                                        <Link
                                            href={`/admin/organizations/${organization.id}/quota`}
                                            className="ml-3 text-xs text-indigo-ink hover:underline"
                                        >
                                            {t.quota}
                                        </Link>
                                        {canManageUsers && (
                                            <button
                                                type="button"
                                                onClick={() => impersonate(organization)}
                                                disabled={
                                                    startImpersonation.isPending
                                                    || organization.status === "Suspended"
                                                }
                                                className="ml-3 text-xs text-indigo-ink hover:underline disabled:opacity-50"
                                            >
                                                {t.enterTeam}
                                            </button>
                                        )}
                                    </td>
                                </tr>
                            ))}
                        </tbody>
                    </table>
                </div>
            )}

            {canManageUsers && <>
            <h2 className="text-base font-bold text-ink mt-10 mb-3">{t.entries}</h2>
            {isImpersonationsError ? (
                <AdminErrorState compact onRetry={() => refetchImpersonations()} />
            ) : impersonations.length === 0 ? (
                <p className="text-sm text-ink-3">{t.noEntries}</p>
            ) : (
                <ul className="space-y-2">
                    {impersonations.map((entry) => (
                        <li key={entry.id} className="text-xs text-ink-3">
                            <span className="text-ink">{entry.actorEmail}</span>
                            {" → "}
                            <span className="text-ink">{entry.organization.name}</span>
                            {" — "}
                            {entry.reason}
                            {" ("}
                            {new Date(entry.issuedAt).toLocaleString(tr.locale)}
                            {")"}
                        </li>
                    ))}
                </ul>
            )}
            </>}
        </div>
    );
}
