# Last Shift: Co-op Multiplayer (Photon Fusion)

Two nurses, one night shift. The co-op mode puts two players in the same hospital over the internet: they share the patients, the shift clock and the Shift Penalty, and each keeps their own hunger, wakefulness and hands. It uses **Photon Fusion 2** in **Shared Mode** and has one level, **Medium Co-op**, built from a new hospital model and blueprint.

> The co-op mode was made for this assignment and as a demonstration. The single-player game (Tutorial, Easy, Medium, Hard) is unchanged.

## Contents

- [Overview](#overview)
- [Installation and setup](#installation-and-setup)
- [How to host a session](#how-to-host-a-session)
- [How to join a session](#how-to-join-a-session)
- [Cooperative gameplay](#cooperative-gameplay)
- [Network architecture](#network-architecture)
- [Level design](#level-design)
- [Testing results](#testing-results)
- [Known limitations](#known-limitations)
- [Screenshot checklist](#screenshot-checklist)
- [Files](#files)

## Overview

### What the co-op mode is

One player hosts a session under a name, the other joins it by that name, and the host starts the shift. Both load **Medium Co-op** and play the same shift together:

- Either nurse can check and treat any patient. A request treated by one disappears for both.
- The hospital's treatments are split between two medication rooms on opposite sides of the building, so the nurses depend on each other: one fetches while the other treats, or they **hand items to each other** (E on the other nurse).
- The shift is won or lost together.

### Why Photon Fusion, and why Shared Mode

Photon Fusion is the networking SDK the assignment calls for. It handles the session (creating, finding and joining it by name through Photon Cloud), networked objects, networked properties, RPCs and loading the level for both players, without running our own server.

Fusion offers Host Mode and Shared Mode. We chose **Shared Mode**:

- **The existing nurse controller stays as it is.** In Shared Mode each player moves their own nurse with the game's first-person controller, and Fusion replicates the result. Host Mode would have meant rewriting movement and interaction to run inside Fusion's input and prediction loop.
- **Shared state still has one owner.** Patients, the shift clock and the Shift Penalty belong to the session's master client (the player who created the session, Player 1). The other player never changes them directly: they send a request, and Player 1's game checks it and applies it once.
- **Cheat protection isn't needed here.** Shared Mode trusts each player about their own position and stats, which is fine for a two-player co-op game between friends.

### Why only the Medium level

The co-op mode is one complete level rather than four partial ones. Medium is the middle of the difficulty curve and already splits its supplies between two cabinets, which suits two players. Medium Co-op keeps Medium's balance (deadlines, penalty, request intervals, shift length) as its starting point; see [Level design](#level-design).

### Shared and individual state

| Shared by both players | Each player's own |
|---|---|
| Patients: who lies in which bed, their symptoms and severity | Hunger (energy) and wakefulness |
| Requests, request timers and urgency | The held item |
| Treatment results (treated, wrong item, death) | Movement, camera and interaction |
| Cabinet stock (unlimited, as in single-player) | HUD and menus (closet menu, patient monitor, inspection panel) |
| Shift clock and Shift Penalty | The medical cart's contents (see [Known limitations](#known-limitations)) |
| Victory and defeat | |

## Installation and setup

### Requirements

| | Version |
|---|---|
| Unity | **6000.3.25f1** |
| Photon Fusion | **Fusion 2 SDK 2.1.4** (`Fusion.Runtime` 2.1.4) |
| Photon account | Free, with a Fusion App ID |
| Mono.Cecil package | `com.unity.nuget.mono-cecil` 1.10.2 (added by the Fusion import) |

### Install Photon Fusion

The project already contains Fusion 2 under `Assets/Photon/`. To install it in a fresh copy:

1. Download the Fusion 2 SDK `.unitypackage` from Photon's Fusion "SDK & Release Notes" page.
2. Open the project in Unity and import the whole package.
3. The import adds the Fusion scripting defines, the Mono.Cecil package and the Fusion Hub window.

### Create a Photon App ID

1. Sign in at the [Photon Dashboard](https://dashboard.photonengine.com).
2. **Create a new app**: type **Fusion**, SDK version **Fusion 2**.
3. Copy the app's **App ID**.

### Configure the App ID

1. In Unity open **Tools > Fusion > Fusion Hub** (or **Tools > Fusion > Realtime Settings**).
2. Paste the App ID into **App Id Fusion**. It is stored in `Assets/Photon/Fusion/Resources/PhotonAppSettings.asset`.
3. Leave **Fixed Region** empty: both players are matched to the best region automatically. If two players can't find each other's session, set the same fixed region (e.g. `eu`) for both.

Use your own App ID for your own builds. Every build contains the App ID, so it identifies the app rather than protecting it; Photon limits concurrent users per App ID.

### Project settings the co-op mode needs

These are already set in the repository; check them if something stops working.

| Setting | Value | Why |
|---|---|---|
| `NetworkProjectConfig.fusion` > **Assemblies To Weave** | includes `LastShift.Multiplayer` | Fusion's weaver must process our networked scripts. |
| `Assets/Scripts/Multiplayer/LastShift.Multiplayer.asmdef` > **Allow 'unsafe' code** | on | Fusion's woven code calls Fusion internals; without it every RPC fails in builds with `MethodAccessException`. |
| Player Settings > **Run In Background** | on | A networked game must keep running when its window is not focused. |
| Build Settings | `level_load_screen` (0), the levels, the end screens and `MediumCoop` | `MediumCoop` is loaded by build index through Fusion's scene manager. |

### Rebuilding the co-op level and its wiring

Both steps are editor tools, safe to re-run:

1. **Tools > Last Shift > Build Medium Co-op Level** (`MediumCoopLevelBuilder`) creates `Assets/Scenes/MediumCoop.unity` from the co-op model. It refuses to overwrite an existing scene.
2. **Tools > Last Shift > Multiplayer > Set Up Co-op** (`CoopSetupTool`) adds the networking to it:
   - builds `Assets/Prefabs/Multiplayer/CoopNurseAvatar.prefab`
   - adds a `NetworkObject` and `NetworkPatient` to every bed, and a `CoopNetwork` object with `CoopShift`
   - turns off patient shuffling in `MediumCoopGameConfig`, so both players' games admit the same patient to each bed
   - relabels **Start Shift** to **Single Player** and adds the **Multiplayer** button to the main menu
   - adds `MediumCoop` to Build Settings and removes Fusion's demo scene

### Build and run

1. **File > Build Profiles**, platform **Windows**, then **Build**. A development build shows errors on screen, which helps when testing.
2. Run two copies: the editor plus a build, or two builds (on one or two computers).

## How to host a session

1. **Open the main menu** and log in as usual. The main menu offers **Single Player**, **Multiplayer**, Settings and Quit.

   ![Main menu with Single Player and Multiplayer](docs/images/multiplayer/01-main-menu.png)

2. **Select Multiplayer.** The Multiplayer panel opens. There is no level choice: co-op is Medium Co-op only.
3. **Enter a session name**: 3-20 letters, digits, `-` or `_` (for example `nightshift1`).

   ![Multiplayer panel with a session name](docs/images/multiplayer/02-multiplayer-panel.png)

4. **Click Host Session.** The status line shows "Creating session..." while the game connects to Photon. If a session with that name already exists, you're told to pick another name or join it.
5. **Wait for the second player.** The lobby shows the session name, the player count, each player's status and "Waiting for Player 2 to join...".

   ![Lobby while waiting for Player 2](docs/images/multiplayer/03-host-waiting.png)

6. **Start the shift.** When Player 2 joins, the lobby shows 2/2 and "Ready", and **Start Shift** becomes clickable (only for the host). Both players load Medium Co-op.

   ![Lobby with two connected players](docs/images/multiplayer/05-lobby-two-players.png)

## How to join a session

1. **Open the main menu**, log in and click **Multiplayer**.
2. **Enter the host's session name** exactly as they typed it.
3. **Click Join Session.** The status line shows "Joining session...". Joining never creates a session, so a mistyped name gives "No session with that name", and a session that already has two players gives "That session is full".

   ![Player 2's lobby after joining](docs/images/multiplayer/04-join.png)

   *Player 2's screen (Windows build) after joining session `nightshift6`: "Player 2: you, connected", waiting for the host. Only the host has a Start Shift button.*

4. **Wait in the lobby** ("Joined. Waiting for Player 1 to start the shift...").
5. **The level loads** for both players when the host clicks Start Shift.

**Leave Session** in the lobby disconnects and returns to the Multiplayer panel. **Back** returns to the main menu.

## Cooperative gameplay

### Two players in one hospital

Player 1 starts at blueprint marker 1 (by the break room) and Player 2 at marker 2 (by the pantry). Each player sees the other as a nurse in a coloured uniform with a name tag: **Player 1 blue**, **Player 2 green**, the colours of the blueprint's spawn markers. The tag also shows what that nurse is holding. The top of the screen shows "You are Player N | Player M: connected".

![Player 1 sees Player 2 in the patient corridor](docs/images/multiplayer/07-both-players.png)

*Player 1's view: Player 2's green avatar in the corridor outside Rooms 503-504, holding Disinfectant. The tag and the "[E] Player 2" prompt come from `CoopAvatar`.*

### Shared patient requests

Both players see the same patients, symptoms, severities, time left and urgency: on the beds, on the room signs and in the patient monitor (R).

![Player 1's patient monitor during a two-player shift](docs/images/multiplayer/08-shared-requests.png)

*Player 1's patient monitor during a two-player shift: six requests with severity, urgency and time left. Player 2's tag is visible down the corridor.*

### Collecting medication and treating patients

The closets work as in single-player: open one with E, read each item's "Treats:" line, take one item. **Medication W** has Paracetamol, Antihistamine and Ointment. **Medication E** has Water, IV Bags, Bandages and Disinfectant.

Either player can treat any patient. A right item resolves the request for both players; a wrong item follows the normal rules (the patient may survive or die, depending on severity). If both players deliver to the same patient at the same moment, only the first delivery counts and the second player gets their item back.

![Player 1 at Room 502 holding Disinfectant](docs/images/multiplayer/09a-before-treating.png)
![Room 502 treated](docs/images/multiplayer/09-treating.png)

*Player 1 at Room 502: holding Disinfectant for the Infected Wound request (top), and right after delivering it (bottom). The request is gone and the hands are free.*

### Handing items to each other

Look at the other nurse while holding an item: the prompt reads "Give Paracetamol to Player 2". Press **E**, the normal interact key. The item moves to the other player's hands if they're empty; otherwise the prompt says their hands are full, and the item stays with you. Both players get a short confirmation.

![After a handoff from Player 2 to Player 1](docs/images/multiplayer/10-handoff.png)

*Right after Player 2 handed over their Disinfectant: Player 1's Holding slot shows it, and Player 2's tag (in the distance) no longer shows an item. The confirmation toast lasts 2.5 s and had faded by the time of this capture.*

### Individual hunger and wakefulness

Each player has their own hunger and wakefulness bars, drained as in single-player (hunger while moving, wakefulness over shift time). The **coffee machine is in the break room** and the **food machine is in the pantry**; a machine refills only the player who used it.

![Player 2's own bars](docs/images/multiplayer/11-individual-stats.png)

*Player 2's HUD (Windows build, upper-left part of the screen) in session `nightshift5`. Hunger is 81% after walking around and Wakefulness 48%, while the editor's Player 1, standing still, stayed at 100% Hunger. The clock and the Shift Penalty are the shared ones.*

### Shared clock, Shift Penalty, victory and defeat

There is one shift clock (6:00) and one Shift Penalty bar. An expired request, or a patient who dies, adds penalty once, for both players.

- **Victory:** the clock reaches 0. Both players get the victory screen.
- **Defeat:** the Shift Penalty reaches 100%, or **either** player's hunger or wakefulness runs out. Both players get the game over screen, which names who ran out: "Player 2 fell asleep on the job" for the other player, "You (Player 2) fell asleep on the job" for the one who did.
- **Disconnection:** if the other player leaves or loses connection during the shift, the remaining player gets a "Player N disconnected" notice with a **Return to main menu** button.

After the end screen the session closes; the next co-op shift is a new session.

![Player 1's game over screen after falling asleep](docs/images/multiplayer/12-game-over-shared.png)

*Player 1's game over screen in a two-player session, after Player 1's wakefulness ran out. In the earlier test sessions, Player 2's game showed the matching "Player 1 fell asleep on the job" screen at the same moment (see [Testing results](#testing-results)).*

## Network architecture

```mermaid
flowchart TB
    subgraph Cloud["Photon Cloud: Fusion Shared Mode session (2 players max)"]
        S[(Session state:<br/>networked properties, RPCs,<br/>network scene)]
    end

    subgraph P1["Player 1 (session creator = master client)"]
        R1["NetworkRunner + CoopSession"]
        NP1["NetworkPatient ×6<br/><b>state authority</b><br/>runs BasePatient"]
        CS1["CoopShift<br/><b>state authority</b><br/>clock, Shift Penalty, outcome"]
        A1["CoopAvatar (Player 1)<br/><b>state authority</b>"]
        L1["Local only: nurse controller, camera, HUD,<br/>PlayerStats hunger/wakefulness, held item"]
    end

    subgraph P2["Player 2"]
        R2["NetworkRunner + CoopSession"]
        NP2["NetworkPatient ×6<br/>mirror copies"]
        CS2["CoopShift<br/>follows clock and penalty"]
        A2["CoopAvatar (Player 2)<br/><b>state authority</b>"]
        L2["Local only: nurse controller, camera, HUD,<br/>PlayerStats hunger/wakefulness, held item"]
    end

    R1 <--> S
    R2 <--> S
    NP1 -- "symptom id, time left,<br/>request serial, end reason" --> S
    S -- "properties" --> NP2
    NP2 -- "RPC_Deliver(item id, serial)" --> NP1
    NP1 -- "RPC_DeliveryResult" --> NP2
    CS1 -- "clock, Shift Penalty" --> S
    S --> CS2
    CS2 -- "RPC_ReportEnd" --> CS1
    CS1 -- "RPC_End (to all)" --> S
    A1 <-- "NetworkTransform, held item,<br/>RPC_Offer / RPC_OfferAnswer" --> A2
```

### Authority

- **State authority** decides an object's networked state. In Shared Mode:
  - the **scene objects** (the six beds' `NetworkPatient` and the `CoopShift` object) belong to the **master client**, Player 1, who created the session
  - each **avatar** belongs to the player who spawned it, so each player moves their own avatar
- **Input authority** isn't used. Shared Mode doesn't route player input through Fusion: each game reads its own keyboard and mouse through the existing Input System controls, so one player's input can never move the other's nurse.

### Where the code lives

All networking is in its own assembly, `LastShift.Multiplayer` (`Assets/Scripts/Multiplayer/`), so the single-player game doesn't depend on Fusion. The gameplay code gained a few small hooks that mention no networking:

| Hook | What it allows |
|---|---|
| `BasePatient` mirror mode (`SetMirror`, `MirrorRequest`, `MirrorRequestEnded`, `MirrorRejected`) | A patient copy that only shows state set from outside: no requests of its own, no expiry, no penalties. It still raises the normal events, so the HUD, room signs and monitor work unchanged. |
| `PatientTreatmentReceiver.Relay` (`IDeliveryRelay`) | Hands a delivered item to whoever runs the patient instead of resolving it locally. |
| `ShiftTimer.SyncRemainingSeconds`, `PlayerStats.SyncDistanceFromDismissal` | Follow another game's clock and Shift Penalty. |
| `ShiftOutcomeController.EndOverride`, `FailedBy` | Hand the end-of-shift decision to the session; name who ran out on the end screen. |

### Components

| Component | On | Role |
|---|---|---|
| `CoopSession` | the `NetworkRunner` object (kept across scenes) | Starts the runner (`GameMode.Shared`, `PlayerCount = 2`), hosting and joining, lobby state, loading `MediumCoop` for both through `NetworkSceneManagerDefault`, leaving, disconnect notices. Implements `INetworkRunnerCallbacks`. |
| `MultiplayerMenu` | the main menu | The Multiplayer panel and lobby, built at runtime. Local UI only. |
| `NetworkPatient` | each bed | Player 1's copy writes the request into networked properties; Player 2's copy mirrors it. Validates relayed deliveries. |
| `CoopShift` | `CoopNetwork` scene object | Shared clock and Shift Penalty; the shared outcome; places each player on their spawn and spawns their avatar. |
| `CoopAvatar` | `CoopNurseAvatar` prefab | The visible nurse, colour, name tag, held item; item handoff. |
| `CoopItems` | static | Items cross the network as stable ids (`MedicalItemData.Id`), resolved by each game to its own copy from the level's stock. |

### Networked properties

Persistent state is in networked properties, so a late or missed message can't leave the players out of sync.

| Property | Owner writes | The other game |
|---|---|---|
| `NetworkPatient.SymptomId` (`NetworkString<_32>`) | the current symptom's id, empty when none | shows the same symptom (severity comes from the same patient JSON) |
| `NetworkPatient.RemainingTime` | the deadline, every tick | corrects its countdown |
| `NetworkPatient.RequestSerial` | +1 per new request | notices a new request even if it missed the end of the old one; rejects deliveries meant for an old request |
| `NetworkPatient.LastEndReason`, `Deceased` | how the last request ended | raises the same "treated / expired / died" events |
| `CoopShift.SecondsLeft`, `DistanceFromDismissal`, `Ready` | the clock and the Shift Penalty | follows them |
| `CoopAvatar.PlayerNumber`, `HeldItemName` + `NetworkTransform` | position, rotation, number, held item | shows the avatar, colour and tag |

### RPCs

RPCs are used only for one-off events, never every frame.

| RPC | From → to | Purpose |
|---|---|---|
| `NetworkPatient.RPC_Deliver(itemId, serial)` | any → Player 1 | A delivery from Player 2. Player 1 checks the request is still open and is the same request, resolves the item, and applies the result once. |
| `NetworkPatient.RPC_DeliveryResult(itemId, outcome, deliverer)` | Player 1 → Player 2 | Wrong-item feedback; a too-late item goes back to the deliverer's hands. |
| `CoopShift.RPC_ReportEnd(result, reason)` | any → Player 1 | Player 2's game over (their hunger or wakefulness). |
| `CoopShift.RPC_End(result, reason, player)` | Player 1 → all | Ends the shift for both, naming who ran out. |
| `CoopAvatar.RPC_Offer(itemId, giver)` / `RPC_OfferAnswer(accepted)` | giver → receiver → giver | Item handoff. The item waits in the giver's pending slot until the receiver answers, so it is never in two pairs of hands and never lost. |

### Treatment validation, step by step

```mermaid
sequenceDiagram
    participant N2 as Player 2's nurse
    participant M as Player 2's patient (mirror)
    participant A as Player 1's patient (state authority)
    N2->>M: E with Water in hand
    M->>M: item leaves the hands
    M->>A: RPC_Deliver("Water", serial 7)
    alt request 7 still open and Water treats it
        A->>A: BasePatient.Deliver → Treated (bonus, timer reset)
        A-->>M: SymptomId = "" , LastEndReason = Treated (properties)
        M->>M: request resolved on Player 2's screen
    else already treated or expired (or a newer request)
        A-->>M: RPC_DeliveryResult(NoRequest)
        M->>N2: Water back in Player 2's hands
    end
```

## Level design

### The blueprint

![Medium Co-op blueprint](docs/images/multiplayer/blueprint.png)

The model (`Assets/Hospital3D/Models/co op model/Medium_Coop.obj`, 36 × 28 m, with a separate ceiling) and the blueprint came with the assignment. The model has walls, floors and doors but no furniture, colliders or spawns.

![Medium Co-op seen from above](docs/images/multiplayer/06-level-overview.png)

*The built scene from directly above (orthographic render from the editor, ceiling hidden for the shot), north at the top. The patient rooms run along the top, with the floor lines, the closets on the west and east walls, the food machine (red, in the pantry, bottom left here) and the coffee machine (dark blue, in the break room, bottom right here), and the nurse at spawn 1. It is mirrored left to right compared with the blueprint; see the note below.*

### From blueprint to scene

`MediumCoopLevelBuilder` builds the scene with the same shared level kit as the other levels:

1. **Measuring the model.** The wall pieces in the `.obj` are named. Reading their extents gave the exact room bounds and door openings, which match the blueprint: six patient rooms along the north wall with doors onto a full-width corridor; Medication W, Supply room and Laundry on the west; Medication E, Laboratory and Storage on the east; the break room and pantry either side of the entrance; an open central hall with no nurse station.
2. **Building.** The model and ceiling get mesh colliders. Ceiling lights go in every room, the corridor and the hall, the same as in the other levels.
3. **Placing objects.** Everything is placed in the model's coordinates:

   | Blueprint | In the level |
   |---|---|
   | Patient 1-6 | Rooms 501-506, a bed in each, head to the north wall beside the door, with a room sign |
   | Medication W | Closet against the west wall facing the door: Paracetamol, Antihistamine, Ointment |
   | Medication E | Closet against the east wall facing the door: Water, IV Bag, Bandage, Disinfectant |
   | Break room | Coffee machine (wakefulness) |
   | Pantry | Food machine (hunger) |
   | Corridor | One shared medical cart between Rooms 503 and 504 |
   | Spawn markers 1 and 2 | `PlayerSpawn` (by the break room) and `PlayerSpawn2` (by the pantry) |
   | Entrance | A closed door, plus a wall section above it, which the model leaves open |
   | Supply room, Laundry, Laboratory, Storage | Left empty, like Medium's empty rooms |

4. **NavMesh and floor lines.** The NavMesh is baked, and the coloured floor lines are painted from the NavMesh routes to each closet and the vending machines.
5. **Checked reachable.** Every bed, closet, machine and the cart can be reached on foot from both spawns. The distances are mirror-symmetric: 18.8 m from each spawn to the nearer medication room, 9.4 m to the nearer vending machine.

Unity's OBJ importer mirrors the model left to right, as in every level of this project. So in the game Patient 1 is on the right as you walk in, the mirror image of the blueprint's top view. The layout and the room adjacencies are the same.

### Differences from single-player Medium

| | Medium | Medium Co-op | Why |
|---|---|---|---|
| Players | 1 | 2 | |
| Patients | 5 | 6 | The blueprint has six patient rooms. With two nurses the capacity estimate from our balancing work allows about 10, so 6 keeps the pressure low enough for a first co-op version. |
| Patient assignment | shuffled | fixed (by room order) | Both players' games must admit the same patient to each bed. |
| Supplies | Pharmacy (station) + Supply Room | Medication W + Medication E, opposite sides | Each half of the building holds half of the treatments, so the players need each other or a handoff. |
| Vending | both machines in one break room | coffee in the break room, food in the pantry | One machine near each spawn. |
| Layout | wings around a nurse station | open central hall, rooms on three sides | From the blueprint. |
| Deadlines, penalty, request intervals, shift length | 90 s, 12%, 8-16 s, 6:00 | same | Medium's balance is the starting point. |

The co-op balance is configurable without touching single-player Medium: `Assets/Data/Levels/MediumCoopGameConfig.asset` (patients, outcomes, patient count) and the scene's bed and shift settings.

## Testing results

Two-player tests ran on one Windows computer with the **Unity editor as Player 1 (host)** and a **Windows development build as Player 2**, both connected through Photon Cloud (region `eu`). Player 2's results come from the tester at the build; Player 1's from the editor's game state.

**How the editor side was driven.** Player 1 was controlled through the Unity editor's scripting connection (MCP), not by hand. Menu buttons were pressed by invoking their own `onClick`. The nurse was placed with a teleport. Closets, beds and the coffee machine were used through the same methods that pressing E calls (`MedicalContainer.TryRemove` + `NurseItemCarrier.TryHold`, `NurseInteractable.Interact`, `VendingMachine.Interact`). An idle editor nurse keeps losing wakefulness, so in the second documentation session (`nightshift2`) an editor-only script used the coffee machine whenever Player 1's wakefulness dropped below 40%. Player 2 was played normally by hand.

| Test | Expected | Actual | Result |
|---|---|---|---|
| Host creates a session | Session created | Sessions `nightshift1`-`nightshift4`, `nightshift` and `nightshift2` created, Player 1 = master client, 2 players max | Pass |
| Second player joins | Both in the lobby | Player 2 joined; lobby showed 2/2, "Player 2 joined. Ready to start" | Pass |
| Third player tries to join | Rejected | Not tried (needs a third instance). Sessions are created with `PlayerCount = 2` | Not tested |
| Join with a name that doesn't exist | Clear error | Not tried. Joining uses `EnableClientSessionCreation = false` | Not tested |
| Host starts the game | Both load MediumCoop | Both loaded MediumCoop, each at their own spawn | Pass |
| Player 2 moves | Player 1 sees it | Player 2's avatar moved in Player 1's view, green tag "Player 2" | Pass |
| Player 1 moves | Player 2 sees it | Player 1 was controlled from the editor and stood still; Player 2 saw the avatar in place | Partly tested |
| Both move at once | Controls stay independent | Not tried with both moving at once. Each game reads only its own input | Not tested |
| A patient makes a request | Same on both | Same rooms, symptoms and times on both | Pass |
| Collect medication | Held item appears | Player 2 took items from Medication E | Pass |
| Treat a patient | Updates on both | Requests treated by Player 2 cleared on both; Player 1's game counted 2 treated. Player 1 treated Room 502's Infected Wound twice with Disinfectant: request ended `Treated`, "Ms. Katz was treated successfully" | Pass |
| Held item on the other player's tag | Tag shows the item | Player 1 saw "Player 2 / Bandage", later "Player 2 / Disinfectant" | Pass |
| Both treat the same request | Counted once | Not tried. Deliveries are validated by request serial on Player 1's game | Not tested |
| Wrong medication | Normal rules apply | Not tried in co-op | Not tested |
| Food machine | Only that player's hunger rises | Only Player 2's hunger rose | Pass |
| Coffee machine | Only that player's wakefulness rises | Each player's wakefulness ran out separately; refills are per player | Pass |
| Item handoff | Moves without duplication | Player 2 pressed E on Player 1 holding Disinfectant: Player 1's hands then held Disinfectant, and Player 2's tag showed no item. Player 1 then delivered it to Room 502 (Treated) | Pass |
| Medical cart | Consistent shared state | Not synchronized: each player sees their own cart | Not implemented |
| A request expires | Penalty applied once, on both | Shift Penalty rose once, on both | Pass |
| Player 1 runs out of wakefulness | Both lose; screen names Player 1 | Both got Game Over: Player 1 "You (Player 1) fell asleep...", Player 2 "Player 1 fell asleep...". Happened again in session `nightshift`: Player 1's screen showed 6 expired requests, Shift Penalty 72%, 3:21 left | Pass |
| Player 2 runs out of wakefulness | Both lose; screen names Player 2 | Both got Game Over, Player 2's screen named Player 2 | Pass |
| Shift Penalty reaches 100% | Both lose | Tested with one player in the editor: Game Over, then the session closed. Not tested with two players | Partly tested |
| Shift clock reaches 0 | Both win | Not played to the end (6 minutes). Uses the same end message as defeat | Not tested |
| A player disconnects mid-shift | Notice for the other | Not checked on screen. Player 1's game registered Player 2 leaving | Not tested |
| Leave and start a new session | No stale state | Four sessions in a row (`nightshift1`-`nightshift4`) in the same editor and build; later, Player 2 joined `nightshift2` after `nightshift` ended in a game over | Pass |
| Single-player: EditMode tests | All pass | 108 of 108 passed (level scenes, wayfinding, room signs, treatment data, seals, cart placement) | Pass |
| Single-player: PlayMode tests | All pass | 66 of 74 passed; 8 failed for reasons not caused by co-op (below) | Partly passed |

**The 8 PlayMode failures** (every regular class was run; `BalancingExperiments` is `[Explicit]` and was not run):

- **4 tests that finish a shift fail on the cloud save:** `BotSmokeTests.SimpleBot_PlaysAWholeEasyShift`, `EasyFlowTests.EasyShift_...FinishToVictory`, `HardFlowTests.HardShift_...FinishToVictory` and `ShiftFlowTests.HungerEmpty_ShowsGameOver_TooHungry_AndMainMenuWorks`. At the end of the shift, `UnityCloudManager.SaveLevelResultToCloud` reads `AuthenticationService.Instance` and throws `ServicesInitializationException`, because tests load a level directly without the login screen initialising Unity Services. The test framework fails a test on any unhandled exception. This code came with the login and cloud save feature, before the co-op work, and the co-op changes don't touch that call.
- **4 `InputBindingTests` fail only in the full run:** with the whole suite they fail (the keys don't reach the game). Run on their own, all 4 pass, so the features they check work. The failure depends on test order: some earlier test leaves state behind. Which test does it hasn't been investigated.

**A bug found by testing:** the first two-player test showed that treatments and the shared end of the shift did nothing in the build. Every RPC failed with `MethodAccessException`, because Fusion's woven code calls Fusion internals and our assembly wasn't compiled with "Allow unsafe code". Turning that on fixed it; see [Project settings](#project-settings-the-co-op-mode-needs).

## Known limitations

- **The medical cart isn't synchronized.** Each player sees and fills their own copy of the cart.
- **No host migration or rejoining.** If either player leaves during the shift, the shift can't continue; the other player is sent back to the menu.
- **Player 1's game runs the shift.** If Player 1's connection is poor, Player 2 sees requests and treatments a little later.
- **Shared Mode trusts each player** about their own position and stats; there is no cheat protection.
- **The end screen's Restart button** replays Medium Co-op alone, without the network (patients then run locally). Use Main Menu, then Multiplayer, for another co-op shift.
- **Either player's hunger or wakefulness ends the shift for both.** Single-player ends the shift when your bar empties; in co-op this was the smallest adaptation that keeps one shared result.
- **Avatars have no walking animation**, and players can't see each other's arms.
- **The level is the mirror image of the blueprint's top view**, because of how Unity imports OBJ models (see [Level design](#level-design)).
- **The menu still starts with the login screen**, as in single-player.
- **Not tested yet:** a third player being rejected, a wrong session name, simultaneous treatment of the same request, wrong medication in co-op, the clock running out, and the disconnect notice (see [Testing results](#testing-results)).
- **Ending a shift in the editor logs a cloud-save exception** when nobody has logged in (tests, or opening a level directly). This comes from the single-player cloud save, not from co-op; see [Testing results](#testing-results).

## Screenshot checklist

Every image in this document is a real capture from the game; none is generated or edited beyond cropping.

| File | Source | Status |
|---|---|---|
| `01`-`03`, `05`, `07`-`10`, `12` | Player 1, Unity editor Game view (1920 × 1080), sessions `nightshift` and `nightshift2` | Captured |
| `04-join.png` | Player 2, Windows build (Print Screen), session `nightshift6` | Captured |
| `06-level-overview.png` | Orthographic editor render of `MediumCoop.unity` from above, ceiling hidden for the shot only | Captured |
| `11-individual-stats.png` | Player 2, Windows build (Print Screen), session `nightshift5`; cropped to remove an empty transparent margin | Captured |
| `blueprint.png` | Copy of `Assets/Hospital3D/Models/co op model/Blueprint.png` | Provided with the model |

## Files

| Path | What |
|---|---|
| `Assets/Scripts/Multiplayer/` | `CoopSession`, `MultiplayerMenu`, `NetworkPatient`, `CoopShift`, `CoopAvatar`, `CoopItems`, the `LastShift.Multiplayer` assembly |
| `Assets/Scripts/Multiplayer/Editor/CoopSetupTool.cs` | **Tools > Last Shift > Multiplayer > Set Up Co-op** |
| `Assets/Scripts/Editor/MediumCoopLevelBuilder.cs` | **Tools > Last Shift > Build Medium Co-op Level** |
| `Assets/Scenes/MediumCoop.unity`, `Assets/Scenes/MediumCoop/` | The co-op level and its NavMesh and floor lines |
| `Assets/Prefabs/Multiplayer/CoopNurseAvatar.prefab` | The networked nurse avatar |
| `Assets/Data/Levels/MediumCoopGameConfig.asset` | Co-op balance (patients from `MediumPatients.json`) |
| `Assets/Hospital3D/Models/co op model/` | The co-op hospital model and blueprint |
| `Assets/Photon/` | Photon Fusion 2 SDK |
| `docs/images/multiplayer/` | Screenshots for this document |
