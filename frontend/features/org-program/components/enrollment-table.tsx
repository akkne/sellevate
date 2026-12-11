"use client";

import { DataTable, type Column } from "@/shared/components/data-table";
import { EmptyState } from "@/shared/components/empty-state";
import {
    NO_ENROLLMENTS_DESCRIPTION,
    NO_ENROLLMENTS_TITLE,
} from "../constants/program-dictionary";
import {
    describeUnknownPerson,
    formatProgramDate,
} from "../lib/format-program-text";
import type { ProgramEnrollment } from "../types/program";

interface EnrollmentTableProps {
    enrollments: ProgramEnrollment[];
    memberNamesByUserId: Map<string, string>;
    isLoading: boolean;
}

export function EnrollmentTable({
    enrollments,
    memberNamesByUserId,
    isLoading,
}: EnrollmentTableProps) {
    const columns: Column<ProgramEnrollment>[] = [
        {
            key: "person",
            header: "Человек",
            render: (enrollment) => (
                <span className="font-medium text-ink">
                    {memberNamesByUserId.get(enrollment.userId) ??
                        describeUnknownPerson(enrollment.userId)}
                </span>
            ),
        },
        {
            key: "since",
            header: "Дата зачисления",
            render: enrollment => formatProgramDate(enrollment.enrolledAt),
        },
    ];

    return (
        <DataTable
            columns={columns}
            rows={enrollments}
            rowKey={(enrollment) => enrollment.userId}
            isLoading={isLoading}
            empty={
                <EmptyState
                    icon="users"
                    title={NO_ENROLLMENTS_TITLE}
                    description={NO_ENROLLMENTS_DESCRIPTION}
                />
            }
        />
    );
}
