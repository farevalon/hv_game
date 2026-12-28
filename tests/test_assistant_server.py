"""The v1.1 FastAPI app (T-315): status, access code, rate limit, size limits, errors; the key never leaks."""

import httpx
import openai
import pytest
from fastapi.testclient import TestClient
from langchain_core.language_models.fake_chat_models import FakeMessagesListChatModel
from langchain_core.messages import AIMessage

import main as entry
from hv_game.assistant.agent import Knowledge
from hv_game.assistant.config import Settings
from hv_game.server import app as server
from hv_game.server.security import (
    AddressFailureLimit,
    FailureLimit,
    RateLimiter,
    client_address,
    code_matches,
    host_name,
    is_json,
    is_local,
    same_origin,
    visitor_key,
)

KEY = "sk-or-v1-TESTKEYTESTKEYTESTKEY"
CODE = "trainer-2026"
QUESTION = {"question": "How far from 24 kV parts?", "context": {"phase": "between_stations"}}


class FakeToolModel(FakeMessagesListChatModel):
    def bind_tools(self, tools, **kwargs):
        return self


def fake_llm(_settings):
    msg = AIMessage(
        content="Keep 1.5 m [1].",
        usage_metadata={"input_tokens": 10, "output_tokens": 5, "total_tokens": 15},
        response_metadata={"token_usage": {"cost": 0.00001}},
    )
    return FakeToolModel(responses=[msg])


@pytest.fixture(scope="module")
def knowledge():
    return Knowledge.load()


@pytest.fixture
def web(tmp_path):
    (tmp_path / "index.html").write_text("<html>game</html>", encoding="utf-8")
    return tmp_path


def make_client(knowledge, web, llm=fake_llm, host="localhost", client=("127.0.0.1", 50000), **kw):
    settings = Settings(_env_file=None, openrouter_api_key=KEY, usage_log=None, **kw)
    app = server.create_app(settings, llm_factory=llm, knowledge=knowledge, web_dir=web)
    return TestClient(app, base_url=f"http://{host}", client=client)


def test_security_helpers():
    assert host_name("LOCALHOST:8000") == "localhost" and host_name("[::1]:80") == "[::1]"
    assert is_local("localhost:8000", "127.0.0.1") and not is_local("evil.example", "127.0.0.1")
    assert not is_local("localhost", "203.0.113.5")
    assert code_matches("abc", "abc") and not code_matches("abd", "abc") and not code_matches(None, "abc")
    assert code_matches("ünï", "ünï")


def test_client_address_trusts_only_the_proxy_hops():
    assert client_address("10.0.0.2", ["1.1.1.1"], 0) == "10.0.0.2"  # local: the socket peer, XFF ignored
    assert client_address("10.0.0.2", ["127.0.0.1, 203.0.113.5"], 1) == "203.0.113.5"  # the entry the proxy wrote
    assert client_address("10.0.0.2", ["9.9.9.9", "8.8.8.8, 203.0.113.5"], 1) == "203.0.113.5"
    assert client_address("10.0.0.2", ["9.9.9.9, 203.0.113.5, 10.0.0.9"], 2) == "203.0.113.5"
    assert client_address("10.0.0.2", [], 1) == "10.0.0.2" and client_address(None, [], 0) == "unknown"
    assert not is_local("localhost", "127.0.0.1", hops=1)  # behind a proxy nobody is local


def test_content_type_and_origin_helpers():
    assert is_json("application/json") and is_json("Application/JSON; charset=utf-8")
    assert not is_json("text/plain") and not is_json(None) and not is_json("application/json-patch+json")
    assert same_origin(None, "localhost:8000") and same_origin("http://localhost:8000", "localhost:8000")
    assert same_origin("https://Trainer.example.com", "trainer.example.com")
    assert not same_origin("https://evil.example", "trainer.example.com") and not same_origin("null", "localhost")
    assert not same_origin("http://localhost:9000", "localhost:8000")


