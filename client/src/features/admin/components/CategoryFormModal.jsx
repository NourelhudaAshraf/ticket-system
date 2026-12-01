import { useEffect, useState } from "react";
import { useForm, useWatch } from "react-hook-form";
import { listAgents } from "../../../api/agents.js";
import {
  createCategory,
  restoreCategory,
  updateCategory,
} from "../../../api/categories.js";
import Button from "../../../components/ui/Button.jsx";
import FormErrorSummary from "../../../components/ui/FormErrorSummary.jsx";
import Input from "../../../components/ui/Input.jsx";
import Modal from "../../../components/ui/Modal.jsx";
import Select from "../../../components/ui/Select.jsx";
import { useToast } from "../../../components/ui/useToast.js";
import { useApi } from "../../../hooks/useApi.js";
import {
  applyServerErrors,
  categoryNameRules,
} from "../../../utils/validation.js";

// One dialog for "New category" (category = null) and "Edit category" (rename / change default agent).
// The default agent is required. Each agent works in exactly one category, so the choices
// depend on the mode (FR-149):
//   - new category: agents with no category, or who are not the default agent of their current
//     one (a category can't lose its default agent). The chosen agent moves into the new category.
//   - edit: only this category's own agents. To pick someone else, move them here on the Users page.
export default function CategoryFormModal({
  open,
  category,
  onClose,
  onSaved,
}) {
  const toast = useToast();
  // GET /agents?categoryId=… — reloads each time the dialog opens, so membership changes show up.
  const agentsApi = useApi(
    () => (open ? listAgents(category?.id) : Promise.resolve(null)),
    [open, category?.id],
  );
  const editing = !!category;
  const agents = (agentsApi.data ?? []).filter(
    (a) => editing || !a.categoryId || !a.isDefaultAgent,
  );
  const {
    register,
    handleSubmit,
    control,
    reset,
    setError,
    formState: { errors, isSubmitting },
  } = useForm({ mode: "onTouched" });

  // Keeps the Default agent dropdown's label in sync when reset() fills the form.
  const defaultAgentId = useWatch({ control, name: "defaultAgentId" });
  // For the name's character counter.
  const name = useWatch({ control, name: "name" });

  // Values waiting for "Replace default agent?" to be confirmed (null = no confirmation open).
  const [pending, setPending] = useState(null);
  // Server messages that belong to no field.
  const [formErrors, setFormErrors] = useState([]);
  // Set when creating hit a deleted category with the same name (FR-152): { categoryId, message,
  // defaultAgentId }. Shows the "Restore it?" panel; null = no question open.
  const [restoreOffer, setRestoreOffer] = useState(null);
  const [restoring, setRestoring] = useState(false);

  // Closing also clears any server messages and open question, so the next opening starts clean.
  function close() {
    setFormErrors([]);
    setRestoreOffer(null);
    onClose();
  }

  // FR-153: brings the deleted category back with the default agent chosen in this form.
  async function restore() {
    setRestoring(true);
    setFormErrors([]);
    try {
      const restored = await restoreCategory(restoreOffer.categoryId, {
        defaultAgentId: restoreOffer.defaultAgentId,
      });
      toast.success(`Category “${restored.name}” restored.`);
      setRestoreOffer(null);
      onSaved(restored);
    } catch (error) {
      setRestoreOffer(null);
      if (error.code === "agent_not_eligible")
        setError("defaultAgentId", {
          type: "server",
          message: "Choose a user with the Agent role.",
        });
      else
        setFormErrors(applyServerErrors(error, setError, ["defaultAgentId"]));
    } finally {
      setRestoring(false);
    }
  }

  // Fill the form each time the dialog opens.
  useEffect(() => {
    if (open)
      reset({
        name: category?.name ?? "",
        defaultAgentId: category?.defaultAgentId ?? "",
      });
  }, [open, category, reset]);

  const agentName = (id) =>
    agents.find((a) => a.id === id)?.name ?? "the selected agent";

  // Editing a category that already has a default agent and picking someone else: ask first.
  function onSubmit(values) {
    const replacing =
      editing &&
      category.defaultAgentId &&
      values.defaultAgentId !== category.defaultAgentId;
    if (replacing) setPending(values);
    else return save(values);
  }

  // On success the edit dialog closes too (onSaved); on an error the message shows in the edit form.
  const [saving, setSaving] = useState(false);
  async function confirmReplace() {
    setSaving(true);
    await save(pending);
    setSaving(false);
    setPending(null);
  }

  async function save(values) {
    const body = {
      name: values.name.trim(),
      defaultAgentId: values.defaultAgentId,
    };
    setFormErrors([]);
    try {
      const saved = editing
        ? await updateCategory(category.id, body)
        : await createCategory(body);
      toast.success(
        editing ? "Category saved." : `Category “${saved.name}” created.`,
      );
      onSaved(saved);
    } catch (error) {
      // The name belongs to a deleted category: ask whether to restore it instead (nothing was saved).
      if (error.code === "category_deleted_exists")
        return setRestoreOffer({
          categoryId: error.categoryId,
          message: error.message,
          defaultAgentId: body.defaultAgentId,
        });
      if (error.code === "name_taken")
        return setError("name", { type: "server", message: error.message });
      if (error.code === "agent_not_eligible")
        return setError("defaultAgentId", {
          type: "server",
          message: "Choose a user with the Agent role.",
        });
      setFormErrors(
        applyServerErrors(error, setError, ["name", "defaultAgentId"]),
      );
    }
  }

  return (
    <>
      <Modal
        open={open}
        onClose={close}
        title={editing ? `Edit ${category.name}` : "New category"}
        footer={
          <>
            <Button variant="secondary" onClick={close}>
              Cancel
            </Button>
            <Button type="submit" form="category-form" loading={isSubmitting}>
              {editing ? "Save" : "Create category"}
            </Button>
          </>
        }
      >
        <form
          id="category-form"
          onSubmit={handleSubmit(onSubmit)}
          noValidate
          className="space-y-4"
        >
          <FormErrorSummary messages={formErrors} />

          {restoreOffer && (
            <div
              role="alert"
              className="space-y-3 rounded-xl border border-amber-200 bg-amber-50 px-4 py-3 text-sm text-amber-900"
            >
              <p className="whitespace-pre-line">{restoreOffer.message}</p>
              <p className="text-amber-800">
                It comes back with its old name and tickets, and{" "}
                <strong>{agentName(restoreOffer.defaultAgentId)}</strong> as its
                default agent.
              </p>
              <div className="flex flex-col gap-2 md:flex-row md:justify-end">
                <Button
                  variant="secondary"
                  onClick={() => setRestoreOffer(null)}
                  disabled={restoring}
                >
                  Cancel
                </Button>
                <Button loading={restoring} onClick={restore}>
                  Restore
                </Button>
              </div>
            </div>
          )}
          <Input
            label="Name"
            maxLength={60}
            count={name?.length ?? 0}
            error={errors.name?.message}
            {...register("name", categoryNameRules)}
          />

          <div>
            <Select
              label="Default agent"
              value={defaultAgentId ?? ""}
              error={errors.defaultAgentId?.message}
              {...register("defaultAgentId", {
                required: "Choose the default agent for this category.",
              })}
            >
              <option value="">Choose an agent</option>
              {agents.map((a) => (
                <option key={a.id} value={a.id}>
                  {!editing && a.categoryName
                    ? `${a.name} (moves from ${a.categoryName})`
                    : a.name}
                </option>
              ))}
            </Select>
            {editing && category.defaultAgentName && (
              <p className="mt-1 text-xs text-slate-500">
                Current default agent:{" "}
                <strong className="font-medium text-slate-700">
                  {category.defaultAgentName}
                </strong>
              </p>
            )}
            <p className="mt-1 text-xs text-slate-500">
              {editing
                ? "Only agents of this category are listed. To choose someone else, move them to this category on the Users page first."
                : "New tickets in this category are assigned to this agent, who moves into it. Agents who lead another category are not listed."}
            </p>
            {agentsApi.data && agents.length === 0 && (
              <p className="mt-1 text-sm text-amber-700">
                {editing
                  ? "This category has no agents yet — move one here on the Users page first."
                  : "No available agents — invite one on the Users page first."}
              </p>
            )}
          </div>
        </form>
      </Modal>

      {/* Opens on top of the edit dialog (the browser stacks <dialog>s opened with showModal()). */}
      <Modal
        open={pending !== null}
        onClose={() => setPending(null)}
        title="Replace default agent?"
        footer={
          <>
            <Button variant="secondary" onClick={() => setPending(null)}>
              Cancel
            </Button>
            <Button loading={isSubmitting || saving} onClick={confirmReplace}>
              Replace
            </Button>
          </>
        }
      >
        <p className="text-sm text-slate-700">
          <strong>{category?.defaultAgentName ?? "Another agent"}</strong> is
          currently the default agent of <strong>{category?.name}</strong>. New
          tickets in this category will go to{" "}
          <strong>{pending && agentName(pending.defaultAgentId)}</strong>{" "}
          instead.
        </p>
        <p className="mt-3 text-sm text-slate-500">
          Existing tickets keep their assigned agent, and{" "}
          {category?.defaultAgentName ?? "the current default agent"} stays in
          this category (you can move them to another one on the Users page).
        </p>
      </Modal>
    </>
  );
}
