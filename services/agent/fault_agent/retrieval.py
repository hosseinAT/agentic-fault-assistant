"""BM25 search over the Markdown knowledge base."""

from __future__ import annotations

import math
import re
from collections import Counter
from dataclasses import dataclass
from pathlib import Path

from .domain import FAULTS, HEALTHY

KNOWLEDGE_DIR = Path(__file__).resolve().parent.parent / "knowledge"

_STOPWORDS = frozenset(
    "der die das den dem des ein eine einer eines einem einen und oder ist sind im in am an auf "
    "bei mit von vom zu zum zur für nicht es sich wird werden wie auch als aus nach seit".split()
)
_SUFFIXES = ("ungen", "ung", "en", "er", "es", "em", "e", "n", "s")


def tokenize(text: str) -> list[str]:
    tokens = []
    for word in re.findall(r"[a-zäöüß0-9]+", text.lower()):
        if word in _STOPWORDS:
            continue
        for suffix in _SUFFIXES:
            if word.endswith(suffix) and len(word) - len(suffix) >= 4:
                word = word[: -len(suffix)]
                break
        tokens.append(word)
    return tokens


@dataclass(frozen=True)
class Document:
    fault: str
    title: str
    text: str
    checks: tuple[str, ...]
    actions: tuple[str, ...]


@dataclass(frozen=True)
class Hit:
    document: Document
    score: float


def _bullets(text: str, heading: str) -> tuple[str, ...]:
    match = re.search(rf"^## {heading}\n(.*?)(?=^## |\Z)", text, re.M | re.S)
    if match is None:
        raise ValueError(f"Abschnitt fehlt: {heading}")
    return tuple(line[2:].strip() for line in match[1].splitlines() if line.startswith("- "))


class KnowledgeBase:
    def __init__(self, root: Path = KNOWLEDGE_DIR, k1: float = 1.5, b: float = 0.75) -> None:
        self._documents: dict[str, Document] = {}
        for path in sorted(root.glob("*.md")):
            text = path.read_text(encoding="utf-8")
            if path.stem not in FAULTS:
                raise ValueError(f"Kein bekanntes Fehlerbild: {path.name}")
            self._documents[path.stem] = Document(
                path.stem,
                text.splitlines()[0].removeprefix("# "),
                text,
                _bullets(text, "Prüfschritte"),
                _bullets(text, "Maßnahmen"),
            )
        missing = FAULTS.keys() - self._documents.keys() - {HEALTHY}
        if missing:
            raise ValueError(f"Wissensdokumente fehlen: {sorted(missing)}")
        self._k1, self._b = k1, b
        self._terms = {k: Counter(tokenize(d.text)) for k, d in self._documents.items()}
        self._mean = sum(c.total() for c in self._terms.values()) / len(self._terms)
        self._frequency = Counter(t for counts in self._terms.values() for t in counts)

    def get(self, fault: str) -> Document | None:
        return self._documents.get(fault)

    def search(self, query: str, limit: int = 3) -> list[Hit]:
        terms = set(tokenize(query))
        hits = []
        for fault, counts in self._terms.items():
            norm = self._k1 * (1 - self._b + self._b * counts.total() / self._mean)
            score = 0.0
            for term in terms & counts.keys():
                df = self._frequency[term]
                idf = math.log(1 + (len(self._terms) - df + 0.5) / (df + 0.5))
                score += idf * counts[term] * (self._k1 + 1) / (counts[term] + norm)
            if score > 0:
                hits.append(Hit(self._documents[fault], score))
        return sorted(hits, key=lambda h: h.score, reverse=True)[:limit]
