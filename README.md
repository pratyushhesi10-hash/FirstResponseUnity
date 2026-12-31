# First Response

[**Play Station 17 in your browser**](https://station-17-first-response.bigledge16.chatgpt.site) · Keyboard and mouse · No headset required

We built Station 17 for TSA's Virtual Reality Simulation event. The first version was a simple test: could you pick up a first aid kit and set it down on the right pad? We kept that exercise as **Kit handling**. In **Forearm graze**, you open that same kit and use the supplies inside.

![The Station 17 workbench with the red kit, practice arm and training menu](docs/captures/comfort/after/01.jpg)

## Try the desktop demo

Start with **Forearm graze** in **Guided training**. Open the red case with **E**, choose a packet with **1**, **2** or **3**, then press **E** again to unwrap it. The prompt at the bottom changes as you work. In the timed version, you have 90 seconds and the prompts are off.

| In the browser | Controls |
| --- | --- |
| Walk and look around | WASD and right-drag |
| Crouch or return to the bench | C or H |
| Hold a supply against the practice arm | Hold Space or the left mouse button |
| Sweep the wipe | Hold Space for a second, then hold Right Arrow |
| Line up the kit and place it | F, then E |
| Pause or restart | P or R |

If you’re working from the ZIP, follow the [local launch instructions](DesktopDemo/README.md#run-the-zip). Opening `index.html` directly won’t load Unity’s data.

## Open the Unity project

Use Unity **6000.6.11f1**. Open the project root in Unity Hub, let the packages finish importing, then open `Assets/Scenes/WorkshopIncident.unity` and press Play.

In the Editor's simulator, hold `[` or `]` to move a hand. **G** grips the case and **T** opens it while you're holding it. Hold **Shift** to use the left hand's buttons. These controls are different from the browser version.

## Where things live

- [WorkshopIncident.cs](Assets/Workshop/Scripts/WorkshopIncident.cs) starts and ends each attempt, switches exercises and runs the timer.
- [CareSequence.cs](Assets/Workshop/Scripts/CareSequence.cs) checks the order of the gestures. It also checks that the player actually lifts the gauze between contacts.
- [DesktopDemo](DesktopDemo) builds the mouse and keyboard version in a separate copy so the original XR rig stays intact.

The mannequin exercise is a simulation. A score measures actions in the game, not a medical qualification. See [credits and sources](CREDITS.md) for asset licenses and development notes.
