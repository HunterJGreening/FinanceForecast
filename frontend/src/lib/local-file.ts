/** Save helpers so Push can overwrite the same filename (Chromium showSaveFilePicker). */

type FilePickerWindow = Window & {
  showSaveFilePicker?: (options: {
    suggestedName?: string;
    excludeAcceptAllOption?: boolean;
    types?: { description: string; accept: Record<string, string[]> }[];
  }) => Promise<FileSystemFileHandle>;
};

export function canSaveLocalFiles() {
  return (
    typeof window !== "undefined" &&
    window.isSecureContext &&
    typeof (window as FilePickerWindow).showSaveFilePicker === "function"
  );
}

/**
 * Writes `blob` over a user-chosen path. Prefer the original name so they can
 * confirm replace on the same AR/AP CSV (or workbook).
 */
export async function saveOverLocalFile(
  blob: Blob,
  suggestedName: string,
): Promise<"rewrote" | "cancelled" | "unavailable"> {
  const picker = (window as FilePickerWindow).showSaveFilePicker;
  if (!picker || !window.isSecureContext) return "unavailable";

  const lower = suggestedName.toLowerCase();
  const isCsv = lower.endsWith(".csv") || lower.endsWith(".txt");
  const types = isCsv
    ? [{ description: "CSV", accept: { "text/csv": [".csv"], "text/plain": [".txt"] } }]
    : [
        {
          description: "Excel",
          accept: {
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet": [".xlsx"],
          },
        },
      ];

  try {
    const handle = await picker({
      suggestedName,
      excludeAcceptAllOption: false,
      types,
    });
    const writable = await handle.createWritable();
    await writable.write(blob);
    await writable.close();
    return "rewrote";
  } catch (e) {
    if (e instanceof DOMException && e.name === "AbortError") return "cancelled";
    return "unavailable";
  }
}
