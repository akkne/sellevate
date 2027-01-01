import { useEffect, useRef, useState } from "react";
import { Icon } from "@/shared/components/icon";
import { SkillCover } from "@/features/skills/components/skill-cover";
import { activityTitle, blocks, courseName, examQuestions, lessonQuestion, lessons, optionsFor } from "../course";
import { passingScore, sameActivity, type Activity, type Question } from "../domain";
import { lessonProgress, trainingTarget } from "../metrics";
import { destination, useSession, useCheckpoint } from "../session";
import { Back, Heading, Score } from "./common";
import { AnswerField } from "./reply";
import { ask, type Feedback } from "../training";
import { useMicrophone } from "../voice";
import { ExamResults } from "./exam-results";

function Choices({ question, index, answer, select }: {
    question: Question; index: number; answer?: string; select: (answer: string) => void;
}) {
    return <fieldset className="space-y-2">
        <legend className="mb-4 text-lg leading-snug font-extrabold tracking-tight">{question[0]}</legend>
        {optionsFor(question, index).map(choice => <button key={choice} type="button" className="demo-option"
            aria-pressed={choice === answer} onClick={() => select(choice)}>
            <span className={`grid size-5 shrink-0 place-items-center rounded-full border ${answer === choice ? "border-ink bg-primary text-on-primary" : "border-ink-3"}`}>
                {answer === choice && <Icon name="check" size={14}/>}
            </span>
            {choice}
        </button>)}
    </fieldset>;
}

function ResultActions({ restart, back, score }: { restart: () => void; back: () => void; score: number }) {
    const { actor, go } = useSession();
    return <div className="flex flex-wrap gap-2">
        <button className="demo-control" onClick={restart}>Ещё попытка</button>
        <button className="demo-control" onClick={back}>К программе</button>
        {actor.role === "rep" && <button className="demo-primary" onClick={() => go({ page: "tasks" })}>Мои задания</button>}
        <span className="ml-auto self-center"><Score score={score}/></span>
    </div>;
}

function Exam({ index, back }: { index: number; back: () => void }) {
    const { workspace, actor, record } = useSession();
    const { company } = workspace;
    const [answers, setAnswers] = useCheckpoint<string[]>(`exam/${index}/answers`, []);
    const [step, setStep] = useCheckpoint(`exam/${index}/step`, 0);
    const [target, setTarget] = useCheckpoint(`exam/${index}/target`, passingScore);
    const questions = examQuestions(company, index);
    const done = step === questions.length;
    const correct = answers.filter((answer, i) => answer === questions[i][1]).length;
    const score = Math.round(100 * correct / questions.length);
    function next() {
        if (step === questions.length - 1) {
            const item = record({ kind: "exam", index, score });
            setTarget(trainingTarget(workspace, item, actor.id, item.at));
        }
        setStep(step + 1);
    }
    return <section className="team-panel space-y-5" aria-live="polite">
        {done ? <>
            <h2 className="team-heading">{score >= passingScore ? "Экзамен сдан" : "Пока ниже порога"} · {score}%</h2>
            <p className="demo-note">Верных ответов — {correct} из {questions.length}. Для зачёта нужно не менее 80%.</p>
            {target > score && score >= passingScore && <p className="text-sm font-bold">Чтобы закрыть задание, нужно набрать {target}%. Пройдите экзамен ещё раз.</p>}
            <ResultActions score={score} back={back} restart={() => { setAnswers([]); setStep(0); }}/>
            <ol className="divide-y divide-line">{questions.map(([question, answer, , , explanation], i) => <li key={i} className="space-y-1 py-4">
                <h3 className="font-bold">{i + 1}. {question}</h3>
                <p className={`text-sm font-semibold ${answer === answers[i] ? "text-positive" : "text-negative"}`}>
                    {answer === answers[i] ? "Верно" : "Ошибка"} · {answers[i]}
                </p>
                {answer !== answers[i] && <p className="text-sm">Верный ответ — {answer}</p>}
                <p className="demo-note">{explanation}</p>
            </li>)}</ol>
        </> : <>
            <p className="demo-note">Вопрос {step + 1} из {questions.length} · Порог сдачи 80%</p>
            <progress aria-label="Ход экзамена" className="demo-track" value={step + 1} max={questions.length}/>
            {index < 4 && <p className="text-sm text-ink-secondary">Клиент говорит эту фразу. Какой приём стоит применить?</p>}
            <Choices question={questions[step]} index={step} answer={answers[step]} select={value => {
                const result = [...answers];
                result[step] = value;
                setAnswers(result);
            }}/>
            <div className="flex flex-wrap justify-between gap-2">
                <button disabled={step === 0} className="demo-control" onClick={() => setStep(step - 1)}>Назад</button>
                <button disabled={!answers[step]} className="demo-primary" onClick={next}>
                    {step + 1 < questions.length ? "Далее" : "Сдать экзамен"} <Icon name="arrow-right" size={16}/>
                </button>
            </div>
        </>}
    </section>;
}

