"use client";

import { useInterfaceText } from "@/shared/hooks/use-interface-text";
import { useOrganizationWorkspace } from "@/features/org-shell/hooks/use-organization-workspace";
import { WorkspacePageHeader as PageHeader } from "@/features/org-shell/components/workspace-page-header";
import { ContentQueueCard } from "@/features/org-content-generation/components/content-queue-card";
import { useContentHubCounters } from "@/features/org-content-generation/hooks/use-content-hub-counters";
import {
    describeAdaptationsQueue,
    describeOverridesQueue,
    describeOwnLessonsQueue,
} from "@/features/org-content-generation/utils/queue-copy";

/**
 * O9 «Контент» (docs/product/team.md §2 O9). One fork in the road so that the sidebar
 * carries one entry instead of three.
 *
 * It reads counts and nothing else — three list endpoints, one per queue, none of them detail. The
 * three destinations are owned by other slices (O10 here, O12 and O14 elsewhere); this page links
 * to them and builds none of them.
 */
export default function OrganizationContentPage() {
    const text = useInterfaceText();
    const workspace = useOrganizationWorkspace();
    const { counts, isLoading, hasRunCountFailure, hasAdaptationCountFailure, hasOverrideCountFailure } =
        useContentHubCounters();

    return (
        <>
            <PageHeader
                title={text("Контент", "Content")}
                subtitle={text("Три очереди: свои уроки из ваших материалов, массовая правка под ваш продукт и ваши версии уроков из общей библиотеки.", "Create lessons from your materials, adapt a sales stage or review your copies of library content.")}
            />

            <div className="grid gap-4 md:grid-cols-2 xl:grid-cols-3">
                <ContentQueueCard
                    print="editions"
                    title={text("Собственные уроки", "Custom lessons")}
                    copy={describeOwnLessonsQueue(counts, text)}
                    actionLabel={text("Сделать урок из материалов", "Create a lesson from materials")}
                    actionHref={`${workspace}/content/generation?new=1`}
                    isLoading={isLoading}
                    hasCountFailure={hasRunCountFailure}
                />

                <ContentQueueCard
                    print="playbook"
                    title={text("Массовая правка", "Batch editing")}
                    copy={describeAdaptationsQueue(counts, text)}
                    actionLabel={text("Переписать этап под свой продукт", "Adapt a stage to your product")}
                    actionHref={`${workspace}/content/adaptations`}
                    isLoading={isLoading}
                    hasCountFailure={hasAdaptationCountFailure}
                />

                <ContentQueueCard
                    print="whistle"
                    title={text("Свои версии", "Custom versions")}
                    copy={describeOverridesQueue(counts, text)}
                    actionLabel={text("Разобрать очередь", "Review queue")}
                    actionHref={`${workspace}/content/overrides`}
                    isLoading={isLoading}
                    hasCountFailure={hasOverrideCountFailure}
                />
            </div>
        </>
    );
}
