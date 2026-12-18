import { useCallback, useEffect, useState } from "react";
import { apiRequest } from "../api/client";

/**
 * fetches live device states, processed alerts, and command history every second
 * and it keeps the data updated across different dashboard sections
 * also handles errors and allows manual refreshing
 */
// Interval-driven effect pattern: React (n.d.) useEffect. Available at:
// https://react.dev/reference/react/useEffect 
// [Accessed: 16 October 2026]
export function useDeviceStream() {
  // stores the latest devices, alerts, and command history
  const [stream, setStream] = useState({ devices: [], alerts: [], history: [], insights: [] });

  // stores any errors that occur while fetching data
  const [error, setError] = useState(null);

  // fetches the latest data from all three endpoints
  const refresh = useCallback(async () => {
    try {
      // requests all three datasets at the same time
      const [devices, alerts, history, insights] = await Promise.all([
        apiRequest("/devices"),
        apiRequest("/alerts"),
        apiRequest("/commands/history"),
        apiRequest("/insights"),
      ]);

      // updates the dashboard data and clears previous errors
      setStream({ devices, alerts, history, insights });
      setError(null);
    } catch (err) {
      // stores the error message if a request fails
      setError(err.message);
    }
  }, []);

  // starts polling when the hook mounts and stops when it unmounts
  useEffect(() => {
    // fetches data immediately instead of waiting for the first interval
    refresh();

    // automatically refreshes the data every second
    const interval = setInterval(refresh, 1000);

    // clears the interval to prevent unnecessary background requests
    return () => clearInterval(interval);
  }, [refresh]);

  // exposes the latest data, error state, and manual refresh function
  return { ...stream, error, refresh };
}