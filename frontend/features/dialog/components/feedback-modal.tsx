"use client";

import { useState } from "react";
import Link from "next/link";
import { Modal } from "@/shared/components/modal";
import { DialogFeedback } from "@/features/dialog/hooks/use-dialog";
import { Icon } from "@/shared/components/icon";
import { FeedbackHtml } from "@/shared/components/feedback-html";
import { useDisputeScore } from "@/features/dialog-reviews/hooks/use-dialog-reviews";

interface FeedbackModalProps {
    feedback: DialogFeedback;
    onClose: () => void;
    /**
     * Phase 40.25. The conversation this grade belongs to. When present, the modal offers to
     * dispute the score (docs/product/team.md §4.1).
     *
     * Optional because not every caller of this modal has one to hand, and a missing session id
     * has to degrade to "no dispute button" rather than to a button that fails when pressed.
     */
    sessionId?: string | null;
}

function scoreLabel(score: number) {
    if (score <= 2) return "Нужна практика";
    if (score <= 4) return "Есть над чем поработать";
    if (score <= 6) return "Базовый результат";
    if (score <= 8) return "Хорошо";
    return "Отлично";
}

function exerciseDate(when: string, days: number) {
    const date = new Date(when);
    if (!Number.isFinite(date.getTime())) return days ? `Через ${days} дн.` : "Сразу после разговора";
    date.setDate(date.getDate() + days);
    return date.toLocaleDateString("ru-RU", { day: "numeric", month: "long" });
}

function TrainingPlan({ feedback }: { feedback: DialogFeedback }) {
    if (!feedback.trainingPlan?.length) return null;
    return (
        <section aria-label="Персональный план" className="mt-6 border-t border-line pt-5">
            <h3 className="text-lg font-bold tracking-tight text-ink">Ваш план тренировок</h3>
            {feedback.trainingPlan.some(step => step.repeated) && (
                <p className="mt-1 text-[13px] text-ink-2">Этот навык уже встречался в ваших разборах. Проверьте его на новом клиенте.</p>
            )}
            <ol className="mt-4 space-y-5">
                {feedback.trainingPlan.map((step, index) => (
                    <li key={`${step.skill}-${step.afterDays}`} className="flex items-start gap-3">
                        <span className="grid size-7 shrink-0 place-items-center rounded-full bg-primary-soft font-bold text-primary-ink" aria-hidden>{index + 1}</span>
                        <div className="min-w-0 flex-1 leading-relaxed">
                            <p className="text-xs font-semibold text-ink-3">{exerciseDate(feedback.generatedAt, step.afterDays)}</p>
                            <h4 className="mt-1 font-bold text-ink">{step.title}</h4>
                            <p className="mt-1">{step.exercise}</p>
                            <p className="my-2 rounded-xl bg-bg-2 px-3 py-2 text-ink"><span className="block text-xs font-semibold text-ink-2">Пример фразы</span>{step.example}</p>
                            <p><span className="font-semibold text-ink">Как проверить себя</span> · {step.check}</p>
                            {step.practiceScenario && (
                                <Link
                                    className="mt-3 flex items-center gap-3 rounded-xl border border-line p-3 hover:bg-bg-2"
                                    href={`/dialog?scenario=${encodeURIComponent(step.practiceScenario.scenarioId)}`}
                                    prefetch={false}
                                >
                                    <span className="min-w-0 grow">
                                        <span className="block text-xs font-medium text-ink-3">Отработать с другим клиентом</span>{" "}
                                        <span className="block font-bold text-ink">{step.practiceScenario.title}</span>
                                    </span>
                                    <Icon name="arrow-right" size="md" aria-hidden />
                                </Link>
                            )}
                        </div>
                    </li>
                ))}
            </ol>
        </section>
    );
}

