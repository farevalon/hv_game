"""The Unity workflow (unity.yml): triggers, pins, secrets, the size check and the WebGL smoke test; the WebGL
template; pages.yml's /unity/ publish switch."""

import re
import shutil
import subprocess
from pathlib import Path

import pytest
import yaml

WORKFLOW = Path(__file__).parents[1] / ".github" / "workflows" / "unity.yml"


@pytest.fixture(scope="module")
def text() -> str:
    return WORKFLOW.read_text(encoding="utf-8")


@pytest.fixture(scope="module")
def flow(text) -> dict:
    data = yaml.safe_load(text)
    data["on"] = data.pop(True, data.get("on"))  # YAML 1.1 reads the key `on` as True
    return data


def steps(flow, job):
    return flow["jobs"][job]["steps"]


def uses(flow, job):
    return [step["uses"] for step in steps(flow, job) if "uses" in step]


def test_triggers(flow):
    on = flow["on"]
    assert set(on) == {"push", "pull_request", "workflow_dispatch"}  # never pull_request_target
    assert on["push"]["branches"] == ["main"]
    for event in ("push", "pull_request"):
        paths = on[event]["paths"]
        for path in ("unity/**", "rules/**", "cases/**", ".github/workflows/unity.yml"):
            assert path in paths, (event, path)


def test_job_names_are_fixed(flow):
    # The names go into the branch ruleset later (T-228); renaming a required job blocks merging.
    assert {job: spec["name"] for job, spec in flow["jobs"].items()} == {
        "unity-test": "unity-test",
        "unity-build": "unity-build",
    }


def test_fork_pull_requests_are_skipped(flow):
    for spec in flow["jobs"].values():
        assert "head.repo.full_name == github.repository" in spec["if"]


def test_actions_are_pinned(flow):
    for job in flow["jobs"]:
        for ref in uses(flow, job):
            assert re.search(r"@v\d+(\.\d+)*$", ref), ref
    assert "game-ci/unity-test-runner@v4.4.1" in uses(flow, "unity-test")
    assert "game-ci/unity-builder@v6.0.1" in uses(flow, "unity-build")
    assert flow["env"]["UNITY_IMAGE"] == "unityci/editor:ubuntu-6000.7.1f1-webgl-4.0.0"


def test_editor_image_matches_the_project(flow):
    version = re.search(
        r"m_EditorVersion:\s*(\S+)",
        (Path(__file__).parents[1] / "unity" / "ProjectSettings" / "ProjectVersion.txt").read_text(encoding="utf-8"),
    ).group(1)
    assert f"-{version}-webgl-" in flow["env"]["UNITY_IMAGE"]


def test_secrets_are_never_printed(text):
    for line in text.splitlines():
        if re.search(r"\b(echo|printf|cat)\b", line):
            assert "UNITY_" not in line.replace("Unity secrets not set:$missing", ""), line
    assert "set -x" not in text


def test_unity_steps_get_the_licence_and_run_the_export_first(flow):
    for job in flow["jobs"]:
        names = [step.get("name", step.get("uses", step.get("run", ""))) for step in steps(flow, job)]
        export = next(i for i, step in enumerate(steps(flow, job)) if "hv-game export --unity" in step.get("run", ""))
        unity = next(i for i, step in enumerate(steps(flow, job)) if "game-ci/" in step.get("uses", ""))
        assert export < unity, names
        env = steps(flow, job)[unity]["env"]
        assert set(env) == {"UNITY_LICENSE", "UNITY_EMAIL", "UNITY_PASSWORD"}
        assert all(value == f"${{{{ secrets.{key} }}}}" for key, value in env.items())


def test_build_uses_the_build_script_and_the_shared_size_check(flow):
    build = next(step for step in steps(flow, "unity-build") if "unity-builder" in step.get("uses", ""))
    assert build["with"]["buildMethod"] == "HvGame.Editor.BuildScript.WebGL"
    assert build["with"]["targetPlatform"] == "WebGL"
    assert build["with"]["cliVersion"] == "v0.1.85"
    runs = [step.get("run", "") for step in steps(flow, "unity-build")]
    assert "uv run python scripts/unity.py size unity/Builds/WebGL" in runs
    upload = next(step for step in steps(flow, "unity-build") if "upload-artifact" in step.get("uses", ""))
    assert upload["with"]["name"] == "unity-webgl"
    assert upload["with"]["path"] == "unity/Builds/WebGL"
    assert upload["with"]["retention-days"] == 30  # Pages publishes the latest one at /unity/


