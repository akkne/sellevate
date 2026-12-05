"use client";

import { useInterfaceText } from "@/shared/hooks/use-interface-text";
import { useOrganizationWorkspace } from "@/features/org-shell/hooks/use-organization-workspace";
import { useEffect, useState } from "react";
import { useRouter } from "next/navigation";
import { Button } from "@/shared/components/button";
import { Card, CardContent, CardSkeleton } from "@/shared/components/card";
import { ErrorState } from "@/shared/components/error-state";
import { WorkspacePageHeader as PageHeader } from "@/features/org-shell/components/workspace-page-header";
import { InterviewQuestion } from "@/features/org-profile/components/interview-question";
import { MaterialRunDialog } from "@/features/org-profile/components/material-run-dialog";
import { ProfileDraftPreview } from "@/features/org-profile/components/profile-draft-preview";
import { ProfileFullForm } from "@/features/org-profile/components/profile-full-form";
import { ProfileSummary } from "@/features/org-profile/components/profile-summary";
import { ReadinessBanner } from "@/features/org-profile/components/readiness-banner";
import {
    describeProfileWriteFailure,
    useAnswerProfileQuestion,
    useApplyProfileDraft,
    useOrganizationProfile,
    useOrganizationProfileGaps,
    usePreviewProfileDraft,
    useReplaceOrganizationProfile,
    useStartMaterialRun,
} from "@/features/org-profile/hooks/use-organization-profile";
import type { ExtractedProfileDraft } from "@/features/org-profile/types/organization-profile";
import { clearHandedOverDraft, readHandedOverDraft } from "@/features/org-profile/utils/draft-handoff";
import {
    buildPatchForAnswer,
    countRemainingQuestions,
    selectVisibleQuestions,
    type ProfileAnswerDraft,
} from "@/features/org-profile/utils/interview-answers";
import { formatQuestionCount } from "@/features/org-profile/utils/russian-counts";

const EVENTUAL_CONSISTENCY_NOTE =
    "Изменения доходят до уроков и до ИИ-собеседника за несколько секунд.";

type ProfileScreenMode = "interview" | "form" | "draft";

/**
 * O8 · «Профиль компании» (docs/product/team.md).
 *
 * The screen is an interview by default and a form only on request. That order is the feature: an
 * unfilled profile is not «неполные настройки», it is the state in which every lesson in the product
 * reads «ваш продукт» and 40.19's substitution does nothing at all — and thirty empty inputs are how
 * a profile stays unfilled. Three questions at a time, one `PATCH` per answer.
 */
