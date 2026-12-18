import { useEffect, useState } from "react";
import { apiRequest } from "../api/client";

/**
 * which devices can reach the gateway (nearest first,
 * with their hop counts), which are down, and which are up but cut off
 * the subnet filter lives in App so it is kept when the user leaves and returns
 */
export default function ConnectivityPanel({ subnet, subnets, onSubnetChange }) {
  const [report, setReport] = useState(null);
  const [error, setError] = useState(null);

  useEffect(() => {
    let cancelled = false;

    async function load() {
      try {
        const query = subnet === "all" ? "" : `?subnet=${encodeURIComponent(subnet)}`;
        const data = await apiRequest(`/topology/reachable${query}`);
        if (!cancelled) {
          setReport(data);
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
  }, [subnet]);

  return (
    <section className="card">
      <div className="history-panel__header">
        <h2 className="activity-panel__title">Connectivity from the gateway</h2>
        <select value={subnet} onChange={(e) => onSubnetChange(e.target.value)}>
          <option value="all">All subnets</option>
          {subnets.map((s) => <option key={s} value={s}>{s}</option>)}
        </select>
      </div>

      {error && <p className="form-error">{error}</p>}

      {report && (
        <div className="connectivity">
          <div>
            <h3>Connected ({report.connected.length})</h3>
            <ul>
              {report.connected.map((n) => (
                <li key={n.id}>{n.id} <span className="activity-list__meta">{n.hops} {n.hops === 1 ? "hop" : "hops"}</span></li>
              ))}
            </ul>
          </div>
          <div>
            <h3>Down ({report.down.length})</h3>
            <ul>{report.down.map((id) => <li key={id}>{id}</li>)}</ul>
          </div>
          <div>
            <h3>Cut off ({report.cutOff.length})</h3>
            <ul>{report.cutOff.map((id) => <li key={id}>{id}</li>)}</ul>
          </div>
        </div>
      )}
    </section>
  );
}