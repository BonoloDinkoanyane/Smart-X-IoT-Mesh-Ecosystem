import QuickCommand from "./QuickCommand";

const TYPE_LABELS = {
  critical: "Critical",
  disconnected: "Disconnected",
  "approaching-limit": "Rising",
  unstable: "Unstable",
};

/**
 * The two proactive panels. "Suggested actions" are learned from the user's own
 * history and apply in one click. "Automated insights" are devices the system has
 * flagged on its own. Each one can be inspected, or answered directly with a command
 * through the collapsible Respond control.
 */
export default function InsightsPanel({ insights, devices, onApply, onFocusDevice, onCommand }) {
  const suggestions = insights.filter((i) => i.type === "suggested-action");
  const findings = insights.filter((i) => i.type !== "suggested-action");
  const actuators = devices.filter((d) => d.category === 2);

  return (
    <div className="insights-panels">
      <section className="card insights-panel">
        <h2 className="activity-panel__title">Suggested actions</h2>
        {suggestions.length === 0 ? (
          <p className="empty-note">
            Nothing to suggest yet. Suggestions appear once the system has seen you respond to the same alert more than once.
          </p>
        ) : (
          <ul className="activity-list">
            {suggestions.map((s) => (
              <li key={`${s.deviceId}-${s.title}`} className="insight insight--suggestion">
                <span>{s.title}</span>
                <span className="activity-list__meta">{s.detail}</span>
                <button type="button" onClick={() => onApply(s.suggestedAction)}>Apply</button>
              </li>
            ))}
          </ul>
        )}
      </section>

      <section className="card insights-panel">
        <h2 className="activity-panel__title">Automated insights</h2>
        {findings.length === 0 ? (
          <p className="empty-note">All devices look healthy.</p>
        ) : (
          <ul className="activity-list">
            {findings.map((f) => {
              const device = devices.find((d) => d.deviceId === f.deviceId);
              const isActuator = device?.category === 2;

              return (
                <li key={`${f.deviceId}-${f.type}`} className={`insight insight--${f.type}`}>
                  <span className="insight__head">
                    <span className="insight__badge">{TYPE_LABELS[f.type]}</span>
                    {f.title}
                  </span>
                  <span className="activity-list__meta">{f.detail}</span>
                  <button type="button" onClick={() => onFocusDevice(f.deviceId)}>Show device</button>

                  <details className="insight__respond">
                    <summary>{isActuator ? "Control this device" : "Respond with an actuator"}</summary>
                    <QuickCommand targets={isActuator ? [device] : actuators} onCommand={onCommand} />
                  </details>
                </li>
              );
            })}
          </ul>
        )}
      </section>
    </div>
  );
}