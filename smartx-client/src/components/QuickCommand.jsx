import { useState } from "react";
import { COMMAND_ACTIONS } from "../commandActions";

/**
 * Compact command controls: pick an actuator (when more than one can be targeted),
 * pick an action, then turn it on or off. Used inside insights and device cards so
 * an operator can respond to a problem where they see it.
 */
export default function QuickCommand({ targets, onCommand }) {
  const [targetId, setTargetId] = useState("");
  const [action, setAction] = useState(COMMAND_ACTIONS[0]);

  if (targets.length === 0) {
    return <p className="empty-note">No actuators registered yet.</p>;
  }

  // derives the selection, so a newly registered actuator never leaves it pointing at nothing
  const selected = targets.find((t) => t.deviceId === targetId) ?? targets[0];

  return (
    <div className="quick-command">
      {targets.length > 1 ? (
        <select value={selected.deviceId} onChange={(e) => setTargetId(e.target.value)}>
          {targets.map((t) => <option key={t.deviceId} value={t.deviceId}>{t.deviceId}</option>)}
        </select>
      ) : (
        <span className="quick-command__target">{selected.deviceId}</span>
      )}

      <select value={action} onChange={(e) => setAction(e.target.value)}>
        {COMMAND_ACTIONS.map((a) => <option key={a} value={a}>{a}</option>)}
      </select>

      <div className="device-card__buttons">
        <button type="button" onClick={() => onCommand(selected.deviceId, action, true)}>On</button>
        <button type="button" onClick={() => onCommand(selected.deviceId, action, false)}>Off</button>
      </div>
    </div>
  );
}