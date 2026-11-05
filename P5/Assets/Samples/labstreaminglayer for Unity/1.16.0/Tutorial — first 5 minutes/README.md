# LSL4Unity Tutorial — your first 5 minutes

This sample is the fastest path from "package installed" to "data flowing in
your scene." It runs offline — no external sender required — because a
synthetic sine outlet feeds an inlet inside the same scene.

## Setup

1. Import this sample via **Window → Package Manager → LSL4Unity → Samples
   → Tutorial — first 5 minutes → Import**.
2. Open the imported folder under `Assets/Samples/LSL4Unity/<version>/Tutorial/`.
3. Run **LSL → Tutorial → Build Tutorial Scene** to populate the active scene
   with the demo GameObjects (sender, receiver, cube, marker outlet, HUD,
   four narration panels).
4. **File → Save As…** the scene to `Tutorial.unity`.
5. Press **Play**.

## What you'll see

The cube oscillates left/right, driven by a 1 Hz sine wave streamed via LSL
from a sender on one GameObject to a receiver on another — both inside this
scene. The HUD appears top-left when you press **F8**; it shows the inlet
and outlet rows live.

Press **Space** to fire a string marker through a separate `MarkerOutlet`.
Open **LSL → Show Streams** in another inspector pane to watch
`TutorialMarkers` tick its sample count up each press.

## What you just saw

- A `FloatOutletSender` + `SineWaveSource` (`ISampleSource<float>`) on one
  GameObject pushes one channel of `sin(2π·t)` at the outlet's tick rate.
- A `FloatInletReceiver` on another GameObject resolves the stream by name
  (`TutorialSine`) and fires its `OnSample(float[], double)` `UnityEvent`.
- A tiny `MoveCubeOnSample` script wired to that event translates the cube
  on X by the sample value.
- A `MarkerOutlet` + `KeyboardMarkerSender` shows the irregular-rate /
  event pattern: no continuous samples, just one per keypress.
- An `LSLStreamHud` reports health for both — this is the same component
  you'll drop into your own scenes for a minimal diagnostic overlay.

## Now in your own scene

1. `GameObject → LSL → Float Inlet Receiver`.
2. Set `StreamName` and `StreamType` (or use the 🔍 Pick button to choose
   from live streams).
3. Wire the `OnSample(float[], double)` event to a method on your script.

That's it.

## Next step — replay real data

To replay a recorded `.xdf` file as live LSL streams (so this scene can
receive your real EEG / eye / motion data), see the
[XDF-LSL-replayer](https://github.com/nielsr2/XDF-LSL-replayer) project.
Point it at your file, hit Play, and the existing `FloatInletReceiver` in
this scene picks it up — no code change needed.

## Files

| File | Role |
|---|---|
| `Editor/TutorialSceneBuilder.cs` | One-shot scene populator (`LSL → Tutorial → Build Tutorial Scene`). |
| `Scripts/SineWaveSource.cs` | `ISampleSource<float>` that emits `sin(2π·t)` continuously. |
| `Scripts/MoveCubeOnSample.cs` | Translates the cube from the inlet's `OnSample` event. |
| `Scripts/MarkerExample.cs` | Reference example for sending markers — keypress + public `FireMarker(string)` for use from game code, UnityEvents, and physics callbacks. |
