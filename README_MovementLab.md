# Aschente — Movement Lab, Prototype 04

## Open and play

This project targets Unity **6000.3.13f1** with Input System **1.19.0**.

1. Open `Assets/Scenes/MovementLab.unity` and wait for compilation.
2. Press Play. The existing scene and `Tools > Aschente > Build Movement Lab 01` command remain available; the animator tool does not rebuild or modify the scene unless optional binding is explicitly enabled.

Controls remain:

- Move: **A/D** or **Left/Right**
- Jump: **Space**
- Dash: **Left Shift**
- Flight: hold **F**, with **W/S** or **Up/Down** vertical intent
- Speed presets: **1–4**
- Toggle Dash/Flight: **5 / 6**
- Linear/Eased response: **C**
- Respawn: **R**
- Show/hide live tuning: **Tab** or the visible **Movement Tuning** button

## Prototype 04 live Movement Tuning

Press **Tab** in Play Mode to open the scrollable, mouse-operated panel. The motor keeps running while it is open. Sliders and small `−`/`+` steps edit the real `MovementProfile` values immediately; no parallel tuning copy drives physics. The panel covers:

- Ground base speed, response time, and full-speed brake reference distance.
- Jump height/apex, rise-release and fall gravity, Coyote Time, and Jump Buffer.
- Guided-air forward, reverse, and neutral response.
- Dash enablement, air-Dash permission, next-Dash speed, duration, and cooldown. Speed/duration/cooldown edits apply to the next activation and cannot snap an active Dash.
- Flight enablement, budget, horizontal multiplier, vertical speed, and vertical response.
- Live diagnostics plus configured predictions and simple observed ground-speed, stopping, and completed free-jump samples.

The panel is attached at runtime to the existing Movement Motor. It does not add a serialized scene object, rebuild `MovementLab.unity`, or alter the Animator Controller. Closing the panel leaves the original diagnostics visible. Clicking **Clear Measurements** clears observations only.

### Response curves

**Linear** and **Eased** remain the original authored curves. **C** continues to compare only Linear ↔ Eased. **Custom** is selected in the panel and uses two numeric/slider interior points with fixed `(0,0)` and `(1,1)` endpoints. Point order and values are clamped, output is nondecreasing and bounded to 0–1, and each edit rebuilds the actual runtime `AnimationCurve` used by ground acceleration. The brake-distance readout remains a constant-deceleration prediction; it does not claim an arbitrary acceleration curve has a measured constant stopping distance.

### Speed scenarios versus feel presets

The **1–4 speed scenarios** remain 0.75×, 1.00×, 1.25×, and 1.50× movement modifiers. They are deliberately not stored inside feel presets.

Feel presets deep-copy profile scalars, curve data, response selection, and Dash/Flight flags:

- **Original P03.1 Baseline** is captured from the actual serialized scene configuration when Play Mode starts. It is protected and can always be restored into the mutable runtime profile. Its source scene values include 0.100 s Coyote Time and 0.120 s Jump Buffer.
- **Working A / Working B** are independent runtime snapshots. Capture either, apply either, or use the single compare button to alternate them while retaining the current speed scenario.
- Named presets support Save New, Load, Update Selected, Duplicate, Rename, and two-click Delete. They remain available across Play Mode and Unity restarts.
- Applying any feel preset preserves position, velocity, Dash cooldown, current Flight budget, jump/air-Dash state, and the speed scenario. An active Dash keeps its latched speed and timing. Changing Flight's total budget does not refill current airborne budget.
- **Reset Trial** is the separate, explicit fair-comparison reset and reuses the existing respawn behavior.

The preset-name field suppresses movement shortcuts while it has keyboard focus and clears queued Jump/Dash edges, preventing text entry from becoming gameplay input. All loaded scalar and curve data is finite-checked and clamped. Unsupported-version or corrupt JSON is skipped with a visible warning and does not reset the motor or delete the file.

### Preset persistence

Versioned JSON files are stored under:

`Application.persistentDataPath/MovementLab/Presets`

The panel displays the resolved path at runtime. With the current Windows project identifiers this normally resolves to:

`%USERPROFILE%\AppData\LocalLow\DefaultCompany\2D-Movement-System\MovementLab\Presets`

Names are sanitized to letters, numbers, spaces, hyphens, and underscores. Writes use a temporary file and replacement backup; failed writes leave the active motor and old named preset unchanged. These files are local experiment data—not scene, prefab, ScriptableObject, or source-asset changes.

### Prototype 04 changed files

