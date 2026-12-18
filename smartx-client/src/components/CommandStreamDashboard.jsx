import { useEffect, useMemo, useRef, useState } from "react";
import { apiRequest } from "../api/client";
import DeviceCard from "./DeviceCard";
import ActivityPanel from "./ActivityPanel";
import InsightsPanel from "./InsightsPanel";
import DeviceHistoryPanel from "./DeviceHistoryPanel";
import HistoryExplorer from "./HistoryExplorer";

const CATEGORY_LABELS = ["Environmental", "Power consumption", "Actuator"];

/**
 * real-time command stream page displays live device states, alerts, and command history
 * provides filters for finding devices and controls for sending or undoing commands
 * receives updated backend data from the parent component
 */
export default function CommandStreamDashboard({
  devices, alerts, history, insights, error, refresh, filters, onFiltersChange, 
  selectedDeviceId, onSelectDevice, explorer, onExplorerChange,
}) {
  const { search, category, alertsOnly } = filters;
  const [message, setMessage] = useState(null);

  // devices refresh every second, so the search logger reads them through a ref
  const devicesRef = useRef(devices);
  useEffect(() => {
    devicesRef.current = devices;
  });

  const logTimer = useRef(null);
  const lastLogged = useRef("");
  useEffect(() => () => clearTimeout(logTimer.current), []);

  // the search is logged once the user stops typing, from this handler 
  // and not from an effect on search, so coming back to
  // this page with a saved filter does not log the same search a second time
  function changeSearch(value) {
    onFiltersChange({ ...filters, search: value });

    clearTimeout(logTimer.current);
    const term = value.trim().toLowerCase();

    if (term.length < 2) {
      lastLogged.current = "";
      return;
    }

    if (term === lastLogged.current) return;
    
    if (!devicesRef.current.some((d) => d.deviceId.toLowerCase().includes(term))) return;

    logTimer.current = setTimeout(() => {
      lastLogged.current = term;
      apiRequest("/activity/search", { method: "POST", body: JSON.stringify({ term }) }).catch(() => {});
    }, 800);
  }

  const visibleDevices = useMemo(() => {
    const term = search.trim().toLowerCase();
    return devices.filter(
      (d) =>
        (category === "all" || d.category === Number(category)) &&
        (!alertsOnly || d.hasActiveAlert) &&
        (term === "" || d.deviceId.toLowerCase().includes(term))
    );
  }, [devices, search, category, alertsOnly]);

  const actuators = useMemo(() => devices.filter((d) => d.category === 2), [devices]);

  async function sendCommand(deviceId, action, targetState) {
    try {
      await apiRequest("/commands", { method: "POST", body: JSON.stringify({ deviceId, action, targetState }) });
      setMessage(null);
      refresh();
    } catch (err) {
      setMessage(err.message);
    }
  }

  async function undoLast() {
    try {
      await apiRequest("/commands/undo", { method: "POST" });
      setMessage(null);
      refresh();
    } catch (err) {
      setMessage(err.message);
    }
  }

  function applySuggestion(action) {
    if (action.kind === "search") {
      changeSearch(action.target);
      return;
    }
    sendCommand(action.target, action.action, action.targetState);
  }

  function focusDevice(deviceId) {
    changeSearch(deviceId);
    onSelectDevice(deviceId);
  }

  return (
    <div className="command-stream">
      <InsightsPanel
        insights={insights}
        devices={devices}
        onApply={applySuggestion}
        onFocusDevice={focusDevice}
        onCommand={sendCommand}
      />

      <div className="command-stream__filters card">
        <label className="field">
          <span>Search device ID</span>
          <input value={search} onChange={(e) => changeSearch(e.target.value)} placeholder="e.g. ENV" />
        </label>

        <label className="field">
          <span>Category</span>
          <select value={category} onChange={(e) => onFiltersChange({ ...filters, category: e.target.value })}>
            <option value="all">All categories</option>
            {CATEGORY_LABELS.map((label, i) => <option key={label} value={i}>{label}</option>)}
          </select>
        </label>

        <label className="checkbox-field">
          <input
            type="checkbox"
            checked={alertsOnly}
            onChange={(e) => onFiltersChange({ ...filters, alertsOnly: e.target.checked })}
          />
          <span>Active alerts only</span>
        </label>
      </div>

      {error && <p className="form-error">Backend unreachable: {error}</p>}
      {message && <p className="form-error">{message}</p>}

      <div className="telemetry-widget">
        {visibleDevices.length === 0 ? (
          <p className="empty-note">No devices match.</p>
        ) : (
          visibleDevices.map((d) => (
            <DeviceCard
              key={d.deviceId}
              device={d}
              categoryLabel={CATEGORY_LABELS[d.category]}
              actuators={actuators}
              onCommand={sendCommand}
              onSelectHistory={onSelectDevice}
            />
          ))
        )}
      </div>

      <DeviceHistoryPanel devices={devices} selectedDeviceId={selectedDeviceId} onSelect={onSelectDevice} />

      <HistoryExplorer state={explorer} onChange={onExplorerChange} />

      <ActivityPanel alerts={alerts} history={history} onUndo={undoLast} />
    </div>
  );
}