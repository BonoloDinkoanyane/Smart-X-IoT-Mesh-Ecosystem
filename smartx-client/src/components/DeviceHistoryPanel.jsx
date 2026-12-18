import { useEffect, useState } from "react";
import { apiRequest } from "../api/client";
import Timeline from "./Timeline";

const POINTS = 60;
const TABLE_ROWS = 15;

/**
 * a timeline graph and a chronological table of the selectes device's history
 * The data comes from the per-device history endpoint, which serves
 * it from SortedTelemetryLog, so it already arrives in timestamp order
 */
export default function DeviceHistoryPanel({ devices, selectedDeviceId, onSelect }) {
  // remembers which device the data belongs to
  const [loaded, setLoaded] = useState({ deviceId: null, entries: [] });
  const [error, setError] = useState(null);

  useEffect(() => {
    if (!selectedDeviceId) return;

    let cancelled = false;

    async function load() {
      try {
        const data = await apiRequest(`/devices/${selectedDeviceId}/history?count=${POINTS}`);
        
        if (!cancelled) {
          setLoaded({ deviceId: selectedDeviceId, entries: data });
          setError(null);
        }
      } catch (err) {
        if (!cancelled) setError(err.message);
      }
    }

    load();
    const interval = setInterval(load, 2000);

    return () => {
      cancelled = true;
      clearInterval(interval);
    };
  }, [selectedDeviceId]);

  const entries = loaded.deviceId === selectedDeviceId ? loaded.entries : [];

  return (
    <section className="card history-panel">
      <div className="history-panel__header">
        <h2 className="activity-panel__title">Device history</h2>
        <select value={selectedDeviceId ?? ""} onChange={(e) => onSelect(e.target.value || null)}>
          <option value="">Select a device</option>
          {devices.map((d) => (
            <option key={d.deviceId} value={d.deviceId}>{d.deviceId}</option>
          ))}
        </select>
      </div>

      {error && <p className="form-error">{error}</p>}

      {!selectedDeviceId ? (
        <p className="empty-note">
            Select a device, or press View history on a card, to see its readings over time.
        </p>
      ) : entries.length === 0 ? (
        <p className="empty-note">No readings recorded for this device yet.</p>
      ) : (
        <>
          <Timeline entries={entries} />
          <table className="history-table">
            <thead>
              <tr><th>Time</th><th>Reading</th></tr>
            </thead>
            <tbody>
              {entries.slice(-TABLE_ROWS).map((e) => (
                <tr key={e.timestamp}>
                  <td>{new Date(e.timestamp).toLocaleTimeString()}</td>
                  <td>{e.display}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </>
      )}
    </section>
  );
}