- `Assets/MovementLab/Runtime/MovementTuningPanel.cs` and `.meta` — runtime UI, deep snapshots, JSON persistence, A/B comparison, curve editor, diagnostics, and observations.
- `Assets/MovementLab/Runtime/MovementProfile.cs` — adds the Custom response candidate while retaining Linear/Eased.
- `Assets/MovementLab/Runtime/MovementMotor.cs` — selects Custom response and exposes read-only effective Dash availability/speed plus an explicit response-mode selector.
- `Assets/MovementLab/Runtime/MovementInputCollector.cs` — suppresses and clears gameplay input edges only while the preset-name field is active.
- `Assets/MovementLab/Runtime/MovementDiagnostics.cs` — avoids panel overlap and remains visible when tuning is closed.
- `Assets/MovementLab/Runtime/LabRespawn.cs` — exposes the existing reset behavior for the explicit Reset Trial button.
- `README_MovementLab.md` — Prototype 04 operation and verification notes.

No scene, Animator Controller, animation clip, sprite, package, or main-project file is changed.

### Prototype 04 manual verification

- [ ] **UI-01:** Open/close the panel while moving; tune without pausing or unexpected movement.
- [ ] **UI-02:** Confirm ground, jump, air, Dash, Flight, and forgiveness edits are perceivable and readouts match.
- [ ] **UI-03:** Confirm Linear/Eased/Custom affect actual ground response and Custom remains bounded/nondecreasing.
- [ ] **PR-01:** Capture/apply A/B repeatedly; ensure values, curves, and flags do not cross-contaminate or reset physical state.
- [ ] **PR-02:** Save/reload after Play Mode and Unity restart; duplicate/rename/delete safely; verify corrupt JSON warns without reset/deletion.
- [ ] **PR-03:** Restore protected baseline with Dash/Flight off and compare all four speed scenarios.
- [ ] **RG-01:** At baseline, verify 100 ms Coyote Time, 120 ms Jump Buffer, and one press/one Jump.
- [ ] **RG-02:** Tune during committed Dash; verify locked direction, zero vertical velocity, wall sweep, and latched speed remain correct.
- [ ] **RG-03:** Verify Flight budget and Dash/Flight priority; applying presets must not refill or grant resources.
- [ ] **RG-04:** Verify all seven clips, presenter transitions, facing, respawn, and original controls remain intact.
- [ ] **EX-01:** Compare A/B at the same scenario and Reset Trial location, then repeat at 0.75× and 1.50× and record precision, flow, and expressiveness.

Compile success is not Play Mode or movement-feel acceptance; the checklist above remains human-only.

## Prototype 03 Dash contract

Dash keeps its existing availability, facing fallback, preset scaling, 0.20 s active duration, 0.10 s diagnostic recovery reference, 0.35 s cooldown, and one optional air dash per airtime. The current scene's protected baseline serializes **8 u/s** base Dash speed; **12 u/s** is only the C# initializer used by a newly created motor.

During the active phase, horizontal direction and speed are latched, vertical speed is held at **0**, and gravity, steering, and Flight motion are suspended. A wall sweep interrupts the dash and stops its horizontal travel rather than repeatedly driving into the obstacle. Leaving a ledge does not fake grounded contact. On exit, ordinary air control or valid held Flight resumes from the current velocity; pre-dash vertical velocity is diagnostic only and is deliberately **not restored**. This creates an experimental 0.20-second aerial stall whose strength must be judged manually.

The panel reports active Dash/Flight, current vertical velocity, pre-dash vertical velocity, cooldown, and the latest Dash interruption. Flight budget pauses during Dash. No recovery movement lock, invulnerability, position teleport, extra jump, or resource refill is introduced.

With Dash disabled, Prototype 02 Flight behavior is unchanged. With Dash and Flight disabled, Prototype 01 movement remains the baseline: 100 ms coyote time, 120 ms jump buffer, variable jump height, Guided Trajectory, landing continuity, curves, and four presets.

## Create the Animator Controller

Choose **Tools > Aschente > Create Movement Lab Animator**. Assign any available clips to exactly these seven optional slots:

| Slot | Generated role |
|---|---|
| Idle | Ground Locomotion blend threshold 0 |
| Moving | Ground Locomotion blend threshold 1 |
| Jump Enter | `JumpEnter`, triggered only by an accepted launch |
| Fall | `Fall`, entered on ordinary descent |
| Ground Fall | `GroundFall`, provisionally treated as a brief landing/contact visual |
| Fly | `Fly`, active Flight only |
| Dash | One `Dash` state shared by ground and air Dash |

The generated controller is saved under `Assets/MovementLab/Animations/` at a unique path, so an edited controller is never silently overwritten. Ground locomotion is a **two-clip 1D Idle/Moving Blend Tree** driven by `SpeedNormalized`; no Walk, Run, rise-loop, Ground Dash, or Air Dash clips are invented.

