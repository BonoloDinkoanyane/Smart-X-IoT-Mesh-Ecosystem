import { useEffect, useMemo, useState } from "react";
import "./App.css";
import { apiRequest } from "./api/client";
import { EMPTY_REGISTRATION_DRAFT } from "./registrationOptions";
import { rangeEndingNow } from "./timeRange";
import LandingMenu from "./components/LandingMenu";
import SensorRegistrationForm from "./components/SensorRegistrationForm";
import TelemetryWidget from "./components/TelemetryWidget";
import CommandStreamDashboard from "./components/CommandStreamDashboard";
import TopologyDashboard from "./components/TopologyDashboard";
import { useDeviceStream } from "./hooks/useDeviceStream";
import { useTelemetryPolling } from "./hooks/useTelemetryPolling";
import { useTopology } from "./hooks/useTopology";

export default function App() {
  const [screen, setScreen] = useState("landing");
  const [sensors, setSensors] = useState([]);

  // all shared UI state lives here, so they survive moving between pillars
  const [registrationDraft, setRegistrationDraft] = useState(EMPTY_REGISTRATION_DRAFT);
  const [filters, setFilters] = useState({ search: "", category: "all", alertsOnly: false });
  const [selectedDeviceId, setSelectedDeviceId] = useState(null);
  const [explorer, setExplorer] = useState(() => ({ deviceId: "", ...rangeEndingNow(60), result: null }));
  const [topologyView, setTopologyView] = useState({ subnet: "all", selectedNodeId: null });

  const stream = useDeviceStream();
  const topology = useTopology();
  const overrideStates = useMemo(
    () => Object.fromEntries(stream.devices.map((d) => [d.deviceId, d.overrideState])),
    [stream.devices]
  );
  const readings = useTelemetryPolling(sensors, overrideStates);

  // rebuilds the sensor list from the backend upon load
  useEffect(() => {
    apiRequest("/sensors").then(setSensors).catch(() => {});
  }, []);

  if (screen === "ingestion") {
    return (
      <div className="ingestion-dashboard">
        <button className="back-button" onClick={() => setScreen("landing")}>&larr; Back to menu</button>
        <SensorRegistrationForm
          draft={registrationDraft}
          onDraftChange={setRegistrationDraft}
          onRegistered={(p) => setSensors((prev) => [...prev, p])}
        />
        <TelemetryWidget sensors={sensors} readings={readings} />
      </div>
    );
  }

  if (screen === "commands") {
    return (
      <div>
        <button className="back-button" onClick={() => setScreen("landing")}>&larr; Back to menu</button>
        <CommandStreamDashboard
          {...stream}
          filters={filters}
          onFiltersChange={setFilters}
          selectedDeviceId={selectedDeviceId}
          onSelectDevice={setSelectedDeviceId}
          explorer={explorer}
          onExplorerChange={setExplorer}
        />
      </div>
    );
  }

  if (screen === "topology") {
    return (
      <div>
        <button className="back-button" onClick={() => setScreen("landing")}>&larr; Back to menu</button>
        <TopologyDashboard {...topology} view={topologyView} onViewChange={setTopologyView} />
      </div>
    );
  }

  return (
    <LandingMenu
      onSelectIngestion={() => setScreen("ingestion")}
      onSelectCommands={() => setScreen("commands")}
      onSelectTopology={() => setScreen("topology")}
      sensors={sensors}
      readings={readings}
    />
  );
}