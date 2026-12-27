(() => {
  const style = document.createElement("style");
  style.textContent = ".backup-panel{margin:0 0 18px}.backup-fields{display:grid;gap:6px;margin:12px 0}.backup-fields input[type=password],.backup-fields input[type=file]{width:100%;max-width:520px;padding:10px;border:1px solid var(--line);border-radius:8px;background:white}.backup-actions{display:flex;flex-wrap:wrap;gap:8px}.backup-actions button:disabled{opacity:.55;cursor:not-allowed}#backupStatus{min-height:1.2em;margin-bottom:0}";
  document.head.appendChild(style);

  const panel = document.createElement("section");
  panel.className = "card backup-panel";
  panel.setAttribute("aria-labelledby", "backupHeading");
  panel.innerHTML = `
    <div class="head"><div><h3 id="backupHeading">Backup and restore</h3>
      <p class="muted">Download a copy of your plans or restore a previous backup.</p></div></div>
    <div class="backup-fields">
      <label for="backupKey">Backup key</label>
      <input id="backupKey" type="password" autocomplete="off" spellcheck="false"
        placeholder="Enter your configured BackupKey" aria-describedby="backupHelp">
      <p id="backupHelp" class="muted">The key is used only for this operation and is not saved.</p>
    </div>
    <div class="backup-fields">
      <label for="backupFile">Backup file to restore</label>
      <input id="backupFile" type="file" accept=".json,application/json">
      <p class="muted">Restore replaces all plans currently stored in this application.</p>
    </div>
    <div class="backup-actions">
      <button class="btn alt" id="downloadBackup" type="button">Download backup</button>
      <button class="btn" id="restoreBackup" type="button" disabled>Restore selected backup</button>
    </div>
    <p id="backupStatus" class="muted" role="status" aria-live="polite"></p>`;
  const intro = document.querySelector(".intro");
  const notice = document.getElementById("notice");
  (notice?.parentNode || intro.parentNode).insertBefore(panel, notice || intro.nextSibling);

  const keyInput = panel.querySelector("#backupKey");
  const fileInput = panel.querySelector("#backupFile");
  const downloadButton = panel.querySelector("#downloadBackup");
  const restoreButton = panel.querySelector("#restoreBackup");
  const status = panel.querySelector("#backupStatus");

  const announce = (message, isError = false) => {
    status.textContent = message;
    status.setAttribute("role", isError ? "alert" : "status");
  };
  const setBusy = busy => {
    downloadButton.disabled = busy;
    restoreButton.disabled = busy || !fileInput.files?.length;
    fileInput.disabled = busy;
    keyInput.disabled = busy;
  };
  const errorMessage = async response => {
    if (response.status === 401)
      return "Backup authorization failed. Check that BackupKey is configured and correct.";
    let detail = "";
    try {
      const body = await response.json();
      detail = body.detail || body.title || "";
    } catch { /* The response may not contain JSON. */ }
    if (response.status === 400)
      return detail ? "Backup rejected: " + detail : "Backup rejected. Check that the selected JSON file is a valid backup.";
    return detail || "Backup request failed (" + response.status + "). Please try again.";
  };

  downloadButton.addEventListener("click", async () => {
    const key = keyInput.value;
    keyInput.value = "";
    if (!key) {
      announce("Enter the configured BackupKey to download a backup.", true);
      return;
    }
    setBusy(true);
    announce("Preparing your backup…");
    try {
      const response = await fetch("/api/backup", {
        method: "GET",
        cache: "no-store",
        headers: { Authorization: "Bearer " + key }
      });
      if (!response.ok) throw new Error(await errorMessage(response));
      const blob = await response.blob();
      const url = URL.createObjectURL(blob);
      const link = document.createElement("a");
      link.href = url;
      link.download = "training-plan-backup.json";
      document.body.appendChild(link);
      link.click();
      link.remove();
      window.setTimeout(() => URL.revokeObjectURL(url), 1000);
      announce("Backup downloaded. Store the file somewhere separate from the application.");
    } catch (error) {
      announce(error instanceof TypeError
        ? "Could not reach the backup service. Check your connection and try again."
        : error.message, true);
    } finally {
      keyInput.value = "";
      setBusy(false);
    }
  });

  fileInput.addEventListener("change", () => {
    restoreButton.disabled = !fileInput.files?.length;
    if (fileInput.files?.length) announce("Selected " + fileInput.files[0].name + ". Restore will replace every current plan.");
  });

  restoreButton.addEventListener("click", async () => {
    const file = fileInput.files?.[0];
    if (!file) {
      announce("Choose a JSON backup file before restoring.", true);
      return;
    }
    if (!window.confirm("Restore this backup? This permanently replaces ALL plans currently stored in this application. Make sure you have a separate copy of the current data.")) {
      keyInput.value = "";
      announce("Restore cancelled. Your current plans were not changed.");
      return;
    }
    const key = keyInput.value;
    keyInput.value = "";
    if (!key) {
      announce("Enter the configured BackupKey to restore a backup.", true);
      return;
    }
    setBusy(true);
    announce("Validating and restoring your backup…");
    try {
      const response = await fetch("/api/backup", {
        method: "PUT",
        cache: "no-store",
        headers: {
          Authorization: "Bearer " + key,
          "Content-Type": "application/json"
        },
        body: file
      });
      if (!response.ok) throw new Error(await errorMessage(response));
      fileInput.value = "";
      announce("Backup restored successfully. Reload the page to view the restored plans.");
    } catch (error) {
      announce(error instanceof TypeError
        ? "Could not reach the backup service. Check your connection and try again."
        : error.message, true);
    } finally {
      keyInput.value = "";
      setBusy(false);
    }
  });
})();