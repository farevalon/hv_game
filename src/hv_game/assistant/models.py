"""Request and response shapes of the assistant (``POST /api/assistant``), with bounded sizes.

The browser sends only what the trainee has already seen: finished stations and the failure that just happened,
never the steps or answers of the station still being played (``web/js/flameoffer.js`` builds it; ``extra="forbid"``
rejects any other field).
"""

from __future__ import annotations

from typing import Annotated, Literal

from pydantic import BaseModel, ConfigDict, Field, StringConstraints, field_validator

MAX_QUESTION_CHARS = 1000

Short = Annotated[str, StringConstraints(strip_whitespace=True, max_length=160)]
Text = Annotated[str, StringConstraints(strip_whitespace=True, max_length=800)]


class _Strict(BaseModel):
    model_config = ConfigDict(extra="forbid")


class Failure(_Strict):
    """What just went wrong in play (a penalty, an electrocution, an outage), as the game reported it."""

    kind: Short
    text: Text
    case: Short = ""
    voltage: Short = ""
    rule: Text = ""
    explanation: Text = ""


class StationResult(_Strict):
    """One finished station of the run (or the current one's mistakes so far, without its steps)."""

    title: Short
    points: int = Field(ge=0, le=100)
    completed: bool
    mistakes: list[Text] = Field(default_factory=list, max_length=12)
    recommendation: Text = ""
    common_mistake: Text = ""


class Context(_Strict):
    """Where the trainee asks from: ``play`` (via the flame), ``between_stations`` (case summary) or ``report``."""

    phase: Literal["play", "between_stations", "report"] = "between_stations"
    current_station: Short = ""
    current_case: Annotated[str, StringConstraints(strip_whitespace=True, pattern=r"^([CE]\d{2})?$")] = ""
    """The pool id of the station being played (``C12``, ``E04``); the agent withholds its excerpts by this id."""
    failure: Failure | None = None
    run: list[StationResult] = Field(default_factory=list, max_length=8)


class AskRequest(_Strict):
    """A question (1 to 1000 characters) and its context."""

    question: str
    context: Context = Field(default_factory=Context)

    @field_validator("question")
    @classmethod
    def _bounded(cls, value: str) -> str:
        value = value.strip()
        if not value:
            raise ValueError("Please type a question.")
        if len(value) > MAX_QUESTION_CHARS:
            raise ValueError(f"The question is too long ({len(value)} characters, at most {MAX_QUESTION_CHARS}).")
        return value


class Source(BaseModel):
    """A numbered source: the chunk of docs/safety-basis.md the answer may cite as [n]."""

    n: int
    id: str
    title: str
    url: str
    cited: bool = False


class ToolCall(BaseModel):
    """A tool call of the agent, shown compactly in the panel."""

    name: str
    args: dict
    summary: str


class Usage(BaseModel):
    """Tokens and cost of one answer (all LLM calls of the question)."""

    calls: int = 0
    input_tokens: int = 0
    output_tokens: int = 0
    cost: float = 0.0
    cost_reported: bool = True


class Answer(BaseModel):
    """The assistant's reply."""

    answer: str
    sources: list[Source] = Field(default_factory=list)
    tool_calls: list[ToolCall] = Field(default_factory=list)
    usage: Usage = Field(default_factory=Usage)
    model: str = ""
    capped: bool = False
