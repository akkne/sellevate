import type { BuyerLevel } from "@/features/dialog/hooks/use-dialog";

const levels: Record<BuyerLevel, { title: string; description: string }> = {
    novice: { title: "Новичок", description: "Клиент сам подсказывает, что ему важно, и даёт время исправиться." },
    standard: { title: "Базовый", description: "Уточните задачу и разберите одно сомнение за раз." },
    advanced: { title: "Продвинутый", description: "Покажите на примере, как клиент сможет проверить результат." },
    expert: { title: "Эксперт", description: "Клиент сравнивает варианты. Обоснуйте выгоду и обсудите риски перехода." },
    professional: { title: "Профессиональный переговорщик", description: "Проясните, кто принимает решение, проверьте условия и обоснуйте каждую уступку." },
};

export function buyerLevelTitle(level?: BuyerLevel | null) {
    return level ? levels[level]?.title : undefined;
}

export function BuyerLevelSelect({ level, onChange, disabled }: {
    level: BuyerLevel;
    onChange: (level: BuyerLevel) => void;
    disabled: boolean;
}) {
    return (
        <div>
            <label className="block text-sm font-bold text-ink" htmlFor="buyer-level">Сложность</label>
            <select
                id="buyer-level"
                aria-describedby="buyer-level-hint"
                className="field mt-1.5 w-full cursor-pointer"
                value={level}
                disabled={disabled}
                onChange={event => onChange(event.target.value as BuyerLevel)}
            >
                {Object.entries(levels).map(([key, choice], index) => (
                    <option key={key} value={key}>{index + 1} · {choice.title}</option>
                ))}
            </select>
            <p id="buyer-level-hint" className="mt-2 text-[13px] leading-5 text-ink-2" aria-live="polite">
                {levels[level].description}
            </p>
        </div>
    );
}
