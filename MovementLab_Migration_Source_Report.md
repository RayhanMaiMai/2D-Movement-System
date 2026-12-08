# Movement Lab Migration Source Report

**Task:** MLAB-MIG-00 — read-only source audit  
**Report date:** 2026-11-02 (Asia/Jakarta)  
**Source root:** `D:\Poject\2D-Movement-System`  
**Destination:** not inspected; later MLAB-MIG-01 work only

## A. Executive Summary and Evidence Scope

The current on-disk Movement Laboratory identifies itself as **Prototype 03.1**. Its working candidate setup is scene-authored in `Assets/Scenes/MovementLab.unity`: a root `Apprentice Player` owns a direct-keyboard input collector, a custom side-view **3D** `Rigidbody`/`CapsuleCollider` motor, diagnostics, respawn, and animation presenter; a child `Capsule Visual` owns the `SpriteRenderer` and `Animator`. There is no player prefab and no movement `asmdef`.

The motor is a single-writer, fixed-step velocity controller. It supports curve-shaped ground response, braking/reversal, guided airborne steering, variable jump height, 100 ms coyote time, 120 ms jump buffering, optional committed Dash, and optional budgeted Flight. The scene defaults Dash and Flight off. Animation is presentation-only: `MovementAnimationPresenter.Update()` derives a priority state from motor truth and cross-fades a transitionless controller. Seven clips ultimately reference one sliced sprite sheet.

Concise transfer recommendation: preserve the validated behavior by adapting the motor rules into the target project's existing input/locomotion ownership rather than copying a second input and physics authority wholesale. Manually transfer the controller, seven clips, sprite sheet, and their `.meta` files as one GUID-preserving package, then bind the target presentation layer deliberately. Treat diagnostics, respawn, camera, scene builder, and controller generator as lab-only unless explicitly needed. Dash and Flight remain independently toggled experiments, not assumed permanent abilities.

### Evidence conventions

- **SOURCE-VERIFIED:** traced through current C# source and call sites.
- **ASSET-VERIFIED:** read from serialized Unity YAML, importer metadata, scene, controller, clip, or project setting.
- **DOCUMENTED ONLY:** asserted by README/notes but not proven by source or serialized assets.
- **HUMAN-REPORTED:** explicitly reported by a human. No new human report was supplied for this audit.
- **INFERRED:** reasoned from verified evidence; not executed in Play Mode.
- **UNVERIFIED:** inaccessible, absent, target-project-dependent, or requiring human Play Mode observation.

No Play Mode run was performed. Therefore movement feel, collision behavior under every geometry, visual appearance, and any claim that a configuration is “accepted” or “working” remain **UNVERIFIED** in this audit, even where the implementation is fully traced.

## B. Repository and Environment Fingerprint

| Item | Finding | Evidence |
|---|---|---|
| Absolute source root | `D:\Poject\2D-Movement-System` | SOURCE-VERIFIED from workspace |
| Unity project root | `.` (repository/workspace root; `Assets`, `Packages`, and `ProjectSettings` are direct children) | ASSET-VERIFIED |
| Git branch / HEAD | **UNVERIFIED:** no `.git` directory is present and `git status --short` reports “not a git repository” | SOURCE-VERIFIED command result |
| Working tree state | **UNVERIFIED as Git state.** No clean/stage/reset operation was attempted. | SOURCE-VERIFIED command result |
| Unity | `6000.3.13f1`, revision `8c4f11e4fb20` | `ProjectSettings/ProjectVersion.txt:1-2` |
| Input backend | New Input System only (`activeInputHandler: 1`) | `ProjectSettings/ProjectSettings.asset:684` |
| Key package | `com.unity.inputsystem` 1.19.0 | `Packages/manifest.json`; `Packages/packages-lock.json:156-163` |
| Rendering | URP 17.3.0; project contains a 2D renderer | `Packages/manifest.json`; `Assets/Settings/Renderer2D.asset` |
| Animation | Unity animation module plus 2D Animation 13.0.4 and Sprite package 1.0.0 | `Packages/manifest.json`; lock file |
| Physics actually used | Built-in 3D physics module: `Rigidbody`, `CapsuleCollider`, `BoxCollider`, `Physics.CapsuleCastAll`, `SweepTest` | `MovementMotor.cs:5,25-26,226-228,345-366`; scene YAML |
| Physics settings relevant | 3D gravity `(0,-9.81,0)` exists but motor disables body gravity; default contact offset `0.01` is used in Dash sweep range | `ProjectSettings/DynamicsManager.asset:7,11`; `MovementMotor.cs:90,227` |
| Fixed timestep | `0.02` s (50 Hz); maximum allowed timestep `0.33333334` s | `ProjectSettings/TimeManager.asset:6-7` |
| Assemblies | No `.asmdef` or `.asmref` under `Assets`/`Packages`; runtime compiles into `Assembly-CSharp`, editor tools into `Assembly-CSharp-Editor` | ASSET-VERIFIED inventory and scene class identifiers |
| Defines | No project scripting define symbols serialized | `ProjectSettings/ProjectSettings.asset:587` |
| Tests | Unity Test Framework 1.6.0 is installed, but no Movement Lab test scripts/assemblies were found or executed | package manifest; ASSET-VERIFIED inventory |

### Scenes and setup authority

