"use client";

import { useInterfaceText } from "@/shared/hooks/use-interface-text";
import { useState } from "react";
import { Chip } from "@/shared/components/common";
import { ConfirmDialog } from "@/shared/components/confirm-dialog";
import { ErrorState } from "@/shared/components/error-state";
import { WorkspacePageHeader as PageHeader } from "@/features/org-shell/components/workspace-page-header";
import { canManagePlatformUsers, useAuthStore } from "@/shared/stores/auth-store";
import { InviteComposer } from "@/features/org-people/components/invite-composer";
import { InviteOutcomeList } from "@/features/org-people/components/invite-outcome-list";
import { PendingInvitesTable } from "@/features/org-people/components/pending-invites-table";
import { ReadOnlyNotice } from "@/features/org-people/components/read-only-notice";
import { RosterTable } from "@/features/org-people/components/roster-table";
import { DEFAULT_INVITE_ROLE } from "@/features/org-people/constants/people-dictionary";
import {
    describePeopleWriteFailure,
    useCreateInvites,
    useDeactivateMembership,
    useOrganizationInvites,
    useOrganizationMembers,
    useRevokeInvite,
} from "@/features/org-people/hooks/use-organization-people";
import type {
    CreateInvitesResponse,
    InviteStatusFilter,
    MembershipStatusFilter,
    OrganizationInvite,
    OrganizationMember,
} from "@/features/org-people/types/organization-people";
import { describeMemberName } from "@/features/org-people/utils/format-people";
import {
    buildInviteOutcomeLines,
    summarizeInviteOutcome,
    type InviteOutcomeLine,
    type InviteOutcomeSummary,
} from "@/features/org-people/utils/invite-outcome";

const PAGE_SUBTITLE =
    "Кто работает в компании, кого вы позвали и кто больше не с вами. Учётная запись появляется здесь только по приглашению — другой двери в систему нет.";

const ROLE_CHANGE_NOTE =
    "Роль участника не меняется: маршрута, который бы её менял, в API нет. Другая роль означает новое приглашение на тот же адрес.";

const DEACTIVATION_NOTE =
    "«Отключить» — это отзыв доступа, а не удаление человека. Прогресс, разговоры и строки в заданиях остаются: это история компании.";

interface LastInviteOutcome {
    lines: InviteOutcomeLine[];
    summary: InviteOutcomeSummary;
    role: string;
}

/**
 * O16 · «Люди» (docs/product/team.md).
 *
 * Two reads and three writes, and the gap between them is the screen's whole shape: reading the
 * roster and the invite queue is `RequireOrgAdmin`, because a `TenancyAdmin` hands out assignments
 * to these people, while inviting, revoking and offboarding are `RequireOrgSuperAdmin`. An
 * administrator who is not a superadmin therefore gets the same two lists with no buttons at all —
 * and a sentence saying why, rather than a row of dead controls that read as breakage.
 */
