const contours = "bg-[url('/skill-covers/contours.svg')] bg-size-[100%_100%]";
const moire = "bg-[url('/skill-covers/moire.svg')] bg-size-[100%_100%]";
const strata = "bg-[url('/skill-covers/strata.svg')] bg-size-[100%_100%]";
const blockArt: Record<number, string> = {
    1: contours,
    2: moire,
    3: "bg-[url('/skill-covers/contours.svg')] bg-size-[145%_150%] bg-right-bottom -scale-y-100 [mask-image:linear-gradient(to_right,transparent,black_20%)]",
    4: strata,
};
const skillArt = new Map([["customer-questions", moire], ["next-step", strata]]);

export function CoverArtwork({ slug, blockNumber, className }: { slug?: string; blockNumber?: number | null; className: string }) {
    const art = blockArt[blockNumber ?? 0] ?? skillArt.get(slug ?? "") ?? contours;
    return <div aria-hidden="true" className={`pointer-events-none absolute inset-y-0 right-0 -z-1 bg-no-repeat ${className} ${art}`} />;
}

export function SkillCover({ slug, blockNumber, title, stage, progress, progressLabel, heading: Heading }: {
    slug: string;
    blockNumber?: number | null;
    title: string;
    stage: string;
    progress: number | null;
    progressLabel: string;
    heading: "h1" | "h2";
}) {
    return (
        <header className="relative isolate overflow-hidden rounded-[24px] bg-path-forest text-white sm:rounded-[30px]">
            <CoverArtwork slug={slug} blockNumber={blockNumber} className="path-cover-pattern w-[47%]" />
            <div className="path-cover-copy relative flex min-h-[212px] flex-col items-start justify-between gap-6 p-6 sm:min-h-[255px] sm:px-9 sm:py-8 xl:min-h-[278px] xl:px-10">
                {stage && <span className="inline-flex max-w-full items-center gap-2 text-xs font-semibold tracking-wide text-white/85">
                    <span className="size-2 shrink-0 rounded-full bg-primary" />{stage}
                </span>}
                <Heading className="max-w-full text-[clamp(2.15rem,4.1vw,4.25rem)] leading-[1.02] font-bold tracking-[-.045em] text-balance [overflow-wrap:anywhere] sm:max-w-[72%]">{title}</Heading>
                {progress !== null && <div className="w-full -translate-y-2 sm:w-2/3 sm:-translate-y-3">
                    <div className="mb-2 flex items-baseline justify-between gap-2 text-xs font-semibold">
                        <span className="text-white/80">{progressLabel}</span><span>{progress}%</span>
                    </div>
                    <progress aria-label={progressLabel} className="path-cover-progress block h-2 w-full overflow-hidden rounded-full" max="100" value={progress} />
                </div>}
            </div>
        </header>
    );
}
