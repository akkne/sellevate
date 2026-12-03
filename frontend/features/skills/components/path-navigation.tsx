import Link from "next/link";
import type { PathCopy } from "../constants/path-copy";
import { pathHref, type PathBlock } from "../path-blocks";

interface PathNavigationProps {
    skillSlug: string;
    blocks: PathBlock[];
    selected?: PathBlock;
    copy: PathCopy;
}

export function PathNavigation({ skillSlug, blocks, selected, copy }: PathNavigationProps) {
    const numbered = blocks.filter(block => block.number !== null);
    if (!numbered.length) return null;

    return (
        <nav aria-label={copy.blocks} className="mb-5 sm:mb-6">
            <ol className="grid list-none grid-cols-2 gap-2 p-0 sm:gap-3 lg:grid-cols-4">
                {numbered.map(block => {
                    const ordinal = String(block.number).padStart(2, "0");
                    return (
                        <li key={block.topicId}>
                            <Link href={pathHref(skillSlug, block)} scroll={false}
                                aria-label={`${copy.block} ${ordinal} · ${block.title}`}
                                aria-current={block.topicId === selected?.topicId ? "page" : undefined}
                                className="block h-full min-w-0 rounded-2xl border border-line-2 bg-surface p-3 text-ink transition-colors hover:border-ink-3 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ink aria-[current=page]:border-ink-heading aria-[current=page]:ring-1 aria-[current=page]:ring-ink-heading">
                                <span className="block text-xs font-semibold text-ink-3 tabular-nums">{copy.block} {ordinal}</span>
                                <span className="mt-0.5 block text-sm leading-tight font-bold [overflow-wrap:anywhere] sm:text-[15px]">{block.title}</span>
                            </Link>
                        </li>
                    );
                })}
            </ol>
        </nav>
    );
}