export default function OrganizationPeoplePage() {
    const text = useInterfaceText();
    const authenticatedUser = useAuthStore((state) => state.authenticatedUser);
    const canManagePeople = canManagePlatformUsers(authenticatedUser?.role);

    const [memberStatusFilter, setMemberStatusFilter] = useState<MembershipStatusFilter>("active");
    const [inviteStatusFilter, setInviteStatusFilter] = useState<InviteStatusFilter>("pending");

    const [rawEmails, setRawEmails] = useState("");
    const [inviteRole, setInviteRole] = useState<string>(DEFAULT_INVITE_ROLE);
    const [lastInviteOutcome, setLastInviteOutcome] = useState<LastInviteOutcome | null>(null);
    const [inviteErrorMessage, setInviteErrorMessage] = useState<string | null>(null);
    const [writeErrorMessage, setWriteErrorMessage] = useState<string | null>(null);
    const [memberPendingDeactivation, setMemberPendingDeactivation] =
        useState<OrganizationMember | null>(null);

    const membersQuery = useOrganizationMembers(memberStatusFilter);
    const invitesQuery = useOrganizationInvites(inviteStatusFilter);

    const createInvites = useCreateInvites();
    const revokeInvite = useRevokeInvite();
    const deactivateMembership = useDeactivateMembership();

    const submitInvites = (emails: string[], role: string) => {
        setInviteErrorMessage(null);
        createInvites.mutate(
            { emails, role },
            {
                onSuccess: (response: CreateInvitesResponse) => {
                    setLastInviteOutcome({
                        lines: buildInviteOutcomeLines(response, emails),
                        summary: summarizeInviteOutcome(response),
                        role,
                    });
                    setRawEmails("");
                },
                onError: (error: unknown) => {
                    setInviteErrorMessage(describePeopleWriteFailure(error));
                },
            }
        );
    };

    const submitRevoke = (invite: OrganizationInvite) => {
        setWriteErrorMessage(null);
        revokeInvite.mutate(invite.id, {
            onError: (error: unknown) => setWriteErrorMessage(describePeopleWriteFailure(error)),
        });
    };

    const confirmDeactivation = () => {
        if (!memberPendingDeactivation) return;
        setWriteErrorMessage(null);
        deactivateMembership.mutate(memberPendingDeactivation.userId, {
            onSuccess: () => setMemberPendingDeactivation(null),
            onError: (error: unknown) => {
                setWriteErrorMessage(describePeopleWriteFailure(error));
                setMemberPendingDeactivation(null);
            },
        });
    };

    const pendingDeactivationName = memberPendingDeactivation
        ? describeMemberName(
              memberPendingDeactivation.displayName,
              memberPendingDeactivation.email
          )
        : "";

    return (
        <>
            <PageHeader title={text("Люди", "People")} subtitle={text(PAGE_SUBTITLE, "Manage your team roster, invitations and access.")} />

            {!canManagePeople && <ReadOnlyNotice />}

            {writeErrorMessage && (
                <p className="mb-6 text-sm" style={{ color: "var(--bad)" }} role="alert">
                    {writeErrorMessage}
                </p>
            )}

            <section className="studio-people-section">
                <div className="mb-3 flex flex-wrap items-center justify-between gap-3">
                    <h2 className="text-xs font-medium uppercase tracking-wide text-ink-3">{text("Состав команды", "Team roster")}</h2>
                    <div className="flex gap-2">
                        <Chip
                            selected={memberStatusFilter === "active"}
                            onClick={() => setMemberStatusFilter("active")}
                        >{text("Работают", "Active")}</Chip>
                        <Chip
                            selected={memberStatusFilter === "all"}
                            onClick={() => setMemberStatusFilter("all")}
                        >{text("С отключёнными", "Include deactivated")}</Chip>
                    </div>
                </div>

                {membersQuery.isError ? (
                    <ErrorState
                        title={text("Не удалось загрузить состав команды", "Couldn’t load the roster")}
                        message={text("Проверьте подключение и попробуйте снова.", "Check your connection and try again.")}
                        onRetry={() => membersQuery.refetch()}
                        compact
                    />
                ) : (
                    <RosterTable
                        members={membersQuery.data ?? []}
                        statusFilter={memberStatusFilter}
                        isLoading={membersQuery.isLoading}
                        canManagePeople={canManagePeople}
                        currentUserId={authenticatedUser?.id ?? null}
                        deactivatingUserId={
                            deactivateMembership.isPending
                                ? (deactivateMembership.variables ?? null)
                                : null
                        }
                        onDeactivate={setMemberPendingDeactivation}
                    />
                )}

                <p className="mt-4 text-sm text-ink-3">{text(DEACTIVATION_NOTE, "Revoking access preserves progress, conversations and assignment history.")}</p>
                <p className="mt-2 text-sm text-ink-3">{text(ROLE_CHANGE_NOTE, "To give someone a different role, send a new invitation to the same address.")}</p>
            </section>

            {canManagePeople && (
                <InviteComposer
                    rawEmails={rawEmails}
                    onRawEmailsChange={setRawEmails}
                    role={inviteRole}
                    onRoleChange={setInviteRole}
                    onSubmit={submitInvites}
                    isPending={createInvites.isPending}
                    errorMessage={inviteErrorMessage}
                />
            )}

            {lastInviteOutcome && (
                <InviteOutcomeList
                    lines={lastInviteOutcome.lines}
                    summary={lastInviteOutcome.summary}
                    role={lastInviteOutcome.role}
                />
            )}

            <section className="studio-people-section mb-10">
                <div className="mb-3 flex flex-wrap items-center justify-between gap-3">
                    <h2 className="text-xs font-medium uppercase tracking-wide text-ink-3">{text("Приглашения", "Invitations")}</h2>
                    <div className="flex gap-2">
                        <Chip
                            selected={inviteStatusFilter === "pending"}
                            onClick={() => setInviteStatusFilter("pending")}
                        >{text("Ждут ответа", "Awaiting response")}</Chip>
                        <Chip
                            selected={inviteStatusFilter === "all"}
                            onClick={() => setInviteStatusFilter("all")}
                        >{text("Все", "All")}</Chip>
                    </div>
                </div>

                {invitesQuery.isError ? (
                    <ErrorState
                        title={text("Не удалось загрузить приглашения", "Couldn’t load invitations")}
                        message={text("Попробуйте загрузить приглашения ещё раз.", "Try loading invitations again.")}
                        onRetry={() => invitesQuery.refetch()}
                        compact
                    />
                ) : (
                    <PendingInvitesTable
                        invites={invitesQuery.data ?? []}
                        statusFilter={inviteStatusFilter}
                        isLoading={invitesQuery.isLoading}
                        canManagePeople={canManagePeople}
                        revokingInviteId={
                            revokeInvite.isPending ? (revokeInvite.variables ?? null) : null
                        }
                        onRevoke={submitRevoke}
                    />
                )}
            </section>

            <ConfirmDialog
                open={memberPendingDeactivation !== null}
                title={text("Отключить доступ?", "Revoke access?")}
                body={
                    <p className="text-sm text-ink-2">
                        {pendingDeactivationName} {text("потеряет доступ к тренажёру. Прогресс, разговоры и строки в заданиях останутся — это история компании. Вернуть человека можно новым приглашением на тот же адрес.", "will lose access to the trainer. Progress, conversations and assignment history are retained. Send a new invitation to restore access.")}</p>
                }
                confirmLabel={text("Отключить", "Revoke access")}
                tone="danger"
                onConfirm={confirmDeactivation}
                onCancel={() => setMemberPendingDeactivation(null)}
                isPending={deactivateMembership.isPending}
            />
        </>
    );
}