export default function OrganizationProfilePage() {
    const text = useInterfaceText();
    const workspace = useOrganizationWorkspace();
    const router = useRouter();

    const profileQuery = useOrganizationProfile();
    const gapsQuery = useOrganizationProfileGaps();

    const answerQuestion = useAnswerProfileQuestion();
    const replaceProfile = useReplaceOrganizationProfile();
    const previewDraft = usePreviewProfileDraft();
    const applyDraft = useApplyProfileDraft();
    const startMaterialRun = useStartMaterialRun();

    const [mode, setMode] = useState<ProfileScreenMode>("interview");
    const [handedOverDraft, setHandedOverDraft] = useState<ExtractedProfileDraft | null>(null);
    const [skippedGapCodes, setSkippedGapCodes] = useState<string[]>([]);
    const [answeringGapCode, setAnsweringGapCode] = useState<string | null>(null);
    const [answerErrorsByGapCode, setAnswerErrorsByGapCode] = useState<Record<string, string>>({});
    const [isMaterialDialogOpen, setIsMaterialDialogOpen] = useState(false);
    const [materialRunError, setMaterialRunError] = useState<string | null>(null);
    const [formSaveError, setFormSaveError] = useState<string | null>(null);

    const previewDraftMutate = previewDraft.mutate;

    useEffect(() => {
        const draft = readHandedOverDraft();
        if (!draft) return;
        setHandedOverDraft(draft);
        setMode("draft");
        previewDraftMutate(draft);
    }, [previewDraftMutate]);

    const leaveDraftMode = () => {
        clearHandedOverDraft();
        setHandedOverDraft(null);
        previewDraft.reset();
        applyDraft.reset();
        setMode("interview");
    };

    const submitAnswer = async (gapCode: string, draft: ProfileAnswerDraft) => {
        setAnsweringGapCode(gapCode);
        setAnswerErrorsByGapCode((current) => {
            const next = { ...current };
            delete next[gapCode];
            return next;
        });

        try {
            await answerQuestion.mutateAsync(buildPatchForAnswer(gapCode, draft));
        } catch (error) {
            setAnswerErrorsByGapCode((current) => ({
                ...current,
                [gapCode]: describeProfileWriteFailure(error),
            }));
        } finally {
            setAnsweringGapCode(null);
        }
    };

    const isLoading = profileQuery.isLoading || gapsQuery.isLoading;
    const hasLoadFailed = profileQuery.isError || gapsQuery.isError;

    if (isLoading) {
        return (
            <>
                <PageHeader title={text("Профиль компании", "Company profile")} />
                <div className="space-y-4 max-w-3xl">
                    <CardSkeleton lines={2} />
                    <CardSkeleton lines={6} />
                </div>
            </>
        );
    }

    if (hasLoadFailed) {
        return (
            <>
                <PageHeader title={text("Профиль компании", "Company profile")} />
                <ErrorState
                    message={text("Не удалось загрузить профиль компании. Проверьте подключение и попробуйте снова.", "Couldn’t load the company profile. Check your connection and try again.")}
                    onRetry={() => {
                        void profileQuery.refetch();
                        void gapsQuery.refetch();
                    }}
                />
            </>
        );
    }

    const profile = profileQuery.data ?? null;
    const gaps = gapsQuery.data;
    const visibleQuestions = selectVisibleQuestions(gaps, skippedGapCodes);
    const remainingQuestionCount = countRemainingQuestions(gaps, visibleQuestions.length);
    const isProfileComplete = (gaps?.totalGapCount ?? 0) === 0;

    if (mode === "draft") {
        return (
            <>
                <PageHeader
                    title={text("Что ИИ прочитал в ваших материалах", "What AI found in your materials")}
                    subtitle={text("Ничего не изменится, пока вы не нажмёте «Применить».", "Select Apply to save these changes.")}
                    backHref={`${workspace}/profile`}
                    backLabel={text("Профиль", "Profile")}
                />
                <div className="max-w-3xl">
                    <ProfileDraftPreview
                        preview={previewDraft.data ?? null}
                        isLoading={previewDraft.isPending}
                        loadError={
                            previewDraft.isError
                                ? describeProfileWriteFailure(previewDraft.error)
                                : null
                        }
                        isApplying={applyDraft.isPending}
                        applyError={
                            applyDraft.isError
                                ? describeProfileWriteFailure(applyDraft.error)
                                : null
                        }
                        onApply={(acceptedFields) => {
                            if (!handedOverDraft) return;
                            applyDraft.mutate(
                                { draft: handedOverDraft, acceptedFields },
                                { onSuccess: leaveDraftMode }
                            );
                        }}
                        onCancel={leaveDraftMode}
                    />
                    <p className="mt-4 text-xs text-ink-3">{text(EVENTUAL_CONSISTENCY_NOTE, "Changes reach lessons and the AI conversation partner within a few seconds.")}</p>
                </div>
            </>
        );
    }

    if (mode === "form") {
        return (
            <>
                <PageHeader
                    title={text("Все поля профиля", "All profile fields")}
                    subtitle={text("Сохраняется целиком, одной кнопкой.", "Save all profile fields together.")}
                    backHref={`${workspace}/profile`}
                    backLabel={text("Профиль", "Profile")}
                />
                <div className="max-w-3xl">
                    <ProfileFullForm
                        profile={profile}
                        isSaving={replaceProfile.isPending}
                        saveError={formSaveError}
                        onSave={(request) => {
                            setFormSaveError(null);
                            replaceProfile.mutate(request, {
                                onSuccess: () => setMode("interview"),
                                onError: (error) =>
                                    setFormSaveError(describeProfileWriteFailure(error)),
                            });
                        }}
                        onClose={() => {
                            setFormSaveError(null);
                            setMode("interview");
                        }}
                    />
                    <p className="mt-4 text-xs text-ink-3">{text(EVENTUAL_CONSISTENCY_NOTE, "Changes reach lessons and the AI conversation partner within a few seconds.")}</p>
                </div>
            </>
        );
    }

    return (
        <>
            <PageHeader
                title={text("Профиль компании", "Company profile")}
                subtitle={text("Из него уроки и собеседник-ИИ берут ваш продукт, ваших клиентов и ваши запреты.", "Lessons and the AI conversation partner use your product details, customer profiles and restrictions.")}
            />

            <div className="space-y-4 max-w-3xl">
                <ReadinessBanner
                    isReadyForParameterization={gaps?.isReadyForParameterization ?? false}
                    remainingOptionalGapCount={gaps?.totalGapCount ?? 0}
                />

                {isProfileComplete ? (
                    <Card>
                        <CardContent>
                            <h2 className="text-sm font-medium text-ink mb-3">{text("Профиль заполнен", "Profile complete")}</h2>
                            {profile ? (
                                <ProfileSummary profile={profile} />
                            ) : (
                                <p className="text-sm text-ink-3">{text("Профиль сохранён, но его не удалось прочитать. Обновите страницу.", "Your profile was saved. Refresh the page to reload it.")}</p>
                            )}
                        </CardContent>
                    </Card>
                ) : visibleQuestions.length === 0 ? (
                    <Card>
                        <CardContent>
                            <p className="text-sm text-ink-3">{text("На сегодня вопросов не осталось. Остальное можно дописать в полной форме.", "You’ve answered today’s questions. You can edit the full profile at any time.")}</p>
                        </CardContent>
                    </Card>
                ) : (
                    <Card>
                        <CardContent>
                            <ul className="divide-y divide-line">
                                {visibleQuestions.map((gap) => (
                                    <InterviewQuestion
                                        key={gap.code}
                                        gap={gap}
                                        isSaving={answeringGapCode === gap.code}
                                        saveError={answerErrorsByGapCode[gap.code] ?? null}
                                        onAnswer={(draft) => submitAnswer(gap.code, draft)}
                                        onSkip={() =>
                                            setSkippedGapCodes((current) => [...current, gap.code])
                                        }
                                    />
                                ))}
                            </ul>
                            {remainingQuestionCount > 0 && (
                                <p className="mt-4 text-xs text-ink-3">{text("Осталось ещё", "Still to answer")} {text(formatQuestionCount(remainingQuestionCount), `${remainingQuestionCount} ${remainingQuestionCount === 1 ? "question" : "questions"}`)}.
                                </p>
                            )}
                        </CardContent>
                    </Card>
                )}

                <Card>
                    <CardContent className="flex flex-wrap items-center justify-between gap-3">
                        <p className="text-sm text-ink-3 max-w-md">{text("Быстрее: загрузите презентацию продукта и скрипт звонка — ИИ заполнит, что сможет, и спросит только про пробелы.", "Upload a product deck and a call script to prefill the profile and identify missing details.")}</p>
                        <Button
                            variant="secondary"
                            iconRightName="arrow-right"
                            onClick={() => {
                                setMaterialRunError(null);
                                setIsMaterialDialogOpen(true);
                            }}
                        >{text("Заполнить по материалам", "Fill from materials")}</Button>
                    </CardContent>
                </Card>

                <div className="flex flex-wrap items-center justify-between gap-3">
                    <Button variant="ghost" onClick={() => setMode("form")}>{text("Показать все поля профиля", "Show all profile fields")}</Button>
                    <p className="text-xs text-ink-3">{text(EVENTUAL_CONSISTENCY_NOTE, "Changes reach lessons and the AI conversation partner within a few seconds.")}</p>
                </div>
            </div>

            <MaterialRunDialog
                open={isMaterialDialogOpen}
                isStarting={startMaterialRun.isPending}
                startError={materialRunError}
                onClose={() => setIsMaterialDialogOpen(false)}
                onStart={(title, material) => {
                    setMaterialRunError(null);
                    startMaterialRun.mutate(
                        { title, material },
                        {
                            onSuccess: (run) => {
                                setIsMaterialDialogOpen(false);
                                router.push(`${workspace}/content/generation/${run.id}`);
                            },
                            onError: (error) =>
                                setMaterialRunError(describeProfileWriteFailure(error)),
                        }
                    );
                }}
            />
        </>
    );
}
