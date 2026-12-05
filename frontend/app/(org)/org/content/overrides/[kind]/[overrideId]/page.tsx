"use client";

import { useInterfaceText } from "@/shared/hooks/use-interface-text";
import { useOrganizationWorkspace } from "@/features/org-shell/hooks/use-organization-workspace";
import Link from "next/link";
import { useParams, useRouter } from "next/navigation";
import { useMemo, useState } from "react";
import { Button } from "@/shared/components/button";
import { Card, CardContent, CardSkeleton } from "@/shared/components/card";
import { ConfirmDialog } from "@/shared/components/confirm-dialog";
import { EmptyState } from "@/shared/components/empty-state";
import { ErrorState } from "@/shared/components/error-state";
import { WorkspacePageHeader as PageHeader } from "@/features/org-shell/components/workspace-page-header";
import { DialogModePromptEditor } from "@/features/org-content-overrides/components/dialog-mode-prompt-editor";
import { OverrideStateBadge } from "@/features/org-content-overrides/components/override-state-badge";
import {
    ThreeWayCompare,
    type CompareColumn,
} from "@/features/org-content-overrides/components/three-way-compare";
import {
    NO_AUTO_MERGE_NOTICE,
    NO_BASE_AT_FORK_NOTICE,
    PLATFORM_PANEL_EDIT_HREFS,
    PLATFORM_PANEL_EDIT_NOTICE,
    describeOverrideKind,
    describeOverrideState,
    resolveOverrideState,
} from "@/features/org-content-overrides/constants/override-dictionary";
import {
    useAcceptBase,
    useAcceptDialogModeBase,
    useContentOverrideReview,
    useDialogModeOverrideReview,
    useKeepDialogModeOverride,
    useKeepOverride,
    useUpdateDialogModePrompts,
} from "@/features/org-content-overrides/hooks/use-content-overrides";
import { useLessonVersions } from "@/features/org-content-overrides/hooks/use-lesson-editor";
import {
    isOverrideKind,
    type LearningOverrideKind,
} from "@/features/org-content-overrides/types/content-override";

const BACK_LABEL = "Свои версии";

const ACCEPT_BASE_CONFIRM_BODY =
    "Ваша версия уйдёт в архив (не удалится — на неё ссылаются записи о прохождении). Команда снова будет видеть общий материал.";

/**
 * O15 «Разбор» (docs/product/team.md O15).
 *
 * Three columns and three actions, and **no fourth action**: there is no «слить автоматически»
 * button because the model has no merge, on purpose (docs/product/generation.md §2.6). Nothing
 * on this screen computes a diff either — the server returns whole documents and the screen shows
 * them side by side.
 */
export default function OrganizationContentOverrideReviewPage() {
    const text = useInterfaceText();
    const workspace = useOrganizationWorkspace();
    const workspaceBackHref = `${workspace}/content/overrides`;
    const routeParameters = useParams<{ kind: string; overrideId: string }>();
    const kind = routeParameters?.kind ?? "";
    const overrideId = routeParameters?.overrideId ?? "";

    if (!isOverrideKind(kind)) {
        return (
            <>
                <PageHeader title={text("Разбор", "Review")} backHref={workspaceBackHref} backLabel={text(BACK_LABEL, "Custom versions")} />
                <EmptyState
                    icon="warning"
                    title={text("Неизвестный тип материала", "Unknown material type")}
                    description={text("Такого раздела нет. Вернитесь к списку своих версий и откройте нужную копию оттуда.", "Go back to your custom versions and open a copy from the list.")}
                />
            </>
        );
    }

    return kind === "modes" ? (
        <DialogModeOverrideReviewScreen overrideId={overrideId} />
    ) : (
        <LearningOverrideReviewScreen kind={kind} overrideId={overrideId} />
    );
}

function ReviewSkeleton() {
    const text = useInterfaceText();
    const workspace = useOrganizationWorkspace();
    const workspaceBackHref = `${workspace}/content/overrides`;
    return (
        <>
            <PageHeader title={text("Разбор", "Review")} backHref={workspaceBackHref} backLabel={text(BACK_LABEL, "Custom versions")} />
            <CardSkeleton lines={6} showHeader={false} />
        </>
    );
}

function NoAutoMergeNotice() {
    const text = useInterfaceText();
    return (
        <p className="mt-6 rounded-xl bg-bg-2 p-4 text-sm text-ink-2">{text(NO_AUTO_MERGE_NOTICE, "Review the changes and choose which version your team will use.")}</p>
    );
}

