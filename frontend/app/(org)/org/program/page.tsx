"use client";

import { useMemo, useState } from "react";
import { Button } from "@/shared/components/button";
import { Card, CardContent } from "@/shared/components/card";
import { ErrorState } from "@/shared/components/error-state";
import { PageHeader } from "@/shared/components/page-header";
import { Skeleton } from "@/shared/components/skeleton";
import {
    ENROLLMENT_TABLE_TITLE,
    ENROLL_BUTTON_LABEL,
    LOAD_FAILED_MESSAGE,
    LOAD_FAILED_TITLE,
    PROGRAM_PAGE_SUBTITLE,
    PROGRAM_PAGE_TITLE,
} from "@/features/org-program/constants/program-dictionary";
import { EnrollPeopleDialog } from "@/features/org-program/components/enroll-people-dialog";
import { EnrollmentTable } from "@/features/org-program/components/enrollment-table";
import { VersionItemsDialog } from "@/features/org-program/components/version-items-dialog";
import {
    describeProgramWriteFailure,
    useEnsureProgramDraft,
    useProgramEnrollments,
    useProgramRoster,
    useProgramVersions,
    usePublishProgramVersion,
} from "@/features/org-program/hooks/use-program";
import {
    buildMemberNameLookup,
    selectCurrentPublishedVersion,
    selectEnrollableMembers,
} from "@/features/org-program/lib/program-versions";
export default function OrganizationProgramPage() {
    const versionsQuery = useProgramVersions();
    const enrollmentsQuery = useProgramEnrollments();
    const rosterQuery = useProgramRoster();

    const ensureDraftMutation = useEnsureProgramDraft();
    const publishMutation = usePublishProgramVersion();

    const [viewContents, setViewContents] = useState(false);
    const [isEnrollDialogOpen, setIsEnrollDialogOpen] = useState(false);
    const [publishNotice, setPublishNotice] = useState<string | null>(null);
    const [saveError, setSaveError] = useState<string | null>(null);

    const versions = useMemo(() => versionsQuery.data ?? [], [versionsQuery.data]);
    const enrollments = useMemo(() => enrollmentsQuery.data ?? [], [enrollmentsQuery.data]);
    const rosterMembers = useMemo(() => rosterQuery.data ?? [], [rosterQuery.data]);

    const currentPublishedVersion = useMemo(
        () => selectCurrentPublishedVersion(versions),
        [versions]
    );

    const memberNamesByUserId = useMemo(() => buildMemberNameLookup(rosterMembers), [rosterMembers]);
    const enrollableMembers = useMemo(
        () => selectEnrollableMembers(rosterMembers, enrollments),
        [rosterMembers, enrollments]
    );

    const saving = ensureDraftMutation.isPending || publishMutation.isPending;
    const saveProgram = async () => {
        setSaveError(null);
        setPublishNotice(null);
        try {
            await ensureDraftMutation.mutateAsync();
            const result = await publishMutation.mutateAsync();
            setPublishNotice(result.createdNewVersion ? "Программа сохранена." : "Программа уже актуальна.");
        } catch (error) {
            setSaveError(describeProgramWriteFailure(error, "Не удалось сохранить программу. Попробуйте ещё раз."));
        }
    };

    if (versionsQuery.isLoading || enrollmentsQuery.isLoading) {
        return (
            <>
                <PageHeader title={PROGRAM_PAGE_TITLE} subtitle={PROGRAM_PAGE_SUBTITLE} />
                <div className="flex flex-col gap-4">
                    <Skeleton height={140} rounded={16} />
                    <Skeleton height={220} rounded={16} />
                </div>
            </>
        );
    }

    if (versionsQuery.isError || enrollmentsQuery.isError) {
        return (
            <>
                <PageHeader title={PROGRAM_PAGE_TITLE} subtitle={PROGRAM_PAGE_SUBTITLE} />
                <ErrorState
                    title={LOAD_FAILED_TITLE}
                    message={LOAD_FAILED_MESSAGE}
                    onRetry={() => {
                        versionsQuery.refetch();
                        enrollmentsQuery.refetch();
                    }}
                />
            </>
        );
    }

    return (
        <>
            <PageHeader title={PROGRAM_PAGE_TITLE} subtitle={PROGRAM_PAGE_SUBTITLE} />

            {saveError && (
                <p className="text-sm mb-4" style={{ color: "var(--bad)" }} role="alert">
                    {saveError}
                </p>
            )}

            {publishNotice && (
                <p className="text-sm mb-4 text-ink-2" role="status">
                    {publishNotice}
                </p>
            )}

            <Card className="mb-6">
                <CardContent>
                    <div className="flex flex-wrap items-center gap-3">
                        {currentPublishedVersion && (
                            <Button variant="outline" onClick={() => setViewContents(true)}>Посмотреть уроки</Button>
                        )}
                        <Button variant="primary" loading={saving} onClick={() => void saveProgram()}>
                            {currentPublishedVersion ? "Обновить программу" : "Подготовить программу"}
                        </Button>
                    </div>
                </CardContent>
            </Card>

            <div className="flex items-center justify-between gap-3 mb-3 flex-wrap">
                <h2 className="text-xs font-medium text-ink-3 uppercase tracking-wide">
                    {ENROLLMENT_TABLE_TITLE}
                </h2>
                {currentPublishedVersion && (
                    <div className="flex items-center gap-3 flex-wrap">
                        <Button
                            size="sm"
                            variant="outline"
                            onClick={() => setIsEnrollDialogOpen(true)}
                        >
                            {ENROLL_BUTTON_LABEL}
                        </Button>
                    </div>
                )}
            </div>

            <EnrollmentTable
                enrollments={enrollments}
                memberNamesByUserId={memberNamesByUserId}
                isLoading={enrollmentsQuery.isFetching && enrollments.length === 0}
            />

            <VersionItemsDialog
                open={viewContents}
                title="Уроки программы"
                programVersionId={currentPublishedVersion?.id ?? null}
                onClose={() => setViewContents(false)}
            />

            {currentPublishedVersion && (
                <EnrollPeopleDialog
                    open={isEnrollDialogOpen}
                    enrollableMembers={enrollableMembers}
                    isRosterLoading={rosterQuery.isLoading}
                    isRosterKnown={!rosterQuery.isError}
                    onClose={() => setIsEnrollDialogOpen(false)}
                />
            )}
        </>
    );
}