- `Assets/Scenes/MovementLab.unity` is the principal source setup: README explicitly directs opening it (`README_MovementLab.md:7`), it is enabled in Build Settings, and it contains the complete player/motor/presenter/controller binding. **ASSET-VERIFIED candidate; human working status UNVERIFIED.**
- `Assets/Scenes/SampleScene.unity` is also enabled, but contains only a camera and Global Light 2D; it has no Movement Lab player. It is not an entry setup for this audit.
- No player prefab or movement ScriptableObject instance exists. `MovementProfile` is an inline serializable object on `MovementMotor`.
- `README_MovementLab.md:1` and the diagnostics title (`MovementDiagnostics.cs:41`) identify the latest on-disk version as 03.1. No newer-version marker was found.
- The controller backup `MovementLabAnimator_BeforeP03_1.controller` is historical evidence, not the active controller.

### Package relevance

The runtime code directly requires `UnityEngine`, `UnityEngine.InputSystem`, 3D physics, animation, SpriteRenderer, and IMGUI. URP/2D renderer assets affect presentation but not motor calculations. The project-level `Assets/InputSystem_Actions.inputactions` is registered in Build Settings but is **not referenced** by Movement Lab code or scene components; input is polled directly from `Keyboard.current`.

## C. Movement System Architecture & Dependency Map

```text
Unity Update
  Keyboard.current
    -> MovementInputCollector.Update()
       continuous: Horizontal, Vertical, JumpHeld, FlightHeld
       queued edges: one Jump request + press/release timestamps; one Dash request
    -> MovementDiagnostics.Update() [lab-only hotkeys/toggles]
    -> LabRespawn.Update() [R or y < -10]

Unity FixedUpdate
  MovementMotor.FixedUpdate()
    -> ProbeGround() via 3D Physics.CapsuleCastAll
    -> refresh landing/coyote/resources
    -> consume eligible buffered Jump
    -> consume/reject Dash request
    -> choose exactly one capability branch:
         active Dash > eligible held Flight > baseline ground/air + gravity
    -> one final Rigidbody.linearVelocity assignment

Unity Update (presentation)
  MovementAnimationPresenter.Update()
    -> read motor state/event counters/velocity/facing
    -> set Animator parameters for diagnostics/compatibility
    -> choose Dash > Fly > grounded landing/locomotion > JumpEnter/Fall
    -> CrossFadeInFixedTime only when desired state changes
    -> update child SpriteRenderer.flipX only

Unity LateUpdate
  SideViewCameraFollow -> follows player (lab-only)
```

### Ownership boundaries

- **Input owner:** `MovementInputCollector` for movement/jump/dash/flight; `MovementDiagnostics` separately owns experiment hotkeys; `LabRespawn` separately owns reset key.
- **Physics owner:** `MovementMotor` normally performs one velocity write per fixed tick. `OnCollisionStay` may additionally zero upward Y on ceiling contact. `LabRespawn` writes position and velocity only on reset.
- **Grounding owner:** `MovementMotor.ProbeGround`; no Physics2D contacts or character controller.
- **Presentation owner:** `MovementAnimationPresenter`; controller contains no transition edges. Animator/root motion never drives physics.
- **Tuning owner:** inline `MovementProfile` serialized on the scene motor, plus three serialized experiment fields and runtime diagnostics controls.

### Scheduling and priority

`MovementInputCollector.Update()` samples render-frame input and retains action edges for `MovementMotor.FixedUpdate()`. In each physics tick the motor executes contact/resource updates, Jump admission, Dash end/start handling, then **Dash > Flight > baseline** and assigns velocity once (`MovementMotor.cs:100-192`). Jump admission precedes Dash admission, so a same-tick accepted jump can make a subsequent Dash admission airborne. Presentation runs in ordinary `Update`, after/between physics ticks, using event sequence counters to avoid repeated one-shots.

## D. Complete Source File and Asset Inventory

### Runtime and tooling

| Path | Type/asset | Role | References/dependencies | Migration classification | Evidence |
|---|---|---|---|---|---|
| `Assets/MovementLab/Runtime/MovementInputCollector.cs` | `MovementInputCollector` | Samples keyboard axes/holds and queues Jump/Dash edges | Required by motor; Input System `Keyboard` | Adapt to main input contracts | SOURCE-VERIFIED `:7,19-55,57-95` |
| `Assets/MovementLab/Runtime/MovementMotor.cs` | `MovementMotor` | Sole movement state/physics controller | Requires `Rigidbody`, `CapsuleCollider`, collector; embeds profile | Adapt behavior into existing motor/actuator; do not add competing writer | SOURCE-VERIFIED `:5-6,84-192` |
| `Assets/MovementLab/Runtime/MovementProfile.cs` | `MovementProfile`, `GroundResponseMode` | Serializable tuning schema and derived jump values | Inline field on motor; no asset instance | Copy/adapt schema and effective serialized values | SOURCE-VERIFIED `:6-98` |
| `Assets/MovementLab/Runtime/MovementAnimationPresenter.cs` | `MovementAnimationPresenter` | Sprite facing and authoritative visual-state selection | Motor, child Animator/SpriteRenderer, exact state/parameter names | Adapt to target animation ownership | SOURCE-VERIFIED `:7-15,84-228` |
| `Assets/MovementLab/Runtime/MovementDiagnostics.cs` | `MovementDiagnostics` | Runtime IMGUI, hotkeys, live toggles/telemetry | Motor, collector, presenter, Input System | Lab-only; omit from production by default | SOURCE-VERIFIED `:7,22-85` |
| `Assets/MovementLab/Runtime/LabRespawn.cs` | `LabRespawn` | R/fall reset and experiment-state reset | Rigidbody, optional motor, Input System | Lab-only; map to target respawn if needed | SOURCE-VERIFIED `:7-32` |
| `Assets/MovementLab/Runtime/SideViewCameraFollow.cs` | `SideViewCameraFollow` | Smooth side-view follow | Bound scene camera and player transform | Lab-only; omit if target owns camera | SOURCE-VERIFIED `:5-22` |
| `Assets/MovementLab/Editor/MovementLabSceneBuilder.cs` | editor menu builder | Rebuilds lab scene/assets | UnityEditor, creates player/environment/camera | Not needed in main project | SOURCE-VERIFIED menu/build symbols `:11-155` |
| `Assets/MovementLab/Editor/MovementLabAnimatorGenerator.cs` | editor window/generator/repair tool | Creates compatible transitionless controller; optionally binds; safely repairs a compatible controller | UnityEditor.Animations, presenter/motor | Optional lab tooling; not runtime | SOURCE-VERIFIED `:10-137,160-209,229-347` |