def test_non_json_body_is_refused_with_415(knowledge, web):
    client = make_client(knowledge, web)
    form = client.post("/api/assistant", content=b'{"question": "hi"}', headers={"content-type": "text/plain"})
    assert form.status_code == 415 and "application/json" in form.json()["error"]
    assert client.post("/api/assistant", data={"question": "hi"}).status_code == 415


def test_cross_origin_post_is_refused_with_403(knowledge, web):
    client = make_client(knowledge, web, host="localhost:8000")
    evil = client.post("/api/assistant", json=QUESTION, headers={"Origin": "https://evil.example"})
    assert evil.status_code == 403 and "own pages" in evil.json()["error"]
    assert client.post("/api/assistant", json=QUESTION, headers={"Origin": "null"}).status_code == 403
    own = client.post("/api/assistant", json=QUESTION, headers={"Origin": "http://localhost:8000"})
    assert own.status_code == 200


def test_failure_limit_window():
    now = [0.0]
    failures = FailureLimit(max_failures=2, window_s=100, clock=lambda: now[0])
    failures.record()
    failures.record()
    assert failures.wait() == 100
    now[0] = 100
    assert failures.wait() == 0


def test_rate_limiter_windows():
    now = [0.0]
    limiter = RateLimiter(per_minute=2, per_day=3, clock=lambda: now[0])
    assert limiter.check("a") == 0 and limiter.check("a") == 0
    assert limiter.check("a") > 0 and limiter.check("b") == 0
    now[0] = 61
    assert limiter.check("a") == 0
    now[0] = 130
    assert limiter.check("a") > 3600  # day limit
    now[0] = 86_401
    assert limiter.check("a") == 0


def test_status_local_without_code(knowledge, web):
    body = make_client(knowledge, web).get("/api/assistant/status").json()
    assert body["enabled"] and body["model"] == "google/gemini-2.5-flash-lite"
    assert not body["access_code_required"] and body["max_question_chars"] == 1000


def test_remote_without_code_is_disabled(knowledge, web):
    client = make_client(knowledge, web, host="trainer.example.com", client=("203.0.113.5", 1))
    body = client.get("/api/assistant/status").json()
    assert not body["enabled"] and "localhost" in body["reason"]
    assert client.post("/api/assistant", json=QUESTION).status_code == 403
    rebinding = make_client(knowledge, web, host="evil.example", client=("127.0.0.1", 1))
    assert rebinding.post("/api/assistant", json=QUESTION).status_code == 403


def test_without_key_everything_is_disabled(knowledge, web):
    app = server.create_app(Settings(_env_file=None, openrouter_api_key=None), knowledge=knowledge, web_dir=web)
    client = TestClient(app, base_url="http://localhost", client=("127.0.0.1", 1))
    assert client.get("/api/assistant/status").json()["enabled"] is False
    assert client.post("/api/assistant", json=QUESTION).status_code == 503


def test_answer_local(knowledge, web):
    response = make_client(knowledge, web).post("/api/assistant", json=QUESTION)
    assert response.status_code == 200 and response.headers["cache-control"] == "no-store"
    body = response.json()
    assert body["answer"] == "Keep 1.5 m [1]." and body["usage"]["calls"] == 1
    assert KEY not in response.text


def test_play_context_with_current_case_is_accepted(knowledge, web):
    """The browser's play context names the case by id (T-322); the server's Context accepts it, bounded."""
    context = {"phase": "play", "current_station": "Emergency: Smoke from a 460 V panel", "current_case": "E04"}
    ok = make_client(knowledge, web).post("/api/assistant", json={"question": "Why?", "context": context})
    assert ok.status_code == 200
    bad = make_client(knowledge, web).post(
        "/api/assistant", json={"question": "Why?", "context": {**context, "current_case": "E04 or anything"}}
    )
    assert bad.status_code == 422


def test_access_code_required_remotely(knowledge, web):
    client = make_client(knowledge, web, host="trainer.example.com", client=("203.0.113.5", 1), access_code=CODE)
    status = client.get("/api/assistant/status").json()
    assert status["enabled"] and status["access_code_required"]
    assert client.post("/api/assistant", json=QUESTION).status_code == 401
    assert client.post("/api/assistant", json=QUESTION, headers={"X-Access-Code": "wrong"}).status_code == 401
    ok = client.post("/api/assistant", json=QUESTION, headers={"X-Access-Code": CODE})
    assert ok.status_code == 200 and CODE not in ok.text and KEY not in ok.text


