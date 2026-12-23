"use client";

import { useEffect, useState } from "react";
import { useRouter } from "next/navigation";
import { Icon } from "@/shared/components/icon";
import { BuyerLevelSelect } from "./buyer-level";
import { startDialogSession, useDialogModes, type BuyerLevel } from "@/features/dialog/hooks/use-dialog";
import { useBuyerCall } from "@/features/dialog/hooks/use-buyer-call";
import {
    SCENARIO_MAX_LENGTH,
    SCENARIO_MIN_LENGTH,
    validateScenario,
} from "@/features/dialog/hooks/use-custom-scenario";

interface CustomScenarioModalProps {
    bundleId: string;
    modeId: string;
    onClose: () => void;
}

const PLACEHOLDER =
    "Я продаю CRM небольшим агентствам. Звоню операционному директору, " +
    "который уже пользуется таблицами и не понимает, зачем платить за систему. " +
    "У него мало времени и он не любит, когда ему что-то навязывают.";

/** Where a validated scenario sends the user — the same session, two surfaces. */
type ScenarioTarget = "text" | "voice";

export function CustomScenarioModal({ bundleId, modeId, onClose }: CustomScenarioModalProps) {
    const router = useRouter();
    const { data: modes } = useDialogModes(bundleId);
    const canCall = useBuyerCall(modes?.find(mode => mode.id === modeId)?.voiceEnabled);
    const [scenario, setScenario] = useState("");
    const [level, setLevel] = useState<BuyerLevel>("standard");
    const [error, setError] = useState<string | null>(null);
    const [pendingTarget, setPendingTarget] = useState<ScenarioTarget | null>(null);

    const isSubmitting = pendingTarget !== null;

    useEffect(() => {
        const handleKeyDown = (event: KeyboardEvent) => {
            if (event.key === "Escape" && !isSubmitting) {
                onClose();
            }
        };

        document.addEventListener("keydown", handleKeyDown);
        return () => document.removeEventListener("keydown", handleKeyDown);
    }, [onClose, isSubmitting]);

    const trimmedLength = scenario.trim().length;
    const isLongEnough = trimmedLength >= SCENARIO_MIN_LENGTH;
    const isTooLong = trimmedLength > SCENARIO_MAX_LENGTH;
    const canSubmit = isLongEnough && !isTooLong && !isSubmitting;

    const handleSubmit = async (target: ScenarioTarget) => {
        if (!canSubmit || (target === "voice" && !canCall)) return;

        setPendingTarget(target);
        setError(null);

        try {
            // Checked before the session is created so a rejected scenario never turns into a
            // conversation the user then has to back out of.
            const verdict = await validateScenario(scenario);
            if (!verdict.isValid) {
                setError(verdict.rejectionReason && /[А-Яа-яЁё]/.test(verdict.rejectionReason)
                    ? verdict.rejectionReason
                    : "Сценарий не связан с продажами. Опишите клиента и предмет переговоров.");
                return;
            }

            // The session is created here, with the scenario, and both destinations resume it by id
            // — neither screen ever has to know the scenario text.
            const session = level === "standard"
                ? await startDialogSession(bundleId, modeId, undefined, scenario.trim())
                : await startDialogSession(bundleId, modeId, undefined, scenario.trim(), { difficulty: level });
            const path = target === "voice"
                ? `/dialog/${bundleId}/${modeId}/voice`
                : `/dialog/${bundleId}/${modeId}`;
            router.push(`${path}?session=${encodeURIComponent(session.id)}`);
        } catch (submitError) {
            setError(
                submitError instanceof Error && /[А-Яа-яЁё]/.test(submitError.message)
                    ? submitError.message
                    : "Не удалось начать разговор. Попробуйте ещё раз."
            );
        } finally {
            setPendingTarget(null);
        }
    };

    return (
        <div className="modal-overlay" onClick={isSubmitting ? undefined : onClose}>
            <div className="modal fade-up" onClick={(event) => event.stopPropagation()}>
                <div className="modal-head">
                    <div className="row gap-3">
                        <span className="itile primary" style={{ width: 40, height: 40 }}>
                            <Icon name="edit" size="md" />
                        </span>
                        <h2 className="h3">Свой сценарий</h2>
                    </div>
                    <button
                        className="icon-btn"
                        onClick={onClose}
                        disabled={isSubmitting}
                        aria-label="Закрыть"
                    >
                        <Icon name="close" size="md" />
                    </button>
                </div>

                <div className="modal-body">
                    <p className="scenario-help">
                        Расскажите, кому вы продаёте, что предлагаете и что мешает сделке.
                        Уточните, в чём сомневается клиент.
                    </p>

                    <textarea
                        className="scenario-input"
                        aria-label="Описание сценария"
                        value={scenario}
                        onChange={(event) => {
                            setScenario(event.target.value);
                            if (error) setError(null);
                        }}
                        placeholder={PLACEHOLDER}
                        rows={7}
                        maxLength={SCENARIO_MAX_LENGTH * 2}
                        autoFocus
                        disabled={isSubmitting}
                        aria-invalid={error != null}
                    />

                    <div className="scenario-meta">
                        <span className={isTooLong ? "scenario-count over" : "scenario-count"}>
                            {trimmedLength} / {SCENARIO_MAX_LENGTH}
                        </span>
                        {!isLongEnough && trimmedLength > 0 && (
                            <span className="scenario-count">
                                ещё {SCENARIO_MIN_LENGTH - trimmedLength} симв.
                            </span>
                        )}
                    </div>

                    <BuyerLevelSelect level={level} onChange={setLevel} disabled={isSubmitting} />

                    {error && (
                        <div className="scenario-error" role="alert">
                            <Icon name="warning" size="sm" />
                            <span>{error}</span>
                        </div>
                    )}
                </div>

                <div className="modal-foot scenario-foot">
                    <button className="btn btn-ghost" onClick={onClose} disabled={isSubmitting}>
                        Отмена
                    </button>
                    <button
                        className={canCall ? "btn btn-soft" : "btn btn-primary"}
                        onClick={() => handleSubmit("text")}
                        disabled={!canSubmit}
                    >
                        {pendingTarget === "text" ? "Проверяем…" : "Написать"}
                    </button>
                    {canCall && (
                        <button
                            className="btn btn-primary"
                            onClick={() => handleSubmit("voice")}
                            disabled={!canSubmit}
                        >
                            <Icon name="mic" size={15} />
                            {pendingTarget === "voice" ? "Проверяем…" : "Позвонить"}
                        </button>
                    )}
                </div>
            </div>
        </div>
    );
}