def test_lfs_cache_and_library_cache(flow):
    for job in flow["jobs"]:
        caches = [step["with"]["path"] for step in steps(flow, job) if "actions/cache" in step.get("uses", "")]
        assert ".git/lfs" in caches and "unity/Library" in caches


# Pages (.github/workflows/pages.yml): /unity/ is a 'coming soon' page until the UNITY_PUBLISH switch is on (T-100).

ROOT = Path(__file__).parents[1]
PAGES = ROOT / ".github" / "workflows" / "pages.yml"
SWITCH = "vars.UNITY_PUBLISH == 'true'"


@pytest.fixture(scope="module")
def pages_text() -> str:
    return PAGES.read_text(encoding="utf-8")


@pytest.fixture(scope="module")
def pages(pages_text) -> dict:
    data = yaml.safe_load(pages_text)
    data["on"] = data.pop(True, data.get("on"))
    return data


def test_pages_never_uses_lfs_or_unity(pages, pages_text):
    for spec in pages["jobs"].values():
        for step in spec.get("steps", []):
            if "actions/checkout" in step.get("uses", ""):
                assert step.get("with", {}).get("lfs", False) is False, step
            assert "game-ci/" not in step.get("uses", "")
            assert "lfs pull" not in step.get("run", "")
    assert "lfs: true" not in pages_text
    assert "secrets.UNITY_" not in pages_text


def test_pages_switch_off_keeps_the_main_build_unpublished(pages):
    build = steps(pages, "build")
    runs = [step.get("run", "") for step in build]
    assemble = runs.index("bash scripts/assemble_site.sh")
    # Every Unity step that downloads a main build is behind the switch, and comes after assemble_site.sh wrote the
    # coming-soon page; the frozen v2.0.0 build (T-196) needs no switch, as it is committed in builds/.
    unity = [
        i
        for i, step in enumerate(build)
        if "unity" in (step.get("name", "") + step.get("run", "")).lower()
        and "builds/v2.0.0" not in step.get("run", "")
    ]
    assert unity and all(i > assemble for i in unity)
    assert all(build[i].get("if", "").startswith(SWITCH) for i in unity)
    # A run triggered by unity.yml builds nothing while the switch is off (nor after a failed Unity run).
    condition = pages["jobs"]["build"]["if"]
    assert "github.event_name != 'workflow_run'" in condition
    assert "github.event.workflow_run.conclusion == 'success'" in condition and SWITCH in condition


def test_pages_publishes_only_this_repositorys_main_builds(pages):
    # Never a fork pull request whose branch is named main: the job's `if` and the API query both check it.
    condition = " ".join(pages["jobs"]["build"]["if"].split())
    assert "github.event.workflow_run.event == 'push'" in condition
    assert "github.event.workflow_run.head_repository.full_name == github.repository" in condition
    assert "pull_request" not in condition
    run = next(step for step in steps(pages, "build") if "gh run download" in step.get("run", ""))["run"]
    assert '.event == \\"push\\"' in run
    assert '.head_repository.full_name == \\"$REPO\\"' in run
    assert "pull_request" not in run


def test_pages_without_an_artifact_falls_back_unless_triggered_by_unity(pages):
    build = steps(pages, "build")
    download = next(step for step in build if "gh run download" in step.get("run", ""))
    run = download["run"]
    assert download["id"] == "unity" and download["env"]["EVENT"] == "${{ github.event_name }}"
    fail = run.split('if [ "$EVENT" = "workflow_run" ]; then', 1)[1].split("fi", 1)[0]
    assert "::error::" in fail and "exit 1" in fail
    assert "::warning::" in run and 'echo "found=false" >> "$GITHUB_OUTPUT"' in run and "exit 0" in run
    assert "/unity/ keeps the frozen v2.0.0 build" in run and "coming-soon" not in run  # T-196: v2 is on Pages
    assert run.rstrip().endswith('echo "found=true" >> "$GITHUB_OUTPUT"')
    serve = build[build.index(download) + 1]
    assert serve["if"] == f"{SWITCH} && steps.unity.outputs.found == 'true'"


