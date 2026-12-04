"use client";

import { useVoiceUsage } from "@/features/voice/hooks/use-voice-usage";
import { Button } from "@/shared/components/button";

const voiceCopy = {
    ru: {
        title: "Минуты озвучки",
        account: "Аудиозвонки на аккаунт",
        available: "Общий лимит на всё время",
        exhausted: "Пять минут аудиозвонков использованы.",
        today: "Сегодня",
        month: "В этом месяце",
        minutes: "мин",
        of: "из",
        dailyReset: "Обновляется ежедневно",
        monthlyReset: "Обновляется ежемесячно",
        dailyReached: "Дневной лимит исчерпан до завтра.",
        monthlyReached: "Лимит исчерпан до следующего месяца.",
        unlimited: "Голосовые звонки без ограничений.",
        loading: "Загружаем лимиты…",
        error: "Не удалось загрузить лимиты.",
        stale: "Не удалось обновить лимиты. Показаны последние данные.",
        retry: "Повторить",
    },
    en: {
        title: "Voice minutes",
        account: "Audio calls per account",
        available: "Lifetime allowance",
        exhausted: "You’ve used your five minutes of audio calls.",
        today: "Today",
        month: "This month",
        minutes: "min",
        of: "of",
        dailyReset: "Resets daily",
        monthlyReset: "Resets monthly",
        dailyReached: "Daily limit reached until tomorrow.",
        monthlyReached: "Monthly limit reached until next month.",
        unlimited: "Voice calls are unlimited.",
        loading: "Loading limits…",
        error: "Couldn’t load your limits.",
        stale: "Couldn’t update your limits. Showing the last available figures.",
        retry: "Try again",
    },
};

export function ProfileVoice({ language }: { language: keyof typeof voiceCopy }) {
    const { data, isPending, isError, isFetching, refetch } = useVoiceUsage();
    const copy = voiceCopy[language];
    const quotas = data ? [
        { label: copy.account, used: data.accountLimitSeconds - data.accountRemainingSeconds, limit: data.accountLimitSeconds,
          reset: copy.available, reached: copy.exhausted },
        { label: copy.today, used: data.dailyUsedSeconds, limit: data.dailyLimitSeconds,
          reset: copy.dailyReset, reached: copy.dailyReached },
        { label: copy.month, used: data.monthlyUsedSeconds, limit: data.monthlyLimitSeconds,
          reset: copy.monthlyReset, reached: copy.monthlyReached },
    ].filter(({ limit }) => limit > 0) : [];

    return (
        <section aria-labelledby="profile-voice-heading" className="min-w-0 self-start rounded-[24px] border border-line bg-surface p-5 sm:p-7">
            <div className="flex items-center justify-between gap-3">
                <h2 id="profile-voice-heading" className="text-[1.35rem] leading-tight font-bold tracking-tight text-ink">
                    {copy.title}
                </h2>
                <span aria-hidden="true" className="grid size-9 shrink-0 place-items-center rounded-full bg-path-forest text-primary">
                    <svg width="21" height="21" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round">
                        <path d="M3 10v4m4-7v10m5-14v18m5-15v12m4-8v4" />
                    </svg>
                </span>
            </div>

            {isPending && <p role="status" className="mt-5 text-sm text-ink-3">{copy.loading}</p>}
            {data && quotas.length === 0 && <p className="mt-5 text-sm text-ink-2">{copy.unlimited}</p>}
            {quotas.map(({ label, used, limit, reset, reached }) => {
                const usedMinutes = (used / 60).toLocaleString(language, { maximumFractionDigits: 2 });
                const limitMinutes = Math.round(limit / 60).toLocaleString(language);
                const exhausted = used >= limit;

                return (
                    <div key={label} className="mt-5 border-t border-line pt-4">
                        <div className="flex flex-wrap items-baseline justify-between gap-x-3 gap-y-1">
                            <span className="text-sm font-semibold text-ink">{label}</span>
                            <span aria-hidden="true" className="flex flex-wrap items-baseline gap-x-1.5 tabular-nums">
                                <strong className="text-[1.65rem] leading-none font-bold tracking-tight text-ink">{usedMinutes}</strong>
                                <span className="text-sm text-ink-3">/ {limitMinutes} {copy.minutes}</span>
                            </span>
                        </div>
                        <progress
                            aria-label={label}
                            aria-valuetext={`${usedMinutes} ${copy.of} ${limitMinutes} ${copy.minutes}`}
                            max={limit}
                            value={Math.min(used, limit)}
                            className={`mt-3 block h-1.5 w-full appearance-none overflow-hidden rounded-full border-0 bg-bg-2 [&::-webkit-progress-bar]:bg-bg-2 [&::-webkit-progress-value]:rounded-full [&::-moz-progress-bar]:rounded-full ${exhausted ? "[&::-webkit-progress-value]:bg-bad [&::-moz-progress-bar]:bg-bad" : "[&::-webkit-progress-value]:bg-success [&::-moz-progress-bar]:bg-success"}`}
                        />
                        <p className="mt-2 text-xs leading-relaxed text-ink-3">{exhausted ? reached : reset}</p>
                    </div>
                );
            })}
            {isError && (
                <div role="alert" className="mt-5 flex flex-col items-start gap-2 text-sm text-ink-2">
                    <p>{data ? copy.stale : copy.error}</p>
                    <Button type="button" variant="secondary" size="sm" loading={isFetching} onClick={() => refetch()}>
                        {copy.retry}
                    </Button>
                </div>
            )}
        </section>
    );
}