function LearningOverrideReviewScreen({
    kind,
    overrideId,
}: {
    kind: LearningOverrideKind;
    overrideId: string;
}) {
    const text = useInterfaceText();
    const workspace = useOrganizationWorkspace();
    const workspaceBackHref = `${workspace}/content/overrides`;
    const router = useRouter();
    const reviewQuery = useContentOverrideReview(kind, overrideId);
    const acceptBase = useAcceptBase();
    const keepOverride = useKeepOverride();
    const [isConfirmingAcceptBase, setIsConfirmingAcceptBase] = useState(false);

    const summary = reviewQuery.data?.summary ?? null;

    // Version numbers for the column headings live on the base lesson's own history, not in the
    // review payload — it carries version ids only. Lessons only: the other families have none.
    const baseVersionsQuery = useLessonVersions(
        summary?.baseId ?? "",
        kind === "lessons" && Boolean(summary?.baseId)
    );

    const versionNumberById = useMemo(() => {
        const lookup = new Map<string, number>();
        for (const version of baseVersionsQuery.data ?? []) lookup.set(version.id, version.versionNumber);
        return lookup;
    }, [baseVersionsQuery.data]);

    const describeVersion = (versionId: string | null, fallback: string) => {
        if (versionId === null) return fallback;
        const versionNumber = versionNumberById.get(versionId);
        return versionNumber === undefined ? fallback : `версия ${versionNumber}`;
    };

    if (reviewQuery.isLoading) return <ReviewSkeleton />;

    if (reviewQuery.isError || !reviewQuery.data || !summary) {
        return (
            <>
                <PageHeader title={text("Разбор", "Review")} backHref={workspaceBackHref} backLabel={text(BACK_LABEL, "Custom versions")} />
                <ErrorState
                    message={text("Не удалось прочитать эту копию. Возможно, её уже разобрали в другой вкладке.", "Couldn’t load this copy. It may have been reviewed in another tab.")}
                    onRetry={() => void reviewQuery.refetch()}
                />
            </>
        );
    }

    const review = reviewQuery.data;
    const state = resolveOverrideState(summary);
    const hasBaseAtFork = review.baseAtFork !== null && review.baseAtFork !== undefined;

    const columns: CompareColumn[] = [
        ...(hasBaseAtFork
            ? [
                  {
                      key: "base-at-fork",
                      title: text("База на момент копирования", "Original when copied"),
                      subtitle: describeVersion(summary.forkedFrom, text("точка форка", "at the time of copying")),
                      document: review.baseAtFork,
                  },
              ]
            : []),
        {
            key: "override",
            title: text("Ваша версия", "Your version"),
            subtitle: text("с вашими правками", "with your changes"),
            document: review.override,
        },
        {
            key: "base-current",
            title: text("База сейчас", "Current original"),
            subtitle: describeVersion(summary.baseCurrent, text("текущий оригинал", "latest shared version")),
            document: review.baseCurrent,
        },
    ];

    const editHref =
        kind === "lessons"
            ? `${workspace}/content/lessons/${summary.overrideId}`
            : PLATFORM_PANEL_EDIT_HREFS[kind];

    const isActing = acceptBase.isPending || keepOverride.isPending;

    return (
        <>
            <PageHeader
                title={summary.title}
                subtitle={`${describeOverrideKind(kind, text)} · ${describeOverrideState(state, text).label}`}
                backHref={workspaceBackHref}
                backLabel={text(BACK_LABEL, "Custom versions")}
                action={<OverrideStateBadge state={state} />}
            />

            <p className="mb-4 text-sm text-ink-3">{describeOverrideState(state, text).hint}</p>

            <Card>
                <CardContent>
                    <ThreeWayCompare
                        columns={columns}
                        missingBaseAtForkNotice={hasBaseAtFork ? undefined : text(NO_BASE_AT_FORK_NOTICE, "The original at the time of copying is unavailable.")}
                    />
                </CardContent>
            </Card>

            <NoAutoMergeNotice />

            <div className="mt-6 flex flex-wrap gap-3">
                <div>
                    <Button
                        variant="secondary"
                        disabled={isActing}
                        onClick={() => setIsConfirmingAcceptBase(true)}
                    >{text("Взять базу", "Use the original")}</Button>
                    <p className="mt-1 max-w-[200px] text-xs text-ink-3">{text("ваша копия уйдёт в архив, команда вернётся к общему материалу", "Archive your copy and switch the team to the shared material")}</p>
                </div>
                <div>
                    <Button
                        variant="secondary"
                        disabled={isActing}
                        onClick={() =>
                            keepOverride.mutate(
                                { kind, overrideId },
                                { onSuccess: () => void reviewQuery.refetch() }
                            )
                        }
                    >
                        {keepOverride.isPending ? text("Отмечаем…", "Marking…") : text("Оставить своё", "Keep my version")}
                    </Button>
                    <p className="mt-1 max-w-[200px] text-xs text-ink-3">{text("отметим, что вы посмотрели; текст не изменится", "Mark this version as reviewed and keep your text")}</p>
                </div>
                {editHref && (
                    <div>
                        <Link href={editHref}>
                            <Button variant="primary">{text("Править", "Edit")}</Button>
                        </Link>
                        <p className="mt-1 max-w-[220px] text-xs text-ink-3">
                            {kind === "lessons"
                                ? text("откроется редактор; публикация сама снимет пометку", "Open the editor and publish to mark this version as reviewed")
                                : text(PLATFORM_PANEL_EDIT_NOTICE, "Edit this material in the platform panel.")}
                        </p>
                    </div>
                )}
            </div>

            {(acceptBase.isError || keepOverride.isError) && (
                <p className="mt-4 text-sm text-bad" role="alert">{text("Действие не прошло. Обновите страницу и попробуйте ещё раз.", "That action failed. Refresh the page and try again.")}</p>
            )}

            <ConfirmDialog
                open={isConfirmingAcceptBase}
                title={text("Вернуться к общему материалу?", "Switch back to the shared material?")}
                body={text(ACCEPT_BASE_CONFIRM_BODY, "Your copy will be archived with its completion records. The team will see the shared material again.")}
                confirmLabel={text("Взять базу", "Use the original")}
                tone="danger"
                isPending={acceptBase.isPending}
                onCancel={() => setIsConfirmingAcceptBase(false)}
                onConfirm={() =>
                    acceptBase.mutate(
                        { kind, overrideId },
                        {
                            onSuccess: () => {
                                setIsConfirmingAcceptBase(false);
                                router.push(workspaceBackHref);
                            },
                        }
                    )
                }
            />
        </>
    );
}