def test_rate_limit_per_visitor(knowledge, web):
    llm_calls = iter([fake_llm(None), fake_llm(None)])
    client = make_client(knowledge, web, llm=lambda s: next(llm_calls), rate_per_minute=2)
    assert client.post("/api/assistant", json=QUESTION).status_code == 200
    assert client.post("/api/assistant", json=QUESTION).status_code == 200
    third = client.post("/api/assistant", json=QUESTION)
    assert third.status_code == 429 and int(third.headers["retry-after"]) > 0 and "Wait" in third.json()["error"]


def test_spoofed_forwarded_for_does_not_reset_the_limit(knowledge, web):
    """Behind Render (one trusted hop) a client-written leftmost X-Forwarded-For entry never picks a new bucket."""
    llm_calls = iter([fake_llm(None) for _ in range(3)])
    client = make_client(
        knowledge,
        web,
        llm=lambda s: next(llm_calls),
        host="trainer.example.com",
        client=("10.0.0.2", 1),
        access_code=CODE,
        rate_per_minute=2,
        trusted_proxy_hops=1,
    )
    headers = {"X-Access-Code": CODE}
    statuses = [
        client.post(
            "/api/assistant", json=QUESTION, headers={**headers, "X-Forwarded-For": f"198.51.100.{i}, 203.0.113.5"}
        ).status_code
        for i in range(3)
    ]
    assert statuses == [200, 200, 429]
    other = client.post("/api/assistant", json=QUESTION, headers={**headers, "X-Forwarded-For": "203.0.113.6"})
    assert other.status_code == 200  # a different real client has its own bucket


def test_forwarded_localhost_from_a_remote_client_is_not_local(knowledge, web):
    direct = make_client(knowledge, web, client=("203.0.113.5", 1))  # local default: hops 0, XFF ignored
    spoof = {"X-Forwarded-For": "127.0.0.1"}
    assert direct.get("/api/assistant/status", headers=spoof).json()["enabled"] is False
    assert direct.post("/api/assistant", json=QUESTION, headers=spoof).status_code == 403
    proxied = make_client(knowledge, web, client=("10.0.0.2", 1), trusted_proxy_hops=1)
    assert proxied.post("/api/assistant", json=QUESTION, headers=spoof).status_code == 403
    both = {"X-Forwarded-For": "127.0.0.1, 203.0.113.5"}
    assert proxied.post("/api/assistant", json=QUESTION, headers=both).status_code == 403


def test_global_limit_on_wrong_access_codes(knowledge, web):
    client = make_client(
        knowledge,
        web,
        host="trainer.example.com",
        client=("10.0.0.2", 1),
        access_code=CODE,
        trusted_proxy_hops=1,
        failed_codes_per_hour=3,
        rate_per_minute=50,
    )
    wrong = [
        client.post(
            "/api/assistant", json=QUESTION, headers={"X-Access-Code": f"guess{i}", "X-Forwarded-For": f"203.0.113.{i}"}
        ).status_code
        for i in range(4)
    ]
    assert wrong == [401, 401, 401, 429]  # from four different addresses: the brake is global
    right = client.post("/api/assistant", json=QUESTION, headers={"X-Access-Code": CODE, "X-Forwarded-For": "9.9.9.9"})
    assert right.status_code == 429 and "wrong access codes" in right.json()["error"]


def test_visitor_key_groups_ipv6_by_its_64():
    assert visitor_key("2001:db8:1:2:aaaa::1") == visitor_key("2001:DB8:1:2:ffff::9") == "2001:db8:1:2::/64"
    assert visitor_key("2001:db8:1:3::1") != visitor_key("2001:db8:1:2::1")
    assert visitor_key("::ffff:203.0.113.5") == visitor_key("203.0.113.5") == "203.0.113.5"
    assert visitor_key("unknown") == "unknown"


