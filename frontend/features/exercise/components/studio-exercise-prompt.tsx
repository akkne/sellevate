import styles from "./studio-exercises.module.css";

interface StudioExercisePromptProps {
    text: string;
    categorize?: boolean;
    english?: boolean;
}

export function StudioExercisePrompt({ text, categorize, english }: StudioExercisePromptProps) {
    const paragraphs = text.trim().split(/\r?\n\s*\n/).map(part => part.trim()).filter(Boolean);
    const rowInstruction = /^(Выбери категорию для каждой строки|Choose a category for each row)\.?$/i;
    let hint = "";
    let heading: string;

    if (categorize && rowInstruction.test(paragraphs.at(-1) ?? "")) {
        // The original bundle puts its title first and ends with a generic form instruction.
        paragraphs.pop();
        heading = paragraphs.shift() ?? "";
        if (!paragraphs.some(paragraph => /выбери|choose/i.test(paragraph))) {
            hint = english ? "Choose a category for each row." : "Выбери категорию для каждой строки.";
        }
    } else {
        heading = paragraphs.pop() ?? "";
        if (!categorize) {
            const sentences = heading.split(/(?<=[.!?])\s+/);
            const firstQuestion = sentences.findIndex(sentence => sentence.includes("?"));
            if (firstQuestion > 0) paragraphs.push(sentences.splice(0, firstQuestion).join(" "));
            if (sentences.length > 1 && /^Выбери вариант, в котором верны обе части\.$/.test(sentences.at(-1) ?? "")) {
                const pairedInstruction = sentences.pop()!;
                hint = english ? "Choose the option with both parts correct." : pairedInstruction;
            }
            heading = sentences.join(" ");
        }
    }

    const context = paragraphs.map((paragraph, index) => <p key={index}>{paragraph}</p>);
    return (
        <div className={styles.prompt}>
            {categorize ? null : context}
            {heading && <h2>{heading}</h2>}
            {categorize && context}
            {hint && <p className={styles.hint}>{hint}</p>}
        </div>
    );
}