function DialogModeOverrideReviewScreen({ overrideId }: { overrideId: string }) {
    const text = useInterfaceText();
    const workspace = useOrganizationWorkspace();
    const workspaceBackHref = `${workspace}/content/overrides`;
    const router = useRouter();
    const reviewQuery = useDialogModeOverrideReview(overrideId);
    const acceptBase = useAcceptDialogModeBase();
    const keepOverride = useKeepDialogModeOverride();
    const updatePrompts = useUpdateDialogModePrompts();
    const [isConfirmingAcceptBase, setIsConfirmingAcceptBase] = useState(false);
    const [isEditing, setIsEditing] = useState(false);

    if (reviewQuery.isLoading) return <ReviewSkeleton />;

    if (reviewQuery.isError || !reviewQuery.data) {
        return (
            <>
                <PageHeader title={text("Разбор", "Review")} backHref={workspaceBackHref} backLabel={text(BACK_LABEL, "Custom versions")} />
                <ErrorState
                    message={text("Не удалось прочитать этот режим диалога. Сервис ИИ мог быть недоступен.", "Couldn’t load this conversation mode. The AI service may be unavailable.")}
                    onRetry={() => void reviewQuery.refetch()}
                />
            </>
        );
    }

    const review = reviewQuery.data;
    const summary = review.summary;
    const state = resolveOverrideState({
        isStale: summary.isStale,
        forkedFrom: summary.forkedFromHash,
        baseCurrent: summary.baseCurrentHash,
    });

    // A mode has no version table, so there is no «база на момент копирования» column to draw: the
    // fork point is a fingerprint and the text it fingerprinted was overwritten in place upstream.
    const columns: CompareColumn[] = [
        {
            key: "override",
            title: text("Ваша версия", "Your version"),
            subtitle: text("с вашими правками", "with your changes"),
            document: {
                chatSystemPrompt: review.overrideChatSystemPrompt,
                feedbackSystemPrompt: review.overrideFeedbackSystemPrompt,
            },
        },
        {
            key: "base-current",
            title: text("База сейчас", "Current original"),
            subtitle: text("текущий оригинал", "latest shared version"),
            document: {
                chatSystemPrompt: review.baseChatSystemPrompt ?? "",
                feedbackSystemPrompt: review.baseFeedbackSystemPrompt ?? "",
            },
        },
    ];

    const isActing = acceptBase.isPending || keepOverride.isPending;

    return (
        <>
            <PageHeader
                title={summary.title}
                subtitle={`${text("режим диалога", "conversation mode")} · ${describeOverrideState(state, text).label}`}
                backHref={workspaceBackHref}
                backLabel={text(BACK_LABEL, "Custom versions")}
                action={<OverrideStateBadge state={state} />}
            />

            <p className="mb-4 text-sm text-ink-3">{describeOverrideState(state, text).hint}</p>

            {isEditing ? (
                <Card>
                    <CardContent>
                        <DialogModePromptEditor
                            chatSystemPrompt={review.overrideChatSystemPrompt}
                            feedbackSystemPrompt={review.overrideFeedbackSystemPrompt}
                            isPending={updatePrompts.isPending}
                            failureMessage={
                                updatePrompts.isError
                                    ? text("Промпты не сохранились. Попробуйте ещё раз.", "Couldn’t save the prompts. Try again.")
                                    : null
                            }
                            onCancel={() => setIsEditing(false)}
                            onSave={(prompts) =>
                                updatePrompts.mutate(
                                    { overrideId, ...prompts },
                                    {
                                        onSuccess: () => {
                                            setIsEditing(false);
                                            void reviewQuery.refetch();
                                        },
                                    }
                                )
                            }
                        />
                    </CardContent>
                </Card>
            ) : (
                <>
                    <Card>
                        <CardContent>
                            <ThreeWayCompare
                                columns={columns}
                                missingBaseAtForkNotice={text(NO_BASE_AT_FORK_NOTICE, "The original at the time of copying is unavailable.")}
                            />
                        </CardContent>
                    </Card>

                    <NoAutoMergeNotice />

                    <div className="mt-6 flex flex-wrap gap-3">
                        <div>
                            <Button
                                variant="secondary"
                                disabled={isActing}
                                onClick={() => setIsConfirmingAcceptBase(true)}
                            >{text("Взять базу", "Use the original")}</Button>
                            <p className="mt-1 max-w-[200px] text-xs text-ink-3">{text("ваша копия уйдёт в архив, команда вернётся к общему режиму", "Archive your copy and switch the team to the shared mode")}</p>
                        </div>
                        <div>
                            <Button
                                variant="secondary"
                                disabled={isActing}
                                onClick={() =>
                                    keepOverride.mutate(overrideId, {
                                        onSuccess: () => void reviewQuery.refetch(),
                                    })
                                }
                            >
                                {keepOverride.isPending ? text("Отмечаем…", "Marking…") : text("Оставить своё", "Keep my version")}
                            </Button>
                            <p className="mt-1 max-w-[200px] text-xs text-ink-3">{text("отметим, что вы посмотрели; текст не изменится", "Mark this version as reviewed and keep your text")}</p>
                        </div>
                        <div>
                            <Button variant="primary" onClick={() => setIsEditing(true)}>{text("Править", "Edit")}</Button>
                            <p className="mt-1 max-w-[220px] text-xs text-ink-3">{text("версий у режима нет — сохранение сразу перенаводит отметку форка", "Saving immediately updates the copy’s reference to the original")}</p>
                        </div>
                    </div>
                </>
            )}

            {(acceptBase.isError || keepOverride.isError) && (
                <p className="mt-4 text-sm text-bad" role="alert">{text("Действие не прошло. Обновите страницу и попробуйте ещё раз.", "That action failed. Refresh the page and try again.")}</p>
            )}

            <ConfirmDialog
                open={isConfirmingAcceptBase}
                title={text("Вернуться к общему режиму?", "Switch back to the shared mode?")}
                body={text(ACCEPT_BASE_CONFIRM_BODY, "Your copy will be archived with its completion records. The team will see the shared material again.")}
                confirmLabel={text("Взять базу", "Use the original")}
                tone="danger"
                isPending={acceptBase.isPending}
                onCancel={() => setIsConfirmingAcceptBase(false)}
                onConfirm={() =>
                    acceptBase.mutate(overrideId, {
                        onSuccess: () => {
                            setIsConfirmingAcceptBase(false);
                            router.push(workspaceBackHref);
                        },
                    })
                }
            />
        </>
    );
}
