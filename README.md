# Smart-X IoT Mesh Ecosystem

A sensor ingestion API and live dashboard for the Smart-X IoT Mesh Ecosystem. Sensors register against a facility hierarchy and stream telemetry through a prioritised processing pipeline. Readings are stored in a self-balancing AVL tree for time-range queries. Registered sensors also form a mesh network, where routes are recalculated when nodes fail.

## Tech stack

- **Backend:** ASP.NET Core Minimal API, .NET 10
- **Frontend:** React with Vite
- **Storage:** In-memory repositories and collections
- **API documentation:** Swagger UI at `/swagger` in Development

## Prerequisites

- .NET 10 SDK
- Node.js (current LTS release) and npm
- PowerShell 7 for the Part 1 and 2 examples
- Bash (Git Bash, WSL, macOS or Linux) for the Part 3 examples

## Getting started

### 1. Clone the repository

```bash
git clone <repository-url>
cd <repository-folder>
```

### 2. Restore and run the backend

```bash
cd SmartX.Api
dotnet restore
dotnet build
dotnet run
```

Keep this terminal open. The API prints its listening address, for example `http://localhost:5099`. Processing events such as critical alerts, late readings and device reconnections are also printed here.

### 3. Install and run the frontend

Open a second terminal at the repository root:

```bash
cd smartx-client
npm install
npm run dev
```

### 4. Open the application

Open the Vite URL. Swagger UI is available at `http://localhost:5099/swagger` when the API is running in Development.

### Configuration

If the backend uses a different port, update `API_BASE_URL` in `smartx-client/src/api/client.js`.

| Setting | Location | Default |
|---|---|---|
| Frontend API address | `smartx-client/src/api/client.js` – `API_BASE_URL` | `http://localhost:5099` |
| Allowed frontend origin | `SmartX.Api/Program.cs` – `AllowClient` CORS policy | `http://localhost:5173` |

### Troubleshooting

| Problem | Likely cause and fix |
|---|---|
| CORS errors | Vite may have started on another port. Use port 5173 or update `AllowClient` in `Program.cs`. |
| Dashboard says “Failed to fetch” | Check that the API is running and that `API_BASE_URL` matches its port. |
| Swagger returns 404 | Run the API with `dotnet run` from `SmartX.Api` in Development. |
| Sensors, history or topology disappear | Data is held in memory and is cleared when the API restarts. Register or seed devices again. |
| Device IDs return 404 after an API restart | Refresh the browser so it no longer uses stale device IDs. |
| Seeded devices show random readings | The dashboard simulator reports for every registered device. Close the browser while running terminal tests. |
| History query returns no matches | Check the device ID and query window. History endpoints expect UTC timestamps. |
| Topology only shows the gateway | Register a sensor or use the telemetry seeding endpoint. |
| Registration rejects a location | Use one of the deployment locations shown in the registration dropdown. |

## Using the application

The project does not require physical hardware. The dashboard simulates one reading per registered sensor every two seconds and sends it through the normal `/telemetry` endpoint.

- Environmental sensors generate values from 0 to 100.
- Power sensors generate values from 0 to 2000.
- Actuators report the state they were last commanded to.
- Random readings can cross critical thresholds and generate alerts.
- The seeding endpoint can create large histories without waiting for the simulator.

### Sensor Data Ingestion and Telemetry

1. Register a sensor with a unique device ID, deployment location and category.
2. Registered sensors appear as live tiles on the landing page.
3. Tile colours indicate status: green (normal), amber (warning), red (critical) and grey (disconnected).
4. Use the paperclip icon on a tile to attach a configuration file, photo or log. The icon highlights when an attachment is present.

Available deployment locations:

- `Facility A/Zone 1/Sub-Zone A`
- `Facility A/Zone 1/Sub-Zone B`
- `Facility A/Zone 2/Sub-Zone C`

The form clears after a successful registration.

### Real-Time Command Stream and History