function Analysis({ feedback }: { feedback: DialogFeedback }) {
    const [expanded, setExpanded] = useState(false);
    if (!feedback.evidence?.length) {
        return (
            <div className="leading-relaxed [&_p]:my-2 [&_strong]:font-semibold [&_ul]:my-2 [&_ul]:pl-5">
                <FeedbackHtml html={feedback.summary} />
                {expanded && <FeedbackHtml html={feedback.content} />}
                {feedback.content !== feedback.summary && (
                    <button className="more-btn" aria-expanded={expanded} onClick={() => setExpanded(!expanded)}>
                        {expanded ? "Свернуть" : "Ещё"} <Icon name={expanded ? "chevron-up" : "chevron-down"} size="sm" />
                    </button>
                )}
            </div>
        );
    }

    return (
        <section aria-label="Разбор реплик" className="space-y-5">
            {feedback.evidence.map((point, index) => (
                <article key={`${point.skill}-${point.messageIndex}`} className="leading-relaxed">
                    <div className="flex flex-wrap items-center justify-between gap-1">
                        <h3 className="font-bold text-ink">{point.title}</h3>
                        <span className={point.isStrength ? "text-xs font-semibold text-success" : "text-xs font-semibold text-ink-3"}>
                            {point.isStrength ? "Что получилось" : "Что улучшить"}
                        </span>
                    </div>
                    <figure className="my-2 border-l-[3px] border-primary pl-3">
                        <figcaption className="text-xs text-ink-3">Ваша реплика №{point.messageIndex + 1}</figcaption>
                        <blockquote className="mt-1 whitespace-pre-wrap wrap-anywhere text-ink">«{point.quote}»</blockquote>
                    </figure>
                    {point.replyQuote && point.replyIndex != null && (
                        <figure className="my-2 border-l-[3px] border-line-strong pl-3">
                            <figcaption className="text-xs text-ink-3">Ответ клиента №{point.replyIndex + 1}</figcaption>
                            <blockquote className="mt-1 whitespace-pre-wrap wrap-anywhere text-ink-2">«{point.replyQuote}»</blockquote>
                        </figure>
                    )}
                    <p>{point.finding}</p>
                    {index === 0 && feedback.scoreConfirmed !== false && feedback.scoreNote && (
                        <p className="mt-2 text-[13px] text-ink-2">{feedback.scoreNote}</p>
                    )}
                </article>
            ))}
        </section>
    );
}

export function FeedbackModal({ feedback, onClose, sessionId }: FeedbackModalProps) {
    const graded = feedback.scoreConfirmed !== false && typeof feedback.score === "number";
    return (
        <Modal open onClose={onClose} title="Обратная связь" size="md"
            footer={<button className="btn btn-primary grow" onClick={onClose}>Готово</button>}
        >
            {graded ? (
                <div className="mb-5 flex items-center gap-3 border-b border-line pb-4">
                    <div className="flex size-14 items-baseline justify-center rounded-2xl bg-primary-soft pt-3 font-bold text-primary-ink">
                        <span className="text-2xl">{feedback.score}</span><span className="text-xs">/10</span>
                    </div>
                    <div>
                        <p className="font-bold text-ink">{scoreLabel(feedback.score)}</p>
                        <p className="text-[13px] text-ink-3">Оценка за диалог</p>
                    </div>
                </div>
            ) : (
                <p className="mb-4 rounded-xl bg-bg-2 p-3" role="status">Не удалось подтвердить оценку. Разбор и упражнения доступны без балла.</p>
            )}
            <Analysis feedback={feedback} />
            <TrainingPlan feedback={feedback} />
            {graded && sessionId && <div className="mt-5"><DisputeSection sessionId={sessionId} /></div>}
        </Modal>
    );
}

/**
 * Phase 40.25. «Менеджер оспаривает оценку ИИ» at the moment the grade is on the screen.
 *
 * Collapsed behind one link on purpose. The mechanism has to exist — without it the first genuinely
 * disputed score costs the product the team's trust in every number it shows — but a form that is
 * open by default invites a complaint about every grade, and a queue nobody can read is the same as
 * no mechanism at all.
 */
function DisputeSection({ sessionId }: { sessionId: string }) {
    const [isOpen, setIsOpen] = useState(false);
    const [comment, setComment] = useState("");
    const dispute = useDisputeScore();

    if (dispute.isSuccess) {
        return (
            <div className="text-[13px] text-ink-3">
                Оценка отправлена руководителю на рассмотрение. Ответ придёт в уведомлениях.
            </div>
        );
    }

    if (!isOpen) {
        return (
            <div>
                <button
                    className="more-btn"
                    style={{ color: "var(--ink-3)" }}
                    onClick={() => setIsOpen(true)}
                >
                    Не согласны с оценкой?
                </button>
            </div>
        );
    }

    return (
        <div className="flex flex-col gap-2">
            <textarea
                className="field"
                rows={3}
                aria-label="Комментарий к оспариванию оценки"
                placeholder="Что именно оценено неверно и почему"
                value={comment}
                onChange={(event) => setComment(event.target.value)}
            />
            {dispute.isError && (
                <span style={{ fontSize: 13, color: "var(--bad)" }}>{dispute.error.message}</span>
            )}
            <div className="row gap-2" style={{ justifyContent: "flex-end" }}>
                <button className="btn btn-ghost" onClick={() => setIsOpen(false)}>
                    Отмена
                </button>
                <button
                    className="btn btn-primary"
                    disabled={comment.trim().length === 0 || dispute.isPending}
                    onClick={() => dispute.mutate({ sessionId, comment: comment.trim() })}
                >
                    Оспорить
                </button>
            </div>
        </div>
    );
}