def test_coming_soon_page_links_the_playable_versions():
    script = (ROOT / "scripts" / "assemble_site.sh").read_text(encoding="utf-8")
    assert "cat > site/unity/index.html" in script
    page = script.split("cat > site/unity/index.html <<'HTML'", 1)[1].split("\nHTML", 1)[0]
    assert "coming soon" in page.lower()
    for href in ('href="../play/"', 'href="../v1/play/"', 'href="../"'):
        assert href in page
    assert "<script" not in page  # light: no Unity loader, no JavaScript


def test_pages_switch_on_downloads_the_latest_green_artifact(pages):
    assert pages["permissions"]["actions"] == "read"
    assert pages["on"]["workflow_run"] == {"workflows": ["Unity"], "types": ["completed"], "branches": ["main"]}
    build = steps(pages, "build")
    download = next(step for step in build if "gh run download" in step.get("run", ""))
    assert download["if"] == SWITCH
    run = download["run"]
    assert "actions/workflows/unity.yml/runs?branch=main&status=success" in run
    assert "--name unity-webgl" in run and "select(.expired | not)" in run
    assert download["env"]["GH_TOKEN"] == "${{ github.token }}"
    serve = build[build.index(download) + 1]
    assert serve["run"] == "bash scripts/assemble_unity.sh unity-webgl"
    upload = next(i for i, step in enumerate(build) if "upload-pages-artifact" in step.get("uses", ""))
    assert build.index(serve) < upload


def test_pages_other_paths_unchanged(pages):
    runs = [step.get("run", "") for step in steps(pages, "build")]
    assert "mkdocs build --strict" in runs
    assert "bash scripts/assemble_frozen.sh frozen/v1 v1" in runs
    frozen = next(step for step in steps(pages, "build") if step.get("with", {}).get("ref") == "v1.0.0")
    assert frozen["with"]["path"] == "frozen/v1"
    paths = pages["on"]["push"]["paths"]
    assert "scripts/assemble_unity.sh" in paths and "scripts/assemble_site.sh" in paths
    assert "builds/**" in paths  # T-196: the frozen v2.0.0 build
    frozen_v2 = next(i for i, run in enumerate(runs) if "builds/v2.0.0/game v2/unity" in run)
    assert "bash scripts/assemble_unity.sh builds/v2.0.0/game unity" in runs[frozen_v2]
    publish = runs.index("bash scripts/assemble_unity.sh unity-webgl")
    assert runs.index("bash scripts/assemble_frozen.sh frozen/v1 v1") < frozen_v2 < publish
    game = ROOT / "builds" / "v2.0.0" / "game"
    assert (game / "index.html").is_file()
    # The whole build is committed: .gitignore's build/ rule once hid Build/ (case-insensitive on Windows).
    for name in ("WebGL.loader.js", "WebGL.framework.js.unityweb", "WebGL.wasm.unityweb", "WebGL.data.unityweb"):
        assert (game / "Build" / name).is_file(), f"builds/v2.0.0/game/Build/{name} is missing"


BASH = shutil.which("bash")


def _site(tmp_path):
    (tmp_path / "scripts").mkdir()
    shutil.copy(ROOT / "scripts" / "assemble_unity.sh", tmp_path / "scripts")
    (tmp_path / "site" / "unity").mkdir(parents=True)
    (tmp_path / "site" / "index.html").write_text("docs", encoding="utf-8")
    (tmp_path / "site" / "unity" / "index.html").write_text("coming soon", encoding="utf-8")
    build = tmp_path / "unity-webgl"
    (build / "Build").mkdir(parents=True)
    (build / "index.html").write_text("unity", encoding="utf-8")
    return build


@pytest.mark.skipif(BASH is None, reason="needs bash")
def test_assemble_unity_replaces_the_coming_soon_page(tmp_path):
    build = _site(tmp_path)
    (build / "Build" / "WebGL.wasm.unityweb").write_bytes(b"x")
    subprocess.run([BASH, "scripts/assemble_unity.sh", "unity-webgl"], cwd=tmp_path, check=True, capture_output=True)
    assert (tmp_path / "site" / "unity" / "index.html").read_text(encoding="utf-8") == "unity"
    assert (tmp_path / "site" / "unity" / "Build" / "WebGL.wasm.unityweb").exists()
    assert (tmp_path / "site" / "index.html").read_text(encoding="utf-8") == "docs"


