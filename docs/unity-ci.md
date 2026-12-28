# Unity license for CI

Version 2 is built and tested in GitHub Actions with [GameCI](https://game.ci/) (workflow `unity.yml`, task T-101).
The Unity Editor in CI needs a license, like the Editor on your PC. This page is for the repository owner: it gives
the steps to hand GitHub a **Unity Personal** license for Unity **6000.7.1f1** through three repository secrets.
Only you do these steps (task T-189); agents never handle the license file or the password.

Checked on **2026-12-22** against the sources at the end of this page. GameCI and Unity change their licensing
from time to time: if a screen looks different from what is described here, the GameCI page
[Activation](https://game.ci/docs/github/activation) is the reference.

## What you need

- The Unity account you want CI to use (an email and a password; see [Two-factor authentication](#two-factor-authentication)).
- Unity Hub on your PC, signed in with that account.
- Owner or admin rights on the GitHub repository.

## The method in short

GameCI's current method for Personal licenses (the actions this project uses, see
[GameCI version and image](#gameci-version-and-image)) is:

1. Activate a Personal license in Unity Hub on your own PC. This writes a license file `Unity_lic.ulf`.
2. Store the **whole content** of that file as the GitHub secret `UNITY_LICENSE`, and your Unity login as the
   secrets `UNITY_EMAIL` and `UNITY_PASSWORD`.
3. The GameCI actions read the three secrets and activate Unity inside the CI container.

Older guides tell you to run the action `game-ci/unity-request-activation-file`, download an `.alf` file and upload it
at `license.unity3d.com`. Don't: that action is marked "no longer maintained and should not be used", and Unity no
longer offers manual activation of Personal licenses (GameCI, [Common issues](https://game.ci/docs/troubleshooting/common-issues)).
License files are not tied to a Unity version or platform (GameCI, [Activation](https://game.ci/docs/github/activation)),
so a file made by the Windows Hub works in GameCI's Linux containers and for Unity 6000.7.1f1.

## Step 1: activate a Personal license in Unity Hub

If a license is already listed in Unity Hub, still do these steps, and check the file's date in step 2.

1. Open **Unity Hub** and sign in with the Unity account CI will use.
2. Open **Preferences** (the gear icon, or the menu **Unity Hub → Preferences**) and select **Licenses**.
3. Click **Add** and choose **Get a free personal license**. Accept the terms if asked.
4. Leave Unity Hub signed in until you have finished step 3 below.

GameCI warns that a license can show in Unity Hub **without** a `.ulf` file being written; that is why you click
**Add** even when a license is already listed.

## Step 2: find the license file

On Windows the file is:

```text
C:\ProgramData\Unity\Unity_lic.ulf
```

(Unity's documentation writes it as `%PROGRAMDATA%\Unity\Unity_lic.ulf`.) `C:\ProgramData` is a hidden folder: type
the path into the address bar of File Explorer, or turn on **View → Show → Hidden items**.

If Windows User Account Control blocked that folder, Unity writes the file to
`C:\Users\<your user name>\AppData\Local\VirtualStore\ProgramData\Unity\Unity_lic.ulf` instead
([Unity Activation FAQ](https://docs.unity.com/en-us/engine/current/manual/get-started/install-and-upgrade/licenses-and-activation/activation-faq)).

!!! warning "Check the date"
    In File Explorer, look at **Date modified** of `Unity_lic.ulf`. It must be the day you did step 1. Unity's newer
    licensing client may update only its own folder (`C:\Users\<you>\AppData\Local\Unity\licenses`, not used by
    GameCI) and leave an old `.ulf` behind, which will most likely be refused in CI. If the date does not change after **Add → Get a free personal license**, sign out of Unity Hub, sign in again and
    repeat step 1; if it still does not change, ask on the GameCI Discord (linked from [game.ci](https://game.ci/);
    the Activation page points there for Personal license screens that look different) before going on.

Do not attach, paste or send this file anywhere except into the GitHub secret in step 3: not into the repository,
an issue, a chat, an email or an AI assistant.

## Step 3: add the three repository secrets

1. Open the repository on GitHub (`https://github.com/<owner>/hv_game`).
2. Click **Settings** (top bar of the repository; you need admin rights to see it).
3. In the left sidebar, open **Secrets and variables** and click **Actions**.
4. On the **Secrets** tab, click **New repository secret**.
5. Add the license:
    1. **Name:** `UNITY_LICENSE`
    2. **Secret:** open `Unity_lic.ulf` in Notepad, press **Ctrl+A**, **Ctrl+C**, and paste everything into the box
       with **Ctrl+V**. Paste the whole file unchanged, from the first `<?xml` line to the last line. Close Notepad
       **without saving**.
    3. Click **Add secret**.
6. Click **New repository secret** again and add the email:
    1. **Name:** `UNITY_EMAIL`
    2. **Secret:** the email address you sign in to Unity with.
    3. Click **Add secret**.
7. Click **New repository secret** again and add the password:
    1. **Name:** `UNITY_PASSWORD`
    2. **Secret:** your Unity account password.
    3. Click **Add secret**.
8. Check that the **Repository secrets** list shows exactly `UNITY_EMAIL`, `UNITY_LICENSE` and `UNITY_PASSWORD`
   (spelled exactly so, in capitals). GitHub never shows a secret's value again; to change one, click its pencil
   icon and paste the new value.

The names must be exactly these three: the GameCI examples read `secrets.UNITY_LICENSE`, `secrets.UNITY_EMAIL` and
`secrets.UNITY_PASSWORD` ([Builder](https://game.ci/docs/github/builder)).

## Step 4: sign out of Unity Hub

GameCI's Personal steps end with signing out of Unity Hub after copying the file. Since Unity Hub 3.7.0 there is no
**Return license** button for Personal licenses; signing out is how the seat is given back
([Activation](https://game.ci/docs/github/activation), [Returning a license](https://game.ci/docs/github/returning-a-license)).
You can sign in again later to use Unity on your PC; if CI then reports that no seats are available, see
[If it fails](#if-it-fails).

## Two-factor authentication

GameCI's activation pages do not say how accounts with two-factor authentication (2FA) behave with `UNITY_EMAIL`
and `UNITY_PASSWORD`; this is **not confirmed** either way. What is known:

- With a Personal license the license itself comes from the file in `UNITY_LICENSE`; the email and password are
  the account it belongs to.
- GameCI's troubleshooting page advises: use an email as the user name, check that you can sign in on Unity's website
  with exactly these credentials, avoid special characters in the password (they can break command lines), and, if you
  sign in to Unity with Google, first set a password on the Unity website and use your Google email with it
  ([Common issues](https://game.ci/docs/troubleshooting/common-issues)).
- Keep 2FA on to begin with. Only if the first run (see below) fails at activation with a message about a
  verification code, consider a separate Unity account for CI only, with a long unique password and its own Personal
  license, instead of turning 2FA off on your main account. Third-party tools that store an authenticator key as a
  secret exist, but they are not part of GameCI's documented steps and are not used here.

## How to check that it worked

The secrets are only used when the Unity workflow of task T-101 exists. After it is merged:

1. Open the repository's **Actions** tab and the latest run of the Unity workflow (pushes to `main` and pull
   requests from branches of this repository run it).
2. The step that runs `game-ci/unity-test-runner` or `game-ci/unity-builder` must get past activation and run the
   tests or the build. A green run means the license works.
3. In the log, secret values appear as `***`. The workflow never prints them; it may check that they are set with
   a step that only tests for an empty value (for example `if [ -z "$UNITY_LICENSE" ]; then exit 1; fi`), never with
   `echo`.

## If it fails

| Symptom in the log | What to do |
|---|---|
| A secret is reported empty or missing | Check the three names in Settings → Secrets and variables → Actions (exact spelling). Runs started from a fork never get secrets (see [Security](#security)). |
| The license is refused, invalid or expired | The `.ulf` is probably old. Repeat steps 1 to 4 with a fresh file and update `UNITY_LICENSE` (pencil icon → paste the new content). |
| "The digital signature is invalid" | The file content was changed on the way, for example by a missing line or an editor that re-saved it. Paste it again, unchanged. GameCI's troubleshooting describes this for other CI systems, with storing the file as base64 as a workaround; only the workflow would have to decode it then. |
| "No available seats" or too many activations | A seat is still held. Sign out of Unity Hub on the PC; if you can't reach that PC, sign in at [id.unity.com](https://id.unity.com/), open **My Account → My Seats**, select the activation and choose **Remove selected activations** ([Unity Activation FAQ](https://docs.unity.com/en-us/engine/current/manual/get-started/install-and-upgrade/licenses-and-activation/activation-faq)). Then rerun the workflow. |
| Login fails | Sign in on Unity's website with the same email and password; check 2FA and special characters (see above). Update `UNITY_PASSWORD` if you changed the password. |

A `License return failed` message at the end of a run does not by itself mean a seat was lost
([Returning a license](https://game.ci/docs/github/returning-a-license)).

Unity binds an activation to a machine: Unity asks you to return a license before you switch computers or change the
hardware or operating system of yours (Activation FAQ). After such a change, activate again and replace
`UNITY_LICENSE`.

## Renewing or replacing the secrets

- **New license file** (after a failure, a new PC or a reinstall): steps 1 to 4, then edit `UNITY_LICENSE`.
- **Changed Unity password:** edit `UNITY_PASSWORD` the same day, or the next run fails.
- **Suspected leak** (a value was pasted somewhere it shouldn't be): change the Unity password at
  [id.unity.com](https://id.unity.com/), remove the activations under **My Seats**, activate again and replace all
  three secrets.

How long a Personal license file stays valid is not stated in the GameCI or Unity pages checked; if runs start
failing at activation after months of working, renew the file as above.

## Security

- The values of the three secrets live **only** in GitHub's encrypted secrets. They never go into the repository, a
  commit message, a pull request, an issue, the docs, a log, a chat or a message to an agent. The agents of this
  project do not open the license file and do not ask for the password.
- GitHub replaces secret values with `***` in logs, but warns that structured values (JSON, XML, YAML) can defeat
  this masking ([Secure use reference](https://docs.github.com/en/actions/reference/security/secure-use)). The `.ulf`
  is XML, so the workflow must never print `UNITY_LICENSE`, even partly.
- Secrets are not passed to workflows triggered from a **fork** ([Using secrets](https://docs.github.com/en/actions/how-tos/write-workflows/choose-what-workflows-do/use-secrets)).
  A pull request from a fork therefore cannot run the Unity job; that is intended. The workflow must not use
  `pull_request_target` to work around it.
- GameCI does not store your credentials or the license file; the secrets are used only during the build and test
  steps (GameCI, [Activation](https://game.ci/docs/github/activation)).

## GameCI version and image

Decided for the workflow `.github/workflows/unity.yml` (T-101) from the research of T-250 (2026-12-23):

- **Editor image:** `unityci/editor:ubuntu-6000.7.1f1-webgl-4.0.0` exists on Docker Hub (generation 4, pushed
  2026-12-17, about 7.9 GB). There are no generation-3 tags for 6000.7.1f1, so `game-ci/unity-builder@v4`, whose
  default is generation 3, fails without an image override. The project stays on 6000.7.1f1.
- **Desktop image** (`unity-desktop.yml`, T-410): `unityci/editor:ubuntu-6000.7.1f1-windows-mono-4.0.0`, generation 4, about 5.9 GB, for
  Windows and Linux. Unity lists no Linux Mono module for the Linux Editor, so we expect it to be built in; the first run has to prove it.
- **Build:** `game-ci/unity-builder@v6.0.1`, a thin wrapper around `game-ci/cli` (`unityVersion: auto` reads
  `ProjectVersion.txt`), with `cliVersion: v0.1.85` pinned so a run is reproducible, `targetPlatform: WebGL`,
  `projectPath: unity`, `customImage` set to the image above and `buildMethod: HvGame.Editor.BuildScript.WebGL`.
  Its inputs were checked in the action's `action.yml` at tag v6.0.1.
- **Tests:** `game-ci/unity-test-runner@v4.4.1` with `containerRegistryImageVersion: 4` and the same image,
  `testMode: all` (edit and play mode), code coverage off (the package is not installed); its inputs were checked
  in `action.yml` at tag v4.4.1.
- **Pins:** release tags (`v6.0.1`, `v4.4.1`), not moving major tags, so a new GameCI release changes nothing until
  the pins are raised on purpose.
- **Runner:** a standard `ubuntu-latest` runner (public repository: free; 4 CPUs, 16 GB RAM, 14 GB SSD). A
  free-disk-space step runs first because of the image size. The LFS store (`.git/lfs`, keyed on
  `git lfs ls-files -l`) and `unity/Library` (keyed on the hashes of `Assets`, `Packages`, `ProjectSettings` and the
  rules package) are cached; artifacts (`unity-webgl`, `unity-test-results`) are kept 30 and 5 days (500 MB of artifact
  storage on the free plan).
- **Expected time:** the first run about 25 to 45 minutes (an estimate), later runs 10 to 20 minutes with the caches.
- **Known issues** (GameCI): IL2CPP memory use, shared memory (fixed in v6), stale `Library/*.pid` files (fixed in
  `game-ci/cli` 0.1.74 and later).

Sources: [unity-builder releases](https://github.com/game-ci/unity-builder/releases),
[unity-test-runner releases](https://github.com/game-ci/unity-test-runner/releases),
[unityci/editor tags](https://hub.docker.com/r/unityci/editor/tags),
[GitHub-hosted runners](https://docs.github.com/en/actions/using-github-hosted-runners/using-github-hosted-runners/about-github-hosted-runners)
and [Actions billing](https://docs.github.com/en/billing/managing-billing-for-your-products/managing-billing-for-github-actions/about-billing-for-github-actions).

## WebGL smoke test

The edit- and play-mode tests run in the Editor on Mono. The WebGL player runs IL2CPP code with managed stripping,
and some failures only happen there: in December 2026 the player stopped at the start screen with
`pool JSON is invalid at voltages.hv24: Cannot deserialize readonly or fixed size dictionary`, because Newtonsoft
builds a `ReadOnlyDictionary`/`ReadOnlyCollection` by reflection for `IReadOnlyDictionary`/`IReadOnlyList`
members. The pool model now uses `Dictionary<,>`/`List<>` (a C# test, `PreserveTests`, rejects interface
collections), and the `unity-build` job starts the built player once, after the size check:

1. `actions/setup-node` (Node 22), then `npm install --prefix "$RUNNER_TEMP/pw" playwright@1.49.1` and
   `playwright install --with-deps chromium`, outside the repository.
2. `node scripts/webgl_smoke.mjs unity/Builds/WebGL --timeout 180 --log webgl-playthrough/smoke-console.log` serves
   the build from a small Node static server on `127.0.0.1`, opens it in headless Chromium with software WebGL
   (`--use-gl=swiftshader --enable-unsafe-swiftshader`) and prints every console line. `--log` also writes them and
   the result to `smoke-console.log` in the play-through folder, also on a failure (T-262).
3. It passes on Boot's ready line `[Boot] seed <n>, ...` and then checks that the canvas fills the 1280x720 window.
   It fails on Boot's warning (`[Boot] Could not start the game: ...`), the template's `[Template]` load error, an
   uncaught page error, or no ready line within 180 s. A failed smoke test fails the job, so no `unity-webgl`
   artifact is uploaded and Pages never publishes that build; the `webgl-playthrough` upload (`if: always()`) still
   runs and carries `smoke-console.log`, so the failure can be read from the artifact.

`tests/js/webgl_smoke.test.mjs` checks the console classification, the server, the arguments and the log file
without a browser, and
`tests/test_workflows.py` checks the steps. To run it on a downloaded build: install `playwright` into a folder
outside the repo, set `PW_NODE_MODULES` to its `node_modules`, then `node scripts/webgl_smoke.mjs <build folder>`.

**Full-window canvas:** the build uses the project template `unity/Assets/WebGLTemplates/HvGame/index.html`
(`PROJECT:HvGame`, set by `BuildScript.ApplyWebSettings` and in ProjectSettings). It is Unity's Minimal loader
(same Build files, Brotli with the decompression fallback) with a fixed canvas of `100vw` x `100vh` on the panel
colour `#0C121C`, no margins or scroll bars, and `matchWebGLToCanvasSize`, so the render size follows the window.

## WebGL play-through

Software WebGL in a local browser takes a laptop to nearly full CPU, so the slice is played on the runner instead.
After the `unity-webgl` upload, `unity-build` runs `node scripts/webgl_playthrough.mjs unity/Builds/WebGL --out
webgl-playthrough --timeout 180`. It reuses the smoke test's static server and Chromium flags (`serve`, `LAUNCH_ARGS`
from `scripts/webgl_smoke.mjs`). The pointer lock is the browser's real one: the game asks for it inside the click
(T-263, see below), and the keys move without it. Then, at 1280x720:

| Step | Input | Detected by | Screenshot |
|---|---|---|---|
| Start screen | none | Boot's `[Boot] seed ...` line | `01-start.png` |
| Start | a click on the backdrop (keyboard focus), Enter, Tab + Enter, then clicks down the Start button's column (computed from `Start.uss` and the panel scale) | GameRunner's `[Game] run: ...` line | - |
| HUD | a click right of the centre (LockCursor) | the same line | `02-hud.png` |
| Inventory | I, then I again | not verified (no console line) | `03-inventory.png` |
| Pause | Esc | not verified (PausePanel's `[Pause] open resume=<x>,<y>` line gives Resume's position) | `04-pause.png` |
| Resume | a click on Resume at that position (fractions of the canvas), Esc if it missed (T-269) | `[Pause] resume`, then `[Player] pointer lock on`: verified when both follow the click; *not verified* (never failed) if the click missed or the browser refused the lock; the note says whether the game asked (`requestPointerLock` calls counted by the init script) | `04b-resume.png` |
| Look | a click right of the centre, then the mouse 200 px left | `[Player] pointer lock on`, then GameRunner's `[Player] spawn` / `[Player] look yaw=.. pitch=..` lines: verified when the yaw turned more than 5 degrees (T-263); **fails the run otherwise** | `05-look.png` |
| Moved | a click, then W held 3 s | GameRunner's `[Player] spawn` / `[Player] pos` lines: verified when the feet moved more than 0.3 m (T-261); otherwise the run fails (T-262) | `06-moved.png` |
| First person | V, then V again (T-265) | `PlayerView`'s `[Player] view first` line: verified if seen; never fails the run. The game starts in third person, so the HUD and moved shots show the worker | `07-first-person.png` |

**Mouse look (T-263).** The user's play test in Brave found that mouse look did not work: `Cursor.lockState` was set
from an Input System callback, which runs in Unity's Update after the browser's mousedown has returned, so the
browser refused the lock or deferred it to a later click, and without the lock the player did nothing. Now the
plugin `Assets/Plugins/WebGL/PointerLock.jslib` asks for the lock in a mousedown listener on the canvas while the game
wants it (`CursorLock.Want`: in play and no panel open), the keys move without the lock as on /play/
(`PlayActivity`), and a "Click to look around" hint shows meanwhile. The Look step tests that path without the old
emulation: one click must lock the pointer and a mouse move must turn the view. If headless Chromium refuses the real
lock, the script switches on an init-script stand-in (`POINTER_LOCK_SHIM`, off by default) that grants the game's
own `requestPointerLock` and never locks by itself, clicks again and logs which way the lock was held. No lock after
that, or no turn, fails the run.

**Resume locks in the same click (T-269).** While the pause screen is open `CursorLock.Want` is false, so the
mousedown on Resume asks for nothing, and UI Toolkit fires the button on the pointer up, in a later Unity frame: the
Resume click used to close the screen without the lock, and the player needed a second click (on /play/ main.js
`resume()` locks inside the Resume click). Now the plugin notes the time of a click made while Want is false (a click
on a panel), and when Want turns true within 1.5 s of it (`PlayActivity.WantsLock`: the panel closed) it asks for
the lock right there. That is still inside the click's user activation, which browsers keep for a few seconds after
the gesture (HTML transient activation; checked with `navigator.userActivation.isActive` where it exists). A click on
Restart, New route or the Reduce-flashing checkbox keeps the panel open, so Want stays false and nothing locks; any
panel a click closes (inventory, questions, summary) locks too, as `resume()` does on /play/. A key press after the
click (Enter on Resume, Esc) cancels it: a keyboard resume plays on unlocked with the "Click to look around" hint, as
on /play/. The Resume step checks the click path; headless Chromium may refuse the real lock, so it never fails the run.

GameRunner logs `[Player] pos` at most once a second and only after the feet moved at least 0.05 m
(`GameRunner.PositionLogDue`), so the line after the feet stop is within 0.05 m of where they stopped and the
measured distance is not under-reported. Start, Look and Moved must be seen in the console, or the run fails: for
Moved, no `[Player] pos` line after W, or less than 0.3 m (low enough for the slow software-WebGL runner). Resume and
First person have console lines too, but are only reported as *not verified* without them. Inventory and Pause are
always reported as *not verified*, with whether the picture changed since the last shot, and never fail the run
(Pause's `[Pause] open` line only gives the position of Resume). The run also fails on a console error (except the browser's own
`favicon.ico` request), an `...Exception` in any console line, Boot's `Could not start the game`, the template's
`[Template]` load error, an uncaught page error, a failed Look step, or a wait longer than 180 s (the step has a 20-minute limit). On a
failure it adds `99-failure.png`.

**Magenta guard (T-260).** The HUD and moved screenshots are decoded in Node (`decodePng`, no PNG package) and the
run fails when more than 3 % of their pixels are Unity's error magenta (R > 240, G < 16, B > 240): a material whose
shader is missing or stripped from the player. The first CI play-through showed the whole 3D view in magenta while
the UI Toolkit HUD was fine, because the greybox copied `GameObject.CreatePrimitive`'s material, which in a player
build is the built-in Default-Material that URP cannot draw. The site, stations and aim outline now copy the asset
`Assets/Resources/Greybox.mat` (URP Simple Lit); an asset in `Resources` is always in the build with its shader and
the variants of its keywords, and `tests/test_unity_stripping.py` checks it. The limit was 20 % at first and is 3 %
since T-262, so a single object with a missing shader fails too (the greybox palette has no magenta). The share is
logged as a `[play]` line;
the check runs after the `unity-webgl` upload, so a failing build stays downloadable.

The artifact `webgl-playthrough` (7 days, uploaded with `if: always()`) holds the smoke test's `smoke-console.log`,
the screenshots, `console.log` (every
console line with a time stamp and the script's own `[play]` lines, including which Start input worked and whether
the pointer lock was held, real or granted) and `summary.txt`. Download it from the run page (Actions -> Unity -> the run ->
Artifacts) or with `gh run download <run id> --name webgl-playthrough`. A failed play-through fails the job, so Pages
skips that run, but the `unity-webgl` build is still uploaded for debugging.

`tests/js/webgl_playthrough.test.mjs` checks the pure parts (console classification, Start click points, panel
scale, screenshot compare, summary, arguments, the pointer-lock shim, the PNG decoder, the magenta classifier and
the `[Player]` position and look lines with their checks) and `tests/test_workflows.py` the step, its
order and the artifact. To run it on a downloaded build, as for the smoke test: `PW_NODE_MODULES=<folder>/node_modules
node scripts/webgl_playthrough.mjs <build folder> --out <folder>` (on a machine that can afford software WebGL).

## Publishing at /unity/

Version 2 is frozen (tag `v2.0.0`, 2026-12-24) and its WebGL build is committed once in `builds/v2.0.0/game` (plain
git, no LFS; it never changes). `.github/workflows/pages.yml` serves it at `/v2/unity/` and at `/unity/` with
`scripts/assemble_unity.sh` (T-196), so neither path needs Unity or a CI artifact. Newer builds of `main` can replace
`/unity/` (never `/v2/unity/`) through a **repository variable**, not a secret: `UNITY_PUBLISH` (Settings → Secrets
and variables → Actions → Variables).

- **Off** (unset, or anything but `true`; the state while version 2 is frozen): `/unity/` and `/v2/unity/` both
  serve the frozen v2.0.0 build. `scripts/assemble_site.sh` still writes a small "coming soon" page at `/unity/` (in
  the docs' colours, linking `/play/`, `/v1/play/` and the documentation), which the frozen build replaces; only
  Render's suspended Blueprint, which does not copy the build, would keep it. No Unity build is downloaded, and a
  finished `unity.yml` run does not redeploy the site.
- **On** (`true`): after the frozen builds, `.github/workflows/pages.yml` looks up, with `gh api`, the successful
  `unity.yml` runs on `main`, newest first, takes the first whose `unity-webgl` artifact has not expired, downloads
  it with `gh run download` (the job has `actions: read`) and runs `scripts/assemble_unity.sh`, which replaces the
  frozen build at `/unity/` with it. A green Unity run on `main` triggers the Pages workflow (`workflow_run`), so a
  new build goes live by itself.
- **Only this repository's own builds:** Pages takes artifacts only from `push` or `workflow_dispatch` runs whose
  head repository is this repository (the API query and the build job's `if` both check it), never from a fork's
  pull request whose branch happens to be named `main`.
- **No build left:** `unity-webgl` is kept 30 days. If none is left, a push or manual Pages run still deploys,
  with a warning, and `/unity/` keeps the frozen v2.0.0 build; only a run triggered by `unity.yml` fails, so `/`,
  `/play/`, `/v1/play/`, `/v2/unity/` and `/kanban/` never fail because of Unity. A fresh build is one click:
  Actions → Unity → Run workflow on `main` (`workflow_dispatch`).
- **Who turns it on:** only the maintainer, with the user's OK; with version 2 frozen it stays off. Agents do not
  change repository variables.
- **No Unity, no LFS in Pages:** the Pages job only copies the committed build or downloads a finished one; it
  checks out with `lfs: false` and needs no Unity secrets.
- **MIME types:** GitHub Pages sets the types from the extension and sends no `Content-Encoding`. The build uses
  Brotli with the decompression fallback (see [Development](development.md)), so its `Build/` files end in
  `.unityweb` and are served without `Content-Encoding` (as `application/vnd.unity`, checked 2026-12-27); the
  loader detects the compression and decompresses them in JavaScript. `assemble_unity.sh` refuses a build with
  `.br`/`.gz` files (no fallback), which would not start on Pages
  (`tests/test_workflows.py` also checks that `builds/v2.0.0/game/Build` has none), and any target that is not a
  relative folder inside `site/` (absolute, empty, `.` or with a `..` segment), since it replaces the target with
  `rm -rf`.

To check the assembled site locally: `uv run hv-game export`, `mkdocs build --strict`, `bash
scripts/assemble_site.sh`, then `bash scripts/assemble_unity.sh builds/v2.0.0/game v2/unity` and `bash
scripts/assemble_unity.sh builds/v2.0.0/game unity`, and serve `site/` (e.g. `python -m http.server -d site`).

## Sources

Checked on 2026-12-22.

- GameCI, [Activation](https://game.ci/docs/github/activation): Personal license steps, the `.ulf` locations, the
  three secret names, signing out of Unity Hub.
- GameCI, [Returning a license](https://game.ci/docs/github/returning-a-license): returning Personal and Pro seats,
  "no available seats".
- GameCI, [Builder](https://game.ci/docs/github/builder): the `env` block with the three secrets.
- GameCI, [Common issues](https://game.ci/docs/troubleshooting/common-issues): no manual Personal activation,
  password and Google-login tips, "digital signature is invalid".
- GameCI, [unity-request-activation-file](https://github.com/game-ci/unity-request-activation-file): marked no
  longer maintained.
- Unity 6.7 (6000.7) Manual, [Activation FAQ](https://docs.unity.com/en-us/engine/current/manual/get-started/install-and-upgrade/licenses-and-activation/activation-faq):
  `%PROGRAMDATA%\Unity\Unity_lic.ulf`, the VirtualStore location, returning licenses, My Seats.
- GitHub Docs, [Using secrets in GitHub Actions](https://docs.github.com/en/actions/how-tos/write-workflows/choose-what-workflows-do/use-secrets)
  and [Secure use reference](https://docs.github.com/en/actions/reference/security/secure-use).

Not confirmed by these sources: how 2FA accounts behave, how long a Personal `.ulf` stays valid, and whether a
`.ulf` from Unity's newer licensing client is still written by every Unity Hub version.