function Lesson({ index, back }: { index: number; back: () => void }) {
    const { workspace: { company }, record } = useSession();
    const [phase, setPhase] = useCheckpoint<"intro" | "quiz" | "reply" | "result">(`lesson/${index}/phase`, "intro");
    const [answer, setAnswer] = useCheckpoint(`lesson/${index}/answer`, "");
    const [reply, setReply] = useCheckpoint(`lesson/${index}/text`, "");
    const [feedback, save] = useCheckpoint<Feedback | null>(`lesson/${index}/feedback`, null);
    const [busy, checking] = useState(false);
    const [error, fail] = useState("");
    const mic = useMicrophone(company.id, setReply);
    const request = useRef<AbortController | null>(null);
    useEffect(() => () => request.current?.abort(), []);
    const question = lessonQuestion(company, index);
    const [line, example] = company.lessons[index];
    const correct = answer === question[1];
    const score = (Number(correct) + Number(feedback?.passed ?? false)) * 50;
    async function check(text: string) {
        checking(true);
        fail("");
        const controller = new AbortController();
        request.current = controller;
        try {
            const result = await ask<Feedback>("lesson", { industry: company.id, index, text }, controller.signal);
            if (controller.signal.aborted) return;
            save(result);
            setReply(text);
            record({ kind: "lesson", index, score: (Number(correct) + Number(result.passed)) * 50 });
            setPhase("result");
        } catch (reason) {
            if (!controller.signal.aborted) fail((reason as Error).message);
        } finally {
            if (!controller.signal.aborted) checking(false);
        }
    }
    return <section className="team-panel space-y-5" aria-live="polite">
        {phase === "intro" && <>
            <p className="demo-note">Приём · 1 из 3</p>
            <h2 className="team-heading">{question[1]}</h2>
            <p className="max-w-[65ch]">{question[4]}</p>
            <div className="space-y-3 rounded-2xl bg-surface-3 p-4 text-sm">
                <p><strong>Клиент</strong> · {line}</p>
                <p><strong>Менеджер</strong> · {example}</p>
            </div>
            <p className="demo-note">Впереди вопрос о приёме и ответ клиенту. За каждую часть можно получить 50%. Урок завершён при 100%.</p>
            <button className="demo-primary" onClick={() => setPhase("quiz")}>Перейти к тесту <Icon name="arrow-right" size={16}/></button>
        </>}
        {phase === "quiz" && <>
            <p className="demo-note">Проверка · 2 из 3</p>
            <p>Клиент говорит эту фразу. Какой приём стоит применить?</p>
            <Choices question={question} index={index} answer={answer} select={setAnswer}/>
            <button className="demo-primary" disabled={!answer} onClick={() => setPhase("reply")}>К ответу клиенту <Icon name="arrow-right" size={16}/></button>
        </>}
        {phase === "reply" && <>
            <p className="demo-note">Практика · 3 из 3</p>
            <h2 className="team-heading">{line}</h2>
            <AnswerField text={reply} change={setReply} send={check} disabled={busy || mic.active} label={busy ? "Проверяем…" : "Проверить"}/>
            <div className="flex flex-wrap items-center gap-3">
                <button className="demo-control" disabled={busy} onClick={() => {
                    if (mic.stage === "listening") mic.stop();
                    else if (mic.active) mic.cancel();
                    else void mic.start();
                }}><Icon name="mic" size={18}/>{mic.stage === "listening" ? "Остановить" : mic.active ? "Отмена" : "Надиктовать"}</button>
                <p className="demo-note">{mic.interim || "Astra оценит смысл ответа. Используйте вымышленные данные."}</p>
            </div>
            {(error || mic.error) && <p role="alert" className="text-sm text-negative">{error || mic.error}</p>}
        </>}
        {phase === "result" && <>
            <h2 className="team-heading">{score === 100 ? "Урок завершён" : "Закрепите приём"} · {score}%</h2>
            <div className="space-y-1">
                <h3 className="font-bold">{correct ? "Приём выбран верно" : "Стоит повторить теорию"}</h3>
                <p className="text-sm">Ваш выбор · {answer}</p>
                {!correct && <p className="text-sm">Подходящий приём · {question[1]}</p>}
                <p className="demo-note">{question[4]}</p>
            </div>
            <div className="space-y-2">
                <h3 className="font-bold">{feedback?.passed ? "Приём применён" : "Попробуйте другую формулировку"}</h3>
                <p className="text-sm">Ваш ответ · {reply}</p>
                <p className="text-sm">{feedback?.advice}</p>
                <p className="rounded-xl bg-surface-3 p-3 text-sm">Вариант от Astra — «{feedback?.alternative}»</p>
            </div>
            <ResultActions score={score} back={back} restart={() => { setPhase("intro"); setReply(""); setAnswer(""); save(null); }}/>
        </>}
    </section>;
}

