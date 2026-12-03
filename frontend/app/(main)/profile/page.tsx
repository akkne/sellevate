"use client";

import { useState } from "react";
import Link from "next/link";
import { useProfile } from "@/features/profile/hooks/use-profile";
import { useSkills } from "@/features/skills/hooks/use-skill-tree";
import { useProgressSummary } from "@/features/skills/hooks/use-progress-summary";
import { useVoiceUsage } from "@/features/voice/hooks/use-voice-usage";
import { useHydrated } from "@/shared/hooks/use-hydrated";
import { EditProfileModal } from "@/features/profile/components/edit-profile-modal";
import { ErrorState } from "@/shared/components/error-state";


const PERSONA_LABELS: Record<string, string> = {
    sdr: "SDR",
    account_executive: "Account Executive",
    account_manager: "Account Manager",
    founder: "Основатель",
    other: "Другое",
};

/** Derive user initials from display name (up to 2 chars). */
function initials(name: string): string {
    const parts = name.trim().split(/\s+/);
    if (parts.length === 1) return parts[0].slice(0, 2).toUpperCase();
    return (parts[0][0] + parts[parts.length - 1][0]).toUpperCase();
}

export default function ProfilePage() {
    const { data: profileStats, avatarSrc, isLoading: profileLoading, refetch: refetchProfile } = useProfile();
    const {
        data: allSkills,
        isLoadingError: skillsLoadingError,
    } = useSkills();
    // Accuracy and mastered-skill counts come from learning-service; the same-named fields on
    // identity-service's /profile are hard-coded zeros left over from the microservices split.
    const {
        data: progressSummary,
        isError: progressSummaryError,
        refetch: refetchProgressSummary,
    } = useProgressSummary();
    const { data: voiceUsage } = useVoiceUsage();
    const english = useHydrated() && navigator.language.toLowerCase().startsWith("en");
    const changeAvatarLabel = english ? "Change avatar" : "Сменить аватар";
    const [editOpen, setEditOpen] = useState(false);

    if (profileLoading) {
        return (
            <div className="pv2-scroll">
                <div className="pv2-cover" />
                <div className="pv2-inner">
                    <div style={{ padding: "0 28px" }}>
                        <div
                            className="pv2-skeleton"
                            style={{ width: 94, height: 94, borderRadius: 22, marginTop: -42 }}
                        />
                        <div className="pv2-skeleton" style={{ width: 180, height: 22, marginTop: 14, borderRadius: 8 }} />
                        <div className="pv2-skeleton" style={{ width: 120, height: 14, marginTop: 8, borderRadius: 6 }} />
                    </div>
                </div>
            </div>
        );
    }

    // E-3: a failed /profile used to render `return null` — a blank page with no message, no
    // retry, indistinguishable from a broken build. profileError is the expected reason
    // profileStats stays undefined once loading has finished.
    if (!profileStats) {
        return (
            <div className="pv2-scroll">
                <div className="pv2-cover" />
                <div className="pv2-inner">
                    <div style={{ display: "flex", alignItems: "center", justifyContent: "center", minHeight: "50vh" }}>
                        <ErrorState
                            title="Не удалось загрузить профиль"
                            onRetry={() => refetchProfile()}
                        />
                    </div>
                </div>
            </div>
        );
    }

    const personaLabel = profileStats.persona
        ? PERSONA_LABELS[profileStats.persona] ?? profileStats.persona
        : null;

    const course = allSkills?.find(skill => skill.slug === "sales-basics");
    const totalLessonsDone = course?.completedLessonCount;

    const hasVoiceQuota =
        voiceUsage &&
        (voiceUsage.dailyLimitSeconds > 0 || voiceUsage.monthlyLimitSeconds > 0);

    return (
        <>
        <div className="pv2-scroll">
            {/* Cover band */}
            <div className="pv2-cover" />

            <div className="pv2-inner">
                {/* Identity row */}
                <div className="pv2-identity">
                    {/* Avatar with ring */}
                    <button type="button" className="flex cursor-pointer flex-col items-center rounded-xl focus-visible:outline-2 focus-visible:outline-primary"
                        onClick={() => setEditOpen(true)} aria-label={changeAvatarLabel}>
                        <span className="pv2-avatar-ring">
                            <span className="pv2-avatar-inner">
                                {avatarSrc ? (
                                    // eslint-disable-next-line @next/next/no-img-element
                                    <img src={avatarSrc} alt={profileStats.displayName} />
                                ) : (
                                    initials(profileStats.displayName)
                                )}
                            </span>
                        </span>
                        <span className="mt-1 text-xs font-medium text-primary-ink">{changeAvatarLabel}</span>
                    </button>

                    {/* Name / persona / email */}
                    <div className="pv2-identity-meta">
                        <div className="pv2-identity-name">{profileStats.displayName}</div>
                        <div className="pv2-identity-sub">
                            {[personaLabel, profileStats.email].filter(Boolean).join(" · ")}
                        </div>
                    </div>

                    {/* Edit profile — opens a modal to change name, position and photo */}
                    <div className="pv2-identity-actions">
                        <button
                            type="button"
                            onClick={() => setEditOpen(true)}
                            className="pv2-edit-profile-button"
                        >
                            <svg width="13" height="13" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                                <path d="M11 4H4a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h14a2 2 0 0 0 2-2v-7"/>
                                <path d="M18.5 2.5a2.121 2.121 0 0 1 3 3L12 15l-4 1 1-4 9.5-9.5z"/>
                            </svg>
                            Редактировать профиль
                        </button>
                    </div>
                </div>

                {/* 4 Stat tiles */}
                <div className="pv2-stats">
                    {/* Accuracy */}
                    <div className="pv2-stat">
                        <div className="pv2-stat-ic green">
                            {/* target / crosshair icon */}
                            <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round">
                                <circle cx="12" cy="12" r="10"/><circle cx="12" cy="12" r="6"/><circle cx="12" cy="12" r="2"/>
                            </svg>
                        </div>
                        <div>
                            <div className="pv2-stat-label">Точность</div>
                            <div className="pv2-stat-value">
                                {progressSummary?.averageExerciseScore == null ? (
                                    "—"
                                ) : (
                                    <>
                                        {progressSummary.averageExerciseScore}
                                        <small>%</small>
                                    </>
                                )}
                            </div>
                        </div>
                    </div>

                    {/* Lessons completed */}
                    <div className="pv2-stat">
                        <div className="pv2-stat-ic blue">
                            {/* book */}
                            <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round">
                                <path d="M4 19.5A2.5 2.5 0 0 1 6.5 17H20"/><path d="M6.5 2H20v20H6.5A2.5 2.5 0 0 1 4 19.5v-15A2.5 2.5 0 0 1 6.5 2z"/>
                            </svg>
                        </div>
                        <div>
                            <div className="pv2-stat-label">Уроки</div>
                            <div className="pv2-stat-value">{skillsLoadingError ? "—" : totalLessonsDone ?? "—"}</div>
                        </div>
                    </div>
                </div>

                {progressSummaryError && (
                    <p className="text-sm text-bad" style={{ margin: "-4px 0 16px" }} role="alert">
                        {english ? "Couldn’t load accuracy." : "Не удалось загрузить точность."}{" "}
                        <button
                            type="button"
                            onClick={() => refetchProgressSummary()}
                            style={{ background: "none", border: "none", color: "inherit", fontWeight: 700, cursor: "pointer", padding: 0, textDecoration: "underline" }}
                        >
                            Повторить
                        </button>
                    </p>
                )}

                {/* Two-column body */}
                <div className="pv2-body">
                    <Link href="/tree" className="pv2-card text-lg font-semibold focus-visible:outline-2">
                        {english ? "Learning path" : "Путь обучения"} →
                    </Link>

                    {/* Right: Voice minutes */}
                    <div className="pv2-card">
                        <div className="pv2-card-head">
                            <span className="pv2-card-title">Минуты озвучки</span>
                        </div>

                        {!hasVoiceQuota ? (
                            <p style={{ fontSize: 13, color: "var(--ink-3)", margin: 0 }}>
                                Голосовые звонки без ограничений.
                            </p>
                        ) : (
                            <div className="pv2-quota-row">
                                {voiceUsage.dailyLimitSeconds > 0 && (
                                    <VoiceBar
                                        label="Сегодня"
                                        usedSeconds={voiceUsage.dailyUsedSeconds}
                                        limitSeconds={voiceUsage.dailyLimitSeconds}
                                        tone="violet"
                                        resetNote="Обновляется ежедневно"
                                    />
                                )}
                                {voiceUsage.monthlyLimitSeconds > 0 && (
                                    <VoiceBar
                                        label="В этом месяце"
                                        usedSeconds={voiceUsage.monthlyUsedSeconds}
                                        limitSeconds={voiceUsage.monthlyLimitSeconds}
                                        tone="green"
                                        resetNote="Обновляется ежемесячно"
                                    />
                                )}
                            </div>
                        )}
                    </div>
                </div>
            </div>
        </div>

        {editOpen && (
            <EditProfileModal
                initialName={profileStats.displayName}
                initialPersona={profileStats.persona}
                avatarSrc={avatarSrc}
                avatarInitials={initials(profileStats.displayName)}
                onClose={() => setEditOpen(false)}
            />
        )}
        </>
    );
}

