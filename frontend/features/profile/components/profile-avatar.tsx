import { useState } from "react";

export function ProfileAvatar({ src, initials, className }: {
    src?: string | null;
    initials: string;
    className: string;
}) {
    const [photoSrc, setPhotoSrc] = useState<string | null>(null);
    return (
        <span aria-hidden="true" className={`relative grid shrink-0 place-items-center overflow-hidden bg-surface-3 font-bold text-ink-2 ${className}`}>
            {initials}
            {src && (
                // The identity service serves a 1×1 color swatch when there is no uploaded photo.
                // eslint-disable-next-line @next/next/no-img-element
                <img src={src} alt="" onLoad={({currentTarget}) => setPhotoSrc(
                    currentTarget.naturalWidth === 1 && currentTarget.naturalHeight === 1 ? null : src
                )} onError={() => setPhotoSrc(null)}
                    className={`absolute inset-0 size-full object-cover ${photoSrc === src ? "opacity-100" : "opacity-0"}`} />
            )}
        </span>
    );
}
