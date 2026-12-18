import { useEffect, useRef, useState } from "react";
import { apiRequest } from "../api/client";

// generates a simulated reading based on the sensor category
function simulateValueFor(category, commandedState) {
  switch (category) {
    case 1: // generates a random power consumption value
      return String(Math.floor(Math.random() * 2000));

    case 2: // returns the actuator's latest commanded state
      return String(commandedState);

    default: // generates a random environmental reading
      return (Math.random() * 100).toFixed(1);
  }
}

/**
 * simulates and sends telemetry readings for registered sensors every 2 seconds
 * keeps the latest readings available across dashboard sections
 * uses a ref to access updated actuator states without restarting the interval
 */
export function useTelemetryPolling(sensors, overrideStates = {}) {
  // stores the latest simulated readings for each sensor
  const [readings, setReadings] = useState({});

  // keeps a reference to the latest actuator override states
  const overridesRef = useRef(overrideStates);

  // updates the ref whenever the component renders
  useEffect(() => {
    overridesRef.current = overrideStates;
  });

  // starts sending simulated telemetry every 2 seconds
  useEffect(() => {
    const interval = setInterval(async () => {
      // generates and sends a reading for each registered sensor
      for (const sensor of sensors) {
        const simulatedValue = simulateValueFor(
          sensor.category,
          overridesRef.current[sensor.deviceId] ?? false
        );

        try {
          // sends the simulated reading to the backend
          const result = await apiRequest("/telemetry", {
            method: "POST",
            body: JSON.stringify({
              deviceId: sensor.deviceId,
              rawValue: simulatedValue,
            }),
          });

          // updates the sensor's latest reading after a successful request
          setReadings((prev) => ({
            ...prev,
            [sensor.deviceId]: {
              value: Number(simulatedValue),
              lastSeen: Date.now(),
              display: result.displayValue,
            },
          }));
        } catch {
          // keeps the previous timestamp if the request fails
        }
      }
    }, 2000);

    // stops the interval when the hook unmounts or sensors change
    return () => clearInterval(interval);
  }, [sensors]);

  // returns the latest simulated readings
  return readings;
}