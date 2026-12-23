import { Icon } from "@/shared/components/icon";
import type { Route } from "../session";

export const stops: { title: string; note: string; member: number; route: Route }[] = [
    {
        title: "Найдите навык для тренировки",
        note: "Перед вами отчёт руководителя. Сравните результаты групп на графике и посмотрите, какой этап разговора даётся команде труднее всего.",
        member: 0, route: { page: "overview" },
    },
    {
        title: "От отчёта к сотруднику",
        note: "В команде 23 продавца, руководитель и специалист по обучению. В карточке каждого сотрудника видны его попытки и прогресс.",
        member: 0, route: { page: "team" },
    },
    {
        title: "Пройдите путь методиста",
        note: "Теперь вы специалист по обучению. В четырёх блоках курса собраны двадцать уроков. В каждом есть разбор приёма, тест и ответ клиенту.",
        member: 1, route: { page: "course", block: 1 },
    },
    {
        title: "Сверьте ответ с правилами компании",
        note: "В базе знаний хранятся условия продуктов, инструкции и скрипты. После экскурсии переключите компанию вверху, чтобы сравнить её материалы.",
        member: 1, route: { page: "library" },
    },
    {
        title: "Посмотрите задание глазами сотрудника",
        note: "В роли продавца видны личные задания. Попытка с оценкой ниже порога остаётся в истории, и сотрудник может повторить её.",
        member: 3, route: { page: "tasks" },
    },
    {
        title: "Сравните два исхода переговоров",
        note: "В разборах можно сопоставить удачный и неудачный разговор. Проверьте, как ответ менеджера меняет следующую реплику клиента.",
        member: 3, route: { page: "reviews" },
    },
    {
        title: "Попробуйте сами",
        note: "Выберите звонок или чат. Обсудите задачу с клиентом и завершите разговор, чтобы получить разбор. Его также увидит руководитель.",
        member: 3, route: { page: "practice" },
    },
];

export function Tour({ index, jump, close, tryIt }: {
    index: number; jump: (index: number) => void; close: () => void; tryIt: () => void;
}) {
    const stop = stops[index];
    return <section aria-label="Экскурсия по Sellevate" className="relative flex flex-wrap items-center gap-4 rounded-2xl bg-[#132b29] p-4 text-white sm:px-5 lg:flex-nowrap print:hidden">
        <div className="hidden shrink-0 items-center gap-1 sm:flex" aria-hidden="true">
            <Icon name="compass" size={32} className="text-primary"/>
        </div>
        <div className="flex-1 basis-65 pr-6" aria-live="polite">
            <p className="text-base leading-tight font-bold"><span className="mr-2 text-primary">{index + 1} из {stops.length}</span>{stop.title}</p>
            <p className="mt-1.5 max-w-[74ch] text-[.85rem] leading-snug text-white/85">{stop.note}</p>
        </div>
        <div className="flex flex-wrap items-center gap-3 lg:mr-6">
            <button disabled={index === 0} onClick={() => jump(index - 1)} className="px-2 text-sm font-bold disabled:opacity-40">Назад</button>
            {index === stops.length - 1 ? <button className="demo-primary" onClick={tryIt}>Пройти тренировку</button>
                : <button className="demo-primary" onClick={() => jump(index + 1)}>Далее <Icon name="arrow-right" size={16}/></button>}
        </div>
        <button aria-label="Завершить экскурсию" className="absolute top-2 right-2 grid size-8 place-items-center rounded-lg hover:bg-white/10" onClick={close}>
            <Icon name="close" size={18}/>
        </button>
    </section>;
}
