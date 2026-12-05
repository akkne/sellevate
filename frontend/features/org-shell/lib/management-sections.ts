import { ORGANIZATION_NAVIGATION_ITEMS, isOrganizationNavigationItemActive, type ManagementPrint } from "../constants/navigation";

export const managementRoot = "/team/manage";

export function managementHref(orgHref: string) {
    return managementRoot + orgHref.slice("/org".length);
}

export function managementSection(pathname: string) {
    const orgPath = "/org" + pathname.slice(managementRoot.length);
    return ORGANIZATION_NAVIGATION_ITEMS.find(item => isOrganizationNavigationItemActive(item.href, orgPath))
        ?? ORGANIZATION_NAVIGATION_ITEMS[0];
}

export function managementPrint(pathname: string, sectionPrint: ManagementPrint): ManagementPrint {
    if (pathname.startsWith(managementRoot + "/content/adaptations")) return "playbook";
    if (pathname.startsWith(managementRoot + "/content/overrides")) return "whistle";
    return sectionPrint;
}

export const printColors: Record<ManagementPrint, string> = {
    stopwatch: "bg-studio-blue text-white",
    playbook: "bg-studio-paper text-studio-ink",
    microphone: "bg-studio-ink text-white",
    jerseys: "bg-studio-lime text-studio-ink",
    editions: "bg-studio-blue text-white",
    whistle: "bg-studio-ink text-white",
};
