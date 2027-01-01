import type { CSSProperties } from "react";
import peopleOne from "../assets/buyers-one.webp";
import peopleTwo from "../assets/buyers-two.webp";
import industries from "../assets/industries.webp";
import { Icon } from "@/shared/components/icon";

// The order refers to the photographic sheets. Search and sorting never change a face.
const portraits = [
    "exit-route", "one-pass", "hard-stop", "permission-first", "matching-case",
    "aftercare-check", "familiar-routine", "effort-clock", "absent-voice", "small-pilot",
    "failure-review", "break-even", "edge-case", "scope-map", "written-record",
    "middle-ground", "warning-signs", "first-result", "approval-path", "stress-test",
    "keep-assets", "damage-limit", "promise-limits", "version-check", "source-trail",
    "whole-bill", "private-review", "one-person", "equal-trial", "shared-burden",
    "payment-rhythm", "own-criteria", "independent-view", "word-boundary", "contact-boundary",
    "lean-scope", "clear-responsibility", "first-steps", "future-fit", "direct-control",
    "backward-plan", "baseline-check", "no-gap", "urgent-help", "live-demo",
    "fair-exchange", "incumbent-loyalty", "quiet-veto", "rapid-iteration", "plain-speech",
];

const sectors = [
    "Программное обеспечение", "Логистика", "Розничная торговля", "Образование",
    "Гостиничный бизнес", "Кафе и рестораны", "Полиграфия", "Организация мероприятий",
    "Мебель", "Промышленное оборудование", "Сельское хозяйство", "Фото и видео",
    "Туризм", "Реклама", "Одежда и текстиль", "Коммерческая недвижимость",
    "Товары для животных", "Спорт и досуг", "Бытовая техника", "Благоустройство",
];

function cell(src: string, index: number, columns: number): CSSProperties {
    const x = index % columns;
    const y = Math.floor(index / columns);
    return {
        "--sheet": `url("${src}")`,
        "--cell": `${x * 100 / (columns - 1)}% ${y * 25}%`,
    } as CSSProperties;
}

export function BuyerPortrait({ id, className }: { id: string; className: string }) {
    const index = portraits.indexOf(id);
    return (
        <span aria-hidden="true" className={`grid shrink-0 place-items-center overflow-hidden bg-bg-2 ${className}`}>
            {index === -1 ? <Icon name="user" /> :
                <span className="block size-full scale-[1.035] bg-[image:var(--sheet)] bg-[length:500%_500%] bg-position-(--cell)"
                    style={cell(index < 25 ? peopleOne.src : peopleTwo.src, index % 25, 5)} />}
        </span>
    );
}

export function ScenarioPhoto({ industry, thumbnail = false, feature = false }: { industry: string; thumbnail?: boolean; feature?: boolean }) {
    const index = sectors.indexOf(industry);
    return (
        <span aria-hidden="true" className={`flex shrink-0 items-center justify-center overflow-hidden bg-bg-2 ${thumbnail
            ? "h-12 w-14 rounded-[13px]" : feature ? "aspect-[1.2] w-[39%] rounded-[18px] library-short:aspect-[1.4]" : "aspect-[2.4] w-full rounded-[18px] lg:[@media(max-height:780px)]:aspect-[2.85]"}`}>
            {index < 0 ? <Icon name="briefcase" size="xl" /> :
                <span className={`block aspect-[1.875] shrink-0 scale-[1.025] bg-[image:var(--sheet)] bg-[length:400%_500%] bg-position-(--cell) ${thumbnail || feature ? "h-full" : "w-full"}`}
                    style={cell(industries.src, index, 4)} />}
        </span>
    );
}