### Scenes, controller, clips, and visuals

| Path | Type/asset | Role | References/dependencies | Migration classification | Evidence |
|---|---|---|---|---|---|
| `Assets/Scenes/MovementLab.unity` + `.meta` | Unity scene, GUID `23698ea5f658713479b87b2835aec116` | Complete scene-authored source setup | All runtime scripts, controller, sprite sheet, generated platform sprite | Reference/setup evidence; do not copy as production scene by default | ASSET-VERIFIED |
| `Assets/MovementLab/Animations/MovementLabAnimator.controller` + `.meta` | Active Animator Controller, GUID `5bad975c8a2de7f4a8e4bdecc7e0dd3d` | One layer, six states, locomotion blend tree, zero transitions | Seven clips; presenter state names | Manual transfer candidate/runtime presentation dependency | ASSET-VERIFIED |
| `Assets/MovementLab/Animations/MovementLabAnimator_BeforeP03_1.controller` + `.meta` | Backup controller, GUID `d010cbfe8c6af634b9d02baa008fbcd6` | Historical pre-repair graph with 13 transitions | Same clip family | Not needed in main project; retain as source backup | ASSET-VERIFIED |
| `Assets/MovementLab/Animations/Anm_Idle.anim` + `.meta` | clip, GUID `38f6257695d8c1f449417bc4bd37b5d2` | Looping idle, four sprite keys | Sprite sheet GUID `5d777...`; blank binding path | Manual transfer candidate/runtime dependency | ASSET-VERIFIED |
| `Assets/MovementLab/Animations/Anm_Moving.anim` + `.meta` | clip, GUID `f0b30e4fba00ae04aa83af1bfca0a153` | Looping moving, four sprite keys | Same sprite sheet | Manual transfer candidate/runtime dependency | ASSET-VERIFIED |
| `Assets/MovementLab/Animations/Anm_JumpEnter.anim` + `.meta` | clip, GUID `e11de891bafbded4f83686a0d7af0d66` | One-frame, non-loop jump-entry pose | Same sprite sheet | Manual transfer candidate/runtime dependency | ASSET-VERIFIED |
| `Assets/MovementLab/Animations/Anm_Fall.anim` + `.meta` | clip, GUID `d6db323de1955b945be46d254aab6181` | One-frame, non-loop fall pose | Same sprite sheet | Manual transfer candidate/runtime dependency | ASSET-VERIFIED |
| `Assets/MovementLab/Animations/Anm_GroundFall.anim` + `.meta` | clip, GUID `814921dc74ccaaf4494877f1e4f14862` | One-frame, non-loop landing/contact pose | Same sprite sheet | Manual transfer candidate/runtime dependency | ASSET-VERIFIED |
| `Assets/MovementLab/Animations/Anm_Fly.anim` + `.meta` | clip, GUID `659c4cd6dd41cff45b46c72e1b7f0447` | Looping Flight, four sprite keys | Same sprite sheet | Manual transfer candidate/runtime dependency | ASSET-VERIFIED |
| `Assets/MovementLab/Animations/Anm_Dash.anim` + `.meta` | clip, GUID `6ebb082197c18964fb2773a208cab67d` | One-frame, non-loop Dash pose | Same sprite sheet | Manual transfer candidate/runtime dependency | ASSET-VERIFIED |
| `Assets/Visuals/Player/SpriteCharacter_MC.png` + `.meta` | 2960×80 sliced sheet (37 serialized 80×80 slices; importer also retains one stale `_37` internal-name entry), GUID `5d777c17edf51f647ba4767cda7e76cc` | All seven clips' sprite source | Multiple-sprite import, 32 PPU, point filtering, mipmaps off | Mandatory manual transfer dependency | ASSET-VERIFIED PNG header/importer metadata |
| `Assets/MovementLab/Generated/WhiteSprite.asset` / `WhiteSprite.sprite.asset` + metas | generated 1×1 platform visual source | Environment only | Scene platforms | Optional lab asset; not needed for movement migration | ASSET-VERIFIED |
| `Assets/InputSystem_Actions.inputactions` + `.meta` | project action asset | Project template input map | Registered globally but unused by lab scripts/setup | Not a Movement Lab dependency; target mapping requires decision | SOURCE/ASSET-VERIFIED reference search |

No `.overrideController`, avatar, avatar mask, sprite atlas, custom material asset, physics material, movement preset asset, or player prefab was found. The scene SpriteRenderer's material GUID is not backed by an asset under `Assets`; it appears to be a built-in/package render material. Its exact package asset name is **UNVERIFIED**, and clips do not reference it.

### Principal scene hierarchy and serialized setup

