import { useEffect, useState } from "react";
import { apiRequest } from "../api/client";
import { rangeEndingNow } from "../timeRange";
import Timeline from "./Timeline";

const QUICK_RANGES = [
  { label: "15 min", minutes: 15 },
  { label: "1 hour", minutes: 60 },
  { label: "6 hours", minutes: 360 },
  { label: "24 hours", minutes: 1440 },
];

/**
 * asks the API for a device's readings between two times
 * the server answers from a self-balancing tree and reports how many readings it had to look at
 * the device, the times and the last result live in the app, so they survive switching pillars
 */
export default function HistoryExplorer({ state, onChange }) {
  const [devices, setDevices] = useState([]);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState(null);

  // which devices have history and how big each tree is, refreshed after every query
  useEffect(() => {
    let cancelled = false;
    apiRequest("/history")
      .then((data) => { if (!cancelled) setDevices(data); })
      .catch(() => {});
    return () => { cancelled = true; };
  }, [state.result]);

  async function runQuery() {
    if (!state.deviceId) {
      setError("Choose a device first.");
      return;
    }

    // the inputs hold local time, the API stores and compares utc
    const from = new Date(state.from);
    const to = new Date(state.to);

    if (Number.isNaN(from.getTime()) || Number.isNaN(to.getTime())) {
      setError("Enter both a start and an end time.");
      return;
    }
    if (from > to) {
      setError("The start time must not be after the end time.");
      return;
    }

    setBusy(true);
    setError(null);

    try {
      const query = `from=${encodeURIComponent(from.toISOString())}&to=${encodeURIComponent(to.toISOString())}&limit=200`;
      const result = await apiRequest(`/history/${encodeURIComponent(state.deviceId)}?${query}`);
      onChange({ ...state, result });
    } catch (err) {
      setError(err.message);
    } finally {
      setBusy(false);
    }
  }

  const r = state.result;
  const stats = devices.find((d) => d.deviceId === state.deviceId);

  return (
    <section className="card history-explorer">
      <h2 className="activity-panel__title">Device History</h2>

      <div className="history-explorer__form">
        <label className="field">
          <span>Device</span>
          <select value={state.deviceId} onChange={(e) => onChange({ ...state, deviceId: e.target.value })}>
            <option value="">Select a device</option>
            {devices.map((d) => (
              <option key={d.deviceId} value={d.deviceId}>
                {d.deviceId} ({d.readings.toLocaleString()} readings)
              </option>
            ))}
          </select>
        </label>

        <label className="field">
          <span>From</span>
          <input type="datetime-local" value={state.from} onChange={(e) => onChange({ ...state, from: e.target.value })} />
        </label>

        <label className="field">
          <span>To</span>
          <input type="datetime-local" value={state.to} onChange={(e) => onChange({ ...state, to: e.target.value })} />
        </label>

        <button type="button" onClick={runQuery} disabled={busy}>
          {busy ? "Searching..." : "Run query"}
        </button>
      </div>

      <div className="quick-ranges">
        <span className="empty-note">Last:</span>
        {QUICK_RANGES.map((q) => (
          <button key={q.label} type="button" onClick={() => onChange({ ...state, ...rangeEndingNow(q.minutes) })}>
            {q.label}
          </button>
        ))}
      </div>

      {stats && (
        <p className="query-proof">
          This device's history is held in a tree {stats.height} levels deep for {stats.readings.toLocaleString()} readings
          (the most an AVL tree of that size can reach is {stats.maxHeightBound}).
        </p>
      )}

      {error && <p className="form-error">{error}</p>}

      {r && (
        <>
          <dl className="history-stats">
            <div><dt>Readings in range</dt><dd>{r.matched.toLocaleString()}</dd></div>
            <div><dt>Min / max</dt><dd>{r.min ?? "none"} / {r.max ?? "none"}</dd></div>
            <div><dt>Average</dt><dd>{r.average ?? "none"}</dd></div>
          </dl>

          <p className="query-proof">
            {r.deviceId}: answered by examining {r.nodesVisited.toLocaleString()} of {r.totalReadings.toLocaleString()} stored
            readings in {r.elapsedMicroseconds} microseconds.
          </p>

          <Timeline entries={r.entries} />

          {r.matched > r.entries.length && (
            <p className="empty-note">Showing the first {r.entries.length} of {r.matched.toLocaleString()} readings.</p>
          )}

          {r.entries.length > 0 && (
            <table className="history-table">
              <thead>
                <tr><th>Time</th><th>Reading</th></tr>
              </thead>
              <tbody>
                {r.entries.slice(0, 8).map((e) => (
                  <tr key={e.timestamp}>
                    <td>{new Date(e.timestamp).toLocaleString()}</td>
                    <td>{e.display}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}
        </>
      )}
    </section>
  );
}