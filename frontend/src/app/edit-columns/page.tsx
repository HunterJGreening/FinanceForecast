"use client";

import { useEffect, useState } from "react";
import { api, ColumnConfigColumnDto } from "@/lib/api";
import { Button } from "@/components/ui/button";
import { ErrorState, LoadingState, PageHeader, Panel } from "@/components/ui/panel";

type Side = "ar" | "ap" | "bank";

export default function EditColumnsPage() {
  const [side, setSide] = useState<Side>("ar");
  const [columns, setColumns] = useState<ColumnConfigColumnDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  const load = (s: Side = side) => {
    setLoading(true);
    api
      .getColumnConfig(s)
      .then((sheet) => setColumns(sheet.columns))
      .catch((e) => setError(e.message))
      .finally(() => setLoading(false));
  };

  useEffect(() => {
    load(side);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [side]);

  async function save() {
    setBusy(true);
    setError(null);
    try {
      const sheet = await api.saveColumnConfig(side, columns);
      setColumns(sheet.columns);
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e));
    } finally {
      setBusy(false);
    }
  }

  function move(index: number, dir: -1 | 1) {
    const next = [...columns];
    const j = index + dir;
    if (j < 0 || j >= next.length) return;
    [next[index], next[j]] = [next[j], next[index]];
    setColumns(next.map((c, i) => ({ ...c, sortOrder: i })));
  }

  function addColumn() {
    setColumns((prev) => [
      ...prev,
      {
        id: crypto.randomUUID().replace(/-/g, ""),
        targetField: "CustomField",
        displayName: "New column",
        sourceHeader: "",
        enabled: true,
        sortOrder: prev.length,
      },
    ]);
  }

  if (loading && columns.length === 0) return <LoadingState label="Loading columns…" />;

  return (
    <div className="mx-auto max-w-4xl px-4 py-6">
      <PageHeader
        title="Edit Columns"
        description="Rename and map headers for AR, AP, and Bank Transactions. Source header helps CSV/Excel auto-detect; changes persist."
        actions={
          <Button disabled={busy} onClick={() => void save()}>
            Save
          </Button>
        }
      />
      {error ? <ErrorState message={error} /> : null}

      <div className="mb-4 flex flex-wrap gap-2">
        <Button variant={side === "ar" ? "primary" : "secondary"} onClick={() => setSide("ar")}>
          AR columns
        </Button>
        <Button variant={side === "ap" ? "primary" : "secondary"} onClick={() => setSide("ap")}>
          AP columns
        </Button>
        <Button variant={side === "bank" ? "primary" : "secondary"} onClick={() => setSide("bank")}>
          Bank columns
        </Button>
        <Button variant="secondary" onClick={addColumn}>
          Add column
        </Button>
      </div>

      <Panel className="scroll-x-touch p-2">
        <table className="w-full text-left text-sm">
          <thead>
            <tr className="border-b border-border text-muted">
              <th className="p-2">Enabled</th>
              <th className="p-2">Display name</th>
              <th className="p-2">Target field</th>
              <th className="p-2">Source header</th>
              <th className="p-2">Order</th>
            </tr>
          </thead>
          <tbody>
            {columns.map((c, i) => (
              <tr key={c.id} className="border-b border-border/50">
                <td className="p-2">
                  <input
                    type="checkbox"
                    checked={c.enabled}
                    onChange={(e) =>
                      setColumns((prev) =>
                        prev.map((x, idx) =>
                          idx === i ? { ...x, enabled: e.target.checked } : x,
                        ),
                      )
                    }
                  />
                </td>
                <td className="p-2">
                  <input
                    className="w-full rounded border border-border px-2 py-1"
                    value={c.displayName}
                    onChange={(e) =>
                      setColumns((prev) =>
                        prev.map((x, idx) =>
                          idx === i ? { ...x, displayName: e.target.value } : x,
                        ),
                      )
                    }
                  />
                </td>
                <td className="p-2">
                  <input
                    className="w-full rounded border border-border px-2 py-1"
                    value={c.targetField}
                    onChange={(e) =>
                      setColumns((prev) =>
                        prev.map((x, idx) =>
                          idx === i ? { ...x, targetField: e.target.value } : x,
                        ),
                      )
                    }
                  />
                </td>
                <td className="p-2">
                  <input
                    className="w-full rounded border border-border px-2 py-1"
                    value={c.sourceHeader ?? ""}
                    placeholder="Excel header"
                    onChange={(e) =>
                      setColumns((prev) =>
                        prev.map((x, idx) =>
                          idx === i ? { ...x, sourceHeader: e.target.value } : x,
                        ),
                      )
                    }
                  />
                </td>
                <td className="p-2">
                  <div className="flex gap-1">
                    <Button variant="ghost" onClick={() => move(i, -1)}>
                      ↑
                    </Button>
                    <Button variant="ghost" onClick={() => move(i, 1)}>
                      ↓
                    </Button>
                  </div>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </Panel>
    </div>
  );
}
