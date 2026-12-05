"use client";

import { useAdminText } from "@/features/admin/hooks/use-admin-text";
import { useState } from "react";
import Link from "next/link";
import { use } from "react";
import {
    useAdminSkills,
    useUpdateSkill,
    useAdminTopics,
    useCreateTopic,
    useDeleteTopic,
    type AdminSkill,
} from "@/features/admin/hooks/use-admin";
import { useSkillStages } from "@/features/skills/hooks/use-skill-tree";
import { AdminErrorState } from "@/features/admin/components/admin-error-state";

export default function AdminSkillDetailPage({
    params,
}: {
    params: Promise<{ id: string }>;
}) {
    const tr = useAdminText();
    const { id } = use(params);

    // R-6 (Q-14): `isLoadingError`, not bare `isError` — a background refetch failing must not
    // discard the already-rendered page (or, below, the already-rendered topics list).
    const {
        data: skills = [],
        isLoading: skillsLoading,
        isLoadingError: skillsError,
        refetch: refetchSkills,
    } = useAdminSkills();
    const { stages } = useSkillStages();
    const skill = skills.find((s) => s.id === id);

    const updateSkill = useUpdateSkill(id);
    const [editMode, setEditMode] = useState(false);
    const [form, setForm] = useState<Omit<AdminSkill, "id"> | null>(null);

    const {
        data: topics = [],
        isLoading: topicsLoading,
        isLoadingError: topicsError,
        refetch: refetchTopics,
    } = useAdminTopics(skill?.iconicName || "");
    const createTopic = useCreateTopic(skill?.iconicName || "");
    const deleteTopic = useDeleteTopic(id);

    const [showTopicForm, setShowTopicForm] = useState(false);
    const [topicForm, setTopicForm] = useState({
        iconicName: "",
        title: "",
        orderInSkill: 0,
    });
    const [confirmDeleteTopicId, setConfirmDeleteTopicId] = useState<string | null>(null);

    function startEdit() {
        if (!skill) return;
        setForm({
            iconicName: skill.iconicName,
            title: skill.title,
            description: skill.description,
            orderInTree: skill.orderInTree,
            stage: skill.stage,
        });
        setEditMode(true);
    }

    async function handleSaveSkill() {
        if (!form) return;
        await updateSkill.mutateAsync(form);
        setEditMode(false);
    }

    async function handleCreateTopic() {
        await createTopic.mutateAsync(topicForm);
        setTopicForm({ iconicName: "", title: "", orderInSkill: 0 });
        setShowTopicForm(false);
    }

    if (skillsLoading) {
        return <p className="text-sm text-ink-3">{tr("Loading skill...")}</p>;
    }

    if (skillsError) {
        return <AdminErrorState onRetry={() => refetchSkills()} />;
    }

    if (!skill) {
        return <p className="text-sm text-ink-3">{tr("Skill not found.")}</p>;
    }

    return (
        <div>
            <div className="mb-6">
                <Link
                    href="/admin/skills"
                    className="text-xs text-ink-3 hover:text-ink transition-colors"
                >
                    {tr("← All skills")}
                </Link>
            </div>

            {/* Skill card */}
            <div className="bg-surface rounded-2xl p-5 mb-8">
                <div className="flex flex-wrap gap-3 items-center justify-between mb-4">
                    <h1 className="text-lg font-semibold text-ink">{skill.title}</h1>
                    {!editMode && (
                        <button
                            onClick={startEdit}
                            className="text-sm text-ink-3 hover:text-ink transition-colors"
                        >
                            {tr("Edit")}
                        </button>
                    )}
                </div>

                {editMode && form ? (
                    <div>
                        <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
                            <label className="block">
                                <span className="text-xs text-ink-3">{tr("Iconic Name (English ID)")}</span>
                                <input
                                    className="mt-1 w-full border border-line rounded-md px-3 py-1.5 text-sm focus:outline-none focus:ring-1 focus:ring-indigo/30"
                                    value={form.iconicName}
                                    onChange={(e) => setForm({ ...form, iconicName: e.target.value })}
                                />
                            </label>
                            <label className="block">
                                <span className="text-xs text-ink-3">{tr("Title")}</span>
                                <input
                                    className="mt-1 w-full border border-line rounded-md px-3 py-1.5 text-sm focus:outline-none focus:ring-1 focus:ring-indigo/30"
                                    value={form.title}
                                    onChange={(e) => setForm({ ...form, title: e.target.value })}
                                />
                            </label>
                            <label className="block">
                                <span className="text-xs text-ink-3">{tr("Order in tree")}</span>
                                <input
                                    type="number"
                                    className="mt-1 w-full border border-line rounded-md px-3 py-1.5 text-sm focus:outline-none focus:ring-1 focus:ring-indigo/30"
                                    value={form.orderInTree}
                                    onChange={(e) =>
                                        setForm({ ...form, orderInTree: Number(e.target.value) })
                                    }
                                />
                            </label>
                            <label className="block">
                                <span className="text-xs text-ink-3">{tr("Stage")}</span>
                                <select
                                    className="mt-1 w-full border border-line rounded-md px-3 py-1.5 text-sm focus:outline-none focus:ring-1 focus:ring-indigo/30 bg-surface"
                                    value={form.stage}
                                    onChange={(e) => setForm({ ...form, stage: e.target.value })}
                                >
                                    {!stages.some((s) => s.key === form.stage) && (
                                        <option value={form.stage}>{tr("— Unassigned ({0}) —", form.stage)}</option>
                                    )}
                                    {stages.map((s) => (
                                        <option key={s.key} value={s.key}>
                                            {s.label}
                                        </option>
                                    ))}
                                </select>
                            </label>
                            <label className="block md:col-span-2">
                                <span className="text-xs text-ink-3">{tr("Description")}</span>
                                <textarea
                                    className="mt-1 w-full border border-line rounded-md px-3 py-1.5 text-sm focus:outline-none focus:ring-1 focus:ring-indigo/30"
                                    rows={2}
                                    value={form.description || ""}
                                    onChange={(e) => setForm({ ...form, description: e.target.value || null })}
                                />
                            </label>
                        </div>
                        <div className="flex gap-3 mt-4">
                            <button
                                onClick={handleSaveSkill}
                                disabled={updateSkill.isPending}
                                className="px-4 py-2 text-sm bg-ink text-bg rounded-md hover:opacity-90 disabled:opacity-50 transition-colors"
                            >
                                {updateSkill.isPending ? tr("Saving...") : tr("Save")}
                            </button>
                            <button
                                onClick={() => setEditMode(false)}
                                className="px-4 py-2 text-sm text-ink-3 hover:text-ink transition-colors"
                            >
                                {tr("Cancel")}
                            </button>
                        </div>
                    </div>
                ) : (
                    <dl className="grid grid-cols-1 sm:grid-cols-2 gap-3 text-sm">
                        <div>
                            <dt className="text-xs text-ink-3">{tr("Iconic Name")}</dt>
                            <dd className="text-ink font-mono text-xs">{skill.iconicName}</dd>
                        </div>
                        <div>
                            <dt className="text-xs text-ink-3">{tr("Order")}</dt>
                            <dd className="text-ink">{skill.orderInTree}</dd>
                        </div>
                        <div>
                            <dt className="text-xs text-ink-3">{tr("Stage")}</dt>
                            <dd className="text-ink">{stages.find(stage => stage.key === skill.stage)?.label ?? tr("Other")}</dd>
                        </div>
                        <div className="sm:col-span-2">
                            <dt className="text-xs text-ink-3">{tr("Description")}</dt>
                            <dd className="text-ink">{skill.description || "—"}</dd>
                        </div>
                    </dl>
                )}
            </div>

            {/* Topics */}
            <div className="flex flex-wrap gap-3 items-center justify-between mb-4">
                <h2 className="text-base font-semibold text-ink">{tr("Topics")}</h2>
                <div className="flex items-center gap-3">
                    <Link
                        href={`/admin/skills/${id}/reference`}
                        className="text-sm text-ink-3 hover:text-ink transition-colors"
                    >
                        {tr("Reference materials →")}
                    </Link>
                    <button
                        onClick={() => setShowTopicForm((v) => !v)}
                        className="px-3 py-1.5 text-sm bg-ink text-bg rounded-md hover:opacity-90 transition-colors"
                    >
                        {showTopicForm ? tr("Cancel") : tr("+ New topic")}
                    </button>
                </div>
            </div>

            {showTopicForm && (
                <div className="bg-surface rounded-2xl p-5 mb-4">
                    <div className="grid grid-cols-1 md:grid-cols-3 gap-4">
                        <label className="block">
                            <span className="text-xs text-ink-3">{tr("Iconic Name (English ID)")}</span>
                            <input
                                className="mt-1 w-full border border-line rounded-md px-3 py-1.5 text-sm focus:outline-none focus:ring-1 focus:ring-indigo/30"
                                value={topicForm.iconicName}
                                onChange={(e) =>
                                    setTopicForm({ ...topicForm, iconicName: e.target.value })
                                }
                                placeholder={tr("e.g. introduction-to-sales")}
                            />
                        </label>
                        <label className="block">
                            <span className="text-xs text-ink-3">{tr("Title")}</span>
                            <input
                                className="mt-1 w-full border border-line rounded-md px-3 py-1.5 text-sm focus:outline-none focus:ring-1 focus:ring-indigo/30"
                                value={topicForm.title}
                                onChange={(e) =>
                                    setTopicForm({ ...topicForm, title: e.target.value })
                                }
                            />
                        </label>
                        <label className="block">
                            <span className="text-xs text-ink-3">{tr("Order in skill")}</span>
                            <input
                                type="number"
                                className="mt-1 w-full border border-line rounded-md px-3 py-1.5 text-sm focus:outline-none focus:ring-1 focus:ring-indigo/30"
                                value={topicForm.orderInSkill}
                                onChange={(e) =>
                                    setTopicForm({
                                        ...topicForm,
                                        orderInSkill: Number(e.target.value),
                                    })
                                }
                            />
                        </label>
                    </div>
                    <button
                        onClick={handleCreateTopic}
                        disabled={createTopic.isPending || !topicForm.iconicName || !topicForm.title}
                        className="mt-4 px-4 py-2 text-sm bg-ink text-bg rounded-md hover:opacity-90 disabled:opacity-50 transition-colors"
                    >
                        {createTopic.isPending ? tr("Saving...") : tr("Create topic")}
                    </button>
                </div>
            )}

            {topicsLoading ? (
                <p className="text-sm text-ink-3">{tr("Loading...")}</p>
            ) : topicsError ? (
                <AdminErrorState onRetry={() => refetchTopics()} />
            ) : topics.length === 0 ? (
                <p className="text-sm text-ink-3">{tr("No topics yet.")}</p>
            ) : (
                <div className="overflow-x-auto -mx-4 px-4">
                <table className="w-full text-sm border-collapse min-w-[400px]">
                    <thead>
                        <tr className="border-b border-line">
                            <th className="text-left py-2 px-3 text-xs text-ink-3 font-medium">
                                {tr("Iconic Name")}
                            </th>
                            <th className="text-left py-2 px-3 text-xs text-ink-3 font-medium">
                                {tr("Title")}
                            </th>
                            <th className="text-left py-2 px-3 text-xs text-ink-3 font-medium">
                                {tr("Order")}
                            </th>
                            <th className="py-2 px-3" />
                        </tr>
                    </thead>
                    <tbody>
                        {topics.map((topic) => (
                            <tr
                                key={topic.id}
                                className="border-b border-line hover:bg-bg-2"
                            >
                                <td className="py-2.5 px-3 font-mono text-xs text-ink">
                                    <Link
                                        href={`/admin/skills/${id}/topics/${topic.id}`}
                                        className="hover:underline"
                                    >
                                        {topic.iconicName}
                                    </Link>
                                </td>
                                <td className="py-2.5 px-3 font-medium text-ink">
                                    {topic.title}
                                </td>
                                <td className="py-2.5 px-3 text-ink-3">
                                    {topic.orderInSkill}
                                </td>
                                <td className="py-2.5 px-3 text-right">
                                    {confirmDeleteTopicId === topic.id ? (
                                        <span className="inline-flex gap-2">
                                            <button
                                                onClick={() => {
                                                    deleteTopic.mutate(topic.id);
                                                    setConfirmDeleteTopicId(null);
                                                }}
                                                className="text-xs text-bad hover:underline"
                                            >
                                                {tr("Confirm")}
                                            </button>
                                            <button
                                                onClick={() => setConfirmDeleteTopicId(null)}
                                                className="text-xs text-ink-3 hover:underline"
                                            >
                                                {tr("Cancel")}
                                            </button>
                                        </span>
                                    ) : (
                                        <button
                                            onClick={() => setConfirmDeleteTopicId(topic.id)}
                                            className="text-xs text-ink-3 hover:text-bad transition-colors"
                                        >
                                            {tr("Delete")}
                                        </button>
                                    )}
                                </td>
                            </tr>
                        ))}
                    </tbody>
                </table>
                </div>
            )}
        </div>
    );
}