- **Suggested actions** displays actions learned from previous alert and command patterns
- **Automated insights** identifies critical, disconnected, unstable and approaching-limit devices
- Filter devices by ID, category or active alert. Filters remain in place when switching pillars
- Actuator cards provide override controls
- **Command history** displays recent commands, and **Undo last** restores the state that existed before the latest command.
- **View history** opens a device-specific timeline and chronological readings table.
- The history explorer queries readings between two UTC timestamps. Quick ranges cover 15 minutes, 1 hour, 6 hours and 24 hours. Results include the match count, minimum, maximum, average, timeline and number of AVL nodes visited.

### Network Topology and Mesh Routing

- The graph displays registered devices and the gateway. Highlighted links show the routing tree.
- Hover over a link to view its cost.
- Select a node to highlight its route to the gateway, including path, hop count and cost.
- **Fail node** simulates a failure. The rerouting list displays affected devices' old and new routes. **Restore node** clears a manual failure.
- A device that stops reporting for 10 seconds is marked down automatically.
- The connectivity panel groups connected, down and cut-off devices by subnet.

Application state such as polling, filters and selected devices is kept at the top level, so switching pillars does not reset the current view.

## Architecture

### Telemetry pipeline

```mermaid
flowchart LR
    A["POST /telemetry"] --> B{"Known device and valid value?"}
    B -- no --> X["400 or 404"]
    B -- yes --> C{"Critical reading?"}
    C -- yes --> D["CriticalAlertQueue"]
    C -- no --> E["TelemetryIngestionQueue"]
    D --> F["TelemetryProcessor"]
    E --> F
    F --> H["TelemetryHistoryIndex (AVL tree)"]
    F --> L["SortedTelemetryLog (latest 500)"]
    F --> G{"Newer than current state?"}
    G -- yes --> R["LiveDeviceRegistry"]
    G -- no --> S["History only"]
    F --> I["ActiveErrorTracker"]
    F --> K["PredictiveActionEngine"]
    R --> M["MeshTopologyService"]
```

The telemetry endpoint validates each reading, places it in the appropriate queue and returns `202 Accepted`. A background service processes the queued readings.

Each processing cycle:

1. Processes critical alerts first, ordered by severity.
2. Processes up to 25 standard readings in FIFO order.
3. Checks the critical queue again after each standard reading.

This prevents a critical alert from waiting behind a full batch of standard readings.

### Late readings and current state

A critical reading can be processed before an older standard reading. Every valid reading is added to historical storage, but only a reading newer than the device's current timestamp can update its live state or fault status.

`LiveDeviceRegistry.TryApplyReading` performs the timestamp check and state update under one lock. Older readings are retained in history but cannot overwrite newer values or clear newer faults. Rejected stale updates are counted in `staleRejected`, available from `GET /telemetry/queue`.

### Main data structures

| Structure | Implementation | Purpose |
|---|---|---|
| `Queue<T>` | `TelemetryIngestionQueue` | FIFO queue for standard readings |
| `PriorityQueue<TElement, TPriority>` | `CriticalAlertQueue` | Processes critical alerts by severity |
| `Stack<T>` | `CommandHistoryStack` | Stores override command history |
| `Dictionary<TKey,TValue>` | `LiveDeviceRegistry` | Retrieves current device state by ID in O(1) average time |
| `SortedDictionary<TKey,TValue>` | `SortedTelemetryLog` | Keeps the latest 500 readings in timestamp order |
| `HashSet<T>` | `ActiveErrorTracker` | Tracks active errors and suppresses duplicates |
| AVL tree | `AvlTree<TKey,TValue>` / `TelemetryHistoryIndex` | Stores and queries complete device history |
| Graph with adjacency lists | `MeshGraph` / `MeshTopologyService` | Represents the mesh and supports graph algorithms |

Shared collections are accessed by request threads and the background processor. Synchronisation is used where required to protect shared state.

### Part 1 structures and patterns

