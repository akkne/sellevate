import { useState } from "react";

export function ProfileAvatar({ src, initials, className }: {
    src?: string | null;
    initials: string;
    className: string;
}) {
    const [hiddenSrc, setHiddenSrc] = useState<string | null>(null);
    return (
        <span aria-hidden="true" className={`relative grid shrink-0 place-items-center overflow-hidden bg-surface-3 font-bold text-ink-2 ${className}`}>
            {initials}
            {src && src !== hiddenSrc && (
                // The identity service serves a 1×1 color swatch when there is no uploaded photo.
                // eslint-disable-next-line @next/next/no-img-element
                <img src={src} alt="" onLoad={({ currentTarget }) => {
                    if (currentTarget.naturalWidth === 1 && currentTarget.naturalHeight === 1) setHiddenSrc(src);
                }} onError={() => setHiddenSrc(src)} className="absolute inset-0 size-full object-cover" />
            )}
        </span>
    );
}
