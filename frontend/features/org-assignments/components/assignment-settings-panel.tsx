"use client";

import { useInterfaceText } from "@/shared/hooks/use-interface-text";
import { useState } from "react";
import { Button } from "@/shared/components/button";
import { Card, CardContent } from "@/shared/components/card";
import { TextInput, Textarea } from "@/shared/components/input";
import { describeCompletionRule } from "@/features/assignments/utils/completion-rule";
import { AudiencePicker } from "@/features/org-assignments/components/audience-picker";
import { describeContentKind } from "@/features/org-assignments/constants/assignment-dictionary";
import { useUpdateAssignment } from "@/features/org-assignments/hooks/use-org-assignments";
import type {
    Assignment,
    AssignmentAudienceKind,
} from "@/features/org-assignments/types/assignment";
import { describeAssignmentWriteFailure } from "@/features/org-assignments/utils/api-failure";
import { buildAudienceRule, validateAudienceRule } from "@/features/org-assignments/utils/audience-rule";
import {
    buildRepeatScheduleDocument,
    readRepeatOffsetDays,
    validateRepeatOffsetDays,
    REPEAT_SCHEDULE_LIMITS,
} from "@/features/org-assignments/utils/repeat-schedule";
import {
    readDeadlineInput,
    readOpensAtInput,
    writeDateInput,
    writeDateTimeInput,
} from "@/features/org-assignments/utils/schedule-input";

interface AssignmentSettingsPanelProps {
    assignment: Assignment;
}

/**
 * «Содержание и настройки», collapsed by default.
 *
 * On an issued assignment `sourceType`, `sourceRef`, `content` and `completionRule` are shown but
 * frozen — every recorded attempt was scored against them, and the database refuses to change them
 * regardless of what this screen sends. Title, goal, audience, dates and repeats stay editable,
 * because adding a new hire and extending a deadline are ordinary acts of running a team.
 */