def test_address_failure_limit_window():
    now = [0.0]
    failures = AddressFailureLimit(max_failures=2, window_s=100, clock=lambda: now[0], max_visitors=2)
    failures.record("a")
    failures.record("a")
    assert failures.wait("a") == 100 and failures.wait("b") == 0
    now[0] = 100
    assert failures.wait("a") == 0
    for visitor in ("b", "c", "d"):  # memory stays bounded: visitors without recent failures are dropped
        failures.record(visitor)
    assert len(failures.failures) <= 3


def _remote(knowledge, web, **kw):
    settings = {"access_code": CODE, "trusted_proxy_hops": 1, "rate_per_minute": 50, **kw}
    return make_client(knowledge, web, host="trainer.example.com", client=("10.0.0.2", 1), **settings)


def _post(client, address, code):
    headers = {"X-Access-Code": code, "X-Forwarded-For": address}
    return client.post("/api/assistant", json=QUESTION, headers=headers)


def test_one_address_cannot_lock_out_everybody(knowledge, web):
    """The per-address cap runs before the global one: one guesser is stopped before it fills the window (T-331)."""
    client = _remote(knowledge, web, failed_codes_per_hour=5, failed_codes_per_address=3)
    statuses = [_post(client, "203.0.113.7", f"guess{i}").status_code for i in range(6)]
    assert statuses == [401, 401, 401, 429, 429, 429]
    assert "from your address" in _post(client, "203.0.113.7", CODE).json()["error"]  # even the right code waits
    assert _post(client, "198.51.100.1", CODE).status_code == 200  # the others are not locked out


def test_ipv6_guessers_share_their_64(knowledge, web):
    client = _remote(knowledge, web, failed_codes_per_hour=10, failed_codes_per_address=2)
    statuses = [_post(client, f"2001:db8:1:2::{i + 1:x}", "guess").status_code for i in range(3)]
    assert statuses == [401, 401, 429]  # new addresses inside one /64 are one visitor
    assert _post(client, "2001:db8:1:3::1", CODE).status_code == 200


def test_per_address_cap_stays_below_the_global_cap(knowledge, web):
    client = _remote(knowledge, web, failed_codes_per_hour=3, failed_codes_per_address=10)
    statuses = [_post(client, "203.0.113.7", "guess").status_code for _ in range(3)]
    assert statuses == [401, 401, 429]  # capped at 2 (global - 1), so the global window is never full
    assert _post(client, "198.51.100.1", CODE).status_code == 200


def test_locked_out_requests_use_no_question_quota(knowledge, web, monkeypatch):
    counted = []
    original = RateLimiter.check

    def spy(self, visitor):
        counted.append(visitor)
        return original(self, visitor)

    monkeypatch.setattr(RateLimiter, "check", spy)
    client = _remote(knowledge, web, rate_per_minute=3, failed_codes_per_hour=50, failed_codes_per_address=2)
    assert [_post(client, "203.0.113.7", "guess").status_code for _ in range(2)] == [401, 401]
    assert counted == ["203.0.113.7"] * 2  # wrong codes still count as questions
    locked = [_post(client, "203.0.113.7", CODE) for _ in range(5)]
    assert {r.status_code for r in locked} == {429} and all("wrong access codes" in r.json()["error"] for r in locked)
    assert len(counted) == 2  # refused by the lock-out before the rate limiter: no quota used


@pytest.mark.parametrize(
    ("body", "status", "message"),
    [
        ({"question": ""}, 422, "type a question"),
        ({"question": "x" * 1001}, 422, "too long"),
        ({"question": "ok", "context": {"phase": "play", "steps": ["B"]}}, 422, "Invalid request"),
        ({"question": "ok", "extra": 1}, 422, "Invalid request"),
    ],
)
def test_bad_requests_become_messages(knowledge, web, body, status, message):
    response = make_client(knowledge, web).post("/api/assistant", json=body)
    assert response.status_code == status and message in response.json()["error"]


