"""render.yaml (T-315): the static site stays as it was; the v1.1 app is a Python web service with secret env vars."""

from pathlib import Path

import yaml

ROOT = Path(__file__).resolve().parents[1]


def services():
    return {s["name"]: s for s in yaml.safe_load((ROOT / "render.yaml").read_text(encoding="utf-8"))["services"]}


def test_static_site_unchanged():
    site = services()["hv-safety-trainer"]
    assert site["runtime"] == "static" and site["staticPublishPath"] == "site"


def test_v11_app_service():
    app = services()["hv-safety-trainer-v11"]
    assert (app["type"], app["runtime"], app["plan"]) == ("web", "python", "free")
    assert 'uv" sync --locked' in app["buildCommand"] and "hv-game export" in app["buildCommand"]
    assert "hv_game.server.app:create_app" in app["startCommand"] and "$PORT" in app["startCommand"]
    assert "--factory" in app["startCommand"] and "0.0.0.0" in app["startCommand"]
    env = {e["key"]: e for e in app["envVars"]}
    for secret in ("OPENROUTER_API_KEY", "HVGAME_ACCESS_CODE"):
        assert env[secret] == {"key": secret, "sync": False}  # set in the dashboard, never a value in the repo
    assert app["healthCheckPath"] == "/api/assistant/status"


def test_v11_app_trusts_only_renders_proxy_hop():
    """uvicorn's --forwarded-allow-ips="*" would take the client-written leftmost X-Forwarded-For entry (T-321)."""
    app = services()["hv-safety-trainer-v11"]
    assert "--no-proxy-headers" in app["startCommand"] and "forwarded-allow-ips" not in app["startCommand"]
    env = {e["key"]: e.get("value") for e in app["envVars"]}
    assert env["HVGAME_TRUSTED_PROXY_HOPS"] == "1"