function Study({ item }: { item: Activity }) {
    const { go, workspace: { company }, actor, setupTask } = useSession();
    const exam = item.kind === "exam";
    const block = exam ? Math.min(item.index, 3) : Math.floor(item.index / 5);
    const back = () => go({ page: "course", block });
    return <div className="mx-auto max-w-[50rem] space-y-4">
        <Back onClick={back}>К программе</Back>
        <Heading title={activityTitle(company, item)} note={`${company.name} · ${courseName}${exam ? "" : ` · Урок ${item.index + 1}`}`}>
            {actor.role !== "rep" && <button className="demo-control" onClick={() => setupTask(item)}>Назначить</button>}
        </Heading>
        {exam ? <Exam index={item.index} back={back}/> : <Lesson index={item.index} back={back}/>}
    </div>;
}

function Unit({ item }: { item: Activity }) {
    const { actor, go, setupTask, workspace: { company, attempts } } = useSession();
    const mine = attempts.filter(a => sameActivity(item, a) && a.memberId === actor.id);
    const best = mine.length ? Math.max(...mine.map(a => a.score)) : null;
    const exam = item.kind === "exam";
    const passed = best !== null && best >= (exam ? 80 : 100);
    return <div className="flex flex-wrap items-center justify-between gap-x-3 gap-y-1 py-3">
        <button className="flex min-w-0 flex-1 basis-65 items-center gap-3 rounded-lg text-left hover:underline" onClick={() => go(destination(item))}>
            <span className={`grid size-9 shrink-0 place-items-center rounded-xl text-sm font-bold ${passed ? "bg-good-soft text-positive" : exam ? "bg-primary-soft text-ink" : "bg-surface-3 text-ink-secondary"}`}>
                {passed ? <Icon name="check" size={18}/> : exam ? <Icon name="trophy" size={18}/> : item.index + 1}
            </span>
            <span className="min-w-0 flex-1">
                <span className="block text-sm leading-tight font-bold">{activityTitle(company, item)}</span>
                <span className="demo-note mt-1 block">{passed ? `Завершено · ${best}%` : best !== null ? `Повторить · ${best}%`
                    : exam ? "5 вопросов · Порог 80%" : "Приём, тест и ответ клиенту"}</span>
            </span>
            <Icon name="chevron-right" className="shrink-0 text-ink-secondary" size={17} />
        </button>
        {actor.role !== "rep" && <button className="demo-link ml-auto px-2" onClick={() => setupTask(item)}>Назначить</button>}
    </div>;
}

export function Course() {
    const { actor, workspace, route, go } = useSession();
    const mine = workspace.attempts.filter(a => a.memberId === actor.id);
    const completed = lessonProgress(mine);
    const first = lessons.findIndex((_, i) => !completed.has(i));
    const [block, choose] = useState(route.block ?? (first < 0 ? 0 : Math.floor(first / 5)));
    if (route.examResults && actor.role !== "rep") return <ExamResults close={() => go({ page: "course", block })}/>;
    if (route.activity) return <Study item={route.activity}/>;
    const inBlock = Array.from(completed).filter(id => Math.floor(id / 5) === block).length;
    return <>
        <Heading title={courseName} note={`${workspace.company.name} · Личный прогресс ${completed.size} из 20 уроков`}>
            {actor.role !== "rep" && <button className="demo-control" onClick={() => go({ page: "course", block, examResults: true })}>Результаты экзаменов</button>}
            <button className="demo-primary" onClick={() => go(destination({ kind: "exam", index: 4 }))}><Icon name="trophy" size={17}/>Итоговый экзамен</button>
        </Heading>
        <div className="flex flex-wrap items-center gap-1.5" role="group" aria-label="Блоки курса">
            {blocks.map((title, i) => <button key={i} title={title} aria-pressed={block === i}
                className="demo-control px-2.5! aria-pressed:border-ink! aria-pressed:bg-ink! aria-pressed:text-surface! sm:px-4!"
                onClick={() => choose(i)}>Блок {i + 1}</button>)}
        </div>
        <SkillCover key={block} blockNumber={block + 1} title={blocks[block]} stage={`Блок ${block + 1} из 4`}
            progress={inBlock * 20} progressLabel={`Пройдено уроков — ${inBlock} из 5`} heading="h2"/>
        <section className="team-panel divide-y divide-line py-2!">
            {Array.from({ length: 5 }, (_, i) => <Unit key={i} item={{ kind: "lesson", index: block * 5 + i }}/>)}
            <Unit item={{ kind: "exam", index: block }}/>
        </section>
        <section className="team-panel py-2!"><Unit item={{ kind: "exam", index: 4 }}/></section>
    </>;
}
