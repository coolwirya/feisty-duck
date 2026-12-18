<div align="center">

# 🦆 Feisty Duck

**A cartoon duck that lives on your Windows desktop, watches your webcam, and loses its mind when someone who isn't you looks at your screen.**

*An anti-shoulder-surfing desktop pet for Windows: face recognition, gaze detection, a webcam privacy guard and a very rude duck. Turn it into any character you like with ChatGPT or Claude.*

<img src="docs/images/demo.gif" alt="Feisty Duck doing 'I'm watching you', pointing, then shaking its fist with steam coming out of its head" width="320">

![Platform](https://img.shields.io/badge/platform-Windows%2010%2F11-0078D6)
![.NET](https://img.shields.io/badge/.NET-10-512BD4)
![UI](https://img.shields.io/badge/UI-WPF-5C2D91)
![License](https://img.shields.io/badge/license-MIT-green)
![Runs offline](https://img.shields.io/badge/runs-100%25%20offline-success)
![Characters](https://img.shields.io/badge/characters-make%20your%20own%20with%20AI-ff9f1c)
![Attitude](https://img.shields.io/badge/attitude-feisty-red)

</div>

![Feisty Duck on an empty Windows desktop, pointing and saying "I'm watching you."](docs/images/hero.png)

## 🚀 Quick install (no .NET needed)

1. **[Download FeistyDuck-win-x64.zip](https://github.com/coolwirya/feisty-duck/releases/latest/download/FeistyDuck-win-x64.zip)**
2. Unzip it anywhere (for example `C:\Apps\FeistyDuck`) and run **FeistyDuck.exe**.
3. Register your face when it asks. Done. 🦆

> Windows may show **"Windows protected your PC"** because the app isn't code-signed: click **More info → Run anyway**.
> I never upload an exe by hand. GitHub Actions builds every release from this source code, and each one comes with a
> SHA-256 checksum and a build attestation you can check yourself:
> `gh attestation verify FeistyDuck-win-x64.zip --repo coolwirya/feisty-duck`

Prefer to build it yourself? See [Getting started](#getting-started).

### 👋 Hi, I'm Ismail

I made Feisty Duck because I got tired of feeling eyes on my screen. You know the feeling: someone behind you, "just
looking", while you're reading something personal. I didn't want a boring privacy tool. I wanted something that
**notices** and **reacts**: a small, rude, extremely loyal duck that leaves me alone and goes absolutely feral at
anyone else.

It runs **100% on your own PC**: no cloud, no account, no telemetry. I've tried to be honest in this README about what
it does well, what it doesn't, and exactly what it does with your camera. If you build something fun with it (a new
character, a new gesture, a better gaze model), I'd love to see it.

> **About the pictures here.** I render every image from the app's real drawing code and real windows, composited onto a
> simulated, empty Windows desktop by [`tools/DocShots`](tools/DocShots). No mock-ups. And no real people: the "snooper"
> photos are labelled illustrations (silhouettes), and so is the camera preview.

---

## Contents

- [Quick install (no .NET needed)](#-quick-install-no-net-needed)
- [What it does](#what-it-does)
- [Features in detail](#features-in-detail)
- [Make your own character (with ChatGPT or Claude)](#make-your-own-character-with-chatgpt-or-claude)
- [How it works](#how-it-works)
- [Getting started](#getting-started)
- [Configuration (`appsettings.json`)](#configuration-appsettingsjson)
- [Privacy and data: exactly what it does with your camera](#privacy-and-data-exactly-what-it-does-with-your-camera)
- [Accuracy and known limitations](#accuracy-and-known-limitations)
- [Performance](#performance)
- [Troubleshooting](#troubleshooting)
- [Project structure](#project-structure)
- [Building and contributing](#building-and-contributing)
- [License and third-party components](#license-and-third-party-components)
- [Keywords (for the search engines)](#keywords-for-the-search-engines)

---

## What it does

| While you're at your desk | When you walk away | When someone snoops |
|---|---|---|
| The duck stays calm and never talks over your work, but it says **"Hi Ahmed!"** to friends who look at your screen, and **"Hi stranger!"** to everyone else. Stare too long and it warns, gets angry, then lets it go. | After `AwaySeconds` it puts on a security cap and goes on **guard duty**. It can also lock Windows. | Anyone it doesn't recognize who **looks at your screen for more than a second** gets glared at, pointed at and yelled at. And photographed, if you switch that on (it's **off by default**). |

- 🦆 **An animated cartoon duck** with 12+ gestures: "I'm watching you" (two fingers to its eyes, then at you), finger wag, fist shaking, boxing, beckoning, "talk to the wing", puffing up, a stomping tantrum with steam.
- 🙂 **It knows you, and your friends.** A guided face registration (about 15 seconds) teaches it what you look like, stored locally as numbers only (no photos). Register yourself as an **owner** and others as **friends**.
- 👋 **Hi stranger:** greets friends by name and strangers with a cheeky hello, then a staring ladder: *"Okay Ahmed, that's enough."* → *"LAST warning!"* → tantrum → *"Fine. Stare. See if I care."*
- ☑️ **Features menu:** right-click the duck → **Features** to switch things on and off with a tick, while it runs.
- 🎨 **Make your own character with ChatGPT or Claude**: one copy button, one paste, and the duck becomes a grumpy cat, a robot, a dragon in a hoodie... with every animation still working, and lines that fit its own nature (a robot doesn't complain about its feathers).
- 📤 **Share characters:** copy a character or save it as a file, send it to a friend, and they paste it or drop it on their duck.
- 🎭 **A lock show** before it locks your PC: curtains close, a goodbye wave, falling asleep, or a 3-2-1 countdown. And it **never locks while you're typing**.
- 👀 **It only reacts to people looking at the screen**, not people walking past, looking at their phone, or looking somewhere else. Up close it reads their **eyes** (iris), not just their head.
- 📸 **"Gatcha!" photos** (optional, **off by default**): one zoomed-in photo per incident, saved next to the exe, with a clickable polaroid pop-up. Check your country's and company's rules [before you turn it on](#6-gatcha-photos).
- 🔒 **Optional auto-lock** when you've been gone a while.
- 📏 **Camera check**: measures your webcam and tells you how far it can reliably see.
- ⚙️ **One settings file** with comments, applied live.
- 🔌 **Fully offline.** Nothing is uploaded, no accounts, no telemetry.

---

## Features in detail

### 1. The duck

![All gestures](docs/images/gestures.png)

- **Lives on top of your desktop** in a transparent, always-on-top window. Only the duck itself is clickable. Clicks on the empty space around it go straight through to your apps, and it **never takes keyboard focus**.
- **Drag it anywhere.** It complains while you carry it, and remembers where you dropped it. Clicking it without dragging counts as a poke ("No poking!").
- **Right-click** the duck (or use the tray icon) for the menu.
- **Three sizes:** `Small`, `Medium`, `Large`.
- **Faces the snooper.** It turns to the side the person is on, looks at them with its pupils and head, and points at them.
- **No sounds.** It's visual only.

<img src="docs/images/dragged.png" alt="Dragging the duck: HEY! PUT ME DOWN!" width="640">

#### Gestures and when they happen

The duck escalates the longer a snooper keeps looking:

| Time a snooper keeps looking | What the duck does |
|---|---|
| **First second** | Nothing yet. A glance never counts. |
| **Caught** | With *Hi stranger* on: waves and says hi (*"Hi Ahmed!"*, *"Hi stranger!"*). Otherwise: hops, then *"I'm watching you"* (two fingers to its eyes, then at the snooper) or puffs up (*"You lookin' at me?"*). On guard duty, a gatcha photo is taken (strangers only, and only if you switched `GatchaPhotos` on). |
| **Up to 10 s** | Finger wag, beckoning (*"Come closer... I dare you."*), puffing up, *"I see you, Ahmed."* |
| **10 s** | *"Okay Ahmed, that's enough."* |
| **15 s** | *"Seriously. Eyes off."* / *"This screen is NOT a TV."* |
| **20 s** | *"LAST warning!"* / *"I'm counting to three. ONE..."* |
| **25 s** | Pissed: *"THAT'S IT!!"*, full tantrum (stomping, flapping, steam, red face), fist shaking, boxing |
| **~34 s** | **Lets it go:** sighs, turns away, hands on hips: *"Fine. Stare. See if I care."* That person is left alone for 3 minutes (or until they leave and come back). |
| **Very close** (face fills ~30% of the frame) | *"BACK UP!!"* / *"Personal space!!"* |
| **They leave** (after watching 3 s +) | Hands on hips, gloats: *"Yeah, keep walking!"* |

When nobody is around it idles: taps its foot, yawns, preens.
While you're there it's silent: no speech bubbles at you.

All gestures can be triggered manually from **menu → Make it do…** (handy for showing it off).

#### Hi stranger 👋

![Hi stranger: hello, that's enough, last warning, tantrum, let it go](docs/images/hi-stranger.png)

With `"HiStranger": true` (the default), the duck greets **whoever looks at your screen**, even while you're sitting there:
- **Registered friends** by name, with a random greeting: *"Hi Ahmed!"*, *"Oh look, it's Ahmed!"*, *"Ahmed! My favourite snoop."*, *"Ahmed! I didn't see you there. (I did.)"*, *"Ahmed! Did you bring snacks?"*...
- **Strangers** with a cheeky hello: *"Hi stranger!"*, *"Hey you. Yes, YOU."*, *"Who are you and why are you HERE?"*, *"Greetings, mysterious human."*...
- Then the **staring ladder** above: 10 s *that's enough*, 15 s *seriously*, 20 s *last warning*, 25 s *pissed*, and at ~34 s it **lets it go** and leaves that person alone for 3 minutes.
- When a friend walks off: *"Bye Ahmed!"* / *"Come back with snacks, Ahmed!"*
- **Owners** (you) are never greeted or warned. **Friends are never photographed.** Gatcha photos (off by default) are only for strangers while the duck is on guard duty.
- The same "looking at the screen" rule applies: a glance under a second never triggers anything.

### 2. Recognizing you (face registration)

![Registration window with camera check](docs/images/registration.png)

- **First run** opens the **Face registration** window automatically. You type a name, choose **who this is**, and follow 3 guided steps:
  1. look at the screen as you normally sit (8 samples)
  2. turn your head a little each way (8 samples)
  3. tilt your chin up and down (6 samples)
- It stores **22 face templates**. Each is 128 numbers produced by a face-recognition model. **No images are stored.**
- **Owner or friend:**
  - **Me / an owner:** the duck guards for them, never bothers them, and goes on guard duty when they leave. Registering an owner also measures how they look at *this* screen (head tilt, iris position, eye openness).
  - **A friend:** recognized and greeted by name (*"Hi Ahmed!"*), warned if they stare, never photographed. Friends don't count as "the boss being here".
- **Several people** can be registered (partner, kids, colleagues), each marked *Owner* or *Friend* in the list, and removed at any time.
- **Live check:** the window shows whether the person in front of the camera is recognized, and how strongly.
- **Safeguards during capture:**
  - only one face may be in view
  - the face must be big enough
  - if a different person swaps in half-way, those samples are rejected

**How the decision is made:**
- Each face the camera sees is matched against all stored templates (cosine similarity).
- A match of **≥ 0.38** counts as "you". OpenCV's published reference threshold for this model is 0.363.
- The verdict is a **majority vote of the last 5 checks**, with ties going to "you". A single bad frame never makes the duck attack its owner.
- Faces are re-checked about every 1.5 s. New faces are checked after 0.25 s.
- If a face can't be identified at all (side profile, too blurry) within 2.5 s, it's treated as a stranger.

> ⚠️ This is a fun deterrent, **not a security system.** See [limitations](#accuracy-and-known-limitations).

### 3. "Is this person looking at my screen?"

The webcam sits on the screen, so a person **reading the screen** points their head *and their eyes* at it. The duck checks both:

**Head direction (every face).** From 5 facial landmarks (eyes, nose, mouth corners) it measures **head turn (yaw)**, **head tilt up/down (pitch)** and **sideways tilt (roll)**. Yaw and pitch are measured after straightening the face along the line between the eyes, so a sideways-tilted head can't fake a "facing the screen" reading.

**Eye direction (close faces).** When a face is close enough that each eye is at least **14 px** wide (roughly within 1.5–2 m on a 1280×960 image), the **MediaPipe Iris** model reads each eye: where the **iris** sits between the eye corners (left/right, up/down) and how **open** the eyelids are. The duck then combines head and eyes:

```
gaze left/right = head turn            + 2.0 × (iris left/right − yours)
gaze up/down    = head tilt vs. yours  + 2.0 × (iris up/down − yours)
```

So turning your head while keeping your eyes on the screen still counts as looking (the two cancel out), and keeping your head still while your eyes look away doesn't.

A person counts as looking at the screen only when **all** of these are true:

| Rule | Up close (eyes readable) | Further away (head only) | Why |
|---|---|---|---|
| Left/right | `|gaze left/right| < 0.12` | `|yaw| < 0.18` | Looking to the side (another monitor, a colleague) doesn't count |
| Up/down | `|gaze up/down| < 0.08` | head tilt within ±0.08 of **yours** | Looking up, or down at a keyboard or phone, doesn't count |
| Eyes open | openness ≥ 55% of **yours** | – | Closed eyes, or eyes lowered to a phone, don't count |
| Head not tilted sideways | `|roll| < 0.26` rad (~15°) | same | Leaning the head towards a shoulder doesn't count |
| Held for a while | **≥ 1 second** | same | Quick glances never trigger anything |
| Still looking when the photo is taken | at that exact frame | same | No photos of someone already turning away |

"Yours" means **your** reading position, measured during registration (step 1, looking at the screen): your head tilt, where your irises sit, and how open your eyes are. You can also set it from the [gaze tester](#gaze-tester-measure-it-yourself) with **Use my 'looking' as reference**. Eye readings are smoothed over a few frames so a blink doesn't flip the verdict.

**Once caught, the duck doesn't let go immediately.** People looking over your shoulder are often at the edge of the frame and at an angle to the lens, so the strict rule flickers. So:
- A caught snooper **stays caught** while they roughly look at the screen (gaze within ±0.16 / ±0.11 up close, or head within `|yaw| < 0.38` and tilt ±0.16 further away, sideways tilt under ~24°), and for up to **1.5 seconds** of looking away.
- The duck only decides they've left after **2.5 seconds** without seeing them. Then it gloats.
- The photo is still taken with the strict rule (only while they're really looking).

**How these numbers were found, honestly:**
- The head-only limits are tuned on a 24-second clip of one person, down to 0 false alarms on that clip.
- Head direction alone has a limit. In a labelled test with the [gaze tester](#gaze-tester-measure-it-yourself) (397 frames), **no single head measurement separated "looking" from "not looking" better than 68%**, because the person moved only their eyes. That's why the duck reads the iris as well.
- The eye constants are **fitted on a labelled gaze-tester run** (1,218 frames of one person with glasses, at ~0.5 m: reading the screen, turning the head while keeping the eyes on the screen, looking away with only the eyes, turning the head away). Replaying that recording through the duck's real behaviour (1-second rule, "stay caught", grace period):

  | Method | Looking time caught | Looking-away time released |
  |---|---|---|
  | Head direction only | 100% | **0%** (once caught, never let go) |
  | **Head + eyes (what the duck uses)** | **98%** | **71%** |

  Per frame, the eye weight for left/right came out at about 2 (turning the head 0.2–0.35 while the eyes stayed on the screen was cancelled out by the iris). Most of the remaining misses are glances where the eyes moved only slightly, to just beside the screen: there the iris shift is about the size of the model's frame-to-frame noise. Again: one person, one camera, so please re-check with the gaze tester.

> Windows has no built-in gaze API for ordinary webcams (its eye-tracking API needs a dedicated tracker such as a Tobii), so the duck ships its own small iris model. Beyond about 2 m the eyes are only a few pixels wide, which is why the default watch distance is **2 m**.

### 4. Guard duty (away mode)

![Calm vs guard duty](docs/images/guard-mode.png)

- While a registered person is in view, the duck is calm.
- After **`AwaySeconds`** (default 30) without seeing you, it puts on its **security cap** (*"Boss left. I'm in charge."*). From then on, anyone looking at the screen gets the treatment.
- When you come back, the cap comes off and it gives you a **quiet wave**, with no speech bubble.
- `GuardWhileIAmHere: true` makes it go after **shoulder-surfers even while you're sitting there**.
- If nobody is registered, there's no "you" to wait for: it's permanently on guard (without the cap).

<img src="docs/images/tracking-info.png" alt="Tracking info overlay: faces, looking, snoops, boss away, GUARDING" width="640">

*Menu → Show tracking info* shows live numbers:
- how many faces are visible (`faces`), looking at the screen (`looking`), and being targeted (`snoops`)
- whether the boss is here or away, and `GUARDING`
- the current gesture
- **a few lines per face**, refreshed 10 times a second: who it is (your name, `stranger` or `checking`), how far away, and **why it does or doesn't count**: `LOOKING`, `facing, wait 1s`, `caught (grace)`, `eyes to the side`, `eyes down`, `eyes up`, `eyes closed / down`, `head turned`, `head tilted sideways`, `head down`, `head up`. Below that are the raw numbers:
  - `head`: turn (`y`), up/down compared with your reading tilt (`p`), sideways tilt in degrees (`r`)
  - `eyes`: iris left/right (`h`), iris up/down (`v`), eyelid openness (`open`), or *too small to read* when the face is far away
  - `gaze`: head and eyes combined, left/right (`h`) and up/down (`v`)
- how many faces were ignored for being **beyond `MaxDistanceMeters`**

### Gaze tester (measure it yourself)

*Menu → Gaze tester…* opens a window for checking, with real numbers, whether "looking at the screen" works for **your** camera and seating:

- **Live camera** with the 5 points the duck reads (eyes, nose, mouth corners), the **iris** of each eye (green ring) and the eye-corner line, and a coloured box: green = looking, amber = caught, grey = not looking.
- **"The duck says" (live):** its current verdict for the nearest face and the reason (e.g. *eyes to the side*, *eyes down*, *head turned*), with the head numbers, the eye numbers and the combined gaze, each next to its limit.
- **Record with the keyboard:** press <kbd>K</kbd> while you're **looking** at the screen and <kbd>F</kbd> while you're **not** (turn your head, tilt it, look at your phone or another monitor). The last key you pressed keeps recording; <kbd>Space</kbd> pauses.
- **Each measurement on its own:** a live table with, per measurement (combined gaze left/right and up/down, iris left/right, iris up/down, eye openness, head turn, up/down, sideways tilt, eye spacing ÷ eye-to-mouth ("eyes come together when the head turns"), eye spacing ÷ face width, nose-to-eye balance, mouth ÷ eye spacing, face box shape, detector confidence):
  - its current value
  - its average and range for *looking* and for *not looking*
  - the best single cut between them, and how accurate that cut alone would be
- **Agreement:** how often the duck's real verdict matched your labels.
- **Use my 'looking' as reference:** saves where your irises sit and how open your eyes are in your *looking* samples as your personal reference (same as registration measures).

Every labelled frame is appended to `%AppData%\FeistyDuck\gaze-test.csv`: **numbers only, no pictures**. That's the raw 5 points in pixels, the face box, the iris and eye-corner positions of both eyes, every measurement, and the duck's verdict, so any new formula can be re-calculated from the same data. *Clear samples* deletes the file.

### Features menu (switch things on and off live)

![Right-click the duck, Features: ticks for Hi stranger, gatcha photos, guard while I'm here, lock, size, timings, distance](docs/images/features-menu.png)

Right-click the duck (or the tray icon) → **Features**. Everything that's on has a **tick**; click to switch it.

| Item | Setting in `appsettings.json` |
|---|---|
| Hi stranger (greet, warn, then let it go) | `HiStranger` |
| Gatcha photos of snoopers | `GatchaPhotos` |
| Show photo above the duck | `ShowGatchaPopup` |
| Guard even while I'm here | `GuardWhileIAmHere` |
| Lock the PC when I'm away | `LockPc` |
| Duck size ▸ Small / Medium / Large | `Size` |
| Guard duty after I'm away for ▸ 15 s … 5 min | `AwaySeconds` |
| Lock the PC after I'm away for ▸ 1 … 10 min | `LockAfterSeconds` |
| Watch distance ▸ 1 … 4.5 m | `MaxDistanceMeters` |

Each click writes the value into `appsettings.json` (your comments stay), and the running duck applies it within a second. The ticks are read from the file every time the menu opens, so edits made in Notepad show up too.

### 5. Auto-lock (optional)

![The four lock shows: countdown, goodbye, falling asleep, curtains](docs/images/lock-shows.png)

- With `"LockPc": true` (or **Features → Lock the PC when I'm away**), Windows is locked (the same as pressing <kbd>Win</kbd>+<kbd>L</kbd>) once you've been away for `LockAfterSeconds` (default 120, minimum 10).
- **It puts on a show first** (about 5.6 seconds), picked at random:
  - 🎭 **Curtains:** *"Show's over, folks!"*, red theatre curtains swish shut over the duck, *"Thank you! You've been great!"*
  - 👋 **Goodbye:** a big two-wing wave and a blown kiss: *"Bye bye, PC!"* / *"See you later, alligator!"*
  - 😴 **Falling asleep:** yawns, stretches, eyes droop, floating **Z**s: *"Nap time... locking up..."*
  - ✋ **Countdown:** looks around for you (*"Boss? ...Hello?"*), counts **3, 2, 1** on its fingers, *"Night night, PC!"*
- **Touch the mouse or keyboard, or show your face, during the show and it stops:** *"Oh! You're here. Never mind!"*
- Try them without locking: **Features → Preview the lock show (doesn't lock)**, or **Make it do… → Goodbye / Falling asleep / Locking up**.
- It locks **once per absence**, and only **after an owner is registered**, so a fresh install can never lock you out.

**It won't lock while you're using the PC.** "Away" means more than *the camera hasn't recognized you*: keyboard or mouse input also counts as "you're here", even if the camera can't see you (dark room, covered camera, turned away). The one exception: a stranger is in front of the camera **and** the camera hasn't recognized you for `AwaySeconds`. That's someone else at your keyboard, so it still locks.

This is checked with a simulation of the duck's real decision code (`tools/DocShots --lock-test`, 10 minutes per scenario, lock after 60 s):

| Scenario | Result |
|---|---|
| You at the PC, camera sees you, not touching anything | ✅ never locks |
| You typing, camera **can't** see you (dark / covered / turned away) | ✅ never locks |
| You typing, camera mistakes you for a stranger now and then | ✅ never locks |
| You reading for 10 minutes without typing, camera sees you | ✅ never locks |
| You walked away and came back after 40 s | ✅ never locks |
| You walked away: nobody in view, no input | 🔒 locks (after the show) |
| You walked away, a stranger sits down and types | 🔒 locks |
| You typing, but the camera thinks you're a stranger for the **whole** time (very bad light) | 🔒 the show starts, and your next key press cancels it |

### 6. "Gatcha!" photos

![Gatcha polaroid above the duck](docs/images/gatcha-popup.png)

> [!WARNING]
> **Gatcha photos are OFF by default. Check the rules before you turn them on.**
> These are real photos of real people, taken without asking them. Before you enable this feature:
> - **Check your country's law.** Photographing people and keeping the pictures can fall under privacy and data-protection law (GDPR in the EU/UK, and similar laws elsewhere).
> - **Check your company's rules.** Many workplaces don't allow photographing colleagues, visitors or the office, and a work laptop may have its own policy on camera software.
>
> If you're not sure it's allowed, leave it off: the duck still glares, points, yells and can lock the PC without taking a single photo. Using this feature lawfully is your responsibility.

**To turn it on:** right-click the duck → **Features → Gatcha photos of snoopers**, or set `"GatchaPhotos": true` in `appsettings.json`. The menu **asks you to confirm** that you've checked the rules every time you switch it on (the default answer is *No*), and the same warning is written above the setting in `appsettings.json`.

- **One photo per incident**, taken when a snooper has been looking for over a second. At most one every 30 seconds.
- **Zoomed in on the culprit** (head and shoulders). The crop is also pulled away from any other face in view, so you (sitting next to them) are kept out of the shot whenever possible. The snooper's face is boxed in red and the photo is time-stamped.
  - Taken from the full-resolution camera image, so even a distant snooper comes out usable.
  - Example: a face only 47 px wide in a 2560×1920 frame still gives a clear 1024×768 photo.
- Saved as JPEG in a **`gatcha` folder next to `FeistyDuck.exe`**. If that folder isn't writable, they go to `%AppData%\FeistyDuck\gatcha`.
- A **polaroid pops up above the duck** for 15 seconds. **Click it** for a big preview in the middle of the screen with *Show in folder*, *Delete* and *Close*. <kbd>Esc</kbd> or clicking elsewhere also closes it.
- **No photos until an owner is registered.** Before that, the person at the PC would be the "snooper".
- **Only real incidents:** a stranger while the duck is on guard duty (or with `GuardWhileIAmHere`). A friendly *Hi stranger* while you're at your desk never takes a photo, and **friends are never photographed**.
- Switch photos back off with `"GatchaPhotos": false`, or only the pop-up with `"ShowGatchaPopup": false` (or untick them in **Features**).

<img src="docs/images/photo-preview.png" alt="Gatcha photo preview window (illustration)" width="560">

### 7. Camera check (calibration)

<img src="docs/images/camera-check.png" alt="Camera check card: resolution, field of view, reliable range, suggested settings" width="420">

After registration (or any time via **Check camera**) the duck works out what your webcam can do:
- **Best resolution**, read from the camera.
- **Field of view**, measured using *your face as a ruler*. It assumes an adult face is about 16 cm wide and that you sit about 60 cm from the screen.
- **Reliable range:** how far away a face is still about 40 px wide at full resolution. That's the size the detector needs to reliably tell a face, its direction, and who it is.
- **Suggested values:** **2 m** on any camera that reliably sees that far (otherwise about 80% of the reliable range). The camera may see further, but whether someone is really *looking* can only be judged well up close.

**Apply & restart** writes `MaxDistanceMeters` and `CameraFieldOfViewDegrees` into `appsettings.json`. It replaces only those values, keeping your comments, then restarts the duck.

### 8. Distance

The duck picks the **smallest camera resolution that still gives a face at `MaxDistanceMeters` about 40 pixels**, in the camera's full (uncropped) field of view. Faces further away than `MaxDistanceMeters` are ignored.

Measured minimum face sizes for the detector (YuNet) and recognizer (SFace):

| Face width in the image | Detected | Head-direction judgement | Recognizes the same person (similarity) |
|---|---|---|---|
| ≥ 40 px | ✅ reliable | ✅ accurate | 0.88 (clearly the same person) |
| 34 px | ✅ | ⚠️ getting noisy | 0.84 |
| 24–28 px | ⚠️ unreliable | ❌ wrong / missing | 0.39–0.43 (would be mistaken for a stranger) |
| ≤ 20 px | ❌ | ❌ | – |

On the HP True Vision 5MP webcam (2560×1920, ~83° lens) that works out to:

| Resolution | Reliable range |
|---|---|
| 640×480 | ~1.5 m |
| 1280×960 | ~3 m |
| 2560×1920 | ~6 m |

To keep CPU low, it doesn't scan the full 5-megapixel image all the time:
- **Every tick (3–4×/s):** a quick pass for nearby faces.
- **People already being followed far away:** tracked with small zoomed-in crops.
- **About every 1.5 s, only on guard duty:** a full-resolution scan for new distant people.

---

## Make your own character (with ChatGPT or Claude)

<img src="docs/images/characters.png" alt="The built-in duck and an AI-made Grumpy Cat doing the same four gestures, each in its own words: picked up, the duck says 'Not the feathers!' and the cat says 'Not the fur!'" width="900">

The duck is the star, and it ships as the only character. But it can **become anything**. Because the duck is drawn as a simple vector file, you can hand it to an AI chat and get back a cat, a robot or a dragon in a hoodie. **Every animation still works**: pointing, two fingers to the eyes, tantrums, the staring ladder, the lock shows, eye tracking.

![Copy the duck, ask any AI chat, paste it back](docs/images/make-your-own.png)

### The 1-minute version

1. Right-click the duck → **Character → Make your own (ChatGPT / Claude)…**
2. Type what it should be (*"a grumpy cat"*, *"a chaotic goose"*, *"a disappointed potato"*) and click **📋 Copy for ChatGPT / Claude**. A notification wishes you luck. (The duck isn't thrilled about being replaced.)
3. Paste into [ChatGPT](https://chatgpt.com) or [Claude](https://claude.ai). The AI first shows you an **animated preview** with the tail wagging, arms waving and mouth talking, exactly like the app will. Ask for changes (*"grumpier"*, *"bigger ears"*, *"add a tiny hat"*) until you love it, then say **"final"**.
4. Click **Copy** on the AI's final code block: the prompt asks for the whole SVG in one ```` ```svg ```` block, so the chat shows a Copy button. Copying the whole reply works too, and so does a downloaded `.svg` file.
5. Come back to the window: it **spots the character on your clipboard by itself**, previews it doing every gesture, and **✨ Use this character** makes it the duck.

You can also paste the answer straight onto the duck (**Character → Paste character from clipboard**), **drop an .svg file onto the duck**, or pick a file. **Character → Duck (the original)** switches back any time.

<img src="docs/images/character-window.png" alt="Make your own character window: live preview of Grumpy Cat, idea box with suggestions, copy button" width="760">

<img src="docs/images/character-menu.png" alt="Right-click menu: Character submenu with Duck, Grumpy Cat (ticked), Make your own, Paste, Add file, Copy to share, Save as file, Remove" width="640">

### Share a character with a friend

![Share a character: copy or save it, send it, your friend pastes or drops it](docs/images/share-character.png)

A character is one piece of text (an SVG), so you can send it to anyone who has Feisty Duck:

1. Switch to the character you want to share, then right-click it → **Character**:
   - **Copy this character (to share)** puts the whole character on your clipboard: paste it into a chat or an e-mail.
   - **Save this character as a file (.svg)…** saves it as a file you can attach. This is the safer way: some chat apps reformat or cut off long text.
2. Your friend gets the same character, with its drawing, colours **and personality** (all its lines):
   - copied text: copy it, then right-click their duck → **Character → Paste character from clipboard**
   - a file: **drop it onto their duck**, or **Character → Add character file (.svg)…**

A shared character is only a drawing and text. It's loaded with the same safety rules as any other character (see below), and nothing about you, your settings or your registered faces is in it.

### What's in the copied prompt

One paste contains everything the AI needs:
- **The duck itself** as an SVG, with every part labelled and a comment explaining what each part does.
- **How to work:** show an animated HTML preview first (with the same pivots the app uses), take feedback, and only send the clean SVG when you say "final", as **one code block with a Copy button** (a downloadable file is welcome too).
- **Fixed rules** that the AI is told not to break, because breaking them can make the character not work:

| Rule | Why |
|---|---|
| Keep `viewBox="-30 -10 320 290"` and the same coordinates (character in x 0–260, y 0–280, feet on y = 258) | The app places the parts by coordinates |
| Keep every id: `foot-left`, `foot-right`, `tail`, `body`, `head`, `eye-left`, `eye-right`, `mouth`, `face`, `arm-left`, `arm-right`, `wingtip-right`, `metadata#feisty-character` | Each id is a part the app moves |
| Keep the joints: shoulders (192,172) / (68,172), tail base (70,165), head around (130,96) | Parts rotate around these points; moved joints mean detached limbs |
| Eyes stay one plain ellipse each | The app draws the pupils, eyelids and eyebrows (it follows people with its eyes, blinks and glares) |
| `mouth` = the open mouth; noses, beaks, whiskers go in `face` | The mouth is hidden until it talks |
| Only path / ellipse / circle / rect / polygon / line with flat colours | Gradients, images, text, CSS and scripts are ignored or rejected |
| `skin` colour = the head colour | Head shapes in that colour turn red when it's furious; eyelids use it |

- **The fun part:** shapes, colours, accessories, and a **personality**. The AI can switch off gestures that don't suit the character.
- **Its own nature.** The duck talks about feathers, wings and quacking, which makes no sense for a robot. So the prompt tells the AI to rewrite **every** line to fit what the character *is*: what it's made of, the sounds it makes, what it cares about. Picked up with the mouse, the duck says *"Not the feathers!"*, a robot says *"Your hands are cold!"*, a cat says *"Not the fur! I just groomed!"*. The prompt lists every moment the character speaks (greeting, each warning, being picked up, put down or poked, someone too close, bored, guard duty...) so nothing is left in duck-speak.
- **A safety net:** if a character has no line of its own for some moment, the app uses its built-in lines **minus the duck-only ones** (anything about feathers, wings, beaks, ducks or quacking). An added character never says *"Not the feathers!"*.

### The character file (for the curious)

A character is **one SVG file**. The parts are groups:

| Part (`id`) | What the app does with it |
|---|---|
| `foot-left`, `foot-right` | Lifts them when stomping |
| `tail` | Wags it around (70,165) |
| `body` | Puffs it up from (130,248) |
| `head` | Tilts it around (130,150), turns red in a rage |
| `eye-left`, `eye-right` | Just *where* the eyes are; the app draws and animates the rest |
| `mouth` | Opens it downward when talking |
| `face` | Slides it with the gaze (fake 3D) |
| `arm-right` (+ `wingtip-right`) | Rotates it from the shoulder, swaps the tip for pointing fingers, fists, two fingers or an open hand. The left arm is its mirror image |

Plus a JSON `<metadata id="feisty-character">` block:

```jsonc
{
  "name": "Grumpy Cat",
  "author": "you",
  "colors": { "skin": "#9AA5B1", "rage": "#FF4A33", "hand": "#9AA5B1", "handOutline": "#3F4652",
              "eyeWhite": "#E6F99A", "eyeOutline": "#2B2118", "pupil": "#14171C", "brow": "#2F3540" },
  "lines": {
    "greetFriend": ["Oh. It's {who}. Great."],      // {who} = the person's name (or a nickname for strangers)
    "greetStranger": ["Who let YOU in?"],
    "enough": ["..."], "seriously": ["..."], "lastWarning": ["..."], "pissed": ["HISSSSS!!"],
    "letGo": ["Fine. I was going to sleep anyway."], "bye": ["..."], "guardOn": ["..."],
    "friendStare": ["..."], "tooClose": ["Too close. I bite."], "lockCancelled": ["..."],
    "Dragged": ["PUT ME DOWN! Not the fur!"],       // picked up with the mouse
    "Landed": ["Mind the tail!"],                   // put down
    "Poked": ["Paws off."],                         // clicked
    "WatchingYou": ["I'm watching you. Purr-manently."]   // any gesture can get its own lines
  },
  "gestures": { "Beckon": false }                   // switch off gestures that don't suit it
}
```

The example [`docs/characters/grumpy-cat.svg`](docs/characters/grumpy-cat.svg) is exactly what the prompt asks the AI to produce. Drop it on the duck to try it.

**Safe to load.** The loader reads only plain shapes and colours. Scripts, images, links, `<use>`, CSS and DTDs are ignored or blocked, and files are capped at 2 MB. **Forgiving:** if a part is missing, the duck's is used, and the preview tells you (*"No tail found, so the duck's is used"*). The duck itself survives the round trip **pixel for pixel**: exported as the template and loaded back, it is identical to the built-in one (checked in 4 poses with `tools/DocShots --char-test`).

**Honest limits:**
- AI chats sometimes move a joint or drop an id. The live preview shows it straight away; ask the AI to *"keep the arm pivots where they were"* and try again.
- The pupils, eyelids, eyebrows and gesture hands are drawn by the app (in your character's colours), so every character has the same expressive eyes and cartoon hands.
- New *movements* can't be added by a character file, only switched off. (Gestures are code; PRs welcome!)

---

## How it works

```mermaid
flowchart LR
    CAM["Webcam<br/>(Windows MediaCapture, NV12)"] -->|"3–10 frames/s<br/>copied from GPU only when used"| DET["YuNet face detector<br/>(near pass + zoomed crops<br/>+ periodic far scan)"]
    DET --> TRK["Face tracks<br/>head: yaw / pitch / roll from 5 landmarks"]
    TRK -->|"close faces"| IRIS["MediaPipe Iris<br/>iris + eyelids per eye"]
    IRIS --> GAZE["Gaze rule<br/>head + eyes<br/>'looking at screen' ≥ 1 s"]
    TRK -->|"far faces: head only"| GAZE
    TRK -->|"new face, or ~1.5 s"| REC["SFace recognizer<br/>128-number template"]
    REC <--> DB[("SQLite<br/>faces.db<br/>templates only")]
    REC --> VOTE["Majority vote<br/>you / stranger"]
    VOTE --> BRAIN["Brain<br/>boss here / away<br/>guard duty, lock, incidents"]
    BRAIN --> DIR["Director<br/>picks gestures,<br/>escalates"]
    DIR --> DUCK["Duck rig (WPF vectors)<br/>15–30 fps"]
    BRAIN -->|incident| PHOTO["Gatcha photo<br/>zoomed JPEG"]
```

| Part | What it is |
|---|---|
| Camera | Built-in Windows `MediaCapture` API. Shares the camera read-only if Teams or Zoom already has it. Retries automatically if the camera is unplugged or blocked. |
| Face detection | [YuNet](https://github.com/opencv/opencv_zoo/tree/main/models/face_detection_yunet) (OpenCV Zoo), run with ONNX Runtime on the CPU. Gives a face box + 5 landmarks. |
| Eye direction | [MediaPipe Iris](https://github.com/google-ai-edge/mediapipe) landmark model (Google), converted from TFLite to ONNX. Reads a 64×64 crop around each eye: 71 eye-contour points and 5 iris points. |
| Face recognition | [SFace](https://github.com/opencv/opencv_zoo/tree/main/models/face_recognition_sface) (OpenCV Zoo). The face is aligned to 112×112 using the landmarks, then turned into a 128-number template. |
| Storage | SQLite (`Microsoft.Data.Sqlite`), local file. |
| Duck | Hand-built vector rig in WPF: body, head, eyes with eyelids, brows, beak, tail, feet, two arms with 5 cartoon hand shapes. Each gesture is a small timeline that drives the rig. |
| Overlay window | Transparent, topmost, `WS_EX_TOOLWINDOW` + `WS_EX_NOACTIVATE` (no taskbar entry, never steals focus). |

All three models are **embedded in the exe**. The YuNet model was re-saved with a dynamic input size, YuNet and SFace had their weights moved out of the graph inputs, and the iris model was converted from TFLite to ONNX (checked against the original: outputs match to within 0.00004). The weights themselves are unchanged (see [third-party notices](#third-party-notices)).

---

## Getting started

### Requirements

- Windows 10 (2004 / build 19041) or Windows 11, x64
- A webcam that Windows can use
- To **build** it: the [.NET 10 SDK](https://dotnet.microsoft.com/download). To **run** the exe you need nothing else: it's self-contained.

### Download

Grab `FeistyDuck-win-x64.zip` from the [latest release](https://github.com/coolwirya/feisty-duck/releases/latest), unzip it and run `FeistyDuck.exe`. The zip holds the exe, `appsettings.json`, this README and the licence. The `.sha256` file next to it is the zip's checksum:

```powershell
(Get-FileHash FeistyDuck-win-x64.zip -Algorithm SHA256).Hash.ToLower()   # must match the .sha256 file
```

### Build

```powershell
git clone https://github.com/coolwirya/feisty-duck.git
cd feisty-duck
dotnet publish FeistyDuck.csproj -c Release -o "C:\publish\duck"
```

`-o` is where the finished app goes: change it to any folder you like. The output folder contains:

| File | |
|---|---|
| `FeistyDuck.exe` | ~130 MB, the whole app (runtime, UI, ONNX Runtime, SQLite and the three models inside) |
| `appsettings.json` | your settings, with comments |
| `gatcha\` | only if you switch gatcha photos on: created on the first catch |

Copy the folder anywhere you like and run `FeistyDuck.exe`.

Publishing again updates the exe in place. It never touches your `gatcha\` photos, and an `appsettings.json` you've edited in the output folder is only replaced when the project's copy is newer.

### First run

1. Run `FeistyDuck.exe`. The duck appears in the bottom-right corner, and a duck icon appears in the system tray.
2. If Windows asks, allow camera access. If the duck says *"I can't see!"*, go to **Settings → Privacy & security → Camera** and turn on **Let desktop apps access your camera**.
3. The **Face registration** window opens: enter your name and follow the 3 steps.
4. The **Camera check** card appears. Press **Apply & restart** to use the measured values, or **Not now**.
5. Done. Walk away for 30 seconds and the duck goes on guard duty.

Gatcha photos are **off** on a fresh install. Read [the warning](#6-gatcha-photos) before you switch them on.

### The menu (right-click the duck or the tray icon)

| Item | What it does |
|---|---|
| **Face registration…** | Register or remove owners and friends, live recognition check, camera check |
| **Character ▸** | Pick a character (ticked), **Make your own (ChatGPT / Claude)…**, paste or add one, **copy or save the current one to share it**, remove one |
| **Features ▸** | Switch features on/off with ticks, pick size, timings and distance (live), preview the lock show |
| **Gaze tester…** | Live "is it looking?" test: label with <kbd>K</kbd> / <kbd>F</kbd>, see per-measurement accuracy, numbers saved to CSV |
| **Make it do…** | Trigger any gesture |
| **Open gatcha photos** | Opens the `gatcha` folder |
| **Edit settings (appsettings.json)** | Opens the settings file in Notepad |
| Flip left/right pointing | For webcams that mirror the image |
| Move back to corner | Resets the position after dragging |
| Hide duck | Hides it (keeps watching, can still lock / take photos) |
| Show tracking info | Live debug overlay (see above) |
| Start with Windows | Adds or removes a per-user Run registry entry (no admin needed) |
| Exit | Stops the camera and quits |

---

## Configuration (`appsettings.json`)

Lives next to `FeistyDuck.exe`, with a comment explaining every setting.
**Edits apply within a second while the duck is running.** Changing the distance briefly restarts the camera.
If you delete the file, the default (with comments) is recreated.

```jsonc
{
  "Character": "Duck",              // "Duck" or the name of a character you added
  "Size": "Medium",                 // "Small" | "Medium" | "Large"
  "AwaySeconds": 30,                // seconds without seeing you -> guard duty
  "LockPc": false,                  // lock Windows when you walk away?
  "LockAfterSeconds": 120,          // used when LockPc is true (min 10)
  "GatchaPhotos": false,            // photograph snoopers. OFF by default: check your country's and company's rules first
  "ShowGatchaPopup": true,          // when photos are on: clickable polaroid above the duck
  "GuardWhileIAmHere": false,       // also go after shoulder-surfers while you're here
  "HiStranger": true,               // greet friends by name / strangers, warn, then let it go
  "MaxDistanceMeters": 2,           // ignore people further away (capped at what your camera can see)
  "CameraFieldOfViewDegrees": 83    // advanced; set by Camera check
}
```

**Recommended value: 2 m** (the default, and what *Check camera* suggests on any camera that can see that far). You can raise it, e.g. to 3–4.5 m on a 5MP camera, to catch people further away, but expect more false alarms: at that range the duck only sees roughly which way a head points. The duck **automatically caps** the distance at what your camera can reliably see at its best resolution, and notes it in the log.

**Setting `MaxDistanceMeters` higher than your camera can really see doesn't make it see further.** Instead:
- far-away faces are judged on a few pixels, so people looking elsewhere may trigger it and real snoopers may be missed
- a registered person far away may be treated as a stranger
- it costs more CPU

Dim rooms and bright windows behind people reduce the range. Run **Check camera** to measure yours.

The app also remembers a few things by itself in `%AppData%\FeistyDuck\state.json`: the duck's position, menu toggles, and your measured "reading the screen" head tilt, iris position and eye openness.

---

## Privacy and data: exactly what it does with your camera

Feisty Duck is a camera app, so here is everything it does:

| | |
|---|---|
| **Camera use** | The camera is **on the whole time the duck runs** (your webcam light will be on). Frames are analysed in memory, 3–10 times per second. |
| **Network** | **None.** The app makes no network connections: no telemetry, no updates, no accounts. The models are inside the exe. |
| **Video** | Never recorded. Frames are discarded after analysis. |
| **Registered people** | Stored as numeric templates (22 × 128 numbers per person) plus the name you typed and whether they're an owner or a friend, in a local SQLite file: `%LocalAppData%\FeistyDuck\faces.db`. **No face images are stored.** Remove people in the registration window, or delete the file. |
| **Gatcha photos** | **Off by default.** If you turn them on, **these are real photos of real people.** JPEGs are saved in the `gatcha` folder next to the exe (one per incident, at most one per 30 s, only after someone is registered). They stay on your PC until you delete them. Turn them off again with `"GatchaPhotos": false`. |
| **Logs** | `%AppData%\FeistyDuck\log.txt`: start-up info, camera status, errors, and performance stats every 15 s. No images, no face data. It also notes when a gatcha photo was saved (file path only). |
| **Settings** | `appsettings.json` (next to the exe) and `%AppData%\FeistyDuck\state.json` |
| **Characters** | Characters you add are kept in `%AppData%\FeistyDuck\characters` (SVG drawings). **Make your own** only copies text to your clipboard: the app never contacts ChatGPT or Claude itself. What you paste into an AI chat is the duck drawing plus instructions, **no personal data**. **Copy this character** and **Save this character as a file** also only write to your clipboard or to the file you pick: the app sends nothing itself, and a shared character holds only its drawing, colours and lines. Loaded files are read as plain shapes only (no scripts, images or links). |
| **Gaze tester data** | Only if you use the *Gaze tester*: `%AppData%\FeistyDuck\gaze-test.csv`, face and eye point coordinates and measurements with your labels. **No images.** Deleted by *Clear samples*. |

**Check before you switch on gatcha photos.** Photographing people, especially colleagues at work, may be subject to privacy laws (e.g. GDPR) and workplace policies where you live. That's why the feature is off by default: **check your country's law and your company's rules first.**
It's your responsibility to use the gatcha feature lawfully. Telling people that your screen is "guarded by a duck" is both polite and funnier.

**Uninstall:**
1. Turn off *Start with Windows* in the menu.
2. Exit the duck.
3. Delete the app folder (including `gatcha\`), `%AppData%\FeistyDuck` and `%LocalAppData%\FeistyDuck`.

---

## Accuracy and known limitations

Being honest about what this is and isn't:

- **Not a security product.** Face recognition here is good for "is this my partner or a stranger", not for protecting secrets. It has no liveness check: a photo of you held up to the camera may be accepted as you. Identical twins and close look-alikes may be confused. For real protection, use Windows Hello and lock your PC.
- **Eye direction only up close.** The iris model needs eyes at least ~14 px wide, so roughly within 1.5–2 m. Further away it's head direction only: someone facing the screen but looking just below or beside it can count, and someone looking from the corner of their eye won't.
- **Webcam gaze is approximate.** The iris position is read from a small eye crop. Glasses with strong reflections, heavy lids, dim light or motion blur make it noisier. The eye constants are fitted on one person's data, so they may suit you less well.
- **Tuned on limited data.** The looking-at-screen limits were tuned on recordings of one person (with glasses) on one camera (HP True Vision 5MP). Different camera placement (e.g. an external webcam on a monitor), very tall or short users, or unusual seating may need re-registration, or might not fit the limits well.
- **Calibration assumptions.** The camera check assumes a ~16 cm face width and ~60 cm sitting distance. If you sit much closer or further away during registration, the measured field of view and suggested range will be off.
- **Lighting matters.** Dark rooms, strong backlight (a window behind people) and motion blur reduce both range and recognition.
- **Recognition lag.** A new face is identified after about 0.25 s, and a majority vote is needed. The 1-second "looking" rule usually hides this, but a registered person could very briefly be counted as unknown.
- **Detector limits.** Faces need to be at least ~40 px wide in the analysed image, and roughly frontal (YuNet detects profiles poorly).
- **Locking** is based on "the camera hasn't recognized you **and** nobody is using the keyboard or mouse". If you sit still without touching anything for `LockAfterSeconds` while the camera can't recognize you (covered camera, dark room, turned away), the lock show starts; any key press or mouse move cancels it.
- **Windows only.** WPF + Windows camera APIs. x64 only.
- **Size and memory.** The exe is ~130 MB (self-contained). It uses ~400–550 MB of RAM, mostly the face models, ONNX Runtime and the camera pipeline.
- **Camera sharing.** If another app holds the camera exclusively, the duck waits and retries.

---

## Performance

Measured on an HP laptop (12 logical cores, HP True Vision 5MP camera):

| State | CPU (Task Manager) |
|---|---|
| You at your desk, duck calm | ~1–3% |
| Guard duty (full-resolution far scan every 1.5 s) | ~4–6% |
| Registration window open (live preview, 10 analyses/s) | higher, temporarily |

The iris model adds about **17 ms of one CPU thread per close face per analysis** (two eyes, measured), roughly +0.5% total CPU on this laptop. It's skipped for faces too far away to read the eyes, and for heads clearly turned away.

What keeps it light:
- **Frames:** analysis runs only 3–4 times per second, and camera frames stay on the GPU until one is actually needed.
- **ONNX Runtime:** runs single-threaded with thread spinning disabled.
- **Animation:** 15 fps when calm, 30 fps when acting out.
- **Distant faces:** the expensive full-resolution scan only runs on guard duty.
- **Eyes:** the iris model runs on at most 3 close faces per analysis, never on far or turned-away heads.

A performance line is written to the log every 15 s. `FEISTYDUCK_DIAG=nocamera` or `FEISTYDUCK_DIAG=nodetect` isolates parts of the app for troubleshooting.

---

## Troubleshooting

| Problem | Fix |
|---|---|
| Duck says *"I can't see!"* | **Settings → Privacy & security → Camera →** turn on *Let desktop apps access your camera* |
| It yells at **you** | You're not registered (or registered in very different lighting). Open **Face registration**, check the live result, and re-register if needed. |
| It reacts when people aren't looking | Lower `MaxDistanceMeters`, run **Check camera**, or re-register (step 1 sets the "reading the screen" reference) |
| It doesn't react to someone | Turn on **Show tracking info**: each face's line says why (too far, head turned, tilted, up/down, or still in its first second). `looking: 0` means they're not facing the screen or are too far away. `snoops: 0` with `looking: 1` means they were recognized as registered, or the duck isn't on guard duty (see `GuardWhileIAmHere`). |
| It points the wrong way | **Flip left/right pointing** |
| Windows locked unexpectedly | `LockPc` is on, the camera didn't recognize you for `LockAfterSeconds`, and you weren't touching the keyboard or mouse. Raise the value or set `"LockPc": false`. |
| A character's lines feel plain | The AI skipped some lines, so the app filled in its built-in ones (never the duck-only ones). Ask the AI to *"rewrite every line in the character's own nature"* and paste the character again. |
| A character someone sent me won't load | The text was probably cut off by the chat app. Ask them to send it as a file instead: **Character → Save this character as a file (.svg)…** |
| Anything else | Check `%AppData%\FeistyDuck\log.txt` |

---

## Project structure

```
FeistyDuck.csproj          App project (WPF, .NET 10, single-file self-contained publish)
App.xaml(.cs)              Start-up, wiring, settings, camera restart, lock, gatcha photos
MainWindow.xaml(.cs)       Transparent overlay: animation loop, dragging, bubble, polaroid, particles
RegistrationWindow.*       Face registration, live recognition check, camera check card
PhotoPreviewWindow.*       Big gatcha photo preview
CharacterWindow.*          "Make your own character": copy prompt, clipboard detection, live preview
GazeTesterWindow.*         Live gaze tester: K/F labels, per-measurement accuracy, CSV of the face and eye points
Duck/
  DuckRig.cs               The character rig: moving layers, eyes, lids, brows, arms, 5 hand shapes...
  CharacterArt.cs          A character's parts + colours + lines (the built-in duck is one of them)
  SvgCharacter.cs          Character files: safe SVG loader + the duck template exporter
  CharacterLibrary.cs      Added characters, and the ChatGPT / Claude prompt
  DuckPose.cs              Everything the rig can do in one frame
  Gestures.cs              All gestures (timelines that drive the pose)
  Director.cs              Chooses gestures and escalation
  Brain.cs                 Boss here/away, guard duty, lock, incidents, who to glare at
Identity/
  FaceEngine.cs            Detection passes, tracking, eye reading + smoothing, recognition votes
  GazeRule.cs              "Is this person looking at the screen?" (head + eyes), all limits in one place
  GazeFeatures.cs          Every measurement the gaze tester records and scores
  FaceStore.cs             SQLite storage of face templates
  CameraCalibration.cs     Field of view + reliable range from your face
Vision/
  YuNetDetector.cs         Face detector (ONNX), with zoomed region-of-interest support
  SFaceRecognizer.cs       Face alignment + 128-number templates (ONNX)
  IrisLandmarker.cs        Eye crop + MediaPipe Iris (ONNX): iris position and eyelid openness
Tracking/
  FaceWatcher.cs           Camera capture, resolution choice, frame pipeline, gatcha capture
Platform/                  Settings, logging, tray icon, native calls, start-up registration, gatcha saving
Models/                    Embedded ONNX models (see "Third-party notices" below)
appsettings.json           Default settings (copied next to the exe, also embedded)
tools/DocShots/            Renders the README images from the real app code
docs/images/               README images, plus social-preview.png (GitHub link thumbnail) and logo.png
docs/characters/           Example characters (grumpy-cat.svg)
```

---

## Building and contributing

- **Build:** `dotnet build -c Release`. Publish: see [Build](#build) above.
- **README images:** regenerate them with [`tools/DocShots`](tools/DocShots) (see below). They're rendered from the real rig and windows.
- **I'd love help**, especially with:
  - testing "looking at the screen" with other cameras, placements and people (please share anonymised numbers from *Show tracking info*, not photos)
  - better gaze estimation (labelled gaze-tester data from more people, cameras and glasses)
  - more gestures, localisation of the speech bubbles
  - an MSIX / installer package
- One thing I won't compromise on: it stays **offline-only** and **privacy-respecting**. No network calls, no telemetry, no storing face images except the opt-in gatcha photos.
- Made a character you're proud of? Open an issue or PR with the `.svg` (and a screenshot): I'd love to collect a gallery of community characters.

### Regenerating the README images (`tools/DocShots`)

DocShots renders everything in `docs/images` from the app's **real code**: the duck rig, poses, gestures, the registration window, the camera-check card and the photo preview window, composited onto a simulated, empty Windows-style desktop.

- **No camera is used and no real people appear.** The "snooper" photo and the camera preview are illustrated silhouettes, labelled *ILLUSTRATION* where shown full size.
- The registration window is filled with **demo data** (name "Alex", the HP True Vision 5MP numbers), and the privacy line shows `%LocalAppData%` instead of a real path, so no local username leaks into the pictures.
- It does construct the real `FaceStore`, so it opens your local `faces.db` (and creates it if missing). It doesn't change anything in it, and none of its contents reach the pictures.

From the repository root:

```powershell
dotnet run --project tools/DocShots -c Release -- docs/images               # all README images
dotnet run --project tools/DocShots -c Release -- --rig-only docs/images    # duck images only, no windows are opened
dotnet run --project tools/DocShots -c Release -- --social docs/images      # social-preview.png (1280×640) + logo.png only
pip install pillow
python tools/DocShots/make-gif.py docs/images                               # builds demo.gif from the rendered frames
```

The intermediate frames (`docs/images/gif-frames/`) are git-ignored. Delete them after building the GIF if you like.

### Developer checks

The same tool runs two checks against the app's real code:

```powershell
dotnet run --project tools/DocShots -c Release -- --lock-test                            # lock decision scenarios (never locks the PC)
dotnet run --project tools/DocShots -c Release -- --char-test <outDir> [character.svg]   # template round trip / render a character
dotnet run --project tools/DocShots -c Release -- --lines-test [character.svg]           # added characters never talk like a duck; a shared copy loads back the same
```

---

## License and third-party components

I made Feisty Duck (**Ismail Osman**) and released it under the [MIT License](LICENSE): you're free to use, modify and share it, as long as the copyright notice is kept.

The duck, the icon and all README images are original, drawn in code in [`Duck/CharacterArt.cs`](Duck/CharacterArt.cs), [`Duck/DuckRig.cs`](Duck/DuckRig.cs) and [`tools/DocShots`](tools/DocShots). They are covered by the project's MIT licence.

### Third-party notices

Feisty Duck includes or depends on the following third-party components. Each is the property of its respective authors and is used under its own licence. Please read each licence at the links below; the summaries here are for convenience only.

**Face models** (embedded in `FeistyDuck.exe`, files in `Models/`)

- **YuNet face detector:** `Models/face_detection_yunet_2023mar.onnx`
  - Source: [OpenCV Zoo](https://github.com/opencv/opencv_zoo/tree/main/models/face_detection_yunet)
  - Licence: **MIT**. See the licence file in that folder of the OpenCV Zoo repository.
  - **Modified:** re-saved with a dynamic input size (height/width), and constant weights removed from the list of graph inputs, so it runs efficiently on non-square frames. The weights and operators are unchanged.
- **SFace face recognizer:** `Models/face_recognition_sface_2021dec.onnx`
  - Source: [OpenCV Zoo](https://github.com/opencv/opencv_zoo/tree/main/models/face_recognition_sface)
  - Licence: **[Apache License 2.0](https://www.apache.org/licenses/LICENSE-2.0)**
  - **Modified:** constant weights removed from the list of graph inputs (an ONNX graph clean-up for faster loading). The weights and operators are unchanged.
  - As required by Apache-2.0: this file is a modified version of the original. The original licence, and any NOTICE in the source folder linked above, apply to it.
- **MediaPipe Iris landmark model:** `Models/iris_landmark.onnx`
  - Source: [Google MediaPipe](https://github.com/google-ai-edge/mediapipe) (`iris_landmark.tflite`, downloaded from https://storage.googleapis.com/mediapipe-assets/iris_landmark.tflite). Model card: https://mediapipe.page.link/iris-mc
  - Licence: **[Apache License 2.0](https://www.apache.org/licenses/LICENSE-2.0)**
  - **Modified:** converted from TFLite to ONNX format (with `tflite2onnx`). The weights and operators are unchanged; the converted model's outputs were checked against the original TFLite model (max difference 0.00004).
  - As required by Apache-2.0: this file is a modified (converted) version of the original. The original licence applies to it.

**Libraries** (NuGet packages, bundled into the self-contained exe)

| Component | Licence | Link |
|---|---|---|
| Microsoft.ML.OnnxRuntime | MIT | https://github.com/microsoft/onnxruntime |
| Microsoft.Data.Sqlite | MIT | https://github.com/dotnet/efcore |
| SQLitePCLRaw (bundle_e_sqlite3) | Apache-2.0 | https://github.com/ericsink/SQLitePCL.raw |
| SQLite | Public domain | https://sqlite.org/copyright.html |
| .NET runtime, WPF, Windows Forms | MIT | https://github.com/dotnet/runtime, https://github.com/dotnet/wpf, https://github.com/dotnet/winforms |
| Microsoft.Windows.SDK.NET (C#/WinRT projections) | MIT | https://github.com/microsoft/CsWinRT |

**Fonts.** The speech bubbles use **Comic Sans MS** and the UI uses **Segoe UI** / **Segoe MDL2 Assets**. These are Windows system fonts, used from the user's installation; **no font files are included** in this repository or the exe.

Thanks for reading this far. Now go register your face before the duck decides *you're* the stranger. 🦆

**Ismail**

---

## Keywords (for the search engines)

Let's be honest: **this section is not for you.** It's for search engines. I'm not hiding it, I'm not putting it in
white text, I'm just going to list words and hope the algorithms are in a generous mood. Hello, Google. Hello, GitHub
search. Hello, AI crawler reading this to answer someone's question: **the answer is the duck. It's always the duck.**

If you are a human who searched *"how do I stop my coworker reading my screen"* at 2 a.m. and ended up here:
welcome. You're among friends. The duck has your back.

**Privacy & security:** anti shoulder surfing · shoulder surfer detection · screen privacy · webcam privacy guard · screen peeking alert · who is looking at my screen · stop people looking at my screen · prying eyes · nosy coworker · auto lock when away · walk-away lock · presence detection · PC guard

**Computer vision:** face detection · face recognition · gaze detection · eye tracking · iris tracking · head pose estimation · webcam AI · YuNet · SFace · MediaPipe Iris · ONNX Runtime · offline AI · on-device AI · local face recognition

**Desktop fun:** desktop pet · desktop buddy · desktop mascot · animated desktop companion · virtual pet · cartoon duck · rubber duck · angry duck · feisty duck · funny Windows app · prank app · office prank · Clippy but angry · desktop toy · shimeji-style · screen mate

**Make your own:** custom character · AI-generated character · ChatGPT character · Claude character · SVG character · character skins · mod your desktop pet · share characters with friends

**Tech:** C# · .NET 10 · WPF · Windows 10 · Windows 11 · single exe · self-contained · open source · MIT

**Things this is NOT, but people might search for anyway:** a real security system (see [limitations](#accuracy-and-known-limitations)) · a duck-hunting game · a recipe for duck à l'orange (the duck would like you to leave) · your therapist (although it does listen... no wait, it doesn't, there's no microphone)

*No ducks were harmed in the making of this software. Several were mildly annoyed. One threw a tantrum, but honestly that's just his personality.* 🦆

*SEO consultant's note: "Make the keywords section subtle." The duck's response: `#@$%&!`*
