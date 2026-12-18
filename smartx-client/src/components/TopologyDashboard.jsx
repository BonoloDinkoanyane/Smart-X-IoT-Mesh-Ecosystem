import { useState } from "react";
import { apiRequest } from "../api/client";
import MeshGraphView from "./MeshGraphView";
import ConnectivityPanel from "./ConnectivityPanel";

function Stat({ label, value }) {
  return (
    <div className="stat">
      <span className="stat__label">{label}</span>
      <span className="stat__value">{value}</span>
    </div>
  );
}

function RouteDetail({ node, route }) {
  if (node.isGateway) return <p className="empty-note">The gateway is the root: every route ends here.</p>;
  if (node.status === "down") return <p className="empty-note">This node is down, so it has no route.</p>;
  if (node.status === "cut-off") {
    return <p className="empty-note">This node is up but cut off: every path to the gateway runs through failed nodes.</p>;
  }
  if (!route) return null;

  return (
    <div>
      <p className="route-path">{route.path.join(" → ")}</p>
      <p className="activity-list__meta">
        {route.hops} {route.hops === 1 ? "hop" : "hops"}, {route.cost} nJ/bit
      </p>
      {route.rerouted && (
        <p className="activity-list__meta">
          Rerouted. Usual route: <span className="route-path">{route.previousPath.join(" → ")}</span> ({route.previousCost} nJ/bit)
        </p>
      )}
    </div>
  );
}

/**
 * The Network Topology and Mesh Routing page. The topology and the view settings (which
 * subnet, which node is selected) arrive as props from App, so nothing resets when the user
 * switches pillars. Failing a node makes the API recompute every route, and the changes
 * show up here within a couple of seconds.
 */
// Controlled view state: React (n.d.) State: A Component's Memory. Available at:
// https://react.dev/learn/state-a-components-memory [Accessed: 12 November 2026].
export default function TopologyDashboard({ topology, error, refresh, view, onViewChange }) {
  const [message, setMessage] = useState(null);

  if (!topology) {
    return <p className="empty-note">{error ? `Backend unreachable: ${error}` : "Loading the mesh..."}</p>;
  }

  const { subnet, selectedNodeId } = view;
  const nodes = topology.nodes;
  const selected = nodes.find((n) => n.id === selectedNodeId) ?? null;
  const route = topology.routes.find((r) => r.nodeId === selectedNodeId) ?? null;
  const rerouted = topology.routes.filter((r) => r.rerouted);
  const subnets = [...new Set(nodes.filter((n) => !n.isGateway).map((n) => n.subnet))].sort();

  async function setFailed(id, failed) {
    try {
      await apiRequest(`/topology/nodes/${encodeURIComponent(id)}/${failed ? "fail" : "restore"}`, { method: "POST" });
      setMessage(null);
      refresh();
    } catch (err) {
      setMessage(err.message);
    }
  }

  return (
    <div className="topology">
      <div className="topology-stats">
        <Stat label="Connected" value={`${topology.reachable} of ${nodes.length - 1}`} />
        <Stat label="Down" value={topology.down} />
        <Stat label="Cut off" value={topology.cutOff} />
        <Stat label="Spanning tree cost" value={`${topology.mstCost} nJ/bit`} />
        <Stat label="Cost with all nodes up" value={`${topology.baselineCost} nJ/bit`} />
        <Stat label="Prim and Kruskal" value={topology.mstAlgorithmsAgree ? "agree" : "DISAGREE"} />
      </div>

      {error && <p className="form-error">Backend unreachable: {error}</p>}

      <section className="card mesh-card">
        <MeshGraphView
          topology={topology}
          selectedNodeId={selectedNodeId}
          onSelectNode={(id) => onViewChange({ ...view, selectedNodeId: id })}
        />

        <div className="legend">
          <span className="legend__item"><span className="legend__swatch legend__swatch--up" /> up</span>
          <span className="legend__item"><span className="legend__swatch legend__swatch--down" /> down</span>
          <span className="legend__item"><span className="legend__swatch legend__swatch--cut-off" /> cut off</span>
          <span className="legend__item"><span className="legend__swatch legend__swatch--gateway" /> gateway</span>
          <span className="legend__item"><span className="legend__line legend__line--mst" /> routing tree (Prim)</span>
          <span className="legend__item"><span className="legend__line legend__line--route" /> selected route</span>
        </div>
      </section>

      <div className="topology-columns">
        <section className="card">
          <h2 className="activity-panel__title">Selected node</h2>
          {!selected ? (
            <p className="empty-note">Click a node in the graph to see its route to the gateway.</p>
          ) : (
            <>
              <p className="topology-detail__id">{selected.id}</p>
              <p className="activity-list__meta">
                {selected.isGateway ? "Gateway" : `${selected.subnet}, ${selected.status}`}
              </p>

              <RouteDetail node={selected} route={route} />

              {!selected.isGateway && (
                <div className="device-card__buttons">
                  <button type="button" onClick={() => setFailed(selected.id, true)}>Fail node</button>
                  <button type="button" onClick={() => setFailed(selected.id, false)}>Restore node</button>
                </div>
              )}

              {message && <p className="form-error">{message}</p>}
            </>
          )}
        </section>

        <section className="card">
          <h2 className="activity-panel__title">Rerouted around failures</h2>
          {rerouted.length === 0 ? (
            <p className="empty-note">Every node is using its usual route.</p>
          ) : (
            <ul className="activity-list">
              {rerouted.map((r) => (
                <li key={r.nodeId}>
                  <span>{r.nodeId}</span>
                  <span className="activity-list__meta">now {r.path.join(" → ")} ({r.cost} nJ/bit)</span>
                  <span className="activity-list__meta">was {r.previousPath.join(" → ")} ({r.previousCost} nJ/bit)</span>
                </li>
              ))}
            </ul>
          )}
        </section>
      </div>

      <ConnectivityPanel
        subnet={subnet}
        subnets={subnets}
        onSubnetChange={(s) => onViewChange({ ...view, subnet: s })}
      />
    </div>
  );
}