"""FastAPI app of version 1.1: the web game (``web/``) and the safety assistant at ``/api/assistant``.

Run locally with ``uv run python main.py --app`` (uvicorn on 127.0.0.1) or on Render (``render.yaml``). The
OpenRouter key stays on the server. Protection: an access code (``HVGAME_ACCESS_CODE``; without one the assistant
answers only to localhost), a global limit on wrong codes, a per-visitor rate limit keyed on the address the trusted
proxy saw (``HVGAME_TRUSTED_PROXY_HOPS``, never a client-written X-Forwarded-For entry) and size limits, plus the
spending limit set on the key in OpenRouter. Questions and the key are never logged.
"""

from __future__ import annotations

import asyncio
import logging
from collections.abc import Callable
from pathlib import Path

import openai
from fastapi import FastAPI, Request
from fastapi.responses import JSONResponse, RedirectResponse
from fastapi.staticfiles import StaticFiles
from langchain_core.language_models import BaseChatModel
from pydantic import ValidationError
from starlette.concurrency import run_in_threadpool

from hv_game.assistant.agent import Knowledge, ask
from hv_game.assistant.config import Settings
from hv_game.assistant.llm import make_llm
from hv_game.assistant.models import MAX_QUESTION_CHARS, AskRequest
from hv_game.cases.loader import ROOT
from hv_game.server.security import (
    AddressFailureLimit,
    FailureLimit,
    RateLimiter,
    client_address,
    code_matches,
    is_json,
    is_local,
    same_origin,
    visitor_key,
)

WEB_DIR = ROOT / "web"
MAX_BODY_BYTES = 16_384
"""Largest accepted request body (a 1000-character question plus the run context fits easily)."""
NO_STORE = {"Cache-Control": "no-store"}
log = logging.getLogger("hv_game.server")


def _error(status: int, message: str, headers: dict | None = None) -> JSONResponse:
    return JSONResponse({"error": message}, status_code=status, headers={**NO_STORE, **(headers or {})})


def upstream_message(error: Exception) -> tuple[int, str]:
    """A status and a short message for a failed LLM call; never the exception text (it could echo request data)."""
    status = getattr(error, "status_code", None)
    if isinstance(error, openai.AuthenticationError) or status == 401:
        return 502, "The server's OpenRouter key was rejected. Tell the trainer who runs this server."
    if status == 402:
        return 502, "The assistant's OpenRouter credit or spending limit is used up. Try again later."
    if isinstance(error, openai.RateLimitError) or status == 429:
        return 503, "The language model is busy (rate limited). Try again in a minute."
    if isinstance(error, openai.APITimeoutError | TimeoutError):
        return 504, "The language model took too long to answer. Try again."
    if isinstance(error, openai.APIConnectionError):
        return 502, "The server cannot reach OpenRouter right now. Try again later."
    return 502, f"The language model service failed{f' ({status})' if status else ''}. Try again later."