- **Generics:** `TelemetryPacket<T>` supports different reading types without unnecessary boxing.
- **Operator overloading:** `SensorReading` supports combining and comparing readings.
- **Jagged arrays:** `TelemetryBatchStore` buffers variable-length batches before flattening them into a `List<double>`.
- **Recursion:** `DeploymentNode.ValidatePath` checks a sensor location against the deployment hierarchy.
- **Repository pattern:** `ISensorRepository` separates sensor storage from the API.
- **Factory pattern:** `TelemetryPacketFactory` creates the appropriate generic packet for each sensor category.
- **Custom collection:** `RollingReadingWindow` keeps a fixed-capacity rolling window for live spike detection.

### Commands and predictive insights

`OverrideCommandService` applies actuator commands and records the previous state. Undo restores that exact state under a lock.

`PredictiveActionEngine` learns which actions tend to follow particular alerts. A pattern is suggested when:

- It has been observed at least twice.
- Its confidence is at least 50% of the trigger's occurrences.
- Its trigger is currently active.

The learning window is two minutes. Undoing a command does not remove a pattern already learned.

### Main thresholds and settings

| Setting | Value |
|---|---|
| Environmental critical high | 90 or above (severity 7); 95 or above (severity 9) |
| Environmental critical low | 5 or below (severity 8) |
| Power critical high | 1800 W or above (severity 8); 1950 W or above (severity 10) |
| Disconnect timeout | 10 seconds, checked every second (severity 6) |
| Processor cycle | 100 ms |
| Standard batch size | 25 readings |
| Learning window | 2 minutes |
| Minimum pattern support | 2 observations |
| Minimum pattern confidence | 50% |
| Mesh radio range | 24 metres |
| Link cost | 100 nJ/bit + 0.1 nJ/bit per square metre |
| Seeding limits | 50 devices and 500,000 readings total |

## Data structures and algorithms

### AVL tree for telemetry history

An ordinary binary search tree can become unbalanced when timestamps arrive in sorted order. In that case, it behaves like a linked list and operations can degrade to O(n).

The custom AVL tree rebalances after insertions using rotations. Its height remains O(log n), giving O(log n) insertion time. `TelemetryHistoryIndex` maintains one tree per device, keyed by timestamp. All readings, including late readings, are inserted so the historical record remains complete.

### Time-range queries

A range query searches only branches that could contain timestamps within the requested interval. It uses an explicit stack rather than recursive traversal.

- **Time complexity:** O(log n + k), where `k` is the number of matching readings.
- **Linear scan comparison:** O(n).
- **Query metrics:** The response includes `NodesVisited` and elapsed time.

The history explorer displays the number of nodes examined, making it possible to compare the work done by a range query with the total number of stored readings.

### Range-query benchmark

`GET /benchmark/range` compares a linear list scan, a plain binary search tree and the AVL tree. It also compares inserting out-of-order readings into a sorted list and the AVL tree.

The benchmark uses a fixed query seed and a window of 100 readings. The plain tree is limited to 5,000 readings because sorted insertion can produce O(n²) construction time. Run the benchmark in Release mode for more useful timing results. 

```bash
cd SmartX.Api
dotnet run -c Release
```

From another terminal:

```bash
curl -s "http://localhost:5099/benchmark/range?sizes=1000,5000,10000,100000&queries=200&window=100"
```

The benchmark reports tree heights, query timings, speedup, late-insert timings and correctness checks. `resultsMatch` should be `true` and `avlInvariantsHold` should be `true`.

### Mesh graph

`MeshGraph` stores the network as an adjacency-list graph. Each node stores the links connected to it, so visiting its neighbours takes O(degree) time.

The graph contains the registered devices and a gateway at the origin. Device coordinates are generated using a deterministic golden-angle spiral. Nodes within 24 metres are connected. If a node has no neighbour in range, it is connected to its nearest neighbour so the generated mesh remains connected.

The same coordinates are used by the dashboard graph.

### Breadth-first search (BFS)

BFS starts at the gateway and visits available nodes through their links.

- **Connected:** An up node reachable from the gateway.
- **Down:** A manually failed node or a device that has reported before but has gone offline.
- **Cut off:** An up node that cannot be reached from the gateway.
- **Hop count:** The minimum number of links from the gateway.

