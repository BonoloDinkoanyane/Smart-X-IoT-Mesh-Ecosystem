import { useCallback, useEffect, useState } from "react";
import { apiRequest } from "../api/client";

/**
 * polls the mesh every two seconds
 * it lives in the app, so the picture and the selection survive moving between pillars
 * a failed poll keeps the last good topology on screen and only records the error
 */
export function useTopology() {
  const [state, setState] = useState({ topology: null, error: null });

  const refresh = useCallback(async () => {
    try {
      const topology = await apiRequest("/topology");
      setState({ topology, error: null });
    } catch (err) {
      setState((prev) => ({ ...prev, error: err.message }));
    }
  }, []);

  useEffect(() => {
    refresh();
    const interval = setInterval(refresh, 2000);
    return () => clearInterval(interval);
  }, [refresh]);

  return { ...state, refresh };
}