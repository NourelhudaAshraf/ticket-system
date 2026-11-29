import {
  HubConnectionBuilder,
  HubConnectionState,
  LogLevel,
} from "@microsoft/signalr";
import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import { useAuth } from "../auth/useAuth.js";
import { RealtimeContext } from "./useRealtime.js";

// Server → browser events this app listens for (contracts/realtime-hub.md).
const EVENTS = ["notificationCreated", "unreadCountChanged", "ticketChanged"];

// How long to wait before trying again when the very first connection fails (e.g. API restarting).
const START_RETRY_MS = 5000;

// Holds the one live connection to /hubs/notifications for the signed-in user (like a single
// socket.io client shared by the whole app). It opens after sign-in and closes on sign-out.
// The sign-in cookie goes along automatically because the hub is on the same origin (Vite proxy).
export function RealtimeProvider({ children }) {
  const { user } = useAuth();
  const userId = user?.id;

  const connectionRef = useRef(null);
  const handlersRef = useRef(new Map()); // event name → Set of handler functions
  const joinedRef = useRef(new Set()); // ticket ids the open pages want updates for
  const [reconnectedAt, setReconnectedAt] = useState(0);

  useEffect(() => {
    if (!userId) return undefined;

    let stopped = false;
    let retryTimer = null;
    let failedOnce = false;

    const connection = new HubConnectionBuilder()
      .withUrl("/hubs/notifications")
      .withAutomaticReconnect() // retries after 0, 2, 10, 30 seconds when an open connection drops
      .configureLogging(LogLevel.Warning)
      .build();
    connectionRef.current = connection;

    // Pass each server event on to whoever subscribed to it.
    EVENTS.forEach((event) =>
      connection.on(event, (payload) =>
        handlersRef.current.get(event)?.forEach((handler) => handler(payload)),
      ),
    );

    // After any (re)connect the server has forgotten our ticket groups, so join them again.
    const rejoinTickets = () =>
      Promise.all(
        [...joinedRef.current].map((id) =>
          connection.invoke("JoinTicket", id).catch(() => false),
        ),
      );

    connection.onreconnected(() => {
      rejoinTickets();
      setReconnectedAt(Date.now()); // pages reload what they show (FR-137)
    });

    // withAutomaticReconnect only covers a connection that was open once, so the first start
    // retries on its own until it works or the user signs out.
    const start = () =>
      connection
        .start()
        .then(() => {
          rejoinTickets();
          if (failedOnce) setReconnectedAt(Date.now());
        })
        .catch(() => {
          failedOnce = true;
          if (!stopped) retryTimer = setTimeout(start, START_RETRY_MS);
        });

    start();

    return () => {
      stopped = true;
      clearTimeout(retryTimer);
      connectionRef.current = null;
      connection.stop();
    };
  }, [userId]);

  const subscribe = useCallback((event, handler) => {
    const handlers = handlersRef.current;
    if (!handlers.has(event)) handlers.set(event, new Set());
    handlers.get(event).add(handler);
    return () => handlers.get(event)?.delete(handler);
  }, []);

  // Safe to call before the connection is ready: the id is remembered and joined once connected.
  const joinTicket = useCallback((ticketId) => {
    joinedRef.current.add(ticketId);
    const connection = connectionRef.current;
    if (connection?.state === HubConnectionState.Connected) {
      connection.invoke("JoinTicket", ticketId).catch(() => {});
    }
  }, []);

  const leaveTicket = useCallback((ticketId) => {
    joinedRef.current.delete(ticketId);
    const connection = connectionRef.current;
    if (connection?.state === HubConnectionState.Connected) {
      connection.invoke("LeaveTicket", ticketId).catch(() => {});
    }
  }, []);

  const value = useMemo(
    () => ({ subscribe, joinTicket, leaveTicket, reconnectedAt }),
    [subscribe, joinTicket, leaveTicket, reconnectedAt],
  );

  return (
    <RealtimeContext.Provider value={value}>
      {children}
    </RealtimeContext.Provider>
  );
}