BFS takes O(V + E), where V is the number of vertices and E is the number of links. A device that has never reported is treated as up, so newly registered or seeded devices are not immediately marked down.

`GET /topology/reachable?subnet=...` runs the connectivity check for a selected subnet.

### Prim's algorithm

Prim builds a minimum spanning tree (MST) from the gateway. It repeatedly selects the lowest-cost link that connects a node outside the tree to a node already inside it.

A priority queue selects the next candidate link. The resulting parent map is used by `PathToRoot` to find each node's route to the gateway.

- **Time complexity:** O(E log V) with the priority queue.
- The MST minimises the total cost of the network backbone. It does not necessarily provide the individually shortest route for every node.

### Kruskal's algorithm

Kruskal independently builds an MST by considering links from lowest to highest cost and skipping links that would create a cycle. A union-find structure uses path halving and union by rank.

The topology response includes `mstAlgorithmsAgree`. Prim and Kruskal should produce the same total MST cost.

### Failure detection and rerouting

The topology service calculates the current routes using the live device state and compares them with baseline routes where all nodes are available.

When a node fails:

1. BFS identifies connected, down and cut-off nodes.
2. Prim builds a new routing tree using the available nodes.
3. The service compares each current route with its baseline route.
4. Devices whose paths changed are included in the rerouting results with their old and new paths and costs.

A device can fail manually through the dashboard or automatically after 10 seconds without a reading.

### Complexity summary

| Operation | Structure or algorithm | Time complexity |
|---|---|---|
| Insert a reading | AVL tree | O(log n) |
| Query a time range with k matches | AVL tree | O(log n + k) |
| Scan all readings | List | O(n) |
| Visit a node's neighbours | Adjacency list | O(degree) |
| Find connected and cut-off nodes | BFS | O(V + E) |
| Build routing tree | Prim with priority queue | O(E log V) |
| Cross-check minimum spanning tree | Kruskal with union-find | O(E log E) |

## API reference

Interactive API documentation is available at `/swagger` while the backend is running in Development.

| Method | Route | Purpose |
|---|---|---|
| POST | `/sensors` | Register a sensor and add it to the mesh |
| GET | `/sensors` | List registered sensors |
| POST | `/sensors/{deviceId}/attachments` | Upload a config file, photo or log (`multipart` field: `file`) |
| POST | `/telemetry` | Submit a reading; returns `202` with its queue type |
| GET | `/telemetry/queue` | View queue counts and stale-reading rejections |
| POST | `/telemetry/queue/pause` | Pause processing for testing |
| POST | `/telemetry/queue/resume` | Resume processing |
| GET | `/devices` | Get live state for all devices |
| GET | `/devices/{deviceId}` | Get one device's live state |
| GET | `/devices/{deviceId}/history?count=50` | Get the latest readings in timestamp order |
| GET | `/devices/errors` | Get active errors and suppressed-duplicate count |
| GET | `/alerts` | Get processed alerts, newest first |
| POST | `/commands` | Issue an actuator override |
| POST | `/commands/undo` | Undo the most recent command |
| GET | `/commands/history` | Get command history, newest first |
| GET | `/insights` | Get suggested actions and automated insights |
| GET | `/insights/patterns` | Get learned patterns and their counts |
| POST | `/activity/search` | Record a search for the learning engine |
| GET | `/history` | List devices with history, tree heights and rotations |
| GET | `/history/{deviceId}?from=&to=&limit=` | Query readings between two UTC timestamps |
| POST | `/seed/telemetry?devices=&readingsPerDevice=&hours=` | Create seeded devices and historical readings |
| GET | `/benchmark/range?sizes=&queries=&window=` | Compare scan, plain BST and AVL performance |
| GET | `/topology` | Get graph nodes, links, routes and statistics |
| GET | `/topology/summary` | Get a compact topology summary |
| GET | `/topology/reachable?subnet=` | Get connected, down and cut-off devices by subnet |
| POST | `/topology/nodes/{id}/fail` | Simulate a node failure |
| POST | `/topology/nodes/{id}/restore` | Restore a manually failed node |

