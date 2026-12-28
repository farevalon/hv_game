"""One settings object for the safety assistant and its server, read from the environment and ``.env``.

Secrets (``OPENROUTER_API_KEY``, ``HVGAME_ACCESS_CODE``) are ``SecretStr``: they never show in ``repr``, logs or
responses. On Render they are the service's secret environment variables; locally they come from ``.env``.
"""

from __future__ import annotations

from pathlib import Path

from pydantic import AliasChoices, Field, SecretStr
from pydantic_settings import BaseSettings, SettingsConfigDict

from hv_game.cases.loader import ROOT

DEFAULT_MODEL = "google/gemini-2.5-flash-lite"
"""Cheap, tool-capable model on OpenRouter (USD 0.10 / 0.40 per million input / output tokens, checked 2026-12-27)."""

ALLOWED_MODELS = (
    DEFAULT_MODEL,
    "openai/gpt-4.1-nano",
    "mistralai/mistral-small-3.2-24b-instruct",
)
"""Models the server accepts for ``HVGAME_ASSISTANT_MODEL`` (all cheap and tool-capable, from three vendors)."""


USAGE_LOG = ROOT / "data" / "assistant_usage.csv"
"""Per-call usage (time, model, tokens, cost; never the question or the key), gitignored."""


def _env(name: str) -> AliasChoices:
    return AliasChoices(name, name.lower())


class Settings(BaseSettings):
    """Assistant and server settings. Environment variables win over ``.env``."""

    model_config = SettingsConfigDict(
        env_file=ROOT / ".env", env_file_encoding="utf-8", extra="ignore", populate_by_name=True, env_ignore_empty=True
    )

    openrouter_api_key: SecretStr | None = Field(default=None, validation_alias=_env("OPENROUTER_API_KEY"))
    model: str = Field(default=DEFAULT_MODEL, validation_alias=_env("HVGAME_ASSISTANT_MODEL"))
    access_code: SecretStr | None = Field(default=None, validation_alias=_env("HVGAME_ACCESS_CODE"))
    rate_per_minute: int = Field(default=6, ge=1, validation_alias=_env("HVGAME_RATE_PER_MINUTE"))
    rate_per_day: int = Field(default=60, ge=1, validation_alias=_env("HVGAME_RATE_PER_DAY"))
    failed_codes_per_hour: int = Field(default=30, ge=2, validation_alias=_env("HVGAME_FAILED_CODES_PER_HOUR"))
    """Wrong or missing access codes per hour over all visitors; past it every code check waits. At least 2, so the
    per-visitor cap (at most this - 1) is always below it."""
    failed_codes_per_address: int = Field(default=10, ge=1, validation_alias=_env("HVGAME_FAILED_CODES_PER_ADDRESS"))
    """Wrong codes per hour from one visitor (IPv6 by /64), checked first; kept below ``failed_codes_per_hour``."""
    trusted_proxy_hops: int = Field(default=0, ge=0, le=5, validation_alias=_env("HVGAME_TRUSTED_PROXY_HOPS"))
    """Reverse proxies in front of the app that append to X-Forwarded-For: 0 locally (socket peer), 1 on Render."""
    max_tool_steps: int = Field(default=5, ge=1, le=5)
    max_output_tokens: int = Field(default=600, ge=50, le=2000)
    timeout_s: float = Field(default=40.0, gt=0)
    time_budget_s: float = Field(default=60.0, gt=0)
    """Overall time for one question: no new model call (nor retry) starts after it, and the server answers 504 then.
    A model call already running when the budget ends still finishes in the background, so spending can continue for
    that one call (its usage is still logged)."""
    usage_log: Path | None = Field(default=USAGE_LOG, validation_alias=_env("HVGAME_USAGE_LOG"))

    @property
    def enabled(self) -> bool:
        """Whether the assistant can answer: a key is set and the model is on the allow-list."""
        key = self.openrouter_api_key.get_secret_value().strip() if self.openrouter_api_key else ""
        return bool(key) and self.model in ALLOWED_MODELS