def create_app(
    settings: Settings | None = None,
    llm_factory: Callable[[Settings], BaseChatModel] = make_llm,
    knowledge: Knowledge | None = None,
    web_dir: Path = WEB_DIR,
) -> FastAPI:
    """Build the app; tests pass fake settings, a fake LLM factory and their own web folder."""
    settings = settings or Settings()
    limiter = RateLimiter(settings.rate_per_minute, settings.rate_per_day)
    failures = FailureLimit(settings.failed_codes_per_hour)
    # Below the global cap, so one visitor alone can never fill the global window (and lock everybody out).
    address_failures = AddressFailureLimit(
        min(settings.failed_codes_per_address, settings.failed_codes_per_hour - 1)  # config: failed_codes_per_hour >= 2
    )
    state: dict = {"knowledge": knowledge}
    app = FastAPI(title="HV Safety Trainer v1.1", docs_url=None, redoc_url=None, openapi_url=None)

    def code() -> str:
        return settings.access_code.get_secret_value().strip() if settings.access_code else ""

    def visitor(request: Request) -> str:
        peer = request.client.host if request.client else None
        return client_address(peer, request.headers.getlist("x-forwarded-for"), settings.trusted_proxy_hops)

    def lockout(wait: float, message: str) -> JSONResponse:
        return _error(429, f"{message} Wait {round(wait)} s and try again.", {"Retry-After": str(round(wait))})

    def allowed(request: Request) -> bool:
        """With an access code configured everybody needs it; without one only localhost may ask."""
        return bool(code()) or is_local(request.headers.get("host"), visitor(request), settings.trusted_proxy_hops)

    @app.get("/api/assistant/status")
    def status(request: Request) -> JSONResponse:
        enabled = settings.enabled and allowed(request)
        body = {
            "enabled": enabled,
            "model": settings.model if enabled else None,
            "access_code_required": bool(code()),
            "max_question_chars": MAX_QUESTION_CHARS,
            "limits": {"per_minute": settings.rate_per_minute, "per_day": settings.rate_per_day},
        }
        if not enabled:
            local_only = "The assistant answers only on localhost."
            body["reason"] = local_only if settings.enabled else "No OpenRouter key on the server."
        return JSONResponse(body, headers=NO_STORE)

    @app.post("/api/assistant")
    async def assistant(request: Request) -> JSONResponse:
        length = request.headers.get("content-length")
        if length is not None and (not length.isdigit() or int(length) > MAX_BODY_BYTES):
            return _error(413, f"The request is too large (at most {MAX_BODY_BYTES} bytes).")
        if not is_json(request.headers.get("content-type")):
            return _error(415, "Send the question as JSON (Content-Type: application/json).")
        if not same_origin(request.headers.get("origin"), request.headers.get("host")):
            return _error(403, "Questions are accepted only from this server's own pages.")
        if not settings.enabled:
            return _error(503, "The assistant is not configured on this server.")
        if not allowed(request):
            return _error(403, "The assistant answers only on localhost unless the server has an access code.")
        key = visitor_key(visitor(request))
        if code():  # the lock-outs come first: a refused request uses none of the visitor's question quota
            wait = address_failures.wait(key)
            if wait:
                return lockout(wait, "Too many wrong access codes from your address.")
            wait = failures.wait()
            if wait:
                return lockout(wait, "Too many wrong access codes on this server.")
        wait = limiter.check(key)
        if wait:
            return lockout(wait, "Too many questions.")
        if code() and not code_matches(request.headers.get("x-access-code"), code()):
            address_failures.record(key)
            failures.record()
            return _error(401, "Wrong or missing access code.")
        raw = bytearray()
        async for part in request.stream():  # stop reading past the limit, also without a Content-Length
            raw += part
            if len(raw) > MAX_BODY_BYTES:
                return _error(413, f"The request is too large (at most {MAX_BODY_BYTES} bytes).")
        try:
            ask_request = AskRequest.model_validate_json(bytes(raw))
        except ValidationError as error:
            first = error.errors()[0]
            message = str(first.get("msg", "invalid request")).removeprefix("Value error, ")
            where = ".".join(str(p) for p in first.get("loc", ()))
            return _error(422, message if where == "question" else f"Invalid request ({where}): {message}")
        if state["knowledge"] is None:
            state["knowledge"] = Knowledge.load()
        try:
            llm = llm_factory(settings)
        except RuntimeError as error:  # make_llm: not configured
            return _error(503, str(error))
        try:
            # The agent stops starting model calls after the budget; wait_for bounds the response time as well (the
            # worker thread finishes its current call in the background).
            answer = await asyncio.wait_for(
                run_in_threadpool(ask, ask_request, llm, state["knowledge"], settings), settings.time_budget_s
            )
        except Exception as error:  # boundary: an LLM failure becomes a message, never a traceback or request data
            status_code, message = upstream_message(error)
            # Only the error's type and status: never the question, the context or the key.
            log.warning(
                "assistant call failed: %s (status %s)", type(error).__name__, getattr(error, "status_code", None)
            )
            return _error(status_code, message)
        return JSONResponse(answer.model_dump(), headers=NO_STORE)

    @app.get("/play")
    def play_redirect() -> RedirectResponse:
        return RedirectResponse("/play/")

    if (web_dir / "index.html").is_file():
        app.mount("/play", StaticFiles(directory=web_dir, html=True), name="play")
        app.mount("/", StaticFiles(directory=web_dir, html=True), name="game")
    return app