```text
Apprentice Player  (Untagged, layer Default, position -8, 0.55, 0)
  Transform
  LabRespawn
  MovementDiagnostics
  MovementMotor
  MovementInputCollector
  Rigidbody (3D)
  CapsuleCollider (3D)
  MovementAnimationPresenter
  Capsule Visual  (local position 0, 0.5, 0; scale 1)
    Transform
    SpriteRenderer (sorting order 10, authored flipX false)
    Animator (active controller; root motion false; no Avatar)

Environment
  Runway / Gap Landing / Elevated Landing / High Return / Lower Recovery
    SpriteRenderer + BoxCollider (3D), Default layer, no physics material

Main Camera
  Camera + AudioListener + SideViewCameraFollow(target = Apprentice Player)
```

Player Rigidbody serialization: mass 1, linear damping 0, angular damping 0.05, dynamic, gravity off, interpolation on, continuous collision detection, constraints value 120 (freeze Z position and all rotations). `Awake()` reasserts gravity/interpolation/collision/constraints (`MovementMotor.cs:84-97`). Capsule: radius 0.5, height 1.5, Y direction, center `(0,0.25,0)`, non-trigger. Ground layer mask is all 32 layers; all current objects are Default/Untagged.

## E. Runtime Behavior and State-Transition Traces

### Ground start, acceleration, braking, and reverse

Call chain: `MovementInputCollector.Update` → `Horizontal` (`A/D` or arrows, right-left) → `MovementMotor.FixedUpdate` → grounded branch → `CalculateGroundVelocity` → final `Rigidbody.linearVelocity` (`MovementInputCollector.cs:19-37`; `MovementMotor.cs:174-191,284-322`).

- Input magnitude is effectively `-1`, `0`, or `1`; simultaneous left/right cancels.
- From rest/current speed to signed `EffectiveMaxSpeed`, the motor captures a transition start and target and evaluates either the linear or eased normalized curve over `groundResponseTime`. Curve output is clamped and prevented from moving backward.
- Releasing input uses constant braking `vMax²/(2*groundStopDistance)`.
- Opposite input first brakes toward zero; only a later tick begins acceleration toward the opposite maximum. Facing, however, follows latest nonzero input once magnitude reaches 0.1, not current velocity.
- Runtime preset or curve changes do not directly assign velocity. A curve toggle invalidates the current transition so the next tick restarts from actual velocity (`MovementMotor.cs:386-398`).

### Ground → Jump → guided rise → apex → fall → landing

Call chain: Space press/release timestamps in `MovementInputCollector.Update` → fixed-step `HasBufferedJump`/`ConsumeJump` → `velocity.y = JumpSpeed` and Jump event sequence increment → airborne X through `CalculateAirVelocity` → `ApplyNormalGravity` → ground capsule probe → landing sequence/resource reset → presenter event/state selection.

1. A fresh Space press creates or refreshes one queued request. Held state is sampled separately (`MovementInputCollector.cs:43-55`).
2. A fixed tick may launch only if request age ≤ buffer and `_grounded || hasCoyote`. Launch sets Y to derived 10 u/s, clears grounding/coyote, records `_jumpedSinceGround`, and increments `JumpEventSequence` (`MovementMotor.cs:130-143`).
3. In air, horizontal input moves X toward signed max using forward acceleration 16 at base speed or reverse acceleration 12; neutral decelerates by 2. These accelerations scale with `EffectiveMaxSpeed/6` (`:333-343`).
4. Held rise applies base derived gravity ≈27.78 u/s². Release during rise activates multiplier 2.2. Falling uses multiplier 1.3, so downward acceleration ≈36.11 u/s² (`:194-204`; `MovementProfile.cs:96-97`).
5. Ground probing refuses grounded while Y > 0.05, then uses a short downward 3D capsule cast. A valid surface needs normal Y ≥ cos(50°), must not be self, and triggers are ignored (`MovementMotor.cs:345-366`).
6. First false→true contact increments `LandingEventSequence`; grounded resets Jump gate, air Dash, Flight active state, and Flight budget. Negative Y is clamped to zero in the baseline branch (`:107-125,179-187`).
7. Presenter shows JumpEnter while the accepted-jump visual is active and vertical speed is at least `-0.05`, then Fall. A real landing holds GroundFall for the scene's 0.14 s, then Ground Locomotion (`MovementAnimationPresenter.cs:99-160`; scene `:469-471`).

### Coyote-time Jump and buffered Jump

- Walking off ground without having jumped sets coyote expiry to now + 0.1 s. One jump remains possible until expiry (`MovementMotor.cs:122-135`). A launched jump clears the expiry and `_jumpedSinceGround` prevents renewal.
- A press is buffered for 0.12 s using `Time.timeAsDouble`; an expired request is cleared on query (`MovementInputCollector.cs:57-67`).
- If press and release both occurred before an eligible landing/launch, `ConsumeJump` reports `releasedSincePress`; launch still occurs at full initial speed but begins with early-release gravity (`:69-77`; motor `:135-143`).
- If landing and accepted buffered jump occur in the same fixed step, the motor records both counters, but presenter gives Jump priority and clears the landing visual (`MovementAnimationPresenter.cs:99-124`).

### Variable jump height

On a rising tick where Space is not held, `_earlyReleaseActive` becomes true. Early-release gravity replaces normal rising gravity with 2.2×; it does not stack with descending gravity. The flag clears after grounded negative Y is clamped. This changes the remainder of the arc, not the initial launch velocity (`MovementMotor.cs:194-204`).

### Ground Dash and aerial Dash

