"use client";

import { useInterfaceText } from "@/shared/hooks/use-interface-text";
import { useState } from "react";
import { Button, IconButton } from "@/shared/components/button";
import { Card, CardContent } from "@/shared/components/card";
import { ConfirmDialog } from "@/shared/components/confirm-dialog";
import { Chip } from "@/shared/components/common";
import { TextInput, Textarea } from "@/shared/components/input";
import {
    ORGANIZATION_PROFILE_FIELDS,
    PROFILE_FIELD_LABELS,
    TONE_SUGGESTIONS,
} from "../constants/profile-fields";
import type {
    OrganizationProfile,
    UpdateOrganizationProfileRequest,
} from "../types/organization-profile";
import {
    findRemovedBannedClaims,
    moveListItem,
    toProfileFormState,
    toUpdateProfileRequest,
    validateProfileForm,
    type ProfileFormState,
} from "../utils/profile-form";

interface ProfileFullFormProps {
    profile: OrganizationProfile | null;
    isSaving: boolean;
    saveError: string | null;
    onSave: (request: UpdateOrganizationProfileRequest) => void;
    onClose: () => void;
}

function FormSection({
    fieldCode,
    description,
    error,
    children,
}: {
    fieldCode: string;
    description?: string;
    error?: string;
    children: React.ReactNode;
}) {
    return (
        <section className="py-5 border-t border-line first:border-t-0 first:pt-0">
            <h3 className="text-sm font-medium text-ink mb-1">
                {PROFILE_FIELD_LABELS[fieldCode] ?? fieldCode}
            </h3>
            {description && <p className="text-xs text-ink-3 mb-3">{description}</p>}
            {children}
            {error && (
                <p className="mt-2 text-xs text-bad" role="alert">
                    {error}
                </p>
            )}
        </section>
    );
}

/**
 * All seven fields at once, saved with one `PUT`.
 *
 * It is hidden behind a link rather than shown by default because thirty empty inputs is the state
 * the interview exists to avoid. It stays reachable because it is the only place two things can
 * happen: clearing a field, and removing a banned claim — neither of which any other path into the
 * profile can do, deliberately.
 */