@pytest.mark.skipif(BASH is None, reason="needs bash")
def test_assemble_unity_puts_a_build_at_a_target(tmp_path):
    build = _site(tmp_path)
    subprocess.run(
        [BASH, "scripts/assemble_unity.sh", "unity-webgl", "v2/unity"], cwd=tmp_path, check=True, capture_output=True
    )
    assert (tmp_path / "site" / "v2" / "unity" / "index.html").read_text(encoding="utf-8") == "unity"
    assert (tmp_path / "site" / "unity" / "index.html").read_text(encoding="utf-8") == "coming soon"
    assert build.exists()


@pytest.mark.skipif(BASH is None, reason="needs bash")
def test_assemble_unity_refuses_a_build_without_the_decompression_fallback(tmp_path):
    build = _site(tmp_path)
    (build / "Build" / "WebGL.wasm.br").write_bytes(b"x")
    result = subprocess.run([BASH, "scripts/assemble_unity.sh", "unity-webgl"], cwd=tmp_path, capture_output=True)
    assert result.returncode != 0 and b"decompression fallback" in result.stderr
    assert (tmp_path / "site" / "unity" / "index.html").read_text(encoding="utf-8") == "coming soon"


@pytest.mark.skipif(BASH is None, reason="needs bash")
def test_assemble_unity_refuses_a_build_without_Build(tmp_path):
    build = _site(tmp_path)
    shutil.rmtree(build / "Build")
    result = subprocess.run([BASH, "scripts/assemble_unity.sh", "unity-webgl"], cwd=tmp_path, capture_output=True)
    assert result.returncode != 0 and b"Build missing" in result.stderr
    assert (tmp_path / "site" / "unity" / "index.html").read_text(encoding="utf-8") == "coming soon"


@pytest.mark.skipif(BASH is None, reason="needs bash")
@pytest.mark.parametrize("target", ["..", ".", "", "/tmp/x", "../x", "a/../..", "unity/.."])
def test_assemble_unity_refuses_a_target_outside_site(tmp_path, target):
    # T-319: the script runs rm -rf "site/$target"; ".." would delete the repository root, "." or "" all of site/.
    build = _site(tmp_path)
    result = subprocess.run(
        [BASH, "scripts/assemble_unity.sh", "unity-webgl", target], cwd=tmp_path, capture_output=True
    )
    assert result.returncode != 0 and b"target" in result.stderr
    assert (tmp_path / "site" / "index.html").read_text(encoding="utf-8") == "docs"
    assert (tmp_path / "site" / "unity" / "index.html").read_text(encoding="utf-8") == "coming soon"
    assert (tmp_path / "scripts" / "assemble_unity.sh").exists() and build.exists()


def test_frozen_v2_build_has_no_br_or_gz_files():
    # Pages sends no Content-Encoding: the committed build must use the decompression fallback (.unityweb only).
    build = ROOT / "builds" / "v2.0.0" / "game" / "Build"
    assert build.is_dir()
    assert not [p.name for p in build.rglob("*") if p.suffix in (".br", ".gz")]
    assert any(p.suffix == ".unityweb" for p in build.iterdir())


# WebGL smoke test (docs/unity-ci.md#webgl-smoke-test): the built IL2CPP player must start a game in headless Chromium.


def test_build_starts_the_player_after_the_size_check(flow):
    build = steps(flow, "unity-build")
    runs = [step.get("run", "") for step in build]
    size = runs.index("uv run python scripts/unity.py size unity/Builds/WebGL")
    smoke = next(i for i, run in enumerate(runs) if run.startswith("node scripts/webgl_smoke.mjs unity/Builds/WebGL"))
    upload = next(i for i, step in enumerate(build) if "upload-artifact" in step.get("uses", ""))
    assert size < smoke < upload  # a player that cannot start is never uploaded, so Pages never publishes it
    node = next(i for i, step in enumerate(build) if "actions/setup-node" in step.get("uses", ""))
    install = next(i for i, run in enumerate(runs) if 'playwright" install --with-deps chromium' in run)
    assert size < node < install < smoke
    assert '"$RUNNER_TEMP/pw"' in runs[install] and re.search(r"playwright@\d+\.\d+\.\d+", runs[install])
    assert build[smoke]["env"]["PW_NODE_MODULES"] == "${{ runner.temp }}/pw/node_modules"
    for event in ("push", "pull_request"):
        assert "scripts/webgl_smoke.mjs" in flow["on"][event]["paths"]