function VoiceBar({
    label,
    usedSeconds,
    limitSeconds,
    tone,
    resetNote,
}: {
    label: string;
    usedSeconds: number;
    limitSeconds: number;
    tone: "violet" | "green";
    resetNote: string;
}) {
    const usedMin = Math.round(usedSeconds / 60);
    const limitMin = Math.round(limitSeconds / 60);
    const pct = Math.min(100, Math.round((usedSeconds / limitSeconds) * 100));
    const isExceeded = usedSeconds >= limitSeconds;
    const fillClass = isExceeded ? "red" : tone;

    return (
        <div className="pv2-quota-item">
            <div className="pv2-quota-head">
                <span>{label}</span>
                <span className={`pv2-quota-num${isExceeded ? " exceeded" : ""}`}>
                    {usedMin} / {limitMin} мин
                </span>
            </div>
            <div className="pv2-quota-bar">
                <div className={`pv2-quota-fill ${fillClass}`} style={{ width: `${pct}%` }} />
            </div>
            {isExceeded ? (
                <span className="pv2-quota-note warn">
                    Лимит исчерпан — звонки возобновятся{" "}
                    {label === "Сегодня" ? "завтра" : "в следующем месяце"}
                </span>
            ) : (
                <span className="pv2-quota-note">{resetNote}</span>
            )}
        </div>
    );
}
