import type { AdminText } from "./admin-language";
import type { AdminMessage } from "./admin-messages";

const roleNames: Partial<Record<string, AdminMessage>> = {
    User: "User",
    Manager: "Employee",
    TenancyAdmin: "Team leader",
    TenancySuperAdmin: "Team administrator",
    Admin: "Staff administrator",
    SuperAdmin: "Super administrator",
};

export function adminRoleName(role: string, tr: AdminText) {
    const name = roleNames[role];
    return name ? tr(name) : role;
}

export function adminSignInMethod(provider: string, tr: AdminText) {
    return provider === "Password" ? tr("Password") : provider;
}