Call chain: Left Shift edge → queued Dash request → `TryStartDash` → fixed ticks `ApplyCommittedDash` → time expiry, wall interruption, ability toggle, air-Dash toggle, or respawn ends/interrupts it (`MovementInputCollector.cs:40-41,85-94`; `MovementMotor.cs:145-163,220-282,400-459`).

- Admission requires Dash enabled, no active Dash, cooldown elapsed, and—if airborne—air Dash allowed and not already used this airtime.
- Direction snapshots fresh horizontal intent ≥0.1; otherwise it uses latest remembered nonzero facing. With neither, admission fails.
- Speed snapshots `baseDashSpeed * EffectiveMaxSpeed/baseMaxSpeed`; effective scene base is 8 u/s. Direction and speed do not change during Dash even if input or preset changes.
- Active duration is 0.2 s. Each active tick sets Y to exactly zero and X to committed speed. Steering, gravity, Flight motion, and Flight budget consumption are suspended.
- A forward `Rigidbody.SweepTest` of next travel distance + 3D default contact offset interrupts on sufficiently opposing wall normal (`dot < -0.5`), sets X zero for that tick, and records reason.
- Air Dash marks one use until actual grounding. There is no separate ground/air animation state.
- End does **not** restore pre-Dash Y. On the first post-Dash baseline tick gravity resumes from zero, or held eligible Flight resumes. `dashRecoveryReference` is telemetry only and never locks control. Cooldown begins at activation, not at exit.
- A Dash request is consumed even when admission rejects it. Disabling Dash clears queued requests and interrupts active Dash.

### Flight start, navigation, exhaustion, and reset

Call chain: held F plus continuous axes → each non-Dash fixed tick computes `_flightActive = enabled && !grounded && held && budget>0` → `ApplyFlight` → budget decrement (`MovementMotor.cs:164-171,206-218`).

- Flight can begin in any airborne state; there is no separate unlock, start edge, or minimum altitude.
- Horizontal target is input × effective max × 1.0; response uses `horizontalMax/groundResponseTime`. Vertical target is input × 3 u/s and responds at `3/0.25 = 12 u/s²`.
- Gravity is suspended while Flight is active. Neutral vertical input moves Y toward zero.
- Budget decrements only during active Flight, effective scene budget 2.5 s. Releasing F pauses remaining budget. Dash forces Flight inactive and pauses budget.
- At budget zero, held Flight becomes inactive and baseline air/gravity resumes. Actual grounded contact resets budget to 2.5 s every grounded fixed tick. Respawn also resets it.

### Capability competition and edge cases

The implemented physics priority is **accepted Jump state update first; active Dash > eligible held Flight > ordinary ground/air plus gravity**. Dash suppresses Flight; Flight suppresses normal air steering/gravity; neither grants another Jump. A same-tick Jump and Dash can result in an air Dash because Jump clears grounded before Dash admission. Landing happens before capability resolution and resets air resources; an active Dash can still be applied after a grounded probe because Dash has priority. Exact contact experience is **UNVERIFIED** without Play Mode.

Input cleanup caveat: there is no `OnDisable`, `OnApplicationFocus`, or action-map enable/disable lifecycle. If no keyboard exists, continuous values/holds clear, but already queued Jump/Dash requests are not explicitly cleared. Gamepad is unsupported by the Lab collector despite the project action asset containing template mappings. These are migration hazards, not authorization to change source.

### Live movement adjustment

`MovementDiagnostics.Update` maps 1–4 to speed multipliers 0.75/1/1.25/1.5, C to Linear/Eased response, 5 to Dash toggle, and 6 to Flight toggle; IMGUI buttons provide the same controls plus air-Dash toggle (`MovementDiagnostics.cs:22-35,67-84`). Presets change top speed, air acceleration scale, Flight horizontal maximum/acceleration, and future Dash speed. Jump arc and vertical Flight values do not scale. No persistence writes the runtime selection back to assets.

### Visual facing and animation selection

- Effective facing is latched Dash direction while Dashing, otherwise latest horizontal intent whose magnitude reached 0.1 (`MovementMotor.cs:70,127-129,247-255`).
- Presenter changes only child `SpriteRenderer.flipX`, XORed with its authored starting flip; scene `artFacesRightByDefault = true` and authored flip is false (`MovementAnimationPresenter.cs:171-203`; scene `:466-470,924-927`). It never flips root scale/collider.
- Actual priority is: **Dash > active Fly > respawn locomotion grace > grounded GroundFall/locomotion > airborne JumpEnter/Fall** (`MovementAnimationPresenter.cs:147-160`). This is more precise than the shorthand Dash > Fly > Jump/Fall > landing > ground: grounding gates GroundFall and locomotion.
- Dash/Flight clear stale Jump/landing presentation. Descent below -0.05 clears JumpEnter. Respawn forces 0.1 s locomotion grace.
- The presenter sets floats/bools every Update, resets the two trigger parameters, and directly cross-fades by full state path only when desired state changes. The repaired controller has zero transitions, so the presenter is sole transition owner.

## F. Effective Movement Tuning and Serialization

Precedence for this setup is **scene override > C# initializer**. There is no profile asset or prefab override. Runtime diagnostics can temporarily change preset, response mode, and capability toggles; those changes are not serialized.

