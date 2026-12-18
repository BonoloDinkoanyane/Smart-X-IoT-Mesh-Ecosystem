import { useEffect, useState } from "react";
import { apiRequest } from "../api/client";

const THRESHOLDS = { warning: 60, danger: 80 }; // simulated 0-100 scale

/**
 * Generates a simulated reading matching what the backend factory expects for
 * that category: a float for Environmental, a whole number for PowerConsumption,
 * "true"/"false" for Actuator. Sending the wrong shape throws a FormatException
 * server-side in TelemetryPacketFactory.
 */
function simulateValueFor(category) {
  switch (category) {
    case 1: // PowerConsumption
      return String(Math.floor(Math.random() * 2000));
    case 2: // Actuator
      return Math.random() > 0.5 ? "true" : "false";
    default: // Environmental
      return (Math.random() * 100).toFixed(1);
  }
}

/**
 * A live, colour-coded reading per sensor that shifts colour as it nears a
 * danger threshold, and greys out if no reading has arrived recently. Since
 * there's no physical device pushing data, this simulates one reading per
 * sensor every 2 seconds and posts it through the real /telemetry endpoint.
 */
// Interval-driven effect pattern: React (n.d.) useEffect. Available at:
// https://react.dev/reference/react/useEffect (Accessed: 14 September 2026).
export default function TelemetryWidget({ sensors }) {
  const [readings, setReadings] = useState({});

  useEffect(() => {
    const interval = setInterval(async () => {
      for (const sensor of sensors) {
        const simulatedValue = simulateValueFor(sensor.category);

        try {
          const result = await apiRequest("/telemetry", {
            method: "POST",
            body: JSON.stringify({ deviceId: sensor.deviceId, rawValue: simulatedValue }),
          });

          setReadings((prev) => ({
            ...prev,
            [sensor.deviceId]: { value: Number(simulatedValue), lastSeen: Date.now(), display: result.displayValue },
          }));
        } catch {
          // request failed (e.g. stale sensor after a backend restart), leave
          // lastSeen stale so statusFor below greys the tile out
        }
      }
    }, 2000);

    return () => clearInterval(interval);
  }, [sensors]);

  function statusFor(deviceId) {
    const reading = readings[deviceId];
    if (!reading || Date.now() - reading.lastSeen > 6000) return "disconnected";
    if (Number.isNaN(reading.value)) return "normal"; // boolean actuator readings, no threshold applies
    if (reading.value >= THRESHOLDS.danger) return "danger";
    if (reading.value >= THRESHOLDS.warning) return "warning";
    return "normal";
  }

  return (
    <div className="telemetry-widget">
      {sensors.map((sensor) => {
        const status = statusFor(sensor.deviceId);
        return (
          <div key={sensor.deviceId} className={`telemetry-tile telemetry-tile--${status}`}>
            <span className="telemetry-tile__id">{sensor.deviceId}</span>
            <span className="telemetry-tile__value">{readings[sensor.deviceId]?.display ?? "No data yet"}</span>
            <span className="telemetry-tile__status">{status}</span>
          </div>
        );
      })}
    </div>
  );
}