### Important response behaviour

- Sensor registration returns `201` when successful, `409` for a duplicate device ID and `400` for an invalid location or request.
- Unknown device lookups return `404`.
- Telemetry submissions return `202 Accepted` after entering a queue; processing happens in the background.
- Invalid telemetry values and unsupported actuator commands return `400`.
- History query timestamps must be UTC. A reversed time range returns `400`.

## Testing

### Before running tests

For reliable results:

1. Restart the API to clear the in-memory data.
2. Close the dashboard browser tab. Its simulator sends readings automatically and can interfere with terminal tests.
3. Keep the API console visible to see critical alerts, late-reading messages and reconnections.
4. Use the port printed by the API instead of assuming it is always `5099`.

The first undo restores the state before the second command. The second undo restores the original state. A third undo returns `404` because there are no commands left to reverse.

### Testing

#### 1. Late readings stay in history

```bash
post /sensors '{"deviceId":"ENV-S","location":"Facility A/Zone 1/Sub-Zone B","category":0,"attachmentPaths":[]}' > /dev/null
post /telemetry/queue/pause '{}' > /dev/null
post /telemetry '{"deviceId":"ENV-S","rawValue":"42.5"}' > /dev/null
sleep 0.2
post /telemetry '{"deviceId":"ENV-S","rawValue":"97"}' > /dev/null
post /telemetry/queue/resume '{}' > /dev/null
sleep 1
get /devices/ENV-S
get "/devices/ENV-S/history?count=5"
get /telemetry/queue
```

Expected: current state remains at `97`, both readings are in history, and `staleRejected` is `1`. The API console reports that the late reading was kept in history only.

#### 2. Seed history and inspect AVL trees

```bash
post "/seed/telemetry?devices=5&readingsPerDevice=20000&hours=24" '{}'
get /history
```

Expected: five devices are created with 20,000 readings each. The AVL trees should have a height around 15, with a reported maximum height bound and rotation count. Repeating the same seed request should skip existing device IDs.

#### 3. Query a time range

These examples use GNU `date`, available in Git Bash, WSL and Linux:

```bash
NOW=$(date -u +%Y-%m-%dT%H:%M:%SZ)
HOUR=$(date -u -d '1 hour ago' +%Y-%m-%dT%H:%M:%SZ)
MIN=$(date -u -d '1 minute ago' +%Y-%m-%dT%H:%M:%SZ)

get "/history/SEED-001?from=$HOUR&to=$NOW&limit=3"
get "/history/SEED-001?from=$MIN&to=$NOW&limit=3"
```

The response includes the number of matches, nodes visited and elapsed time. A short range should examine substantially fewer nodes than the total history.

#### 4. Verify live history and invalid ranges

```bash
post /sensors '{"deviceId":"ENV-T","location":"Facility A/Zone 1/Sub-Zone B","category":0,"attachmentPaths":[]}' > /dev/null
post /telemetry '{"deviceId":"ENV-T","rawValue":"41.0"}' > /dev/null
sleep 1
post /telemetry '{"deviceId":"ENV-T","rawValue":"43.0"}' > /dev/null
sleep 1

get "/history/ENV-T?from=$MIN&to=$(date -u +%Y-%m-%dT%H:%M:%SZ)"
get "/history/ENV-T?from=2026-12-01T00:00:00Z&to=2026-11-01T00:00:00Z"
get "/history/NOPE?from=$HOUR&to=$NOW"
```

The valid query should return both readings in time order. A reversed range returns `400`. An unknown device returns an empty result.

#### 5. Benchmark the history structures

Run the API in Release mode:

```bash
cd SmartX.Api
dotnet run -c Release
```

Run the benchmark command and check that `resultsMatch` and `avlInvariantsHold` are both `true`.

#### 6. Build the mesh and check the MST

```bash
post "/seed/telemetry?devices=12&readingsPerDevice=50&hours=1" '{}'
get /topology/summary
```