def test_a_failed_smoke_test_leaves_its_console_log(flow):
    # T-262: the smoke test writes its log into the play-through folder, which is uploaded with if: always() even
    # when the smoke step fails (the steps between are skipped, the upload is not).
    build = steps(flow, "unity-build")
    runs = [step.get("run", "") for step in build]
    smoke = next(i for i, run in enumerate(runs) if run.startswith("node scripts/webgl_smoke.mjs"))
    log = re.search(r"--log (\S+)", runs[smoke])
    assert log, "the smoke step writes no log file"
    uploads = [
        i for i, step in enumerate(build) if step.get("if") == "always()" and "upload-artifact" in step.get("uses", "")
    ]
    always = next(i for i in uploads if log.group(1).startswith(build[i]["with"]["path"].rstrip("/") + "/"))
    assert smoke < always
    assert build[always]["with"]["retention-days"] == 7
    script = (ROOT / "scripts" / "webgl_smoke.mjs").read_text(encoding="utf-8")
    assert '"--log"' in script and "writeLog(options.log, lines)" in script


def test_smoke_script_waits_for_boot_and_fails_on_its_errors():
    script = (ROOT / "scripts" / "webgl_smoke.mjs").read_text(encoding="utf-8")
    for flag in ("--use-gl=swiftshader", "--enable-unsafe-swiftshader"):
        assert flag in script
    assert "Could not start the game" in script and '"pageerror"' in script and "timeout" in script
    boot = (ROOT / "unity" / "Assets" / "Scripts" / "Boot" / "Boot.cs").read_text(encoding="utf-8")
    assert 'Debug.Log($"[Boot] seed {' in boot  # the ready line the script waits for
    result = (ROOT / "unity" / "Assets" / "Scripts" / "Boot" / "BootResult.cs").read_text(encoding="utf-8")
    assert '"Could not start the game: {reason}"' in result


# WebGL play-through (docs/unity-ci.md#webgl-play-through): screenshots of the slice from the runner, not the laptop.


def test_build_plays_through_and_uploads_the_screenshots(flow):
    build = steps(flow, "unity-build")
    runs = [step.get("run", "") for step in build]
    smoke = next(i for i, run in enumerate(runs) if run.startswith("node scripts/webgl_smoke.mjs"))
    play = next(
        i for i, run in enumerate(runs) if run.startswith("node scripts/webgl_playthrough.mjs unity/Builds/WebGL")
    )
    assert "--out webgl-playthrough" in runs[play]
    assert build[play]["env"]["PW_NODE_MODULES"] == "${{ runner.temp }}/pw/node_modules"
    assert build[play]["env"]["PLAYWRIGHT_BROWSERS_PATH"] == "${{ runner.temp }}/pw-browsers"
    assert build[play]["timeout-minutes"] <= 30
    uploads = {step["with"]["name"]: i for i, step in enumerate(build) if "upload-artifact" in step.get("uses", "")}
    assert smoke < uploads["unity-webgl"] < play < uploads["webgl-playthrough"]
    upload = build[uploads["webgl-playthrough"]]
    assert upload["if"] == "always()"
    assert upload["with"]["path"] == "webgl-playthrough"
    assert upload["with"]["retention-days"] == 7
    for event in ("push", "pull_request"):
        assert "scripts/webgl_playthrough.mjs" in flow["on"][event]["paths"]


def test_playthrough_script_reuses_the_smoke_test_and_waits_for_the_game_scene():
    script = (ROOT / "scripts" / "webgl_playthrough.mjs").read_text(encoding="utf-8")
    assert 'from "./webgl_smoke.mjs"' in script and "LAUNCH_ARGS" in script and "serve(" in script
    assert '"pageerror"' in script and "addInitScript(POINTER_LOCK_SHIM)" in script
    for shot in ("01-start.png", "02-hud.png", "03-inventory.png", "04-pause.png", "05-look.png", "06-moved.png"):
        assert shot in script, shot
    assert '"07-first-person.png"' in script  # T-265: the optional V step (first person, then back)
    assert '"path": "<Keyboard>/v"' in (ROOT / "unity" / "Assets" / "Input" / "HvGame.inputactions").read_text("utf-8")
    # T-263: the look step fails the run, and the lock stand-in is off unless the real lock is refused.
    assert "window.__hvLockShim = false;" in script and "await finish(`look: " in script
    runner = (ROOT / "unity" / "Assets" / "Scripts" / "Run" / "GameRunner.cs").read_text(encoding="utf-8")
    assert 'Debug.Log($"[Game] run: {' in runner  # the line the play-through waits for after Start
    assert "[Player] look yaw=" in runner and "LogLook(player);" in runner  # the look step's line (T-263)
    keys = (ROOT / "unity" / "Assets" / "Input" / "HvGame.inputactions").read_text(encoding="utf-8")
    for binding in ("<Keyboard>/i", "<Keyboard>/escape", "<Keyboard>/w", "<Mouse>/leftButton"):
        assert f'"path": "{binding}"' in keys, binding
    assert "webgl-playthrough/" in (ROOT / ".gitignore").read_text(encoding="utf-8")


