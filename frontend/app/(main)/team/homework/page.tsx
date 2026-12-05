import { Suspense } from "react";
import { TeamDashboard } from "@/features/team/components/team-dashboard";

export default function HomeworkPage() {
    return <Suspense><TeamDashboard homework /></Suspense>;
}