| Setting | C# default | Effective scene value | Units/notes | Source |
|---|---:|---:|---|---|
| Base max speed | 6 | 6 | u/s at 1× | `MovementProfile.cs:17`; scene `:313` |
| Speed preset | index 1 | index 1 = 1.00× | runtime choices 0.75/1/1.25/1.5 | `MovementMotor.cs:8,14,60`; scene `:384` |
| Effective max choices | derived | 4.5 / 6 / 7.5 / 9 | u/s | SOURCE-VERIFIED derivation |
| Ground response time | 0.12 | 0.12 | s | profile `:20`; scene `:314` |
| Ground stop distance | 0.277 | 0.277 | units; base braking ≈64.98 u/s² | profile `:23`; scene `:315`; motor `:290` |
| Response curve | Linear default | Linear, mode 0 | keys (0,0)→(1,1), slopes 1 | scene `:316-339,385` |
| Alternate curve | EaseInOut | same | keys (0,0)→(1,1), endpoint slopes 0 | scene `:340-363` |
| Air forward acceleration | 16 | 16 | u/s² at 6 u/s preset; scales with preset | profile `:33`; scene `:364`; motor `:335-342` |
| Air reverse acceleration | 12 | 12 | u/s² at base; scales | profile `:36`; scene `:365` |
| Air neutral deceleration | 2 | 2 | u/s² at base; scales | profile `:39`; scene `:366` |
| Jump height design input | 1.8 | 1.8 | Unity units; ideal held arc | profile `:43`; scene `:367` |
| Time to apex | 0.36 | 0.36 | s; ideal held arc | profile `:46`; scene `:368` |
| Derived Jump speed | 10 | 10 | u/s | profile `:97` |
| Derived rising gravity | 27.778 | 27.778 | u/s², manually integrated | profile `:96` |
| Descending gravity multiplier | 1.3 | 1.3 | ≈36.111 u/s² | profile `:49`; scene `:369` |
| Early-release multiplier | 2.2 | 2.2 | ≈61.111 u/s² while rising | profile `:52`; scene `:370` |
| Coyote time | 0.10 | 0.10 | s / 100 ms | profile `:56`; scene `:371` |
| Jump buffer | 0.12 | 0.12 | s / 120 ms | profile `:59`; scene `:372` |
| Max ground angle | 50 | 50 | degrees | profile `:62`; scene `:373` |
| Ground probe distance | 0.08 | 0.08 | units | profile `:65`; scene `:374` |
| Base Dash speed | **12** | **8** | u/s at 1×; scene overrides source/README | profile `:69`; scene `:375` |
| Dash duration | 0.20 | 0.20 | s | profile `:72`; scene `:376` |
| Dash recovery reference | 0.10 | 0.10 | s, diagnostics only | profile `:75`; scene `:377`; motor `:430-433` |
| Dash cooldown | 0.35 | 0.35 | s from activation | profile `:78`; scene `:378` |
| Dash direction threshold | 0.10 | 0.10 | normalized input | profile `:81`; scene `:379` |
| Dash enabled | false | false | runtime toggle 5/UI | motor `:18`; scene `:386` |
| Air Dash allowed | true | true | one per airtime | motor `:20`; scene `:388` |
| Flight budget | **1.0** | **2.5** | active seconds; scene overrides default | profile `:85`; scene `:380` |
| Flight horizontal multiplier | 1.0 | 1.0 | × effective ground max | profile `:88`; scene `:381` |
| Flight vertical speed | 3 | 3 | u/s | profile `:91`; scene `:382` |
| Flight vertical response | 0.25 | 0.25 | s | profile `:94`; scene `:383` |
| Flight enabled | false | false | runtime toggle 6/UI | motor `:19`; scene `:387` |
| Animation cross-fade | 0.05 | 0.05 | s fixed time | presenter `:35`; scene `:469` |
| Landing visual | **0.12** | **0.14** | s; scene overrides default | presenter `:36`; scene `:470` |
| Fall dead zone | 0.05 | 0.05 | u/s vertical | presenter `:37`; scene `:471` |

Discrepancy: README line 23 documents a 12 u/s Dash contract, but the authoritative scene serialization is 8. The report treats 8 u/s as effective on-disk setup and 12 as a C# default/documented-only claim. Likewise, effective Flight budget and landing visual differ from their initializers. No evidence proves any preset or value was manually validated across all speeds.

## G. Animation/Animator Manual Transfer Package

### Exact transfer set

Copy together, preserving folder `.meta` files where practical:

1. `Assets/MovementLab/Animations/MovementLabAnimator.controller` and `.meta`.
2. All seven `Anm_*.anim` files listed in section D and each `.meta`.
3. `Assets/Visuals/Player/SpriteCharacter_MC.png` and `.meta`.
4. `MovementAnimationPresenter.cs` is a behavioral dependency only if the target adopts its presenter ownership model; otherwise reproduce its state/facing contract in the target presenter.

Do **not** substitute `MovementLabAnimator_BeforeP03_1.controller`; it contains 13 competing transitions. It is a backup, not the active package.

### Controller structure

- One layer: `Base Layer`, weight 1, no Avatar mask.
- Default state: `Ground Locomotion`.
- States: `Ground Locomotion`, `JumpEnter`, `Fall`, `GroundFall`, `Fly`, `Dash`.
- `Ground Locomotion` motion: 1D Blend Tree `Idle Moving 1D`, parameter `SpeedNormalized`, thresholds 0 (`Anm_Idle`) and 1 (`Anm_Moving`).
- All state transition arrays are empty. There are no Any State or entry-condition transitions beyond Unity's default entry selection.
- Parameters: `SpeedNormalized` Float; `Grounded` Bool; `VerticalSpeed` Float; `Dashing` Bool; `Flying` Bool; `JumpStarted` Trigger; `Landed` Trigger. Presenter sets the floats/bools but resets, rather than sets, triggers in 03.1.
- Presenter depends on exact full paths `Base Layer.Ground Locomotion`, `.JumpEnter`, `.Fall`, `.GroundFall`, `.Fly`, `.Dash` (`MovementAnimationPresenter.cs:58-64,163-168,215-225`).
- Root motion is disabled both in scene and presenter. No Avatar is assigned.

