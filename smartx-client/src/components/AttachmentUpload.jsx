import { useState } from "react";
import { apiRequest } from "../api/client";

/**
 * Attaches a a file to an already registered sensor
 * Uses FormData, not JSON, because the API endpoint binds
 * this to an IFormFile, which requires a multipart/form-data request body
 */
export default function AttachmentUpload({ deviceId }) {
  const [status, setStatus] = useState(null);

  async function handleFileChange(event) {
    const file = event.target.files[0];
    if (!file) return;

    const formData = new FormData();
    formData.append("file", file);

    try {
      await apiRequest(`/sensors/${deviceId}/attachments`, { method: "POST", body: formData });
      setStatus(`Attached ${file.name}`);
    } catch (err) {
      setStatus(`Upload failed: ${err.message}`);
    }
  }

  return (
    <div className="attachment-upload card">
      <label className="field">
        <span>Attach config file, photo, or log</span>
        <input type="file" onChange={handleFileChange} />
      </label>
      {status && <p>{status}</p>}
    </div>
  );
}