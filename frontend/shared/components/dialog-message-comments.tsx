export interface DialogMessageComment {
    messageIndex: number;
    quotedText: string;
    comment: string;
}

export function DialogMessageComments({ comments }: { comments?: DialogMessageComment[] }) {
    if (!comments?.length) return null;
    return (
        <ol aria-label="Комментарии к репликам" className="mt-3 space-y-3">
            {comments.map(({ messageIndex, quotedText, comment }) => (
                <li key={messageIndex}>
                    <blockquote className="border-l-2 border-primary pl-3">
                        <span className="text-xs font-semibold text-primary-ink">Реплика № {messageIndex}</span>
                        <p className="whitespace-pre-wrap break-words text-sm text-ink-3">{quotedText}</p>
                    </blockquote>
                    <p className="mt-1 whitespace-pre-wrap break-words text-sm text-ink">{comment}</p>
                </li>
            ))}
        </ol>
    );
}