Expected: 12 devices plus the gateway, 12 MST links, no down or cut-off devices, and matching Prim and Kruskal costs.

#### 7. Fail and restore a node

```bash
post /topology/nodes/SEED-001/fail '{}'
get /topology/summary
post /topology/nodes/SEED-001/restore '{}'
get /topology/summary
```

The failure should mark one node down and may populate the rerouting list. If the list is empty, the failed node may be a leaf; try failing additional nodes. Restoring the node should clear the manual failure.

#### 8. Check automatic failure detection

```bash
post /telemetry '{"deviceId":"SEED-001","rawValue":"42.5"}'
get /topology/summary
sleep 13
get /topology/summary
post /telemetry '{"deviceId":"SEED-001","rawValue":"42.5"}'
sleep 1
get /topology/summary
```

The device should be up immediately after reporting, down after the disconnect timeout, and up again after the next reading.

#### 9. Check subnet connectivity and cut-off nodes

```bash
get "/topology/reachable?subnet=Sub-Zone%20A"
get "/topology/reachable?subnet=Sub-Zone%20B"
```

The response lists connected devices with hop counts, as well as down and cut-off devices.

To test a cut-off node, fail most seeded devices and inspect the topology summary:

```bash
for i in $(seq 1 11); do
  post "/topology/nodes/SEED-$(printf %03d $i)/fail" '{}' > /dev/null
done
get /topology/summary
for i in $(seq 1 11); do
  post "/topology/nodes/SEED-$(printf %03d $i)/restore" '{}' > /dev/null
done
get /topology/summary
```

With the first 11 devices down, the remaining device should be cut off if it has no route to the gateway. Restore the nodes afterwards.

#### 10. Check recursive location validation

```bash
post /sensors '{"deviceId":"ENV-N","location":"Facility A/Zone 2/Sub-Zone C","category":0,"attachmentPaths":[]}'
post /sensors '{"deviceId":"ENV-X","location":"Facility A/Zone 2/Sub-Zone A","category":0,"attachmentPaths":[]}'
```

The first location is valid. The second should return `400` because Sub-Zone A is not under Zone 2.

#### 11. Check the dashboard

1. Restart the API and seed devices if a larger history is needed.
2. Start the frontend and confirm that all three pillars appear in the menu.
3. Open Network Topology. Confirm the connected-device count and that Prim and Kruskal agree.
4. Select a node to highlight its route. Fail a central node and check that the rerouting list updates; restore it afterwards.
5. Open Real-Time Command Stream and use the history explorer to query a seeded device. Compare a 24-hour query with a 15-minute query and inspect the nodes-visited proof line.
6. Switch pillars and confirm that filters, selected devices and view state remain available.

## Project structure

```
SmartX.Api/
  Collections/       RollingReadingWindow, AvlTree, MeshGraph
  Endpoints/         SensorEndpoints, CommandEndpoints, DeviceEndpoints,
                     InsightEndpoints, HistoryEndpoints, TopologyEndpoints
  Factories/         TelemetryPacketFactory
  Models/            Packets, readings, device state, alerts, commands,
                     insights and topology view models
  Repositories/      ISensorRepository, InMemorySensorRepository
  Services/          Queues, stack, registry, sorted log, error tracker,
                     TelemetryProcessor, OverrideCommandService,
                     PredictiveActionEngine, InsightService,
                     TelemetryHistoryIndex, TelemetrySeeder,
                     RangeQueryBenchmark, MeshTopologyService,
                     ProcessingGate
  Program.cs
```
```

smartx-client/
  src/
    api/             client.js
    hooks/           useTelemetryPolling, useDeviceStream, useTopology
    components/      LandingMenu, SensorRegistrationForm, TelemetryWidget,
                     AttachmentUpload, DeviceCard, ActivityPanel,
                     InsightsPanel, CommandStreamDashboard,
                     DeviceHistoryPanel, Timeline, HistoryExplorer,
                     MeshGraphView, ConnectivityPanel, TopologyDashboard
    registrationOptions.js
    timeRange.js
    App.jsx
```
