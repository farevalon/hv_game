"""Lexical retrieval (Okapi BM25) over the safety-basis chunks: small, deterministic and with no embedding calls."""

from __future__ import annotations

import math
import re
from collections import Counter

_TOKEN = re.compile(r"[a-z0-9]+(?:\.[0-9]+)?")
STOPWORDS = frozenset(
    "a an and are as at be by can do does for from has have how i in is it its may must not of on or so than that the "
    "their then there these this to was what when where which who why will with you your".split()
)


def tokenize(text: str) -> list[str]:
    """Lower-case word and number tokens without stop words ("1.5 m" keeps "1.5")."""
    return [t for t in _TOKEN.findall(text.lower()) if t not in STOPWORDS]


class Bm25:
    """BM25 index over chunks ``{id, title, text, ...}``; the title counts twice, so a heading match ranks higher."""

    def __init__(self, chunks: list[dict], k1: float = 1.5, b: float = 0.75) -> None:
        self.chunks = chunks
        self.k1, self.b = k1, b
        self.docs = [Counter(tokenize(f"{c['title']} {c['title']} {c['text']}")) for c in chunks]
        self.lengths = [sum(d.values()) for d in self.docs]
        self.avg = sum(self.lengths) / len(self.lengths) if self.lengths else 0.0
        df = Counter(t for d in self.docs for t in d)
        n = len(self.docs)
        self.idf = {t: math.log(1 + (n - f + 0.5) / (f + 0.5)) for t, f in df.items()}

    def search(self, query: str, k: int = 4) -> list[tuple[dict, float]]:
        """The ``k`` best chunks for ``query`` with their scores (only chunks sharing a term; best first)."""
        terms = set(tokenize(query))
        scored = []
        for chunk, doc, length in zip(self.chunks, self.docs, self.lengths, strict=True):
            score = 0.0
            for t in terms:
                f = doc.get(t, 0)
                if f:
                    norm = f + self.k1 * (1 - self.b + self.b * length / (self.avg or 1))
                    score += self.idf[t] * f * (self.k1 + 1) / norm
            if score > 0:
                scored.append((chunk, score))
        scored.sort(key=lambda pair: -pair[1])
        return scored[:k]
