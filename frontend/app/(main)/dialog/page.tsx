"use client";

import { useDialogBundles, useDialogSessions } from "@/features/dialog/hooks/use-dialog";
import { BuyerLibrary } from "@/features/dialog/components/buyer-library";
import { Icon } from "@/shared/components/icon";
import { Skeleton, ErrorState } from "@/shared/components";
import Link from "next/link";
import { Suspense, useState } from "react";
import { createPortal } from "react-dom";
import { useCustomScenarioMode } from "@/features/dialog/hooks/use-custom-scenario";
import { CustomScenarioModal } from "@/features/dialog/components/custom-scenario-modal";

// ── Avatar seeding ────────────────────────────────────────────────────────────
// 7-pair gradient palette matching DESIGN_SPEC §1.1
const AVATAR_PALETTE: [string, string][] = [
    ["#6C5BD9", "#9B8CF0"],
    ["#4C8DF6", "#7FB0FA"],
    ["#E16BA0", "#F09BC2"],
    ["#2FB36F", "#73D6A0"],
    ["#F0863C", "#F7B07A"],
    ["#1E9FB0", "#6FCBD6"],
    ["#8A5BD9", "#B79BFF"],
];

function hashSeed(s: string): number {
    let h = 0;
    for (let i = 0; i < s.length; i++) h = (Math.imul(31, h) + s.charCodeAt(i)) | 0;
    return Math.abs(h);
}

function ava(seed: string): { from: string; to: string } {
    const [from, to] = AVATAR_PALETTE[hashSeed(seed) % AVATAR_PALETTE.length];
    return { from, to };
}

function initials(title: string): string {
    return title
        .split(/\s+/)
        .slice(0, 2)
        .map((w) => w[0]?.toUpperCase() ?? "")
        .join("");
}

// ── Relative timestamp ────────────────────────────────────────────────────────
function relativeTime(iso: string): string {
    const diff = Date.now() - new Date(iso).getTime();
    const mins = Math.floor(diff / 60_000);
    if (mins < 1) return "только что";
    if (mins < 60) return `${mins} мин назад`;
    const hrs = Math.floor(mins / 60);
    if (hrs < 24) return `${hrs} ч назад`;
    const days = Math.floor(hrs / 24);
    return `${days} дн назад`;
}