Missing clips generate warnings and leave their states empty. Jump Enter is treated as a one-shot whose final pose can remain through ascent until vertical speed becomes negative; a looping source clip is warned about but never edited. `Ground Fall = landing/contact` is an adjustable working assumption and never locks movement. An accepted buffered jump on the landing tick skips the landing trigger.

Optional binding reuses a selected character's child Animator or creates one on its visual child/`VisualRoot`, adds the small `MovementAnimationPresenter`, and disables root motion. Existing controller replacement requires confirmation. The presenter only copies authoritative motor state into `SpeedNormalized`, `Grounded`, `VerticalSpeed`, `Dashing`, `Flying`, `JumpStarted`, and `Landed`; animation never controls Rigidbody physics.

The project currently contains and assigns all seven intended `.anim` clips. The generator references those assets directly and never renames, edits, or fabricates clips from sprite frames.

## Animator stability and facing repair

Prototype 03.1 makes `MovementAnimationPresenter` the single owner of visual-state transitions. It changes state only when the desired authoritative state changes, using the order **Dash > active Fly > JumpEnter/Fall > brief GroundFall > Ground Locomotion**. Grounded immediately selects locomotion after the adjustable landing visual; Fall cannot remain latched by velocity, exit time, or a stale trigger. Sustained motor-active Flight remains in Fly until Flight actually ends. Accepted jump and real landing counters are consumed once, and a same-step buffered jump skips GroundFall.

Facing uses `MovementMotor.EffectiveFacingDirection`: latest nonzero horizontal intent normally, and the latched direction throughout active Dash. Only the bound `SpriteRenderer.flipX` changes; the Rigidbody root, collider, scale, offsets, and animation bindings are untouched. `Art Faces Right By Default` is exposed on the presenter and the SpriteRenderer's authored starting flip is preserved.

The existing `MovementLabAnimator.controller` has been repaired in place after creating `MovementLabAnimator_BeforeP03_1.controller`. All seven state/Blend Tree motion references were preserved; only the 13 competing transition edges were removed. For another compatible generated controller, select it and use **Tools > Aschente > Repair Selected Movement Lab Animator**, or assign it in the generator window and click **Back Up and Repair Controller In Place**. The repair validates the six generated states and SpeedNormalized Blend Tree, creates a new backup, then removes transitions. It never edits clips or the scene.

## Manual verification

### Regression

- [ ] OFF/OFF reproduces Prototype 01 ground, air, jump, coyote, buffer, landing, curves, and presets.
- [ ] Dash OFF / Flight ON reproduces Prototype 02 Flight response and budget behavior.

### Dash commitment

- [ ] Ground and air Dash hold one direction/speed and zero vertical speed despite A/D, W/S, F, or gravity.
- [ ] Air Dash travels horizontally without a downward arc; exit resumes gravity or valid held Flight without a recovery lock.
- [ ] Rising/falling momentum is interrupted without teleporting and is not restored at exit.
- [ ] Wall contact interrupts travel; ledges, cooldown, air-dash use, mid-dash toggles, respawn, and preset changes leave no stuck state or free Dash.
- [ ] Flight budget does not drain during Dash and resumes only while still eligible.

### Animation

- [ ] The generator shows precisely seven clip fields and creates the Idle/Moving 1D Blend Tree plus `JumpEnter`, `Fall`, `GroundFall`, `Fly`, and one `Dash` state.
- [ ] JumpEnter follows accepted jumps, GroundFall follows real landing, and an immediate buffered jump can skip GroundFall.
- [ ] Dash visually overrides Fly/Fall, works in air, and exits cleanly after interruption, disabling, landing, or respawn.
- [ ] Missing/incompatible clips are reported; existing assets are not renamed, edited, or silently overwritten.
- [ ] Root motion stays disabled and animations never alter motor position or velocity.

### Prototype 03.1 stability

- [ ] Stay grounded for at least five seconds after landing: Animator returns to Idle/Moving and never remains in Fall.
- [ ] JumpEnter fires once for an accepted jump, Fall begins on real descent, and GroundFall is brief; a buffered landing jump skips GroundFall.
- [ ] Hold F and vary W/S/A/D: Fly remains stable for the complete motor-active Flight interval.
- [ ] Verify Fly → Dash → Fly only when Flight actually resumes; otherwise Dash exits to Fall or Ground Locomotion.
- [ ] Reverse and idle after movement, steer during Flight, and Dash both directions: visual facing is stable and the physics root never flips.
- [ ] Toggle abilities, exhaust Flight, hit a wall during Dash, land, and respawn: desired/current diagnostics converge without a stuck visual.

### Experience notes

- [ ] Compare all Dash/Flight combinations and record predictability, entry agency, commitment, exit readability, and movement re-entry.
- [ ] Specifically record whether pausing vertical momentum for 0.20 s makes Air Dash excessively strong.

No automated test result can accept movement feel; complete these checks manually in Play Mode.