export function ProfileFullForm({
    profile,
    isSaving,
    saveError,
    onSave,
    onClose,
}: ProfileFullFormProps) {
    const text = useInterfaceText();
    const [formState, setFormState] = useState<ProfileFormState>(() =>
        toProfileFormState(profile)
    );
    const [validationErrors, setValidationErrors] = useState<Record<string, string>>({});
    const [claimPendingRemovalIndex, setClaimPendingRemovalIndex] = useState<number | null>(null);
    const [claimsPendingConfirmation, setClaimsPendingConfirmation] = useState<string[] | null>(
        null
    );

    const storedBannedClaims = profile?.bannedClaims ?? [];

    const patchFormState = (patch: Partial<ProfileFormState>) =>
        setFormState((current) => ({ ...current, ...patch }));

    const submit = () => {
        const nextValidationErrors = validateProfileForm(formState);
        setValidationErrors(nextValidationErrors);
        if (Object.keys(nextValidationErrors).length > 0) return;

        const removedClaims = findRemovedBannedClaims(
            storedBannedClaims,
            formState.bannedClaims
        );
        if (removedClaims.length > 0) {
            setClaimsPendingConfirmation(removedClaims);
            return;
        }

        onSave(toUpdateProfileRequest(formState));
    };

    const confirmSaveWithRemovedClaims = () => {
        setClaimsPendingConfirmation(null);
        onSave(toUpdateProfileRequest(formState));
    };

    return (
        <Card>
            <CardContent>
                <div className="rounded-xl bg-warn-soft/60 border border-line p-3 mb-5">
                    <p className="text-xs text-ink-2">{text("Здесь сохраняются все поля разом. Если над профилем работает кто-то ещё, безопаснее отвечать по одному вопросу в интервью.", "This form saves all fields together. If another person is editing the profile, answer one interview question at a time.")}</p>
                </div>

                <FormSection
                    fieldCode={ORGANIZATION_PROFILE_FIELDS.product}
                    description={text("Что вы продаёте — так, как объяснили бы новому менеджеру в первый день.", "Describe what you sell as you would to a new team member on their first day.")}
                >
                    <Textarea
                        value={formState.product}
                        rows={3}
                        onChange={(event) => patchFormState({ product: event.target.value })}
                        disabled={isSaving}
                    />
                </FormSection>

                <FormSection
                    fieldCode={ORGANIZATION_PROFILE_FIELDS.icp}
                    description={text("Сегмент, кто принимает решение, средний размер сделки.", "Include your segment, decision makers and typical deal size.")}
                >
                    <Textarea
                        value={formState.icp}
                        rows={3}
                        onChange={(event) => patchFormState({ icp: event.target.value })}
                        disabled={isSaving}
                    />
                </FormSection>

                <FormSection
                    fieldCode={ORGANIZATION_PROFILE_FIELDS.objections}
                    description={text("Возражения, которые слышат ваши менеджеры, и лучший ответ на каждое.", "List the objections your team hears and the best answer to each.")}
                    error={validationErrors[ORGANIZATION_PROFILE_FIELDS.objections]}
                >
                    <div className="space-y-3">
                        {formState.objections.map((objection, index) => (
                            <div key={index} className="rounded-xl border border-line p-3 space-y-2">
                                <div className="flex items-center gap-2">
                                    <div className="flex-1 min-w-0">
                                        <TextInput
                                            value={objection.text}
                                            inputSize="sm"
                                            placeholder={text("Возражение", "Objection")}
                                            disabled={isSaving}
                                            onChange={(event) =>
                                                patchFormState({
                                                    objections: formState.objections.map(
                                                        (entry, entryIndex) =>
                                                            entryIndex === index
                                                                ? {
                                                                      ...entry,
                                                                      text: event.target.value,
                                                                  }
                                                                : entry
                                                    ),
                                                })
                                            }
                                        />
                                    </div>
                                    <IconButton
                                        icon="delete"
                                        variant="ghost"
                                        size="sm"
                                        aria-label={`${text("Удалить возражение", "Remove objection")} ${index + 1}`}
                                        disabled={isSaving}
                                        onClick={() =>
                                            patchFormState({
                                                objections: formState.objections.filter(
                                                    (_, entryIndex) => entryIndex !== index
                                                ),
                                            })
                                        }
                                    />
                                </div>
                                <TextInput
                                    value={objection.bestResponse}
                                    inputSize="sm"
                                    placeholder={text("Лучший ответ (необязательно)", "Best answer (optional)")}
                                    disabled={isSaving}
                                    onChange={(event) =>
                                        patchFormState({
                                            objections: formState.objections.map(
                                                (entry, entryIndex) =>
                                                    entryIndex === index
                                                        ? {
                                                              ...entry,
                                                              bestResponse: event.target.value,
                                                          }
                                                        : entry
                                            ),
                                        })
                                    }
                                />
                            </div>
                        ))}
                        <Button
                            variant="ghost"
                            size="sm"
                            iconLeft="plus"
                            disabled={isSaving}
                            onClick={() =>
                                patchFormState({
                                    objections: [
                                        ...formState.objections,
                                        { text: "", frequency: "", bestResponse: "" },
                                    ],
                                })
                            }
                        >{text("Ещё возражение", "Add objection")}</Button>
                    </div>
                </FormSection>

                <FormSection
                    fieldCode={ORGANIZATION_PROFILE_FIELDS.scriptStages}
                    description={text("Порядок важен: этапы подставляются в уроки одной строкой через стрелки.", "Set the order in which the stages appear in lessons.")}
                >
                    <div className="space-y-2">
                        {formState.scriptStages.map((stage, index) => (
                            <div key={index} className="flex items-center gap-2">
                                <span className="w-6 shrink-0 text-center text-xs text-ink-3 font-mono tabular-nums">
                                    {index + 1}
                                </span>
                                <div className="flex-1 min-w-0">
                                    <TextInput
                                        value={stage}
                                        inputSize="sm"
                                        disabled={isSaving}
                                        onChange={(event) =>
                                            patchFormState({
                                                scriptStages: formState.scriptStages.map(
                                                    (entry, entryIndex) =>
                                                        entryIndex === index
                                                            ? event.target.value
                                                            : entry
                                                ),
                                            })
                                        }
                                    />
                                </div>
                                <IconButton
                                    icon="arrow-up"
                                    variant="ghost"
                                    size="sm"
                                    aria-label={`${text("Поднять этап", "Move stage up")} ${index + 1}`}
                                    disabled={isSaving || index === 0}
                                    onClick={() =>
                                        patchFormState({
                                            scriptStages: moveListItem(
                                                formState.scriptStages,
                                                index,
                                                index - 1
                                            ),
                                        })
                                    }
                                />
                                <IconButton
                                    icon="delete"
                                    variant="ghost"
                                    size="sm"
                                    aria-label={`${text("Удалить этап", "Remove stage")} ${index + 1}`}
                                    disabled={isSaving}
                                    onClick={() =>
                                        patchFormState({
                                            scriptStages: formState.scriptStages.filter(
                                                (_, entryIndex) => entryIndex !== index
                                            ),
                                        })
                                    }
                                />
                            </div>
                        ))}
                        <Button
                            variant="ghost"
                            size="sm"
                            iconLeft="plus"
                            disabled={isSaving}
                            onClick={() =>
                                patchFormState({ scriptStages: [...formState.scriptStages, ""] })
                            }
                        >{text("Ещё этап", "Add stage")}</Button>
                    </div>
                </FormSection>

                <FormSection
                    fieldCode={ORGANIZATION_PROFILE_FIELDS.tone}
                    description={text("Как ваши менеджеры разговаривают с клиентом. Свободный текст.", "Describe how your team speaks to customers.")}
                >
                    <div className="space-y-2">
                        <Textarea
                            value={formState.tone}
                            rows={2}
                            disabled={isSaving}
                            onChange={(event) => patchFormState({ tone: event.target.value })}
                        />
                        <div className="flex flex-wrap gap-2">
                            {TONE_SUGGESTIONS.map((suggestion) => (
                                <Chip
                                    key={suggestion}
                                    disabled={isSaving}
                                    onClick={() =>
                                        patchFormState({
                                            tone:
                                                formState.tone.trim().length > 0
                                                    ? formState.tone
                                                    : suggestion,
                                        })
                                    }
                                >
                                    {suggestion}
                                </Chip>
                            ))}
                        </div>
                    </div>
                </FormSection>

                <FormSection
                    fieldCode={ORGANIZATION_PROFILE_FIELDS.bannedClaims}
                    description={text("Фразы, которые запрещено обещать клиенту. Собеседник-ИИ их не произнесёт, а проверяющий снизит за них оценку. Это единственное место, где запрет можно снять.", "List promises your team must avoid. The AI partner follows these restrictions and evaluators check for them in practice.")}
                    error={validationErrors[ORGANIZATION_PROFILE_FIELDS.bannedClaims]}
                >
                    <div className="space-y-2">
                        {formState.bannedClaims.length === 0 && (
                            <p className="text-xs text-ink-4">{text("Список пуст — ничего не запрещено.", "No prohibited promises.")}</p>
                        )}
                        {formState.bannedClaims.map((claim, index) => (
                            <div key={index} className="flex items-center gap-2">
                                <span className="w-6 shrink-0 text-center text-bad" aria-hidden>
                                    ✕
                                </span>
                                <div className="flex-1 min-w-0">
                                    <TextInput
                                        value={claim}
                                        inputSize="sm"
                                        placeholder={text("Например: гарантируем рост выручки на 30%", "For example, we guarantee a 30% increase in revenue")}
                                        disabled={isSaving}
                                        onChange={(event) =>
                                            patchFormState({
                                                bannedClaims: formState.bannedClaims.map(
                                                    (entry, entryIndex) =>
                                                        entryIndex === index
                                                            ? event.target.value
                                                            : entry
                                                ),
                                            })
                                        }
                                    />
                                </div>
                                <IconButton
                                    icon="delete"
                                    variant="ghost"
                                    size="sm"
                                    aria-label={`${text("Снять запрет", "Remove restriction")} ${index + 1}`}
                                    disabled={isSaving}
                                    onClick={() => setClaimPendingRemovalIndex(index)}
                                />
                            </div>
                        ))}
                        <Button
                            variant="ghost"
                            size="sm"
                            iconLeft="plus"
                            disabled={isSaving}
                            onClick={() =>
                                patchFormState({ bannedClaims: [...formState.bannedClaims, ""] })
                            }
                        >{text("Ещё запрет", "Add restriction")}</Button>
                    </div>
                </FormSection>

                <FormSection
                    fieldCode={ORGANIZATION_PROFILE_FIELDS.glossary}
                    description={text("Ваши слова вместо общих: «сделка» → «проект».", "Replace generic terms with your company’s vocabulary.")}
                    error={validationErrors[ORGANIZATION_PROFILE_FIELDS.glossary]}
                >
                    <div className="space-y-2">
                        {formState.glossaryEntries.map((entry, index) => (
                            <div key={index} className="flex items-center gap-2">
                                <div className="w-40 shrink-0">
                                    <TextInput
                                        value={entry.term}
                                        inputSize="sm"
                                        placeholder={text("термин", "term")}
                                        disabled={isSaving}
                                        onChange={(event) =>
                                            patchFormState({
                                                glossaryEntries: formState.glossaryEntries.map(
                                                    (glossaryEntry, entryIndex) =>
                                                        entryIndex === index
                                                            ? {
                                                                  ...glossaryEntry,
                                                                  term: event.target.value,
                                                              }
                                                            : glossaryEntry
                                                ),
                                            })
                                        }
                                    />
                                </div>
                                <span className="text-ink-3" aria-hidden>
                                    →
                                </span>
                                <div className="flex-1 min-w-0">
                                    <TextInput
                                        value={entry.definition}
                                        inputSize="sm"
                                        placeholder={text("значение", "meaning")}
                                        disabled={isSaving}
                                        onChange={(event) =>
                                            patchFormState({
                                                glossaryEntries: formState.glossaryEntries.map(
                                                    (glossaryEntry, entryIndex) =>
                                                        entryIndex === index
                                                            ? {
                                                                  ...glossaryEntry,
                                                                  definition: event.target.value,
                                                              }
                                                            : glossaryEntry
                                                ),
                                            })
                                        }
                                    />
                                </div>
                                <IconButton
                                    icon="delete"
                                    variant="ghost"
                                    size="sm"
                                    aria-label={`${text("Удалить термин", "Remove term")} ${index + 1}`}
                                    disabled={isSaving}
                                    onClick={() =>
                                        patchFormState({
                                            glossaryEntries: formState.glossaryEntries.filter(
                                                (_, entryIndex) => entryIndex !== index
                                            ),
                                        })
                                    }
                                />
                            </div>
                        ))}
                        <Button
                            variant="ghost"
                            size="sm"
                            iconLeft="plus"
                            disabled={isSaving}
                            onClick={() =>
                                patchFormState({
                                    glossaryEntries: [
                                        ...formState.glossaryEntries,
                                        { term: "", definition: "" },
                                    ],
                                })
                            }
                        >{text("Ещё термин", "Add term")}</Button>
                    </div>
                </FormSection>

                {saveError && (
                    <p className="mt-4 text-xs text-bad" role="alert">
                        {saveError}
                    </p>
                )}

                <div className="mt-6 flex flex-wrap items-center justify-end gap-2">
                    <Button variant="secondary" onClick={onClose} disabled={isSaving}>{text("Вернуться к интервью", "Back to interview")}</Button>
                    <Button
                        variant="primary"
                        loading={isSaving}
                        disabled={isSaving}
                        onClick={submit}
                    >
                        {isSaving ? text("Сохраняем…", "Saving…") : text("Сохранить", "Save")}
                    </Button>
                </div>
            </CardContent>

            <ConfirmDialog
                open={claimPendingRemovalIndex !== null}
                title={text("Снять запрет?", "Remove this restriction?")}
                tone="danger"
                confirmLabel={text("Снять запрет", "Remove restriction")}
                isPending={false}
                body={
                    <span>{text("После сохранения собеседник-ИИ снова сможет произнести", "After saving, the AI partner can say")}{" "}
                        <b>
                            «
                            {claimPendingRemovalIndex !== null
                                ? formState.bannedClaims[claimPendingRemovalIndex]
                                : ""}
                            »
                        </b>{text(", а проверяющий перестанет снижать за это оценку.", "again and evaluators will allow it.")}</span>
                }
                onCancel={() => setClaimPendingRemovalIndex(null)}
                onConfirm={() => {
                    if (claimPendingRemovalIndex === null) return;
                    patchFormState({
                        bannedClaims: formState.bannedClaims.filter(
                            (_, entryIndex) => entryIndex !== claimPendingRemovalIndex
                        ),
                    });
                    setClaimPendingRemovalIndex(null);
                }}
            />

            <ConfirmDialog
                open={claimsPendingConfirmation !== null}
                title={text("Сохранить и снять запреты?", "Save and remove restrictions?")}
                tone="danger"
                confirmLabel={text("Снять и сохранить", "Remove and save")}
                isPending={isSaving}
                body={
                    <div className="space-y-2">
                        <p>{text("Эти обещания перестанут быть запрещёнными:", "The following promises will be allowed:")}</p>
                        <ul className="space-y-1">
                            {(claimsPendingConfirmation ?? []).map((claim) => (
                                <li key={claim} className="text-ink">
                                    «{claim}»
                                </li>
                            ))}
                        </ul>
                    </div>
                }
                onCancel={() => setClaimsPendingConfirmation(null)}
                onConfirm={confirmSaveWithRemovedClaims}
            />
        </Card>
    );
}
