export default function LandingMenu({ onSelectIngestion, onSelectCommands, onSelectTopology, sensors, readings }) {    return (
   
   <div className="landing-menu">
      <button className="pillar pillar--active" onClick={onSelectIngestion}>
        <span>Sensor Data Ingestion and Telemetry</span>
      </button>

      <button className="pillar pillar--active" onClick={onSelectCommands}>
        <span>Real-Time Command Stream and History</span>
      </button>

      <button className="pillar pillar--active" onClick={onSelectTopology}>
        <span>Network Topology and Mesh Routing</span>
    </button>
    </div>
  );
}