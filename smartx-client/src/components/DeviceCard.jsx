import { useState } from "react";
import { COMMAND_ACTIONS } from "../commandActions";
import QuickCommand from "./QuickCommand";

// determine the device status using its latest reading and connection state
function statusOf(device) {
  if (!device.lastSeen) return { key: "disconnected", text: "waiting for first reading" };
  if (!device.isOnline) return { key: "disconnected", text: "disconnected" };
  return device.hasActiveAlert ? { key: "danger", text: "critical" } : { key: "normal", text: "normal" };
}

/**
 * displays a device's live status and available controls.
 * actuators can be controlled directly, while sensors can trigger
 * commands on other actuators through the quick command component.
 */
export default function DeviceCard({ device, categoryLabel, actuators = [], onCommand, onSelectHistory }) {
    
  const [action, setAction] = useState(COMMAND_ACTIONS[0]);
  const status = statusOf(device);
  const isActuator = device.category === 2;

  return (
    <div className={`telemetry-tile telemetry-tile--${status.key}`}>
      <div className="device-card__top">
        <span className="telemetry-tile__id">{device.deviceId}</span>
        <span className="device-card__category">{categoryLabel}</span>
      </div>

      <span className="telemetry-tile__value">{device.lastDisplayValue ?? "No data yet"}</span>
      <span className="telemetry-tile__status">{status.text}</span>

      <button type="button" className="link-button" onClick={() => onSelectHistory(device.deviceId)}>
        View history
      </button>

      {isActuator ? (
        <div className="device-card__controls">
          <span className="device-card__commanded">Commanded: {device.overrideState ? "ON" : "OFF"}</span>
          <select value={action} onChange={(e) => setAction(e.target.value)}>
            {COMMAND_ACTIONS.map((a) => <option key={a} value={a}>{a}</option>)}
          </select>
          <div className="device-card__buttons">
            <button type="button" onClick={() => onCommand(device.deviceId, action, true)}>
              On
            </button>
            <button type="button" onClick={() => onCommand(device.deviceId, action, false)}>
              Off
            </button>
          </div>
        </div>
      ) : (
        <details className="device-card__respond">
          <summary>Respond with an actuator</summary>
          <QuickCommand targets={actuators} onCommand={onCommand} />
        </details>
      )}
    </div>
  );
}