export default function DialogPage() {
    const { data: bundles, isLoading: bundlesLoading, error: bundlesError, refetch } = useDialogBundles();
    const { data: sessions } = useDialogSessions();
    const {
        data: customScenarioMode,
        isError: customScenarioFailed,
        isFetching: customScenarioFetching,
        refetch: refetchCustomScenarioMode,
    } = useCustomScenarioMode();
    const [isScenarioModalOpen, setIsScenarioModalOpen] = useState(false);

    // The compose dialog needs the hidden bundle/mode ids, so it can only open once they
    // resolve. When they haven't, the button retries instead of sitting there doing nothing.
    const openScenarioModal = () => {
        if (customScenarioMode) {
            setIsScenarioModalOpen(true);
            return;
        }
        void refetchCustomScenarioMode();
    };

    // ── Loading skeleton ──────────────────────────────────────────────────────
    if (bundlesLoading) {
        return (
            <div className="page">
                <div className="container">
                    <div className="practice-header">
                        <Skeleton width={120} height={20} />
                        <Skeleton width={260} height={14} style={{ marginTop: 6 }} />
                    </div>
                    {/* custom-scenario banner skeleton */}
                    <Skeleton height={120} rounded={18} style={{ marginBottom: 26 }} />
                    <Skeleton width={140} height={14} style={{ marginBottom: 12 }} />
                    <div className="bundle-grid">
                        {[1, 2, 3, 4].map((i) => (
                            <Skeleton key={i} height={200} rounded={14} />
                        ))}
                    </div>
                </div>
            </div>
        );
    }

    // ── Error state ───────────────────────────────────────────────────────────
    if (bundlesError) {
        return (
            <div className="page" style={{ padding: "60px 24px" }}>
                <ErrorState
                    title="Не удалось загрузить"
                    message={bundlesError.message}
                    onRetry={() => refetch()}
                />
            </div>
        );
    }

    // ── Empty / unconfigured ──────────────────────────────────────────────────
    if (!bundles?.length && !customScenarioMode && !customScenarioFetching && !sessions?.length) {
        return (
            <div className="page container">
                <div className="empty" style={{ paddingTop: 120 }}>
                    <div className="ic">
                        <Icon name="message" size="lg" />
                    </div>
                    <h1 className="h3" style={{ marginBottom: 8 }}>Практика диалогов пока недоступна</h1>
                    <p className="small">Эта функция ещё в разработке или не настроена</p>
                </div>
            </div>
        );
    }

    // ── Helpers ───────────────────────────────────────────────────────────────
    const recentSessions = sessions?.slice(0, 5) ?? [];
    const latestPlan = sessions?.filter(session => session.status === "completed" && session.practiceFocus)
        .sort((a, b) => Date.parse(b.completedAt ?? b.createdAt) - Date.parse(a.completedAt ?? a.createdAt))[0];

    // ── Render ────────────────────────────────────────────────────────────────
    return (
        <div className="page">
            <div className="container">
                {/* ── Page header ── */}
                <div className="practice-header" style={{ display: "flex", alignItems: "flex-start", justifyContent: "space-between", gap: 12 }}>
                    <div>
                        <h1 className="practice-title">Практика</h1>
                        <p className="practice-subtitle">
                            Потренируйтесь с ИИ-клиентом и получите разбор своих реплик.
                        </p>
                    </div>
                    {/* A-10: /dialog-reviews had no in-app entry point — only reachable by direct URL. */}
                    <Link
                        href="/dialog-reviews"
                        style={{ fontSize: 12, fontWeight: 700, color: "var(--primary-ink)", textDecoration: "none", whiteSpace: "nowrap", paddingTop: 4 }}
                    >
                        {"Разбор разговоров"} →
                    </Link>
                </div>

                {latestPlan && (
                    <Link
                        className="mb-4 flex items-center gap-3 rounded-xl border border-line bg-surface px-4 py-3 text-ink transition-colors hover:border-line-strong"
                        href={`/dialog/${latestPlan.bundleId}/${latestPlan.modeId}?session=${latestPlan.id}&plan=1`}
                    >
                        <Icon name="target" size="lg" aria-hidden />
                        <div className="min-w-0 flex-1">
                            <p className="text-xs font-semibold text-ink-3">Ваш план тренировок</p>
                            <p className="mt-0.5 text-sm font-bold">{latestPlan.practiceFocus}</p>
                        </div>
                        <span className="text-sm font-bold">Открыть</span>
                        <Icon name="arrow-right" size="sm" aria-hidden />
                    </Link>
                )}
                <Suspense fallback={null}><BuyerLibrary /></Suspense>

                <div className="mb-6 flex flex-wrap items-center gap-3 rounded-2xl border border-line bg-surface p-4 sm:px-5">
                    <span className="grid size-11 shrink-0 place-items-center rounded-xl bg-bg-2 text-ink" aria-hidden="true">
                        <Icon name="edit" size={20} />
                    </span>
                    <div className="scenario-banner-body">
                        <p className="scenario-banner-title">Свой сценарий переговоров</p>
                        <p className="scenario-banner-text">
                            Опишите свою ситуацию — клиента, продукт, возражение — и отработайте
                            именно её.
                        </p>
                        {customScenarioFailed && !customScenarioFetching && (
                            <p className="scenario-banner-error" role="alert">
                                Режим сейчас недоступен — попробуйте ещё раз.
                            </p>
                        )}
                    </div>
                    <button
                        className="btn btn-outline scenario-banner-btn"
                        onClick={openScenarioModal}
                        disabled={customScenarioFetching}
                    >
                        {customScenarioFetching
                            ? "Загружаем…"
                            : customScenarioFailed
                                ? "Повторить"
                                : "Описать сценарий"}
                    </button>
                </div>

                {isScenarioModalOpen && customScenarioMode && createPortal(
                    <CustomScenarioModal
                        bundleId={customScenarioMode.bundleId}
                        modeId={customScenarioMode.modeId}
                        onClose={() => setIsScenarioModalOpen(false)}
                    />,
                    document.body,
                )}

                {/* ── Dialog bundles ── */}
                {!!bundles?.length && <p className="practice-section-label">Диалоговые модули</p>}
                {!!bundles?.length && <div className="bundle-grid" role="list">
                    {bundles.map((bundle) => {
                        const { from, to } = ava(bundle.id);
                        const abbr = initials(bundle.title);

                        return (
                            <article key={bundle.id} className="bundle-card" role="listitem">
                                <div className="bundle-card-top">
                                    <div
                                        className="bundle-icon-sq"
                                        style={{ background: `linear-gradient(135deg, ${from}, ${to})` }}
                                        aria-hidden="true"
                                    >
                                        {abbr}
                                    </div>
                                </div>

                                {/* title + description */}
                                <h3 className="bundle-title">{bundle.title}</h3>
                                <p className="bundle-desc">{bundle.description}</p>

                                <div className="bundle-footer">
                                    <Link
                                        href={`/dialog/${bundle.id}`}
                                        className="btn btn-ghost w-full"
                                        aria-label={`${"Открыть модуль"} — ${bundle.title}`}
                                    >
                                        Открыть модуль
                                    </Link>
                                </div>
                            </article>
                        );
                    })}
                </div>}

                {/* ── Recent sessions (only if data exists) ── */}
                {recentSessions.length > 0 && (
                    <div className="practice-sessions">
                        <p className="practice-section-label">Недавние сессии</p>
                        <div className="sessions-card" role="list">
                            {recentSessions.map((session) => {
                                const { from, to } = ava(session.bundleId);
                                const abbr = initials(session.bundleTitle);
                                const ts = relativeTime(session.createdAt);
                                const msgCount = session.messageCount;

                                return (
                                    <div key={session.id} className="session-row" role="listitem">
                                        <div
                                            className="session-icon-sq"
                                            style={{ background: `linear-gradient(135deg, ${from}, ${to})` }}
                                            aria-hidden="true"
                                        >
                                            {abbr}
                                        </div>
                                        <div className="session-row-body">
                                            <p className="session-mode-title">{session.modeTitle}</p>
                                            <p className="session-meta">
                                                {session.bundleTitle}
                                                {msgCount > 0 && ` · ${msgCount} ${msgCount === 1 ? "сообщение" : "сообщений"}`}
                                                {session.status === "completed" ? " · Завершён" : session.status === "active" ? " · В процессе" : ""}
                                            </p>
                                        </div>
                                        <span className="session-ts">{ts}</span>
                                        <Link
                                            href={`/dialog/${session.bundleId}/${session.modeId}?session=${session.id}`}
                                            className="session-open-link"
                                            aria-label={`Открыть транскрипт сессии: ${session.modeTitle}`}
                                        >
                                            Открыть →
                                        </Link>
                                    </div>
                                );
                            })}
                        </div>
                    </div>
                )}

                <div style={{ height: 48 }} />
            </div>
        </div>
    );
}
