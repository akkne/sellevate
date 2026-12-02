"use client";

import ReactMarkdown from "react-markdown";
import { useHydrated } from "@/shared/hooks/use-hydrated";
import { relativeTimeRu } from "@/features/companies/lib/format";
import type { CompanyBriefing } from "@/features/companies/hooks/use-company-briefing";

interface CompanyBriefingCardProps {
    briefing: CompanyBriefing | undefined;
    isLoading: boolean;
    isGenerating: boolean;
    errorMessage: string | null;
    onGenerate: () => void;
}

export function CompanyBriefingCard({
    briefing,
    isLoading,
    isGenerating,
    errorMessage,
    onGenerate,
}: CompanyBriefingCardProps) {
    const hydrated = useHydrated();
    const english = hydrated && navigator.language.toLowerCase().startsWith("en");
    const hasContent = !!briefing?.content;

    return (
        <div className="co-card">
            <div className="co-card-head">
                <span className="eyebrow">ШПАРГАЛКА К ЗВОНКУ</span>
                {hasContent && (
                    <button className="btn-link" onClick={onGenerate} disabled={isGenerating}>
                        {isGenerating ? "Генерируем…" : "Обновить"}
                    </button>
                )}
            </div>

            {isLoading ? (
                <p className="small">Загрузка…</p>
            ) : hasContent ? (
                <>
                    <div className="space-y-2 wrap-anywhere text-sm leading-relaxed text-ink-2 [&_h2]:mt-4 [&_h2]:font-bold [&_h2:first-child]:mt-0 [&_ul]:list-disc [&_ul]:pl-5">
                        <ReactMarkdown>{briefing!.content}</ReactMarkdown>
                    </div>
                    {briefing!.generatedAt && (
                        <p className="small" style={{ color: "var(--ink-3)", marginTop: 8 }}>
                            Обновлено {relativeTimeRu(briefing!.generatedAt)}
                        </p>
                    )}
                    {errorMessage && (
                        <p className="small" style={{ color: "var(--heart)", marginTop: 8 }}>{errorMessage}</p>
                    )}
                </>
            ) : (
                <div className="co-desc-empty">
                    <span>
                        {english
                            ? "Prepare questions for the call using the company description, past conversations and the planned next step."
                            : "Подготовьте вопросы для звонка по описанию компании, записям прошлых разговоров и планам на следующий контакт."}
                    </span>
                    <button className="btn btn-soft" onClick={onGenerate} disabled={isGenerating}>
                        {isGenerating ? "Генерируем…" : "Сгенерировать"}
                    </button>
                    {errorMessage && (
                        <p className="small" style={{ color: "var(--heart)", marginTop: 8 }}>{errorMessage}</p>
                    )}
                </div>
            )}
        </div>
    );
}
