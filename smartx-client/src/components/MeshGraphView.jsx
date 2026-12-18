const PAD = 12;

function pairKey(a, b) {
  return a < b ? `${a}|${b}` : `${b}|${a}`;
}

function shortLabel(node) {
  if (node.isGateway) return "GATEWAY";
  return node.id.startsWith("SEED-") ? node.id.slice(5) : node.id.slice(0, 8);
}

// links touching a down or cut-off node are drawn faint, the spanning tree stands out
function linkClass(link, statusById) {
  const bothUp = statusById.get(link.a) === "up" && statusById.get(link.b) === "up";
  if (!bothUp) return "mesh-link mesh-link--dim";
  return link.inMst ? "mesh-link mesh-link--mst" : "mesh-link";
}

/**
 * draws the mesh from the node coordinates the API supplies
 * the viewBox is computed from the nodes, so the graph fits however many devices exist
 * clicking a node selects it and highlights its route to the gateway along the spanning tree
 */
export default function MeshGraphView({ topology, selectedNodeId, onSelectNode }) {
  const { nodes, links, routes } = topology;

  const byId = new Map(nodes.map((n) => [n.id, n]));
  const statusById = new Map(nodes.map((n) => [n.id, n.status]));

  const minX = Math.min(...nodes.map((n) => n.x)) - PAD;
  const maxX = Math.max(...nodes.map((n) => n.x)) + PAD;
  const minY = Math.min(...nodes.map((n) => n.y)) - PAD;
  const maxY = Math.max(...nodes.map((n) => n.y)) + PAD;

  const route = routes.find((r) => r.nodeId === selectedNodeId);
  const routeSteps = route ? route.path.slice(1).map((id, i) => [route.path[i], id]) : [];

  return (
    <svg
      viewBox={`${minX} ${minY} ${maxX - minX} ${maxY - minY}`}
      className="mesh-graph"
      role="group"
      aria-label="Mesh network graph"
    >
      {links.map((l) => {
        const a = byId.get(l.a);
        const b = byId.get(l.b);
        return (
          <line key={pairKey(l.a, l.b)} x1={a.x} y1={a.y} x2={b.x} y2={b.y} className={linkClass(l, statusById)}>
            <title>{`${l.a} to ${l.b}: ${l.weight} nJ/bit`}</title>
          </line>
        );
      })}

      {routeSteps.map(([from, to]) => (
        <line
          key={`route-${pairKey(from, to)}`}
          x1={byId.get(from).x} y1={byId.get(from).y}
          x2={byId.get(to).x} y2={byId.get(to).y}
          className="mesh-link mesh-link--route"
        />
      ))}

      {nodes.map((n) => (
        <g
          key={n.id}
          className={`mesh-node mesh-node--${n.isGateway ? "gateway" : n.status}${n.id === selectedNodeId ? " mesh-node--selected" : ""}`}
          role="button"
          tabIndex={0}
          aria-label={`${n.id}, ${n.status}`}
          onClick={() => onSelectNode(n.id)}
          onKeyDown={(e) => {
            if (e.key === "Enter" || e.key === " ") {
              e.preventDefault();
              onSelectNode(n.id);
            }
          }}
        >
          <circle cx={n.x} cy={n.y} r={n.isGateway ? 3.6 : 2.6} />
          <text x={n.x} y={n.y + (n.isGateway ? 7.2 : 5.6)} textAnchor="middle">{shortLabel(n)}</text>
        </g>
      ))}
    </svg>
  );
}