def test_oversized_body_is_refused(knowledge, web):
    response = make_client(knowledge, web).post(
        "/api/assistant", content=b"{" + b" " * 20_000 + b"}", headers={"content-type": "application/json"}
    )
    assert response.status_code == 413


def test_streamed_oversized_body_without_length_is_refused(knowledge, web):
    def chunks():  # chunked upload: no Content-Length header, so only the streamed count can refuse it
        yield from (b'{"question": "', b"x" * 10_000, b"y" * 10_000, b"z" * 10_000, b'"}')

    response = make_client(knowledge, web).post(
        "/api/assistant", content=chunks(), headers={"content-type": "application/json"}
    )
    assert response.status_code == 413 and "too large" in response.json()["error"]


def test_time_budget_bounds_the_answer(knowledge, web):
    import time

    class Slow(FakeToolModel):
        def invoke(self, *args, **kwargs):
            time.sleep(1.0)
            return super().invoke(*args, **kwargs)

    client = make_client(knowledge, web, llm=lambda s: Slow(responses=[AIMessage(content="late")]), time_budget_s=0.2)
    started = time.monotonic()
    response = client.post("/api/assistant", json=QUESTION)
    assert response.status_code == 504 and "too long" in response.json()["error"]
    assert time.monotonic() - started < 0.9  # answered at the budget, not after the slow call


def test_llm_factory_runtime_error_is_503_but_agent_runtime_errors_are_not(knowledge, web):
    def unconfigured(_settings):
        raise RuntimeError("The assistant is not configured: no key.")

    assert make_client(knowledge, web, llm=unconfigured).post("/api/assistant", json=QUESTION).status_code == 503

    class Broken(FakeToolModel):
        def invoke(self, *args, **kwargs):
            raise RuntimeError("internal detail with the question text")

    response = make_client(knowledge, web, llm=lambda s: Broken(responses=[])).post("/api/assistant", json=QUESTION)
    assert response.status_code == 502 and "internal detail" not in response.text


def _api_error(cls, status):
    request = httpx.Request("POST", "https://openrouter.ai/api/v1/chat/completions")
    response = httpx.Response(status, request=request, json={"error": {"message": f"bad key {KEY}"}})
    return cls(f"Error code: {status} {KEY}", response=response, body=None)


@pytest.mark.parametrize(
    ("error", "status", "words"),
    [
        (_api_error(openai.AuthenticationError, 401), 502, "key was rejected"),
        (_api_error(openai.APIStatusError, 402), 502, "spending limit"),
        (_api_error(openai.RateLimitError, 429), 503, "busy"),
        (_api_error(openai.InternalServerError, 500), 502, "(500)"),
        (openai.APITimeoutError(request=httpx.Request("POST", "https://openrouter.ai")), 504, "too long"),
    ],
)
def test_upstream_errors_become_messages_without_the_key(knowledge, web, error, status, words):
    class Failing(FakeToolModel):
        def invoke(self, *args, **kwargs):
            raise error

    client = make_client(knowledge, web, llm=lambda s: Failing(responses=[]))
    response = client.post("/api/assistant", json=QUESTION)
    assert response.status_code == status and words in response.json()["error"]
    assert KEY not in response.text and "TESTKEY" not in response.text


def test_game_is_served(knowledge, web):
    client = make_client(knowledge, web)
    assert client.get("/").text == "<html>game</html>"
    assert client.get("/play/").text == "<html>game</html>"
    assert client.get("/play", follow_redirects=False).status_code == 307


def test_main_rejects_combined_modes(capsys):
    with pytest.raises(SystemExit):
        entry.main(["--app", "--kanban"])
    assert "cannot be combined" in capsys.readouterr().err


def test_main_app_mode_runs_uvicorn(monkeypatch, tmp_path):
    calls = {}
    monkeypatch.setattr(entry, "build", lambda: [])
    import uvicorn

    monkeypatch.setattr(uvicorn, "run", lambda app, **kw: calls.update(kw, app=app))
    assert entry.main(["--app", "--port", "8123"]) == 0
    assert calls["host"] == "127.0.0.1" and calls["port"] == 8123 and calls["proxy_headers"] is False
