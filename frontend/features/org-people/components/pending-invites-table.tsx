"use client";

import type { InterfaceText } from "@/shared/utils/interface-text";
import { useInterfaceText } from "@/shared/hooks/use-interface-text";
import { Badge } from "@/shared/components/common";
import { Button } from "@/shared/components/button";
import { DataTable, type Column } from "@/shared/components/data-table";
import { EmptyState } from "@/shared/components/empty-state";
import {
    INVITE_STATUS_PENDING,
    describeInviteStatus,
    describeOrganizationRole,
} from "@/features/org-people/constants/people-dictionary";
import type {
    InviteStatusFilter,
    OrganizationInvite,
} from "@/features/org-people/types/organization-people";
import { formatShortRussianDate } from "@/features/org-people/utils/format-people";

const STATUS_BADGE_VARIANTS: Record<string, "neutral" | "success" | "error"> = {
    pending: "neutral",
    accepted: "success",
    revoked: "error",
    expired: "error",
};

interface PendingInvitesTableProps {
    invites: OrganizationInvite[];
    statusFilter: InviteStatusFilter;
    isLoading: boolean;
    canManagePeople: boolean;
    revokingInviteId: string | null;
    onRevoke: (invite: OrganizationInvite) => void;
}

function buildEmptyState(text: InterfaceText, statusFilter: InviteStatusFilter) {
    if (statusFilter === "pending") {
        return (
            <EmptyState
                icon="send"
                title={text("Непринятых приглашений нет", "No pending invitations")}
                description={text("Здесь ждут те, кому вы уже написали, но кто ещё не завёл учётную запись. Принятое приглашение — это уже участник, ищите его в составе команды.", "Accepted invitations appear in the team roster.")}
                compact
            />
        );
    }

    return (
        <EmptyState
            icon="send"
            title={text("Приглашений ещё не было", "No invitations yet")}
            description={text("В закрытой системе человек попадает в компанию только по приглашению — других дверей нет.", "Send an invitation to add someone to the team.")}
            compact
        />
    );
}

/// The invite queue. Statuses come from the server already decided; the browser neither recomputes
/// «истекло» against its own clock nor sorts an accepted invite into the roster on its own.
export function PendingInvitesTable({
    invites,
    statusFilter,
    isLoading,
    canManagePeople,
    revokingInviteId,
    onRevoke,
}: PendingInvitesTableProps) {
    const text = useInterfaceText();
    const columns: Column<OrganizationInvite>[] = [
        {
            key: "email",
            header: text("Адрес", "Email"),
            render: (invite) => <span className="text-ink">{invite.email}</span>,
        },
        {
            key: "role",
            header: text("Роль", "Role"),
            render: (invite) => describeOrganizationRole(invite.role, text),
        },
        {
            key: "status",
            header: text("Статус", "Status"),
            render: (invite) => (
                <Badge variant={STATUS_BADGE_VARIANTS[invite.status] ?? "neutral"} size="sm">
                    {describeInviteStatus(invite.status, text)}
                </Badge>
            ),
        },
        {
            key: "expiresAt",
            header: text("Действует до", "Expires"),
            render: (invite) => (
                <span style={{ fontFamily: "var(--font-mono)" }}>
                    {formatShortRussianDate(invite.expiresAt, text("ru-RU", "en-US"))}
                </span>
            ),
        },
    ];

    if (canManagePeople) {
        columns.push({
            key: "actions",
            header: "",
            align: "right",
            render: (invite) =>
                invite.status === INVITE_STATUS_PENDING ? (
                    <Button
                        variant="ghost"
                        size="sm"
                        onClick={() => onRevoke(invite)}
                        loading={revokingInviteId === invite.id}
                        disabled={revokingInviteId !== null}
                    >{text("Отозвать", "Revoke")}</Button>
                ) : null,
        });
    }

    return (
        <DataTable
            columns={columns}
            rows={invites}
            rowKey={(invite) => invite.id}
            empty={buildEmptyState(text, statusFilter)}
            isLoading={isLoading}
        />
    );
}