### Clip bindings and dependencies

Every clip binds `SpriteRenderer.m_Sprite` (`classID 212`) at an **empty transform path**. Therefore the Animator must be on the same GameObject as the SpriteRenderer it animates. The source hierarchy satisfies this on `Capsule Visual`. If the target Animator lives above/below the renderer, bindings will not resolve until the target asset/hierarchy is deliberately adapted.

| Clip | Loop | Duration in YAML | Sprite slices |
|---|---|---:|---|
| Idle | yes | 0.51666665 s | `SpriteCharacter_MC_0..3` |
| Moving | yes | 0.51666665 s | `_4..7` |
| Dash | no | 0.016666668 s | `_9` |
| Fly | yes | 0.51666665 s | `_16..19` |
| JumpEnter | no | 0.016666668 s | `_34` |
| Fall | no | 0.016666668 s | `_35` |
| GroundFall | no | 0.016666668 s | `_36` |

All use sample rate 60 and contain no Animation Events. They contain no transform, scale, rotation, or float curves. There is no script-method event dependency.

Sprite importer requirements: GUID `5d777...`, Multiple mode, 32 pixels/unit, 80×80 slices, point filtering (`filterMode: 0`), mipmaps disabled, sRGB/alpha transparency enabled. The clips reference sprite sub-assets by stable internal file IDs, so copying the PNG without its `.meta` can break every clip reference even if filenames match.

### Safe manual-transfer checks

- Copy source asset plus `.meta` before importing dependent controller/clips, or move the entire package together.
- Confirm target repository has no existing asset using any source GUID; resolve collisions deliberately rather than allowing silent reference rebinding.
- After import, inspect every controller motion and every clip's sprite curve for `Missing` references.
- Ensure Animator and SpriteRenderer share one GameObject, or adapt clip paths in a separately authorized task.
- Confirm the target has one transition owner. A transitionless controller requires presenter cross-fades; adding legacy transitions while retaining presenter cross-fades creates competition.
- Preserve state/parameter spelling and types or change the presenter and controller together.
- Keep `applyRootMotion = false`; verify clips remain sprite-only.
- The scene's renderer material is not part of the clip/controller dependency chain. Choose a target-compatible sprite material rather than copying an unidentified built-in/package reference blindly.

## H. Main-Project Integration Hypotheses and Risks

These are source-side classifications only. The named main-project contracts in the audit brief were not inspected and are not asserted to exist in this Lab.

| Source concern | Preliminary classification | Risk | Later audit question |
|---|---|---:|---|
| Ground/jump/air formulas and admission rules | Implement through/adapt to existing motor and `IMovementActuator` | High | Who is the sole Rigidbody/velocity/gravity writer? |
| `MovementInputCollector` direct polling | Adapt to `PlayerInputDriver`; do not copy as second authority | High | How are press, release, held, buffer timestamps, disable, and focus loss represented? |
| Inline `MovementProfile` | Adapt values/schema to target config ownership | Medium | ScriptableObject, component fields, authored stats, or data table? |
| 3D Rigidbody/Collider/Physics queries | Requires decision | Critical | Does target use 2D or 3D physics, and what contact/grounding contracts exist? |
| Dash | Experimental; adapt only if approved | High | Target ability/resource/cancel ownership, collision rules, permission during attacks? |
| Flight | Experimental; adapt only if approved | High | Target eligibility/resource model and permission during attacks? |
| Presenter logic | Adapt to existing animation owner | High | Who owns Animator parameters/state transitions/facing? |
| Controller + seven clips + sheet | Manual transfer asset package | Medium | Can target hierarchy satisfy empty-path SpriteRenderer bindings? |
| Diagnostics, respawn, camera | Lab-only and omitted by default | Low | Are equivalent target debug/respawn/camera systems already present? |
| Editor builders/generator | Optional/omit | Low | Is one-time content tooling wanted in main repository? |
| Input action asset | Leave behind | Medium | Which target actions and device schemes replace direct keyboard polling? |

### Significant hazards

1. **Critical — physics dimension mismatch:** source uses 3D physics despite 2D visuals. A Rigidbody2D target cannot receive these types/queries verbatim.
2. **Critical — competing authority:** copying `MovementMotor` beside `LocomotionComponent`/existing actuator could produce duplicate velocity writes and double gravity.
3. **High — input duplication/lifecycle:** direct `Keyboard.current` bypasses action maps, gamepad, remapping, enable/disable, focus cleanup, and target gameplay gating.
4. **High — animation competition:** a transitionless controller depends on presenter-directed cross-fades. Existing target transitions or a second presenter could fight it.
5. **High — serialized-default drift:** source initializers/README differ from scene values (Dash 12→8, Flight 1→2.5, landing 0.12→0.14). Copying code alone changes behavior.
6. **High — Movement × Weapon ownership:** source has no Combat/Entity/UAO coupling. Later integration must map Free/Slowed/Stopped restrictions without equating locomotion recovery with attack cancel/readiness. Jump, Dash, and Flight permissions require separate target decisions.
7. **Medium — asset binding/GUID loss:** clips depend on sprite subasset internal IDs and empty transform path. Missing `.meta` or hierarchy mismatch breaks visuals.
8. **Medium — event ordering:** Jump resolves before Dash and may convert same-tick Dash to air Dash; target scheduling could change this.
9. **Medium — ground/resource semantics:** only actual ground probe resets air Dash and Flight. Target contact callbacks or slopes may not match.
10. **Medium — mutable runtime tuning:** speed changes alter several derived capabilities but not current Dash latch or jump arc. Target stat modifiers must preserve intended scope.