export function AssignmentSettingsPanel({ assignment }: AssignmentSettingsPanelProps) {
    const text = useInterfaceText();
    const [isExpanded, setIsExpanded] = useState(false);
    const [title, setTitle] = useState(assignment.title);
    const [goal, setGoal] = useState(assignment.goal ?? "");
    const [audienceKind, setAudienceKind] = useState<AssignmentAudienceKind>(
        (assignment.audience.kind as AssignmentAudienceKind) ?? "whole_team"
    );
    const [selectedUserIds, setSelectedUserIds] = useState<string[]>(
        assignment.audience.userIds ?? []
    );
    const [opensAtInput, setOpensAtInput] = useState(writeDateTimeInput(assignment.opensAt));
    const [deadlineInput, setDeadlineInput] = useState(writeDateInput(assignment.deadline));
    const [isRepeatEnabled, setIsRepeatEnabled] = useState(assignment.repeatSchedule !== null);
    const [repeatOffsetDays, setRepeatOffsetDays] = useState<number[]>(
        readRepeatOffsetDays(assignment.repeatSchedule)
    );
    const [saveFailure, setSaveFailure] = useState<string | null>(null);
    const [wasSaved, setWasSaved] = useState(false);

    const updateAssignmentMutation = useUpdateAssignment(assignment.id);

    const isClosed = assignment.status === "closed";
    const isActive = assignment.status === "active";
    const audience = buildAudienceRule(audienceKind, selectedUserIds);
    const audienceFailure = validateAudienceRule(audience);
    const repeatFailure = isRepeatEnabled ? validateRepeatOffsetDays(repeatOffsetDays) : null;
    const completionRuleSentence = describeCompletionRule(assignment.completionRule, text("ru", "en"));

    const save = async () => {
        setSaveFailure(null);
        setWasSaved(false);
        try {
            await updateAssignmentMutation.mutateAsync({
                title: title.trim(),
                goal: goal.trim().length > 0 ? goal.trim() : null,
                sourceType: assignment.sourceType,
                sourceRef: assignment.sourceRef,
                content: assignment.content,
                audience,
                opensAt: readOpensAtInput(opensAtInput),
                deadline: readDeadlineInput(deadlineInput),
                completionRule: assignment.completionRule,
                repeatSchedule: buildRepeatScheduleDocument(isRepeatEnabled, repeatOffsetDays),
            });
            setWasSaved(true);
        } catch (failure) {
            setSaveFailure(describeAssignmentWriteFailure(failure, "save"));
        }
    };

    return (
        <Card>
            <CardContent>
                <div className="flex items-center justify-between gap-3">
                    <h2 className="text-xs font-semibold uppercase tracking-wide text-ink-3">{text("Содержание и настройки", "Content and settings")}</h2>
                    <Button
                        variant="ghost"
                        size="sm"
                        onClick={() => setIsExpanded(!isExpanded)}
                        aria-expanded={isExpanded}
                    >
                        {isExpanded ? text("Свернуть", "Collapse") : text("Развернуть", "Expand")}
                    </Button>
                </div>

                {isExpanded && (
                    <div className="mt-4 flex flex-col gap-4">
                        {isActive && (
                            <p className="text-xs text-ink-4">{text("После выдачи содержание и порог заморожены: люди уже отвечают против них. Название, цель, состав, сроки и повторы менять можно.", "After an assignment is issued, its content and passing score stay fixed. You can edit the title, goal, audience, dates and repeats.")}</p>
                        )}

                        <div>
                            <div className="mb-1 text-xs text-ink-3">{text("Содержание", "Content")}</div>
                            <ol className="flex flex-col gap-1 text-sm text-ink-2">
                                {assignment.content.length === 0 && (
                                    <li className="text-ink-4">{text("Содержания нет.", "No content yet.")}</li>
                                )}
                                {[...assignment.content]
                                    .sort((left, right) => left.orderIndex - right.orderIndex)
                                    .map((item) => (
                                        <li key={`${item.kind}:${item.reference}`}>
                                            {item.orderIndex + 1}. {describeContentKind(item.kind)} ·{" "}
                                            <span className="text-ink-3">{item.reference}</span>
                                            {item.persona?.name && (
                                                <span className="text-ink-3">
                                                    {" "}{text("· персона", "· persona")} {item.persona.name}
                                                </span>
                                            )}
                                        </li>
                                    ))}
                            </ol>
                        </div>

                        <div>
                            <div className="mb-1 text-xs text-ink-3">{text("Порог", "Passing score")}</div>
                            <p className="text-sm text-ink-2">
                                {completionRuleSentence ?? text("Порог задан правилом, которое эта версия панели не умеет показывать.", "This version of the panel cannot display the completion rule.")}
                            </p>
                        </div>

                        <TextInput
                            label={text("Название", "Title")}
                            value={title}
                            disabled={isClosed}
                            onChange={(changeEvent) => setTitle(changeEvent.target.value)}
                        />
                        <Textarea
                            label={text("Цель", "Goal")}
                            rows={2}
                            value={goal}
                            disabled={isClosed}
                            onChange={(changeEvent) => setGoal(changeEvent.target.value)}
                        />

                        <div>
                            <div className="mb-2 text-xs text-ink-3">{text("Кому", "Audience")}</div>
                            <AudiencePicker
                                audienceKind={audienceKind}
                                selectedUserIds={selectedUserIds}
                                onAudienceKindChange={setAudienceKind}
                                onSelectedUserIdsChange={setSelectedUserIds}
                                disabled={isClosed}
                                error={audienceFailure}
                            />
                            <p className="mt-1 text-xs text-ink-4">{text("Нанялся человек после выдачи — добавьте его сюда и нажмите «Сохранить». Строки дописываются, никто не удаляется.", "Add new team members here and save. This keeps the existing enrollments.")}</p>
                        </div>

                        <div className="grid gap-3 sm:grid-cols-2">
                            <TextInput
                                type="datetime-local"
                                label={text("Открыть", "Opens")}
                                value={opensAtInput}
                                disabled={isClosed}
                                onChange={(changeEvent) => setOpensAtInput(changeEvent.target.value)}
                            />
                            <TextInput
                                type="date"
                                label={text("Срок", "Deadline")}
                                value={deadlineInput}
                                disabled={isClosed}
                                onChange={(changeEvent) => setDeadlineInput(changeEvent.target.value)}
                            />
                        </div>

                        <div className="flex flex-col gap-2">
                            <label className="flex items-center gap-2 text-sm text-ink-2">
                                <input
                                    type="checkbox"
                                    checked={isRepeatEnabled}
                                    disabled={isClosed}
                                    onChange={(changeEvent) =>
                                        setIsRepeatEnabled(changeEvent.target.checked)
                                    }
                                />{text("Повторить сокращённо", "Repeat with a shorter version")}</label>
                            {isRepeatEnabled && (
                                <div className="ml-6 flex flex-wrap items-center gap-2 text-sm text-ink-2">{text("через", "after")}{repeatOffsetDays.map((offsetDay, index) => (
                                        <input
                                            key={index}
                                            type="number"
                                            aria-label={`${text("Интервал повтора", "Repeat interval")} ${index + 1}`}
                                            className="w-20 rounded-lg border border-line bg-surface px-2 py-1 text-sm text-ink"
                                            min={REPEAT_SCHEDULE_LIMITS.minimumOffsetDays}
                                            max={REPEAT_SCHEDULE_LIMITS.maximumOffsetDays}
                                            value={offsetDay}
                                            disabled={isClosed}
                                            onChange={(changeEvent) =>
                                                setRepeatOffsetDays(
                                                    repeatOffsetDays.map((existing, position) =>
                                                        position === index
                                                            ? Number(changeEvent.target.value)
                                                            : existing
                                                    )
                                                )
                                            }
                                        />
                                    ))}{text("дней", "days")}</div>
                            )}
                            {repeatFailure && (
                                <p className="text-xs" style={{ color: "var(--heart)" }} role="alert">
                                    {repeatFailure}
                                </p>
                            )}
                            {isActive && (
                                <p className="text-xs text-ink-4">{text("Отменить оставшиеся волны можно только сейчас: у закрытого задания расписание заморожено вместе со всем остальным.", "Cancel remaining repeats before closing the assignment. Closing locks the schedule.")}</p>
                            )}
                        </div>

                        {saveFailure && (
                            <p className="text-sm" style={{ color: "var(--heart)" }} role="alert">
                                {saveFailure}
                            </p>
                        )}
                        {wasSaved && <p className="text-sm text-ink-3">{text("Изменения сохранены.", "Changes saved.")}</p>}

                        {!isClosed && (
                            <div className="flex justify-end">
                                <Button
                                    variant="primary"
                                    loading={updateAssignmentMutation.isPending}
                                    disabled={audienceFailure !== null || repeatFailure !== null}
                                    onClick={() => void save()}
                                >{text("Сохранить", "Save")}</Button>
                            </div>
                        )}
                    </div>
                )}
            </CardContent>
        </Card>
    );
}
