export const MEMBERSHIP_STATUSES = {
    active: "Active",
    deactivated: "Deactivated",
} as const;

export type MembershipStatus = (typeof MEMBERSHIP_STATUSES)[keyof typeof MEMBERSHIP_STATUSES];

/** `GET /memberships?status=all` returns role and status names. */
export interface OrganizationMembership {
    userId: string;
    email: string;
    displayName: string;
    role: string;
    status: string;
    joinedAt: string;
    deactivatedAt: string | null;
}