### Required target contracts for MLAB-MIG-01

Inspect the actual definitions and call sites for `PlayerInputDriver`, `LocomotionComponent`, `IMovementActuator`, Jump interfaces, player Rigidbody/collider/ground detector, ability/state gating, animation presenter/controller, facing owner, character prefab hierarchy, stats/tuning data, respawn, camera, assembly definitions, input actions, Combat/Entity/UAO restrictions, and offensive recovery state. Determine update order and exactly which component writes position/velocity/gravity before drafting any patch.

## I. Manual Verification Checklist for the Later Migration

No Unity automated tests are prescribed. All checks below are human-performed Play Mode checks and should record build/scene, settings, expected/actual result, and video or notes where useful.

### Applicable to the current Lab as source-baseline capture

- [ ] With Dash/Flight off, verify start, sustained speed, release braking, and reversal at each 0.75/1/1.25/1.5 preset in both curve modes.
- [ ] Verify held Jump height/arc, tap short-hop, guided forward/reverse/neutral air steering, apex, faster fall, landing continuity, and ceiling contact.
- [ ] Verify coyote Jump near 100 ms and buffered Jump near 120 ms, including press-release-before-landing and same-tick landing relaunch.
- [ ] Toggle Dash on: verify direction fallback, 8 u/s scene-effective speed at 1×, preset scaling, 0.2 s commitment, cooldown, wall interruption, ledge behavior, one air Dash per airtime, and no restored pre-Dash Y.
- [ ] Toggle Flight on: verify airborne-only start, 2.5 s active budget, pause on release/Dash, four-axis navigation, exhaustion, fall transition, and grounded reset.
- [ ] Verify Dash > Flight > baseline competition, including Fly→Dash→Fly only when still held/eligible and Jump+Dash same-tick behavior.
- [ ] Verify visual priority, Idle/Moving blend, single JumpEnter, descent Fall, 0.14 s GroundFall, stable Fly, shared Dash, left/right facing, and no root/collider flip.
- [ ] Verify reset with R and fall threshold clears active states and presentation without stale inputs.
- [ ] Record feel observations separately from code conformance; no source evidence establishes that all speeds are accepted.

### Post-migration checks in the main project

- [ ] Repeat all applicable baseline checks against the target's actual physics dimension, timestep, layers, slopes, ceilings, walls, and player prefab.
- [ ] Verify exactly one input authority, one movement/gravity writer, one ground owner, one facing owner, and one animation transition owner.
- [ ] Verify keyboard and target-supported gamepad/remapping, input disable/reenable, pause, focus loss, death, scene transition, and respawn cleanup.
- [ ] Verify copied clips have no missing sprites, controller has no missing motions, Animator/renderer binding path is valid, and root motion remains off.
- [ ] Verify Free attacks permit normal locomotion; Slowed attacks apply the authored modifier; Stopped attacks suppress movement as designed.
- [ ] After attack release, verify normal locomotion and eligible Jump can return during offensive recovery without granting attack cancel or renewed offensive readiness.
- [ ] Verify Dash and Flight permissions independently in startup/active/recovery states; do not infer permission from Jump or ordinary locomotion.
- [ ] Verify movement continuity when restrictions change, with no stored input causing unintended Dash/Jump/Flight.

## J. Open Questions and Next-Step Handoff

### Source information still missing or unverified

1. No Git metadata is available, so branch, commit, diff, and provenance cannot be reported.
2. No human Play Mode session accompanied this audit; behavior/feel and “accepted” status remain unverified.
3. The exact identity of the scene's built-in/package SpriteRenderer material GUID was not resolved; it is not a clip dependency.
4. There is no evidence explaining why scene Dash speed, Flight budget, and landing visual override current code/README defaults; preserve the scene-effective baseline until a human decides otherwise.
5. No source implements Movement × Weapon restrictions, gamepad input, action-map lifecycle, invulnerability, attack cancel, or offensive readiness.

### MLAB-MIG-01 inspection list

- Target Unity/package/physics versions and assembly boundaries.
- Player scene/prefab hierarchy, Rigidbody type, colliders, layers, physics materials, fixed timestep, ground/slope/ceiling detection.
- Complete source and call sites for `PlayerInputDriver`, `LocomotionComponent`, `IMovementActuator`, and Jump interfaces.
- Existing velocity/gravity/stat modifier writers and their Update/FixedUpdate/order contracts.
- Target InputActionAsset, action phases, device schemes, buffering, disable/focus/death cleanup.
- Target movement tuning assets and precedence rules.
- Target animation controller/presenter, parameter/state hashes, facing and SpriteRenderer hierarchy.
- Combat/Entity/UAO state machine and actual Free/Slowed/Stopped and offensive-recovery contracts.
- Dash/Flight product decision and permission/resource interfaces.
- Respawn, camera, save/load, networking (if any), and debug tooling that might interact with movement.

**Integration Readiness: `SOURCE INVENTORY COMPLETE`.** The accessible Movement Lab source, active scene setup, serialized effective tuning, controller, clips, sprite dependency, runtime priority, and source-side risks have been inventoried sufficiently for a separate target-project audit and migration-planning task. Readiness does **not** mean implementation-ready: MLAB-MIG-01 must inspect the target contracts, resolve 3D-versus-2D physics and ownership, obtain human baseline evidence, and decide whether experimental Dash/Flight are in scope.
