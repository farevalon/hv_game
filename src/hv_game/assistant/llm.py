"""The one LLM factory of the assistant: LangChain ``ChatOpenAI`` on OpenRouter's OpenAI-compatible API."""

from __future__ import annotations

from langchain_core.language_models import BaseChatModel
from langchain_openai import ChatOpenAI

from hv_game.assistant.config import Settings

OPENROUTER_BASE_URL = "https://openrouter.ai/api/v1"


def make_llm(settings: Settings) -> BaseChatModel:
    """A chat model for ``settings.model`` on OpenRouter; responses carry the cost (``usage: {include: true}``).

    Raises ``RuntimeError`` when no key is configured, so callers turn it into a message.
    """
    if not settings.enabled or settings.openrouter_api_key is None:
        raise RuntimeError("The assistant is not configured: no OPENROUTER_API_KEY, or the model is not allowed.")
    return ChatOpenAI(
        model=settings.model,
        api_key=settings.openrouter_api_key,
        base_url=OPENROUTER_BASE_URL,
        temperature=0.2,
        max_tokens=settings.max_output_tokens,
        timeout=settings.timeout_s,
        max_retries=0,  # the agent retries a 502/503 once itself (agent.invoke_with_retry); no hidden retries
        extra_body={"usage": {"include": True}},
        default_headers={"X-Title": "HV Safety Trainer"},
    )
