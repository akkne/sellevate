import type { GuidebookCopy } from "@/features/skills/constants/guidebook-copy";
import type { TechniqueCard } from "@/features/skills/hooks/use-techniques";

export function TechniqueBadges({ card, copy }: { card: TechniqueCard; copy: GuidebookCopy }) {
    const tone = card.difficulty <= 1 ? "badge-easy" : card.difficulty === 2 ? "badge-medium" : "badge-hard";
    return (
        <>
            {card.teamSource != null ? <span className="chip primary">{copy.team}</span> : (
                <span className={`badge ${tone}`}>{copy.difficulty[card.difficulty - 1] ?? card.difficultyName}</span>
            )}
            {card.isNew && <span className="badge badge-new">{copy.new}</span>}
        </>
    );
}

export function MasteryRing({ card, compact, copy }: { card: TechniqueCard; compact?: boolean; copy: GuidebookCopy }) {
    const size = compact ? 32 : 56;
    const center = size / 2;
    const radius = compact ? 12 : 24;
    const percent = Math.max(0, Math.min(100, card.masteryPercent));
    return (
        <div className={compact ? "mastery-ring-sm" : "mastery-ring"} role="img"
            aria-label={`${copy.mastery} · ${card.masteryLevel} · ${percent}%`}>
            <svg width={size} height={size} viewBox={`0 0 ${size} ${size}`} aria-hidden="true">
                <g fill="none" strokeWidth={compact ? 3 : 4}>
                    <circle cx={center} cy={center} r={radius} stroke="var(--line)" />
                    <circle cx={center} cy={center} r={radius} stroke="var(--primary)" strokeLinecap="round"
                        pathLength="100" strokeDasharray="100" strokeDashoffset={100 - percent}
                        transform={`rotate(-90 ${center} ${center})`} />
                </g>
            </svg>
            <span>{card.masteryLevel > 0 ? `L${card.masteryLevel}` : "—"}</span>
        </div>
    );
}