def test_webgl_template_fills_the_window():
    template = ROOT / "unity" / "Assets" / "WebGLTemplates" / "HvGame"
    page = (template / "index.html").read_text(encoding="utf-8")
    for meta in (template.parent.with_suffix(".meta"), template.with_suffix(".meta"), template / "index.html.meta"):
        assert re.search(r"^guid: [0-9a-f]{32}$", meta.read_text(encoding="utf-8"), re.M), meta
    tags = ("LOADER_FILENAME", "DATA_FILENAME", "FRAMEWORK_FILENAME", "CODE_FILENAME", '"StreamingAssets"')
    for tag in tags:
        assert tag in page, tag
    assert "100vw" in page and "100vh" in page and "overflow: hidden" in page and "matchWebGLToCanvasSize: true" in page
    settings = (ROOT / "unity" / "ProjectSettings" / "ProjectSettings.asset").read_text(encoding="utf-8")
    assert re.search(r"^  webGLTemplate: PROJECT:HvGame$", settings, re.M)
    assert re.search(r"^  webGLDecompressionFallback: 1$", settings, re.M)
    script = (ROOT / "unity" / "Assets" / "Editor" / "BuildScript.cs").read_text(encoding="utf-8")
    assert 'Template = "PROJECT:HvGame"' in script and "PlayerSettings.WebGL.template = Template;" in script
    assert "PlayerSettings.WebGL.decompressionFallback = true;" in script


def test_webgl_pointer_lock_is_requested_inside_the_click():
    """T-263: the lock is asked for in the canvas's mousedown (the browser's gesture), not from Update."""
    plugins = ROOT / "unity" / "Assets" / "Plugins" / "WebGL"
    jslib = (plugins / "PointerLock.jslib").read_text(encoding="utf-8")
    for name in ("HvGamePointerLockWant", "HvGamePointerLocked", "HvGamePointerLockExit"):
        assert f"{name}: function" in jslib, name
    assert 'addEventListener("mousedown"' in jslib and "requestPointerLock()" in jslib
    # T-269: a click that closes a panel (Resume) locks when Want turns on shortly after it, never after a key.
    assert 'addEventListener("mouseup"' in jslib and "panelClick" in jslib and "RESUME_CLICK_MS" in jslib
    assert "state.want && !wanted && state.panelClick >= 0" in jslib
    assert 'document.addEventListener("keydown"' in jslib and "userActivation" in jslib
    player = (ROOT / "unity" / "Assets" / "Scripts" / "Player" / "FirstPersonPlayer.cs").read_text(encoding="utf-8")
    assert "CursorLock.Want(PlayActivity.WantsLock(InputEnabled, Active));" in player
    pause = (ROOT / "unity" / "Assets" / "Scripts" / "Ui" / "PausePanel.cs").read_text(encoding="utf-8")
    assert '"[Pause] open resume="' in pause and '"[Pause] resume"' in pause
    meta = (plugins / "PointerLock.jslib.meta").read_text(encoding="utf-8")
    assert re.search(r"^guid: [0-9a-f]{32}$", meta, re.M)
    assert re.search(r"WebGL: WebGL\r?\n    second:\r?\n      enabled: 1", meta)
    scripts = ROOT / "unity" / "Assets" / "Scripts"
    lock = (scripts / "Player" / "CursorLock.cs").read_text(encoding="utf-8")
    assert "#if UNITY_WEBGL && !UNITY_EDITOR" in lock
    assert lock.count("private static extern") == 3
    for name in ("HvGamePointerLockWant", "HvGamePointerLocked", "HvGamePointerLockExit"):
        assert name in lock, name
    # CursorLock is the one place that touches Cursor.lockState.
    for path in scripts.rglob("*.cs"):
        if path.name != "CursorLock.cs":
            assert "Cursor.lockState" not in path.read_text(encoding="utf-8"), path
