import { useState } from "react";
import { apiRequest } from "../api/client";
import { CATEGORY_OPTIONS, LOCATION_OPTIONS, EMPTY_REGISTRATION_DRAFT } from "../registrationOptions";

/**
 * the field values live in App, passed in as draft and
 * onDraftChange, so a half-filled form survives moving to another pillar and back
 * Only the error message is local,
 */
export default function SensorRegistrationForm({ draft, onDraftChange, onRegistered }) {
  const [error, setError] = useState(null);

  function setField(field, value) {
    onDraftChange({ ...draft, [field]: value });
  }

  async function handleSubmit(event) {
    event.preventDefault();
    setError(null);

    try {
      const profile = await apiRequest("/sensors", {
        method: "POST",
        body: JSON.stringify({ ...draft, attachmentPaths: [] }),
      });
      onRegistered(profile);
      onDraftChange(EMPTY_REGISTRATION_DRAFT);
    } catch (err) {
      setError(err.message);
    }
  }

  return (
    <form onSubmit={handleSubmit} className="registration-form card">
      <label className="field">
        <span>Device ID (MAC / unique ID)</span>
        <input value={draft.deviceId} onChange={(e) => setField("deviceId", e.target.value)} required />
      </label>

      <label className="field">
        <span>Deployment location</span>
        <select value={draft.location} onChange={(e) => setField("location", e.target.value)}>
          {LOCATION_OPTIONS.map((loc) => (
            <option key={loc} value={loc}>{loc}</option>
          ))}
        </select>
      </label>

      <label className="field">
        <span>Sensor category</span>
        <select value={draft.category} onChange={(e) => setField("category", Number(e.target.value))}>
          {CATEGORY_OPTIONS.map((opt) => (
            <option key={opt.value} value={opt.value}>{opt.label}</option>
          ))}
        </select>
      </label>

      <button type="submit">Register sensor</button>
      {error && <p className="form-error">{error}</p>}
    </form>
  );
}

// React (n.d.) State: A Component's Memory.
// Available at: https://react.dev/learn/state-a-components-memory 
// [Accessed: 11 November 2026]